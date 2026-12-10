import { test, mock } from "node:test";
import assert from "node:assert/strict";
import worker, {
  AIQuota, LIMITS, prepareState, reserveProof, issueSession, reserveChat, validateChat, readJson,
} from "./worker.mjs";

const origin = "https://game.example";
const env = {
  ENABLED: "true", ALLOWED_ORIGINS: origin,
  OPENAI_API_KEY: "test-provider-credential", TURNSTILE_SECRET_KEY: "test-verification-credential",
};
const now = Date.parse("2026-12-10T12:00:00Z");
const chat = { messages: [{ role: "user", content: "Write a fictional mystery." }] };

function sessionState() {
  const state = prepareState(undefined, now);
  reserveProof(state, "ip", "proof", now);
  issueSession(state, "session", "ip", origin, now);
  return state;
}

function storage() {
  let state;
  let pending = Promise.resolve();
  return {
    snapshot: () => structuredClone(state),
    transaction(callback) {
      const task = pending.then(async () => {
        let next = structuredClone(state);
        const result = await callback({
          get: async () => next,
          put: async (_key, value) => { next = structuredClone(value); },
        });
        state = next;
        return result;
      });
      pending = task.catch(() => {});
      return task;
    },
  };
}

function request(path, body, token, requestOrigin = origin) {
  const headers = { Origin: requestOrigin, "Content-Type": "application/json", "CF-Connecting-IP": "192.0.2.1" };
  if (token) headers.Authorization = "Bearer " + token;
  return new Request("https://proxy.example" + path, { method: "POST", headers, body: JSON.stringify(body) });
}

test("chat schema rejects arbitrary provider options, roles and oversized history", () => {
  assert.throws(() => validateChat({ ...chat, model: "expensive-model" }), /bounded messages/);
  assert.throws(() => validateChat({ ...chat, url: "https://attacker.example" }), /bounded messages/);
  assert.throws(() => validateChat({ messages: [{ role: "tool", content: "tool output" }] }), /Invalid chat/);
  assert.throws(() => validateChat({ messages: [{ role: "user", content: "x".repeat(LIMITS.inputBytes) }] }), /too long/);
  assert.throws(() => validateChat({ messages: Array(LIMITS.messages + 1).fill(chat.messages[0]) }), /bounded messages/);
  const result = validateChat(chat);
  assert.equal(result.messages.length, 2);
  assert.ok(result.units > LIMITS.outputTokens);
});

test("streamed JSON is size-limited even without Content-Length", async () => {
  const body = new ReadableStream({
    start(controller) {
      controller.enqueue(new TextEncoder().encode('{"large":"'));
      controller.enqueue(new TextEncoder().encode("x".repeat(4096)));
      controller.close();
    },
  });
  const req = new Request("https://proxy.example/chat", {
    method: "POST", body, duplex: "half", headers: { "Content-Type": "application/json" },
  });
  await assert.rejects(readJson(req, 32), /too large/);
});

test("verification proofs cannot mint multiple sessions and per-IP issuance is capped", () => {
  const state = sessionState();
  assert.throws(() => reserveProof(state, "ip", "proof", now), /already been used/);
  issueSession(state, "second", "ip", origin, now);
  assert.throws(() => issueSession(state, "third", "ip", origin, now), /allowance/);
});

test("sessions bind to IP/origin, expire, and enforce paid-call allowance", () => {
  const state = sessionState();
  assert.throws(() => reserveChat(state, "session", "other-ip", origin, 100, "lease", now), /verification/);
  assert.throws(() => reserveChat(state, "session", "ip", "https://other.example", 100, "lease", now), /verification/);
  assert.throws(() => reserveChat(state, "session", "ip", origin, 100, "lease",
    now + LIMITS.sessionSeconds * 1000), /verification/);
  state.sessions.session.calls = LIMITS.sessionRequests;
  assert.throws(() => reserveChat(state, "session", "ip", origin, 100, "lease", now), /allowance/);
});

test("global request, token reservation, and in-flight limits fail closed", () => {
  const state = sessionState();
  state.requests = LIMITS.requestsPerDay;
  assert.throws(() => reserveChat(state, "session", "ip", origin, 1, "lease", now), /allowance/);
  state.requests = 0;
  state.units = LIMITS.tokenUnitsPerDay - 100;
  assert.throws(() => reserveChat(state, "session", "ip", origin, 101, "lease", now), /allowance/);
  state.units = 0;
  for (let i = 0; i < LIMITS.concurrentRequests; i++)
    reserveChat(state, "session", "ip", origin, 100, "lease" + i, now);
  assert.throws(() => reserveChat(state, "session", "ip", origin, 100, "extra", now), /busy/);
  assert.equal(state.requests, LIMITS.concurrentRequests);
  prepareState(state, now + 60001);
  reserveChat(state, "session", "ip", origin, 100, "recovered", now + 60001);
});

