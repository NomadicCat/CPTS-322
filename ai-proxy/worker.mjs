export const LIMITS = Object.freeze({
  requestBytes: 49152,
  inputBytes: 32768,
  outputTokens: 1500,
  messages: 48,
  sessionSeconds: 3600,
  sessionRequests: 80,
  ipSessionsPerDay: 2,
  sessionAttemptsPerDay: 200,
  sessionAttemptsPerMinute: 5,
  requestsPerDay: 300,
  tokenUnitsPerDay: 2000000,
  concurrentRequests: 6,
});

const SYSTEM_PROMPT = "You power Mysterium Noir, a fictional detective game. " +
  "Write only the requested fictional case material or in-character detective dialogue. " +
  "Do not provide unrelated assistance.";
const encoder = new TextEncoder();

class HttpError extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

function json(value, status = 200) {
  return new Response(JSON.stringify(value), {
    status,
    headers: { "Content-Type": "application/json", "Cache-Control": "no-store" },
  });
}

export async function readJson(request, maxBytes) {
  if (!request.headers.get("content-type")?.toLowerCase().startsWith("application/json"))
    throw new HttpError(415, "Content-Type must be application/json.");
  if (Number(request.headers.get("content-length")) > maxBytes)
    throw new HttpError(413, "Request is too large.");
  const reader = request.body?.getReader();
  if (!reader) throw new HttpError(400, "A JSON body is required.");
  const chunks = [];
  let length = 0;
  try {
    while (true) {
      const { done, value } = await reader.read();
      if (done) break;
      length += value.byteLength;
      if (length > maxBytes) {
        await reader.cancel();
        throw new HttpError(413, "Request is too large.");
      }
      chunks.push(value);
    }
  } finally {
    reader.releaseLock();
  }
  const bytes = new Uint8Array(length);
  let offset = 0;
  for (const chunk of chunks) {
    bytes.set(chunk, offset);
    offset += chunk.byteLength;
  }
  try {
    return JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(bytes));
  } catch {
    throw new HttpError(400, "Invalid JSON.");
  }
}

export function validateChat(body) {
  if (!body || Object.keys(body).some(key => key !== "messages") ||
      !Array.isArray(body.messages) || body.messages.length < 1 || body.messages.length > LIMITS.messages)
    throw new HttpError(400, "Supply only a bounded messages array.");
  let bytes = encoder.encode(SYSTEM_PROMPT).byteLength;
  const messages = body.messages.map(message => {
    if (!message || Object.keys(message).some(key => key !== "role" && key !== "content") ||
        !["system", "user", "assistant"].includes(message.role) ||
        typeof message.content !== "string" || !message.content.trim())
      throw new HttpError(400, "Invalid chat message.");
    bytes += encoder.encode(message.content).byteLength + 32;
    return { role: message.role, content: message.content };
  });
  if (bytes > LIMITS.inputBytes) throw new HttpError(413, "Conversation is too long. Start a new case.");
  // Reserve conservatively before the paid request; failures are not refunded.
  return {
    messages: [{ role: "system", content: SYSTEM_PROMPT }, ...messages],
    units: bytes + LIMITS.outputTokens,
  };
}

async function digest(text) {
  const bytes = await crypto.subtle.digest("SHA-256", encoder.encode(text));
  return Array.from(new Uint8Array(bytes), byte => byte.toString(16).padStart(2, "0")).join("");
}

async function ipHash(ip, secret) {
  const key = await crypto.subtle.importKey("raw", encoder.encode(secret),
    { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  const hash = await crypto.subtle.sign("HMAC", key, encoder.encode(ip));
  return Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, "0")).join("");
}

export function prepareState(state, now) {
  state ??= { day: "", requests: 0, units: 0, attempts: 0, ips: {}, sessions: {}, proofs: {}, leases: {} };
  const day = new Date(now).toISOString().slice(0, 10);
  if (state.day !== day) {
    Object.assign(state, { day, requests: 0, units: 0, attempts: 0, ips: {} });
  }
  for (const [key, session] of Object.entries(state.sessions))
    if (session.expires <= now) delete state.sessions[key];
  for (const [key, expires] of Object.entries(state.proofs))
    if (expires <= now) delete state.proofs[key];
  for (const [key, lease] of Object.entries(state.leases))
    if (lease.expires <= now) delete state.leases[key];
  return state;
}

