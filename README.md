# CPTS-322

## Mysterium Noir case setup

At the start of each case, the `Story` component picks one entry from its `Weapons` list and stores it as `Weapon`. Edit the list in the Unity Inspector to change the pool. Blank entries are ignored, and at least one entry is required. The chosen weapon is used in both the generated case and the fallback story.

The default weapon pool matches the six props in the investigation: Knife, Boombox, Lead Pipe, Wrench, Mug, and Fire Extinguisher. The GameManager finds placed GameObjects by their item name, such as `boombox`, without Inspector references. Plain names take priority over older `object-` names when both objects are interactable. To add a usable weapon, tag the prop `Object`, configure its collider and `InteractableObject` component, and add its name to the `Weapons` list. `pipe` matches `Lead Pipe`. Assign a child decal to the component's `Blood Splatter` field to show it only when the prop is the murder weapon.

Each case also creates a named victim with an age, gender, personality, and job, separate from the six suspects. The victim is dead, cannot be questioned or accused, and is included in the case and suspects' generated relationships and backstories.

The six suspects and the victim each get a unique name. Given names are chosen to fit the character's gender, and both parts of the name draw from their fictional family's naming tradition. Names are chosen locally before the story is generated.

After you select Start, the main menu shows **Preparing Case** while the game generates the story, clues, and character backstories. The investigation opens only when the case is ready. If preparation fails, press Enter to return and try again. Entering Play mode from a gameplay scene without a case opens the main menu so you can start a case there.

Case and character generation use the OpenAI API. For local Unity Editor development, place an `api-key.json` file containing `{"apiKey":"YOUR_KEY"}` in the `MysteriumNoir` project folder or repository root; both locations are ignored by Git. Local desktop development also supports a file beside the executable. Do not distribute that file with a public release. Public WebGL builds use the protected backend below, never a provider key in the browser.

### Secure itch.io / WebGL release

**Revoke any OpenAI key included in an earlier build or shared archive.** Remove old key-bearing releases/artifacts and rebuild; deleting the file from a new release does not invalidate previously downloaded copies. The checked-in older WebGL output is not the secure release; generate a new build.

The [Cloudflare Worker](ai-proxy/worker.mjs) stores the OpenAI key as a runtime secret. The browser verifies with Turnstile, receives an in-memory, IP/origin-bound one-hour session, and sends AI requests through the Worker. Only the Worker calls OpenAI. Deployment requires a Cloudflare account with Workers, SQLite-backed Durable Objects, and Turnstile. **The code is not deployed automatically.**

