# BREACH-9: ZERO HOUR

A sixty-second first-person arcade shooter set in a 1977 Las Vegas casino hotel. Kick through a door,
clear the room, pick the next door, repeat until the clock runs out.

Unity **2022.3.62f3**, Built-In render pipeline, legacy Input Manager, TextMeshPro. Rooms, props, materials
and sounds are generated in code. The one exception is the three hostile characters, which need two free CC0 packs (see
[Characters and animation](#characters-and-animation)).

## Playing it

A finished build is one folder that needs nothing installed. Start it with one of its two launchers:

| Launcher | For |
|---|---|
| `Play BREACH-9 (720p).bat` | Any PC with integrated graphics. This is the size the game also opens at by default |
| `Play BREACH-9 (1080p, faster PCs).bat` | A PC with a separate graphics card. See [Performance](#performance) |

The launchers also run the game at *above normal* priority, keep it to a single copy on the first monitor, and warn
when a web browser is open.

Before opening a booth, work through [Docs/BOOTH-CHECKLIST.md](Docs/BOOTH-CHECKLIST.md) on the real screens.
[Docs/BOOTH-RUNSHEET.md](Docs/BOOTH-RUNSHEET.md) is the short page for running the day: starting, keys, sound, what to do when
something goes wrong, and how to record a clip.

## Building it from a fresh clone

You need Windows, Unity **2022.3.62f3** with Windows build support, and the two free packs listed under
[third-party files](#third-party-files-cc0-not-in-this-repository), unpacked into any folder. Then:

```powershell
powershell -ExecutionPolicy Bypass -File Setup\setup.ps1 -Unity <path to Unity.exe> -Quaternius <folder with both packs>
```

It checks each third-party file against the version the game was tested with, copies it into place, imports the
TextMeshPro resources, builds the scene and writes the game to `Builds/BREACH-9`. `-SceneOnly` stops before the
game build; after that, open `Assets/Scenes/Main.unity` and press Play.

In the editor the same two steps are **Breach > Build Scene** and **Breach > Build Windows Game**. Build Scene
deletes and regenerates `Assets/Breach/Generated` and overwrites `Main.unity`; do not hand-edit either.

## Controls

| Key | Action |
|---|---|
| W A S D | Move |
| Mouse | Look |
| Left Shift | Sprint |
| Space | Jump, or vault a waist-high obstacle |
| Left mouse | Fire |
| F | Kick |
| G | Pick up, then throw |
| R or T | Reload, during a run |
| Q | FAST ENTRY at the armed door (2x) |
| E | SAFE ENTRY at the armed door (1x) |
| R, held for a second | Restart: end the run and go back to the title. A bar fills while the key is down and letting go cancels it. It waits for a door kick and its slow motion to finish |
| R or Space, on the results | Play again at once, through the same kind of door |
| F1 / F2 / F3 | Booth operator: pick the crowd contract on the title screen |
| F4 | Booth operator, one display only: show the spectator screen. Left on at the title, it makes way for each run and returns afterwards |
| Escape | Release the cursor (click to recapture) |

## Rules

- A run is 60 seconds and starts on the first breach; the first door animation does not consume time.
  Time bonuses can raise the clock, capped at 90 seconds. The clock ignores slow motion.
- Points come from kills: `250 x combo x entry multiplier`. The combo resets after 4 seconds without a
  kill, or on hitting a civilian or a hologram. A headshot adds `100 x multiplier`.
- Kills add 2s. Clearing a room adds `500 x multiplier` and 3s. Civilian hit: -3s. Hologram: -1s.
- The vault briefcase is optional loot worth `300 x multiplier`; walk into it.
- Health is 100 and regenerates after 3.5 seconds without damage. At 0 the player goes down and the run ends as
  KNOCKED OUT; only a clock that runs out ends it with THE HOUSE CALLS TIME.
- FAST fields five hostiles near the door; SAFE fields three, further back. An ambush adds one or two more.
- The first room of a run is a gentler start for anyone who kicks the door in: the same five hostiles and the
  same 2x, but they join in one at a time. The first acts after about a second, then one every 4 seconds or as
  soon as somebody falls, and the bruiser is last. Every later room fights all at once.
- A quick response to an attack can add a flat bonus (see Reaction times).

## Rooms and cast

Seven rooms form a loop the player walks, always in this order:

| Room | Layout |
|---|---|
| Casino floor | Open gaming floor, columns, tables, slot machines |
| VIP lounge | Bar, sofas, booths |
| Hotel suites | Corridor with rooms off it |
| Underground gambling den | Brick basement, poker and roulette tables, side doors, hanging lamps |
| Casino back office | Narrow corridors, desks, filing cabinets, safe, office doorways |
| Loading area | Double-width service bay, trailer, forklift, crates, barrels, shutters |
| Kitchen vault | Kitchen counters and shelving, vault door, loot |

Each room has its own spawn points, ambush entrances, cover points, props and pooled characters.

| Hostile | Health | Body / head shots | Behaviour and warning before it hurts you |
|---|---|---|---|
| Gunman | 120 | 3 / 1 | Takes cover, shows a red aim line for 0.75s, fires twice; reloads every second burst |
| Bruiser | 240 | 6 / 3 | Hunches and pulses red for 0.9s, then rushes; body shots do not stop it |
| Runner | 80 | 2 / 1 | Flanks and weaves, whooshes before dashing in, slashes, peels off |

The revolver holds 8 rounds and does 40 per hit; head shots multiply that by the target's factor
(3x, bruiser 2x). A click up to 0.15s before the gun is ready still fires. A kick does 35 and knocks
back; bodies and thrown furniture hurt what they hit. A kick, thrown prop, collision or head shot
breaks an attack; a body shot also interrupts a gunman or runner, but not a bruiser.

## Ambushes

`AmbushDirector` (on the `Game` object) may hold back one surprise per room. The exit stays shut until it
has arrived or been cancelled.

| Pattern | What happens |
|---|---|
| Doorway | A gunman steps out of a side doorway |
| Flank | A runner comes in from the side |
| Bruiser rush | A bruiser appears within 11 m, roars and winds up |
| Crossfire | A gunman and a runner from directions 60 to 150 degrees apart, the second 0.8s later |
| Reinforcement | One or two more hostiles, never within the front cone |

Every arrival has a sting, a flash, an alert and a direction marker. A spawn point is refused if it has no
navigation path to the player, is occupied, is closer than the minimum distance, or is in clear view too
near the crosshair. If nothing is valid within a few seconds, the ambush is cancelled.

| Setting | Default |
|---|---|
| Enabled | on |
| Seed (0 = different every run) | 0 |
| Chance per room | 0.85 |
| Quiet rooms at the start of a run | 1 |
| Delay after entry | 2.5 to 6s |
| Cooldown between ambushes | 8s |
| Ambushes at once | 1 |
| Minimum spawn distance | 5 m |
| View half angle / front half angle | 55 / 30 degrees |
| Time from appearing to being allowed to attack | 0.9s |
| Give up after | 3s |

## House heat

The louder a run gets, the harder the house pushes back. `HouseHeatController` (on the `Game` object) adds to a
0-100 total when something happens, never per frame: a shot 0.5, a kill 4, smashed glass 3, an ambush or a FAST
entry 5, a hurt VIP 8. It only rises during a run, and goes back to zero on a restart and between runs.

| Heat | Stage | Announced as | Hostiles' rests | Harder ambush tried first |
|---|---|---|---|---|
| 0-24 | Quiet | - | normal | normal draw |
| 25-49 | Alert | SECURITY ALERT | 10% shorter | normal draw |
| 50-74 | Lockdown | CASINO LOCKDOWN | 20% shorter | 60% of the time |
| 75-100 | Last call | THE HOUSE IS COMING | 35% shorter | 85% of the time |

- "Rests" are the waits between attacks. Warnings, wind-ups and attacks already under way keep their timing.
- Heat never adds hostiles, and the ambush chance, cooldown, limit and spawn rules above stay as they are.
- Heat never changes kill points, combos or contract bonuses.
- `HouseAlarm` recolours the room's existing lamps, fog and ambient light and plays the chime and sirens. The
  pulse is slow (under one per second), not a strobe.
- The last ten seconds always use the last-call lights, a bell and a countdown, whatever the heat.

## Reaction times

These are measured gameplay response latencies. They are not a measure of thinking or cognitive speed, and
they include input, display and frame delay.

- A **threat** starts at its first cue: an ambush arrival, a gunman taking aim, a bruiser winding up, or a
  runner starting a dash.
- The **reaction** is the time to the first damaging hit or kick on that attacker. Hits on anyone else do
  not count. The clock is monotonic and ignores slow motion.
- A threat left for 4s, or still open when the room or run ends, is **unanswered**, not slow.
- A response under 0.1s is treated as anticipation and left out. A cue from an attacker hit in the previous
  second is part of the same fight and does not start a new threat.
- Time to first shot, to first bullet hit and to elimination are recorded separately. The end screen shows
  elimination time; first shot and first hit are kept in `PlayerCombatAnalytics` only.
- An average needs at least 3 responses, a best room at least 2 in that room; otherwise dashes are shown.
- Ambush survival is the share of ambushes during which the player was not knocked out.

Bonus, once per answered threat and not multiplied (`GameManager` > `reactionBonus`, can be switched off):
under 400 ms +150, under 700 ms +100, under 1000 ms +50.

## Game feel settings

**`Assets/Breach/Tuning/GameFeel.asset`** holds the values that decide how the game feels. The scene builder makes it
once and never overwrites it. Changes made while playing in the editor are felt at once and are kept. A built game needs
a new build to pick them up.

| Group | Settings (default) |
|---|---|
| Combo | seconds before a streak is lost (4), steps at 3, 5 and 8 kills in a row, opacity of the gold screen edge (0.3, cannot go above 0.4), its length, growth of the text, and **`comboEscalation`, which switches the edge, the colours and the growth off** |
| Gun | recoil up (2.2 degrees) and sideways (0.9), limit, rise and return, loudness of the miss tick (0.6, 0 is silent) |
| Presses that come too early | click before the gun is ready (0.15 s), click before a reload ends (0.5 s), kick (0.2 s), jump (0.12 s), jump after an edge (0.1 s) |
| Doors and hit-stop | boot to door (0.12 s), shake, freeze for a door (0.06 s), a kill (0.03 s) and a knockout (0.1 s), slow-motion blend |
| Screen | coloured flashes, knockout moment, pause before the results take a key, how long R is held to restart, how long the contract hint stays |

The booth's values are also written down in [Docs/GameFeel.booth.json](Docs/GameFeel.booth.json), with how to put them
back. A fresh clone gets the same values by itself.

**`Assets/Breach/Tuning/BoothAudio.asset`** does the same for sound: overall level, one level for each group, the limiter's
ceiling and recovery, how far and how long the rest makes room, the number of voices and the highest pitch of a streak. The
ceiling can be lowered but never raised above -1 dBFS. Its values are in [Docs/BoothAudio.booth.json](Docs/BoothAudio.booth.json).
`verify_booth.ps1` checks that both files still equal the defaults in the code.

`GameFeel` on the `Game` object hands the first set to the components. If the asset is missing, each component uses its own
values, which are the same. If the combo window is changed, scores change with it: clear the leaderboard.

Everything else is set on the components and prefabs (defaults come from the code, so change them there or in
`BreachCast.cs` to survive a scene rebuild):

| Component | Settings |
|---|---|
| `PlayerController` | walk 4.3 m/s, sprint 6.6, acceleration 32, deceleration 38, air control, bob, strafe tilt, sprint FOV, landing dip, look smoothing (0 = none) |
| `PlayerWeapon` | damage, fire interval, magazine, reload time |
| `Actor` | health, head-shot factor, bullet stun, knockdown speed, knockback scale |
| `EnemyAI` | aim time, charge wind-up, charge speed, acceleration |
| `RoomManager` | first kicked room: delay before the first hostile acts, time until the next one joins in |

## Characters and animation

The **Gunman, Bruiser and Runner** are skinned humanoids with skeletal animation, each with its own build and
clothes. Civilians and the decoy are still jointed primitive shapes posed by `CharacterRig` in code.

### Third-party files (CC0, not in this repository)

Both are the free Standard editions from [Quaternius](https://quaternius.com/), under CC0 1.0. Download
both from the itch.io pages linked there and unpack them. `Setup/setup.ps1` finds and copies these files:

| Put in `Assets/ThirdParty/Quaternius/` | From |
|---|---|
| `UniversalBaseCharacters/Superhero_Male_FullBody.fbx` | Universal Base Characters, `Base Characters/Unity` |
| `UniversalBaseCharacters/T_Superhero_Male_Ligh.png`, `T_Eye_Brown.png` | same pack, `Base Characters/Textures` |
| `UniversalBaseCharacters/T_Superhero_Male_Normal.png` | same pack, `Base Characters/Textures/Normals Unity - Godot` |
| `UniversalBaseCharacters/License_Standard.txt` | same pack |
| `UniversalAnimationLibrary/UAL1_Standard.fbx` | Universal Animation Library, `Unity` (root motion disabled; not `_RM`) |
| `UniversalAnimationLibrary/License.txt` | same pack |

The setup script stops with the names of any file that is absent or a different version. The builder sets the
import settings itself.

The game build carries its licence texts in a `Licences` folder: this project (MIT), both Quaternius packs (CC0)
and the Liberation Sans font (SIL OFL). TextMeshPro's sample emoji are removed, because their licence is unclear.

### How the hostiles are put together

- The free base character is a bare body in underwear, with no clothing. `BreachTailor` smooths and puffs out
  the covered parts and bakes the suit into a texture. It is a painted fitted suit, not tailored geometry.
- `HumanoidBody` drives an Animator Controller built by `BreachHumanoid`, from the same `CharacterRig` state
  the primitive characters use. AI, health, scoring and weapons are unchanged.
- Root motion is off; the AI moves the character. There are no animation events.
- Hit volumes are mounted on the bones and become the ragdoll. A shot hostile plays the start of the death
  clip, then physics takes over; a kick, prop or collision, or a death while down, goes straight to physics.
  A dead body stops blocking bullets at once.
- The flinch clip is the same from every side, so the whole body also tips a few degrees away from the blow.
- A struck hostile flashes red, not the salmon the primitive characters use, which looked like bare skin on a
  humanoid.

| State | Clip |
|---|---|
| Idle, walk, run | `Idle_Loop`, `Walk_Loop`, `Jog_Fwd_Loop`, `Sprint_Loop` (blend tree) |
| Crouch in cover | `Crouch_Idle_Loop`, `Crouch_Fwd_Loop` |
| Pistol ready, aim, fire, reload | `Pistol_Idle_Loop`, `Pistol_Aim_Neutral`, `Pistol_Shoot`, `Pistol_Reload` (upper body) |
| Hit reaction | `Hit_Chest` (upper body) |
| Bruiser wind-up and blow | `Sword_Attack` (played empty-handed), `Crouch_Idle_Loop` before a charge |
| Runner strike | `Punch_Cross` |
| Death | `Death01`, then ragdoll |

What the free edition does **not** contain, and what stands in:

| Missing | Stand-in |
|---|---|
| Stagger | `Hit_Head` slowed down, plus a procedural lean |
| Knockback, fall, get-up | Procedural whole-body tilt over `Jump_Loop` |
| Backwards walk, strafe | `Walk_Loop` / `Jog_Fwd_Loop` played in reverse when backing away |
| First-person arms or reload | None: the first-person revolver keeps its code-driven presentation |

Planted-foot drift, as a share of body speed (0 is no sliding), measured by `PlantedFeetDoNotSkate`: walking
about 0.04, running to cover about 0.27, backing away about 0.39. Bruiser 0.22-0.25, Runner 0.11-0.26.

## Screens and HUD

Title (five controls, house champion, top three, today's best, crowd contracts), in-run HUD (score, clock, house heat,
combo, multiplier, kills, hostiles left, health, ammo, kill feed, hit marker, damage flash). The other controls are
prompted when they help: `[R] / [T] RELOAD` at two rounds or fewer, `[G]` near something to pick up until the first throw. The crosshair turns red over a hostile and blue over a
civilian, the target's name and health show above it, body hits, head shots and kills have different
markers and sounds, a shot that reaches nobody gives a dull tick, and each kill is announced with its points. From three
kills in a row the combo changes colour and grows, and each kill lights the edge of the screen in gold, stronger at five
and at eight. The edge gives way to the red of being hurt. During an ambush an alert and a marker show the direction;
answering a threat shows `REACTION: N MS`. Then results (score, kills, best combo, accuracy, rooms cleared, average and
fastest reaction, average elimination time, best room, ambushes and survival, rank, contract, house heat,
showtimes, the champion before this run, three initials, top ten). A score in the local top three reads HOUSE CHAMPION!,
anything else THE HOUSE STILL STANDS. NEXT CHALLENGER? Both end with the name and score the next visitor has to beat.
`R`, Space or a click on PLAY AGAIN starts the next run, except while initials are being typed. Left alone, the
results return to the title after 15 seconds; moving or clicking the mouse starts that count again.
PLAY AGAIN skips the title, where contracts are chosen, so the results name the contract that comes next, and the new run
shows `HOLD [R] TO CHOOSE THE CONTRACT` for its first five seconds.

The leaderboard is local: `Application.persistentDataPath/leaderboard.json`. Restarting never clears it.
Its reaction value and today's best now mean response to a threat. Entries saved by earlier builds measured
time from room entry to a kill and are not comparable.

## Feedback and spectator display

`FeedbackManager` plays every cue through its `AudioSource`, synthesising any clip slot left empty, and
drives hit-stop through `DualDoorBreach`. A kicked door lands with a short freeze, a low thump and splinters from
`VFXPool`. It also puts `MasterLimiter` on the listener: the finished mix never goes
above -1 dBFS, and anything quieter is left alone. Broken samples (not a number, or endless) become silence.

The mix has five groups: SFX, weapons, breach bass, combo and ambient. They are made in code (`AudioMix`), not as a
Unity AudioMixer asset, so a fresh clone has them without any set-up. On top of them:

- **Making room:** a kicked door or a knockout turns the other groups down for about half a second, and a kill from five
  in a row does the same, more lightly, to SFX and ambient. Enemy warnings and enemy shots are never turned down.
- **Voices:** at most 12 sounds at a time, one on each voice. When they are all in use, the least important one gives way.
- **Repeats:** the same sound does not start twice within 45 to 90 ms. That is shorter than the gun's 190 ms, so no shot goes
  unheard.
- **Streaks:** a kill is pitched higher up to seven in a row and then stays there, and from five the ring of the hit steps back.

`SpectatorDisplayController` runs the crowd's screen. If a second monitor is connected when the game starts, it
fills a second display Canvas and the player's screen stays clean. With one monitor the player gets a small
map inset instead, and F4 swaps in the full spectator view. Plug the monitor in before launching.

- **House cam map**: a 2D plan of the current room (no second 3D camera) with the player, hostiles, guests,
  contract target, ambush direction and exit.
- **Kill broadcast**, score, clock, combo, hostiles left, contract, last reaction, top three and today's best
  reaction. Each player is a numbered challenger until they enter initials.
- **Headlines** under the map: heat stages, bounty, bruiser charge, headshot, prop kill, five-kill streak,
  showtime, last call, raid complete or knocked out. Up to three wait their turn; last call and the
  end of a run cut in.
- **House heat** meter, the score to beat, and a full-size countdown for the last ten seconds.
- **Raid report** on both screens after a run, and an attract card between runs.

## Running a booth

A run plays out with no operator. Results return to the title by themselves, and everything except the
leaderboard and today's best reaction is cleared. Nothing uses the network.

**Crowd contracts** apply to the first room only, one per run, and each bonus is paid at most once, outside
the combo and entry multipliers:

| Key | Contract | Goal | Bonus |
|---|---|---|---|
| F1 | Bounty Hunt | Eliminate the marked hostile within 8 seconds | 500 |
| F2 | Rush Hour | Clear the room with one extra Runner in it | 750 |
| F3 | Protect the VIP | Clear the room without harming the marked guest | 600 |

A ten-second countdown starts when a visitor touches the controls. If nobody chooses in time, or the
player breaches first, the contracts take turns; nobody ever has to wait. An unused choice is offered again after 30 idle
seconds. Bonuses, times and an on/off switch are on `CrowdContractManager` on the `Game` object.

**House hype** fills from headshots, kicks, prop kills, combos, fast ambush answers and clean rooms, and drains
when a guest is hit. At 100 it sets off a four-second SHOWTIME. It never changes the score.

**Ranks** by score: House Guest, Card Shark (3,000), High Roller (8,000), Pit Boss (16,000), House Breaker
(30,000).

## Performance

**Play at 1280x720 on integrated graphics.** There the game holds 60 fps through seven hostiles, the heaviest ambush,
last call, falling bodies and the crowd's screen. 1920x1080 is for a PC with a separate graphics card.

Measured in the Windows release build on a Core i5-1135G7 laptop with Intel Iris Xe graphics, one 60 Hz display:

| | 1280x720 | 1920x1080 |
|---|---|---|
| Fights in the seven rooms, frame limit off | 105-129 fps | 63-78 fps |
| Slowest 1% of those frames | 88-102 fps | 57-68 fps |
| Same fights with a web browser busy in the background | not measured | 39-55 fps |
| Frame limit on, as the game ships | 60 fps | drops below 60 when anything else is running |

The graphics chip is the limit, not the processor. **Close the browser before a show:** it shares the graphics chip,
and each time it redraws the game can miss a few frames.

What keeps it fast, and is easy to undo by accident:

- Every lamp without shadows is drawn in one pass (`LampPass`, `BreachLamps.shader`, up to 32 at once). Turning on
  shadows for a lamp takes it out of that pass and costs a lot more.
- Rooms behind closed doors are not drawn, and nobody in them is simulated.
- `SceneWarmup` shows every room once while loading, and sounds and save files are prepared then too, so nothing is
  set up for the first time in the middle of a fight.
- `CodeWarmup` compiles all of the game's code while loading. Otherwise the first door kicked in after launch compiles
  a hundred methods in one frame, and misses it.
- `DiskWarmup` reads the game's own files once at launch. Without it Windows fetches parts of them during play, and a
  mechanical disk that has gone to sleep holds the game up while it wakes.

`StallWatchdog` writes every freeze over 250 ms to `Logs/release-evidence/stalls-<date>.log` beside the game: when, how
long, the scene, state, room and memory, and the last twelve events. A game that stops responding altogether is written
down while it is still frozen. Each session ends with its number of freezes, so `0 freezes` means it was watching.
If the game folder is read-only, the log goes beside the leaderboard instead. It does not run in the editor.

## Layout

```
Assets/Scripts/Core      run state, scoring, leaderboard, breach/door timing, input, game manager
Assets/Scripts/Player    movement, health, revolver, melee and throwing, view model
Assets/Scripts/Enemies   actor health/death/knockback, three hostile behaviours, civilians, rig, humanoid, ragdoll
Assets/Scripts/Gameplay  room loop, room templates, ambushes, doors, physics props, loot, house heat
Assets/Scripts/Analytics reaction tracking, run summary, reaction bonus (plain C#)
Assets/Scripts/Booth     spectator screen, map, crowd contracts, hype, headlines, raid report
Assets/Scripts/UI, VFX, Feedback
Assets/Editor            procedural art, prefabs, rooms and the scene builder
Assets/Breach/Tuning     game feel and sound settings, made by the scene builder
Assets/Breach/Shaders    hologram, camera grade and the single lamp pass
Assets/Tests/PlayMode    runtime tests and the screenshot tours
Tests                    PowerShell checks that run without Unity
Setup                    one-step build from a fresh clone
Docs                     booth checklist, runsheet, backup of the tuning values
```

Scoring and room bookkeeping are plain C# with no Unity dependency. Gameplay reads input through
`IBreachInput`, so tests drive the real game. Enemies use a NavMesh baked at load from level colliders.

## Tests

Without Unity:

```powershell
Get-ChildItem .\Tests\verify_*.ps1 | ForEach-Object { powershell -NoProfile -ExecutionPolicy Bypass -File $_ }
```

`verify_combat.ps1`, and the behaviour half of phases 3-5, execute the C#. The remaining phase checks only
match source text; they are not runtime evidence.

PlayMode, against the built scene (do not pass `-quit`):

```
Unity.exe -batchmode -projectPath <project> -runTests -testPlatform PlayMode -testResults results.xml
```

Screenshots of the Game view, in a windowed editor, saved to `<project>/Screenshots`:

```
Unity.exe -projectPath <project> -runTests -testPlatform PlayMode -testFilter Breach.PlayTests.ScreenshotTour.Tour
```

`Breach.PlayTests.CombatTour.Moments` does the same for staged combat moments, into `Screenshots/Combat`.
`Breach.PlayTests.BoothTour.Visit` plays a booth visit and saves both screens into `Screenshots/Booth`;
`.TheHouseFightsBack` does the same for each heat stage, the last call and the results.
`Breach.PlayTests.HumanoidTour.Gunman` and `.MeleeFighters` save stills and a numbered frame sequence into `Screenshots/Humanoid`.