export function reserveProof(state, ip, proof, now) {
  if (state.proofs[proof]) throw new HttpError(403, "Verification has already been used.");
  const minute = Math.floor(now / 60000);
  const bucket = state.ips[ip] ??= { sessions: 0, minute, attempts: 0 };
  if (bucket.minute !== minute) Object.assign(bucket, { minute, attempts: 0 });
  if (bucket.sessions >= LIMITS.ipSessionsPerDay || bucket.attempts >= LIMITS.sessionAttemptsPerMinute ||
      state.attempts >= LIMITS.sessionAttemptsPerDay)
    throw new HttpError(429, "Verification allowance reached. Try again later.");
  state.attempts++;
  bucket.attempts++;
  // Turnstile replay detection is eventually consistent; reject local replays atomically too.
  state.proofs[proof] = now + 300000;
}

export function issueSession(state, token, ip, origin, now) {
  const bucket = state.ips[ip];
  if (!bucket || bucket.sessions >= LIMITS.ipSessionsPerDay)
    throw new HttpError(429, "Daily player allowance reached.");
  bucket.sessions++;
  state.sessions[token] = { ip, origin, expires: now + LIMITS.sessionSeconds * 1000, calls: 0 };
}

export function reserveChat(state, token, ip, origin, units, lease, now) {
  const session = state.sessions[token];
  if (!session || session.expires <= now || session.ip !== ip || session.origin !== origin)
    throw new HttpError(401, "Player verification expired or changed. Please verify again.");
  if (session.calls >= LIMITS.sessionRequests || state.requests >= LIMITS.requestsPerDay ||
      state.units + units > LIMITS.tokenUnitsPerDay)
    throw new HttpError(429, "The game's AI allowance has been reached. Try again tomorrow.");
  if (Object.keys(state.leases).length >= LIMITS.concurrentRequests)
    throw new HttpError(429, "The game's AI is busy. Please try again shortly.");
  state.requests++;
  state.units += units;
  session.calls++;
  // Survives Worker restarts; abandoned calls hold a slot until their deadline.
  state.leases[lease] = { expires: now + 60000 };
}

export class AIQuota {
  constructor(ctx, env) {
    this.storage = ctx.storage;
    this.env = env;
  }

  async update(mutator) {
    return this.storage.transaction(async tx => {
      const now = Date.now();
      const state = prepareState(await tx.get("state"), now);
      const result = mutator(state, now);
      await tx.put("state", state);
      return result;
    });
  }

  async fetch(request) {
    try {
      if (this.env.ENABLED !== "true" || !this.env.OPENAI_API_KEY || !this.env.TURNSTILE_SECRET_KEY)
        throw new HttpError(503, "The game's AI is not enabled. Contact the game publisher.");
      const origin = request.headers.get("Origin");
      const ip = request.headers.get("CF-Connecting-IP");
      if (!ip || !allowedOrigin(origin, this.env))
        throw new HttpError(403, "Request is not allowed.");
      const hashedIp = await ipHash(ip, this.env.TURNSTILE_SECRET_KEY);
      const path = new URL(request.url).pathname;
      if (path === "/session") return await this.session(request, hashedIp, ip, origin);
      if (path === "/chat") return await this.chat(request, hashedIp, origin);
      throw new HttpError(404, "Not found.");
    } catch (error) {
      return errorResponse(error);
    }
  }