test("quotas roll over at UTC midnight without resetting unexpired session allowances", () => {
  const state = sessionState();
  state.requests = LIMITS.requestsPerDay;
  state.units = LIMITS.tokenUnitsPerDay;
  state.sessions.session.expires = now + 86400000;
  state.sessions.session.calls = 12;
  prepareState(state, now + 86400000 - 1);
  assert.equal(state.requests, 0);
  assert.equal(state.units, 0);
  assert.equal(state.sessions.session.calls, 12);
});

test("the public boundary rejects unknown/null origins and forwards no credential", async () => {
  for (const badOrigin of ["null", "https://attacker.example"]) {
    const response = await worker.fetch(request("/session", { turnstileToken: "proof" }, null, badOrigin), env);
    assert.equal(response.status, 403);
    assert.equal(response.headers.get("Access-Control-Allow-Origin"), null);
    assert.ok(!(await response.text()).includes(env.OPENAI_API_KEY));
  }
  const preflight = await worker.fetch(new Request("https://proxy.example/chat", {
    method: "OPTIONS", headers: { Origin: origin, "Access-Control-Request-Method": "POST" },
  }), env);
  assert.equal(preflight.status, 204);
  assert.equal(preflight.headers.get("Access-Control-Allow-Origin"), origin);
  assert.equal(preflight.headers.get("Access-Control-Allow-Credentials"), null);
});

test("Turnstile verification checks hostname and action, not just success", async () => {
  const store = storage();
  const quota = new AIQuota({ storage: store }, env);
  const upstream = mock.method(globalThis, "fetch", async () =>
    Response.json({ success: true, hostname: "attacker.example", action: "mysterium_session" }));
  try {
    assert.equal((await quota.fetch(request("/session", { turnstileToken: "proof" }))).status, 403);
    assert.equal(Object.keys(store.snapshot().sessions).length, 0);
  } finally { upstream.mock.restore(); }
});

test("verified requests use fixed provider settings and redact upstream failures", async () => {
  const store = storage();
  const quota = new AIQuota({ storage: store }, env);
  let providerCalls = 0;
  let providerFails = false;
  const upstream = mock.method(globalThis, "fetch", async (url, options) => {
    if (url.includes("siteverify"))
      return Response.json({ success: true, hostname: "game.example", action: "mysterium_session" });
    assert.equal(url, "https://api.openai.com/v1/chat/completions");
    assert.equal(options.headers.Authorization, "Bearer " + env.OPENAI_API_KEY);
    const body = JSON.parse(options.body);
    assert.equal(body.model, "gpt-4o-mini");
    assert.equal(body.max_completion_tokens, LIMITS.outputTokens);
    assert.equal(body.store, false);
    providerCalls++;
    return providerFails
      ? new Response(env.OPENAI_API_KEY, { status: 401 })
      : Response.json({ choices: [{ message: { content: "A fictional clue." } }], internal: env.OPENAI_API_KEY });
  });
  try {
    const session = await quota.fetch(request("/session", { turnstileToken: "proof" }));
    assert.equal(session.status, 200);
    const { sessionToken } = await session.json();
    assert.equal((await quota.fetch(request("/session", { turnstileToken: "proof" }))).status, 403);
    const result = await quota.fetch(request("/chat", chat, sessionToken));
    assert.equal(result.status, 200);
    assert.equal((await result.json()).choices[0].message.content, "A fictional clue.");
    providerFails = true;
    const failed = await quota.fetch(request("/chat", chat, sessionToken));
    assert.equal(failed.status, 502);
    assert.ok(!(await failed.text()).includes(env.OPENAI_API_KEY));
    assert.equal(store.snapshot().requests, 2, "failed paid requests still consume allowance");
    assert.equal(Object.keys(store.snapshot().leases).length, 0);
    assert.equal(providerCalls, 2);
  } finally { upstream.mock.restore(); }
});

test("parallel requests reserve the global cap atomically before provider calls", async () => {
  const store = storage();
  const quota = new AIQuota({ storage: store }, env);
  let unblock;
  const waiting = new Promise(resolve => { unblock = resolve; });
  let started;
  const providerStarted = new Promise(resolve => { started = resolve; });
  const upstream = mock.method(globalThis, "fetch", async url => {
    if (url.includes("siteverify"))
      return Response.json({ success: true, hostname: "game.example", action: "mysterium_session" });
    started();
    await waiting;
    return Response.json({ choices: [{ message: { content: "Clue." } }] });
  });
  try {
    const session = await quota.fetch(request("/session", { turnstileToken: "proof" }));
    const { sessionToken } = await session.json();
    await quota.update(state => { state.requests = LIMITS.requestsPerDay - 1; });
    const first = quota.fetch(request("/chat", chat, sessionToken));
    await providerStarted;
    const second = await quota.fetch(request("/chat", chat, sessionToken));
    assert.equal(second.status, 429);
    unblock();
    assert.equal((await first).status, 200);
    assert.equal(store.snapshot().requests, LIMITS.requestsPerDay);
  } finally {
    unblock();
    upstream.mock.restore();
  }
});

test("disabled backend and missing secrets never reach the provider", async () => {
  const quota = new AIQuota({ storage: storage() }, { ...env, ENABLED: "false" });
  const result = await quota.fetch(request("/session", { turnstileToken: "proof" }));
  assert.equal(result.status, 503);
});
