# BREACH-9: ZERO HOUR — Phase 1–5 Setup

## Primitive scene checklist

1. Create a Camera at `(0, 1.4, 0)`, facing forward toward `+Z`. Add `PlayerController` and `DualDoorBreach` to that same Camera.
2. Create two empty door-pivot objects in front of the camera: left at `(-1, 1.4, 3)` and right at `(1, 1.4, 3)`. Keep them separate from the Camera hierarchy.
3. Add a Cube child to each pivot, scale it to about `(1, 2.2, 0.2)`, and offset the left leaf child by `(+0.5, 0, 0)` and the right leaf child by `(-0.5, 0, 0)` so each pivot is at its outer hinge.
4. Assign the left and right pivot transforms to `DualDoorBreach`. Keep their initial transforms closed; adjust the open angles and slide distance in the Inspector if the hinges swing the wrong way for your scene.
5. Press Play. The cursor locks; use the mouse to look, `Q` for FAST ENTRY, `E` for SAFE ENTRY, `R` to reset, and `Escape` to release the cursor. Click to recapture it; that first click only recaptures, and the next click fires.
6. To see the hitscan tracer in the Game view, enable **Gizmos**. Hits are also logged in the Console. The ray originates at the center of the camera view.

`OnBreachComplete` fires once when the selected door finishes opening. Phase 1/2 leave scoring and target spawning to later systems; the Phase 3 `RoomManager` subscribes to this event and captures `CurrentScoreMultiplier` (2x for FAST, 1x for SAFE). Other consumers can also subscribe with `breach.OnBreachComplete += HandleBreachComplete`.

## Quick Play checks

- `Q` opens only the left pivot in 0.45 seconds; `E` opens only the right pivot in 0.7 seconds. Both show a brief camera shake.
- After the door opens, FAST eases to `Time.timeScale = 0.35` and holds for 1.2 real seconds; SAFE eases to `0.45` and holds for 1.8 real seconds. Both then ease back to `1.0`.
- Press `R` during opening, during slow motion, and after completion. Each time, both doors and the camera return to their authored transforms, time scale becomes `1.0`, and another entry can be chosen.
- Subscribe to `OnBreachComplete` and verify one callback per choice with the matching `EntryType` and multiplier.

## Phase 3 — Room targets and DataCore

1. Keep `DualDoorBreach` on the player Camera. Create an empty room-coordinator object in the target room and add `RoomManager`; assign the Camera's `DualDoorBreach` to `breachController` and a floor-level room-center transform to `roomOrigin`.
2. Create seven distinct primitive targets (for example, Cubes or Spheres) at the desired layout offsets around `roomOrigin`. These authored transforms are the pool's spawn points. Each target must have its Collider and Renderer on the same GameObject as `TargetEntity`, because the player forwards the ray hit from that collider. Keep the primitives in the room, not under a door that moves during entry.
3. Assign all seven `TargetEntity` components to `targetPool`. Their pool slots are reassigned for each entry: FAST is HostileDrone ×3, FriendlyUnit ×1, HoloDecoy ×2, DataCore ×1; SAFE is HostileDrone ×2, FriendlyUnit ×1, HoloDecoy ×1, DataCore ×1. FAST scales the authored offsets by `fastLayoutScale` (default 0.75); SAFE spreads them with `safeLayoutScale` (default 1.25). Keep the first five offsets suitable for the SAFE layout.
4. `TargetEntity` discovers child renderers/colliders automatically when its arrays are empty. Its colors are Inspector fields (bright red hostile, bright blue friendly, amber decoy, cyan core); use a shader exposing `_Color` or `_BaseColor`, and an emission-capable shader for the optional cyan glow. Visual feedback uses `MaterialPropertyBlock`, not per-frame material instances.
5. Leave `requireClearBeforeCore` enabled to lock the core until every hostile is neutralized, or disable it for immediate high-risk core capture. Hostile `reactionMs` is measured from the breach-complete real-time timestamp. `OnTargetResolved(type, isValidHit, reactionMs)` is forwarded by `RoomManager`; `isValidHit` is true for hostiles and a secured core, false for friendly hits and decoys. `OnTargetPenalty(type)` reports the friendly/decoy penalty hook without adding a scoring or time system.
6. Subscribe to `RoomManager.OnRoomCleared` for the next phase. It fires once when the required objective is complete; with immediate core capture, securing the core clears the room even if hostiles remain.
7. `R` remains owned by `DualDoorBreach`. Its reset notification makes `RoomManager` reset the state and deactivate/restore every pooled target; do not add another R-key listener for Phase 3.

