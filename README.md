# CPTS-322

## Mysterium Noir case setup

At the start of each case, the `Story` component picks one entry from its `Weapons` list and stores it as `Weapon`. Edit the list in the Unity Inspector to change the pool. Blank entries are ignored, and at least one entry is required. The chosen weapon is used in both the generated case and the fallback story.

Case and character generation use the OpenAI API. Place an `api-key.json` file containing `{"apiKey":"YOUR_KEY"}` in the `MysteriumNoir` project folder. In the Unity Editor, the repository root is also supported. Both locations are ignored by Git. For a standalone build, put the file beside the executable. Restart Play mode or the game after changing the key. A valid key, network connection, and available API quota are required.

## Settings

From the main menu, select Settings to adjust master volume and mouse sensitivity with sliders. Mouse sensitivity defaults to 5 until changed. Click fullscreen, graphics quality, or VSync to cycle their values. Changes take effect immediately and are saved when returning to the menu. Use Back or Escape to return. Exit closes the standalone game or stops Play mode in the Unity Editor.

During gameplay, press Escape to pause. Choose Continue, Settings, or Quit to Main Menu. During investigation, Skip Investigation goes directly to interrogation. Escape closes settings first, then resumes the game.

In WASD mode, use WASD or the arrow keys to move; releasing the direction keys stops movement immediately. Controller axes do not drive this mode. One move is spent per second, even while standing still. The timer stops while the game is paused.
When moves run out, movement locks and the out-of-moves screen appears. Press Enter to continue to interrogation.

## Interrogation and accusation

The launch-generated case and suspects persist between scenes. Interrogation waits for the suspects' knowledge and backstories to finish generating and provides 20 questions per interrogation. If generation fails, the selection screen reports the error. Previous conversations remain visible and are remembered by the suspects.

Use Skip to Accusation at the bottom of interrogation to open the placeholder accusation screen. Choose a suspect to see whether the accusation was correct, or pass to return to investigation for another day with the same case and memories. Correct accusations receive S, A, B, C, D, or F for days 1, 2, 3, 4, 5, or 6 and later, respectively. The grade thresholds are public fields on the GameManager for balancing.

The accusation UI is editable in `Assets/Master/Scenes/level-accusation.unity`, under `Accusation Manager > Accusation Canvas`. Both the suspect-selection and result panels are scene GameObjects; enable the result panel temporarily to edit it. The manager only fills in suspect names, the day, and the result at runtime. Button actions and suspect indices are wired in each Button's On Click list.