  async session(request, hashedIp, ip, origin) {
    const body = await readJson(request, 4096);
    if (!body || Object.keys(body).some(key => key !== "turnstileToken") ||
        typeof body.turnstileToken !== "string" || !body.turnstileToken || body.turnstileToken.length > 2048)
      throw new HttpError(400, "A verification token is required.");
    const proof = await digest(body.turnstileToken);
    await this.update((state, now) => reserveProof(state, hashedIp, proof, now));
    const verification = await fetch("https://challenges.cloudflare.com/turnstile/v0/siteverify", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ secret: this.env.TURNSTILE_SECRET_KEY, response: body.turnstileToken, remoteip: ip }),
      signal: AbortSignal.timeout(10000),
    });
    if (!verification.ok) throw new HttpError(503, "Player verification is unavailable.");
    const result = await verification.json();
    if (result.success !== true || result.action !== "mysterium_session" ||
        result.hostname !== new URL(origin).hostname)
      throw new HttpError(403, "Player verification failed. Please try again.");
    const token = crypto.randomUUID() + crypto.randomUUID();
    const hash = await digest(token);
    await this.update((state, now) => issueSession(state, hash, hashedIp, origin, now));
    return json({ sessionToken: token, expiresIn: LIMITS.sessionSeconds });
  }

  async chat(request, hashedIp, origin) {
    const authorization = request.headers.get("Authorization");
    if (!/^Bearer [0-9a-f-]{72}$/.test(authorization ?? ""))
      throw new HttpError(401, "Player verification is required.");
    const token = await digest(authorization.slice(7));
    const { messages, units } = validateChat(await readJson(request, LIMITS.requestBytes));
    const lease = crypto.randomUUID();
    await this.update((state, now) => reserveChat(state, token, hashedIp, origin, units, lease, now));
    try {
      const upstream = await fetch("https://api.openai.com/v1/chat/completions", {
        method: "POST",
        headers: { "Content-Type": "application/json", Authorization: "Bearer " + this.env.OPENAI_API_KEY },
        body: JSON.stringify({ model: "gpt-4o-mini", messages, max_completion_tokens: LIMITS.outputTokens, store: false }),
        signal: AbortSignal.timeout(45000),
      });
      if (!upstream.ok) throw new HttpError(502, "The AI provider could not complete the request. Please try again later.");
      const result = await readJson(upstream, 262144);
      const content = result?.choices?.[0]?.message?.content;
      if (typeof content !== "string" || !content.trim())
        throw new HttpError(502, "The AI provider returned an empty response.");
      return json({ choices: [{ message: { role: "assistant", content } }] });
    } finally {
      await this.update(state => { delete state.leases[lease]; });
    }
  }
}

function allowedOrigin(origin, env) {
  if (!origin || origin === "null") return false;
  return (env.ALLOWED_ORIGINS ?? "").split(",").map(value => value.trim()).includes(origin) &&
    /^https:\/\/[^/?#]+$/.test(origin);
}

function errorResponse(error) {
  if (error instanceof HttpError) return json({ error: error.message }, error.status);
  console.error("AI proxy request failed:", error?.name ?? "UnknownError");
  return json({ error: "The game's AI service is temporarily unavailable." }, 503);
}

export default {
  async fetch(request, env) {
    const origin = request.headers.get("Origin");
    let response;
    try {
      if (!allowedOrigin(origin, env) || new URL(request.url).protocol !== "https:")
        throw new HttpError(403, "Request is not allowed.");
      if (!["/session", "/chat"].includes(new URL(request.url).pathname))
        throw new HttpError(404, "Not found.");
      if (request.method === "OPTIONS") {
        if (request.headers.get("Access-Control-Request-Method") !== "POST")
          throw new HttpError(405, "Only POST is allowed.");
        response = new Response(null, { status: 204 });
      } else {
        if (request.method !== "POST") throw new HttpError(405, "Only POST is allowed.");
        const quota = env.AI_QUOTA.get(env.AI_QUOTA.idFromName("global-v1"));
        response = await quota.fetch(request);
      }
    } catch (error) {
      response = errorResponse(error);
    }
    const headers = new Headers(response.headers);
    headers.set("Cache-Control", "no-store");
    headers.set("Vary", "Origin");
    headers.set("X-Content-Type-Options", "nosniff");
    if (allowedOrigin(origin, env)) {
      headers.set("Access-Control-Allow-Origin", origin);
      headers.set("Access-Control-Allow-Methods", "POST");
      headers.set("Access-Control-Allow-Headers", "Content-Type, Authorization");
    }
    return new Response(response.body, { status: response.status, headers });
  },
};