### Phase 3 quick Play checks

- Start the scene, press `Q`, and confirm seven targets activate with three hostiles and the 2x multiplier tag; after `R`, press `E` and confirm five targets activate with two hostiles and the 1x tag.
- With `requireClearBeforeCore` enabled, pulse the core before clearing hostiles and confirm it remains available; neutralize every hostile, capture the core, and confirm one `OnRoomCleared` event.
- Disable `requireClearBeforeCore`, replay, and capture the core first; confirm one `OnRoomCleared` event with hostiles still remaining.
- Pulse a friendly and a decoy; verify the friendly briefly flashes red, the decoy shimmers amber before its hit, and each reports one penalty without hostile credit. Pulse one hostile twice and confirm only one resolution callback and no further collider hit after neutralization.
- Repeat Q/E/R cycles and verify no target, color, counter, multiplier, or callback state leaks into the next room.

## Phase 4 — Game loop, HUD, and local leaderboard

1. Keep `PlayerController` and `DualDoorBreach` on the Camera. Add `GameManager` to that same Camera or a dedicated game-loop object, then assign `breachController`, `playerController`, and the room's `RoomManager` in the Inspector.
2. Create a Screen Space - Overlay Canvas with a `CanvasScaler` set to Scale With Screen Size (1920×1080 reference resolution) and an `EventSystem`. Import TextMeshPro Essential Resources if Unity prompts for them. Add `UIManager` to the Canvas and assign the `GameManager`.
3. Create three top-level UI panels (Idle, Playing, End Screen), each with a `CanvasGroup`, and wire them to `idlePanel`, `playingPanel`, and `endScreenPanel`. Put the title, Q/E prompt, and a leaderboard `TextMeshProUGUI` on Idle; the timer, score, combo, entry multiplier, remaining-hostiles labels, centered crosshair text, and time-feedback text on Playing; and final score, average reaction, accuracy, rooms cleared, initials field, save button/status, top-10 text, and auto-reset countdown on End Screen.
4. Assign the corresponding TextMeshPro fields and CanvasGroups on `UIManager`. Anchor the crosshair at the center of the Canvas, keep the time-feedback label near it, and use bright white/cyan text with green positive and red penalty feedback for booth readability. The script wires the Save button listener when `saveButton` is assigned.
5. Configure the initials `TMP_InputField` for at most three alphanumeric characters; it defaults to `C9F` if left blank. The local offline board is stored at `Application.persistentDataPath/leaderboard.json`, keeps the Top 10, and is readable through `LeaderboardManager.GetTopEntries()` without network access.
6. `Q` starts FAST (2x) and `E` starts SAFE (1x); the 60-second run timer starts on the accepted keypress. LMB fires while Playing. Hostile hits award score/combo and +2s; friendly/decoy hits break combo and deduct 3s/1s; a room clear grants its one-time 500×entry-multiplier and +3s bonus, then closes the doors and resets the room pool for the next Q/E entry without a scene reload.
7. When time reaches zero, the End Screen freezes gameplay. Save a run once with the initials button; after 15 seconds without keyboard or mouse input the system returns to Idle. `R` remains owned by `DualDoorBreach` in every state and synchronously resets the run, doors, room, camera, cursor state, and time scale.

### Phase 4 quick Play checks

