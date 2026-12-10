# CPTS-322

## Mysterium Noir case setup

At the start of each case, the `Story` component picks one entry from its `Weapons` list and stores it as `Weapon`. Edit the list in the Unity Inspector to change the pool. Blank entries are ignored, and at least one entry is required. The chosen weapon is used in both the generated case and the fallback story.

The default weapon pool matches the six props in the investigation: Knife, Boombox, Lead Pipe, Wrench, Mug, and Fire Extinguisher. The GameManager finds placed GameObjects by their item name, such as `boombox`, without Inspector references. Plain names take priority over older `object-` names when both objects are interactable. To add a usable weapon, tag the prop `Object`, configure its collider and `InteractableObject` component, and add its name to the `Weapons` list. `pipe` matches `Lead Pipe`. Assign a child decal to the component's `Blood Splatter` field to show it only when the prop is the murder weapon.

Each case also creates a named victim with an age, gender, personality, and job, separate from the six suspects. The victim is dead, cannot be questioned or accused, and is included in the case and suspects' generated relationships and backstories.

The six suspects and the victim each get a unique name. Given names are chosen to fit the character's gender, and both parts of the name draw from their fictional family's naming tradition. Names are chosen locally before the story is generated.

After you select Start, the main menu shows **Preparing Case** while the game generates the story, clues, and character backstories. The investigation opens only when the case is ready. If preparation fails, press Enter to return and try again. Entering Play mode from a gameplay scene without a case opens the main menu so you can start a case there.

Case and character generation use the OpenAI API. Place an `api-key.json` file containing `{"apiKey":"YOUR_KEY"}` in the `MysteriumNoir` project folder. In the Unity Editor, the repository root is also supported. Both locations are ignored by Git. For a standalone build, put the file beside the executable. Restart Play mode or the game after changing the key. A valid key, network connection, and available API quota are required.

### GitHub Actions WebGL builds

**Warning:** GitHub Secrets keep the key out of Git, not out of the game. The downloadable artifact contains the key, and anyone who can play a hosted WebGL build can retrieve it. Use a separate, restricted project key for a short-lived demo, monitor usage, and revoke it afterwards. Use a backend instead for public distribution. Never commit a real key.

1. In GitHub, open **Settings > Secrets and variables > Actions** and add `OPENAI_API_KEY` with the raw key (not JSON).
2. Configure [GameCI Unity activation](https://game.ci/docs/github/activation/): add `UNITY_EMAIL` and `UNITY_PASSWORD`, plus `UNITY_LICENSE` for a Personal license or `UNITY_SERIAL` for Pro. Do not commit these credentials.
3. After the workflow is on the default branch, open **Actions > Build WebGL with API key > Run workflow** and select that branch. It uses the project's Unity version and enabled scenes.
4. Download `MysteriumNoir-WebGL` from the completed run and extract it. Artifacts expire after one day. Host the entire extracted folder over HTTP(S), including its generated `index.html`, `Build`, `TemplateData`, and `StreamingAssets` contents; opening the HTML directly from disk will not work. Configure the host's [Unity WebGL compression headers](https://docs.unity3d.com/2022.3/Documentation/Manual/webgl-deploying.html) to match the build's compression settings, or enable Decompression Fallback in Unity's WebGL Publishing Settings before building.

The workflow builds first, then writes the secret to the output's `StreamingAssets/api-key.json`. The WebGL player fetches this file and waits for it before making AI requests. Missing or invalid configuration is reported as an error. For a manual WebGL build, create the same file in its output folder. Editor and desktop key loading are unchanged.

This manual workflow does not modify the existing Docker publishing workflow or deploy the generated build. Do not copy the injected key back into the repository or publish the artifact unintentionally.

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