import test from "node:test";
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import vm from "node:vm";

const source = await readFile(new URL("../MysteriumNoir/Assets/Plugins/WebGL/MysteriumVerification.jslib", import.meta.url), "utf8");

function browser({ fullscreen = false, response = { sessionToken: "player-session", expiresIn: 3600 } } = {}) {
  const callbacks = [];
  const removed = [];
  const requests = [];
  const timers = new Map();
  let widgetOptions;
  let exited = false;
  function element() {
    return {
      style: {}, children: [],
      appendChild(child) { this.children.push(child); },
      remove() { this.removed = true; },
    };
  }
  const document = {
    body: element(), head: element(), createElement: element,
    fullscreenElement: fullscreen ? {} : null,
    async exitFullscreen() { exited = true; document.fullscreenElement = null; },
  };
  const library = {};
  vm.runInNewContext(source, {
    LibraryManager: { library },
    mergeInto: Object.assign,
    UTF8ToString: value => value,
    document,
    window: { turnstile: {
      render(_element, options) { widgetOptions = options; return "widget-id"; },
      remove(id) { removed.push(id); },
    } },
    AbortController,
    setTimeout(callback) { timers.set(1, callback); return 1; },
    clearTimeout(id) { timers.delete(id); },
    SendMessage(...args) { callbacks.push(args); },
    async fetch(url, options) {
      requests.push({ url, options });
      return { ok: true, json: async () => response };
    },
  });
  library.MysteriumVerifyPlayer("AIManager", "https://proxy.example", "public-site-key");
  return {
    document, callbacks, removed, requests, timers,
    get widget() { return widgetOptions; },
    get exited() { return exited; },
  };
}

test("browser bridge exits canvas fullscreen and exchanges only a verification proof", async () => {
  const page = browser({ fullscreen: true });
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(page.exited, true);
  assert.equal(page.widget.action, "mysterium_session");
  page.widget.callback("verification-proof");
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(page.requests[0].url, "https://proxy.example/session");
  assert.equal(page.requests[0].options.credentials, "omit");
  assert.deepEqual(JSON.parse(page.requests[0].options.body), { turnstileToken: "verification-proof" });
  assert.deepEqual(page.callbacks[0], ["AIManager", "OnWebSession",
    JSON.stringify({ sessionToken: "player-session", expiresIn: 3600 })]);
  assert.deepEqual(page.removed, ["widget-id"]);
  assert.equal(page.document.body.children[0].removed, true);
  assert.equal(page.timers.size, 0);
});

test("canceling browser verification completes once and sends no AI request", () => {
  const page = browser();
  const overlay = page.document.body.children[0];
  const cancel = overlay.children[0].children[3];
  cancel.onclick();
  page.widget["error-callback"]();
  assert.equal(page.requests.length, 0);
  assert.equal(page.callbacks.length, 1);
  assert.match(JSON.parse(page.callbacks[0][2]).error, /canceled/);
  assert.equal(overlay.removed, true);
});

test("browser verification timeout removes the widget and reports an error", () => {
  const page = browser();
  page.timers.get(1)();
  assert.equal(page.callbacks.length, 1);
  assert.match(JSON.parse(page.callbacks[0][2]).error, /timed out/);
  assert.deepEqual(page.removed, ["widget-id"]);
});