- Start with `Q`; confirm the timer begins at 60.0s, the badge shows x2, and the timer continues to count real seconds during slow motion. Repeat with `E` and confirm x1.
- Fire at hostiles, friendly units, decoys, and the core. Confirm score/combo/reaction statistics, each time bonus/penalty, accuracy, and the friendly/decoy counters behave as expected.
- Clear a room and confirm one room bonus, +3s, a smooth close, and a clean next room on the next Q/E without a scene reload.
- Let the timer expire; verify result stats, initials save, Top 10 ordering, and the 15-second no-input auto-return. Press a key or move the mouse near timeout and verify the inactivity countdown restarts.
- Press `R` during play, during slow motion, and on the End Screen; confirm one reset path restores the scene and `Time.timeScale = 1.0` without a stale HUD flash or duplicated event.
- Run `& '.\Tests\verify_phase4.ps1'` for pure C# scoring/leaderboard and integration source-contract checks. Unity PlayMode verification must be performed in the actual Unity project.

## Phase 5 — Game feel, audio, impact VFX, and spectator display

1. Add `FeedbackManager` to the Camera or game-loop object. Assign its `breachController` and `gameManager`; assign an `AudioSource` if desired, otherwise one is created automatically. The source is configured for 2D booth playback and a small set of voices is pooled for overlapping cues.
2. Audio is ready without imported assets: empty cue slots synthesize a low thump/whoosh, slow-motion sweeps, a combo-pitched hostile pop, penalty buzz, and objective chord once at startup. Drop optional clips into `doorBreachClip`, `slowMotionEnterClip`, `slowMotionExitClip`, `hostileNeutralizedClip`, `penaltyClip`, or `objectiveSecuredClip` to override individual cues; optional `fallbackClickClip` and `fallbackChimeClip` fill the simple transition/penalty and objective slots. Keep the primary `AudioSource` audible to the Camera's `AudioListener`.
3. Tune `hitStopSeconds` from its default `0.03` seconds (Inspector range `0–0.1`). The hit-stop request is coordinated by `DualDoorBreach`, advances on unscaled time, and resumes the current slow-motion scale. `R` cancels it and clears audio, vignette and pooled particles. The procedural edge vignette Canvas and six-burst pool are created once if no `Image` or particle pool is assigned; no external textures/materials are needed.
4. For the optional booth monitor, create a second display Canvas with a `CanvasScaler` and three large high-contrast TMP text objects for status, leaderboard, and best reaction time. Attach `SpectatorDisplayUI` to that Canvas and assign `spectatorCanvas`, `gameManager`, `statusText`, `leaderboardText`, and `bestReactionText`. Leave `showOnSecondaryDisplay` enabled to route the Canvas to display 2; it activates that display only when present and otherwise keeps the spectator Canvas disabled so it cannot cover the player HUD. Turn the option off to disable spectator output.
5. Use large type (roughly 36–56 px at 1080p), strong contrast, and a wide leaderboard column for 10-foot readability. The board refreshes from the offline `GetTopEntries()` snapshot twice per second; the best reaction is the fastest hostile reaction recorded for the current local calendar day and persists separately at `Application.persistentDataPath/daily-reaction.json`.

### Phase 5 quick Play checks

- Leave all cue clips empty and verify synthesized audio plays for breach, slow-motion transitions, hostile, penalty, and room clear; then override one cue with an AudioClip and confirm the remaining fallbacks still work.
- Hit a hostile during slow motion: confirm one impact burst at the ray hit point, a short freeze that resumes at the existing slow-motion scale, and a pop that pitches up as combo grows. Hit a friendly and decoy and confirm a dull buzz and red edge flash; positive time feedback flashes green.
- Press `R` while hit-stop is active and verify immediate time-scale restoration, closed doors, reset room, stopped effects, and clean subsequent feedback.
- With two displays connected, enable the spectator option and verify only display 2 shows the Top 10, live/ready status, and today's best reaction. Disconnect/disable the second display and verify the spectator canvas stays off the player HUD.
- Run `& '.\Tests\verify_phase5.ps1'` for pure synthesis/daily-record and source-contract checks. Use the existing Phase 1–4 scripts for regression checks; Unity audio, particle appearance, and multi-display routing require the actual Unity project and booth hardware.