1. Make a private/draft itch.io upload so you can inspect the embedded game frame in browser developer tools. Evaluate `location.origin` **inside that frame**, not on the itch.io listing page. Record its exact HTTPS origin and hostname; these may be shared itch.io CDN domains. Do not use wildcard origins or allow `null`. Test browser verification in the actual frame before publishing.
2. Create a **Managed Turnstile widget** in Cloudflare. Allow the game frame's hostname. Its site key is public; its secret key is private.
3. Install Node.js 22+ and, in `ai-proxy`, run `npm ci` and `npx wrangler login`. Set `ALLOWED_ORIGINS` in [wrangler.toml](ai-proxy/wrangler.toml) to the exact frame origin (comma-separated for additional approved origins). Set `ENABLED = "true"` when ready to accept traffic.
4. In that directory, run `npx wrangler secret put OPENAI_API_KEY` and `npx wrangler secret put TURNSTILE_SECRET_KEY`; enter the respective keys at the prompts. Use a dedicated, restricted OpenAI project key. **Never** put these secrets in the build, GitHub build variables, source files, command-line arguments, or committed configuration. Run `npm test`, `npm run check`, then `npm run deploy`. Record the HTTPS Worker origin.
5. In GitHub **Settings > Secrets and variables > Actions > Variables**, set `AI_PROXY_URL` to that Worker origin and `TURNSTILE_SITE_KEY` to the public site key. Configure [GameCI Unity activation](https://game.ci/docs/github/activation/) secrets `UNITY_EMAIL`, `UNITY_PASSWORD`, and `UNITY_LICENSE` (Personal) or `UNITY_SERIAL` (Pro). The WebGL workflow does not use `OPENAI_API_KEY`; remove the old build secret if no other workflow needs it.
6. On the default branch, run **Actions > Build secure WebGL**. Download `MysteriumNoir-WebGL`, then upload its full contents to itch.io as an HTML game. Preserve `StreamingAssets/ai-config.json`. For manual builds, create this public file in the output: `{"proxyUrl":"https://YOUR-WORKER.workers.dev","turnstileSiteKey":"YOUR-PUBLIC-SITE-KEY"}`. No key file is shipped; the build guard rejects one under Assets.
7. Test a new case and interrogation in the hosted iframe: verification should appear on Start; network requests should go to `/session` and `/chat` on your Worker. Neither the archive nor browser requests should contain the OpenAI credential. Missing config, denied verification, quota exhaustion, and upstream failure must show an error rather than use a direct-OpenAI fallback. Set WebGL compression headers appropriately for itch.io, or enable Decompression Fallback in Unity's WebGL Publishing Settings.

#### Anonymous-play limits and costs

The backend fixes the provider endpoint/model (`gpt-4o-mini`), disables stored completions, bounds message count/input/output, and rejects client-selected models, URLs, tools, or extra fields. A single strongly consistent Durable Object enforces limits **before** paid calls, including parallel requests and Turnstile replays:

- 2 verified sessions per IP per UTC day; 80 AI calls per session, expiring after one hour. Shared networks share the IP allowance.
- 300 AI calls and 2,000,000 reserved token units globally per UTC day, whichever runs out first.
- At most 6 concurrent paid calls. Busy responses are explicit; the client does not automatically retry/duplicate paid operations.
- At most 200 verification attempts globally per day and 5 per IP per minute.

One case setup uses 13 AI calls; a question normally uses 2 (answer plus testimony classification). Limits are in `LIMITS` in [worker.mjs](ai-proxy/worker.mjs). Token units reserve UTF-8 input bytes plus message overhead and the maximum output tokens conservatively; failures consume their allowance too. **This is a usage ceiling, not a guaranteed dollar budget.** Provider pricing and Cloudflare Worker/Turnstile/storage costs are separate: configure account alerts/limits and monitor them. To stop paid calls, set `ENABLED = "false"` and redeploy; rotate the key if compromised. Never reset/change the Durable Object identity to bypass exhausted quotas.

Turnstile, CORS, and IP limits reduce abuse but cannot prove a request came from an unmodified game. A public anonymous client on a shared itch.io origin cannot have an unextractable password. Someone can consume the demo's allowance, and distributed IPs can bypass per-IP limits; the global ceiling still applies. The compatibility API accepts bounded chat messages from verified players, not server-owned game state. For stronger player isolation or guaranteed gameplay-only requests, require accounts/invites and move case/conversation state server-side before scaling. Explain the use of Cloudflare/OpenAI in your game's privacy notice; the backend retains keyed IP hashes and session/quota state, not dialogue, and never logs request bodies or provider errors.

## Settings

From the main menu, select Settings to adjust master volume and mouse sensitivity with sliders. Mouse sensitivity defaults to 5 until changed. Click fullscreen, graphics quality, or VSync to cycle their values. Changes take effect immediately and are saved when returning to the menu. Use Back or Escape to return. Exit closes the standalone game or stops Play mode in the Unity Editor.

During gameplay, press Escape to pause. Choose Continue, Settings, or Quit to Main Menu. During investigation, Skip Investigation goes directly to interrogation. Escape closes settings first, then resumes the game.

In WASD mode, use WASD or the arrow keys to move; releasing the direction keys stops movement immediately. Controller axes do not drive this mode. One move is spent per second, even while standing still. The timer stops while the game is paused.
When moves run out, movement locks and the out-of-moves screen appears. Press Enter to continue to interrogation.

## Interrogation and accusation

The generated case and suspects persist between scenes. Skip Investigation opens interrogation with the same case, without preparing it again. Interrogation provides 20 questions per interrogation. Previous conversations remain visible and are remembered by the suspects.

After winning, losing, or quitting to the main menu, selecting Play starts a fresh case with new suspects and a new victim, clears previous testimony and conversations, and resets the day to 1. Passing an accusation continues the current case instead.

After the final question's response finishes, an Out of Questions screen appears in the same style as Out of Moves. Press Enter to continue to accusation.

Use Skip to Accusation at the bottom of interrogation to open the placeholder accusation screen. Choose a suspect to see whether the accusation was correct, or pass to return to investigation for another day with the same case and memories. Correct accusations receive S, A, B, C, D, or F for days 1, 2, 3, 4, 5, or 6 and later, respectively. The grade thresholds are public fields on the GameManager for balancing.

The accusation UI is editable in `Assets/Master/Scenes/level-accusation.unity`, under `Accusation Manager > Accusation Canvas`. Both the suspect-selection and result panels are scene GameObjects; enable the result panel temporarily to edit it. The manager only fills in suspect names, the day, and the result at runtime. Button actions and suspect indices are wired in each Button's On Click list.