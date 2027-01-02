# BREACH-9 booth runsheet

Keep this page beside the PC. It is for running the day. Before the first visitor, work through the full
[BOOTH-CHECKLIST.md](BOOTH-CHECKLIST.md) once on the real screens and speakers.

## Start up

1. Copy the whole `BREACH-9` game folder to the PC's **SSD** and run it from there. Do not run it from a hard disk or USB stick.
2. **Plug in the power.** Windows power mode on **Best performance**. Sleep, screen saver and
   "turn off hard disk" on **Never**.
3. **Close Chrome** and every other browser, and any chat, update or recording program. Turn notifications off.
4. Plug in and switch on the crowd's screen **now**: the game only looks for it once, when it starts.
   Windows Settings > Display: **Extend**, with the player's screen as the main display.
5. Double-click **`Play BREACH-9 (720p).bat`**. Never start `Breach9.exe` itself.
   If a black window says a web browser is running, close the game and the browser, then start again.
6. Check: the title is on the player's screen, HOUSE CAM is on the crowd's screen, and you can hear the game.

## Controls and quirks

Tell the visitor: **WASD to move, mouse to aim and fire, Q to kick the door, R to reload.**

| Key | Does |
|---|---|
| Q / E | Enter fast (double points) / enter safely |
| F / G | Kick / pick up and throw |
| **R or T**, tapped | Reloads |
| **R, held for 1 second** | Ends the run and returns to the title. A bar fills; letting go cancels. Use it when a visitor walks away |
| R or Space, on the results | Next run at once. The mouse works too: PLAY AGAIN |
| F1 / F2 / F3, on the title | The crowd picks: Bounty Hunt / Rush Hour / Protect the VIP |
| **F4** | One-screen booths only: shows or hides the crowd's screen. Leave it on at the title; it makes way for each run |
| Escape | Frees the mouse; click to take it back |
| Alt+F4 | Closes the game |

- **The hold-to-restart bar fills but nothing happens yet?** It waits for a door kick and its slow motion to end.
- **`NEXT:` on the results** names the contract the next run gets. If nobody chooses, the three take turns. To choose,
  wait for the title (15 seconds without touching anything), or hold R in the new run.
- **Nobody has to choose.** Ten seconds after someone touches the controls, the game picks.
- The leaderboard survives all of this, and a restart.

## Sound

- **There is no mute key in the game.** Mute with the Windows volume, the keyboard's mute key or the speakers.
- A limiter inside the game keeps the loudest moments from distorting. It does **not** keep the speakers at a safe
  volume: you set that.
- **On a PA or with a subwoofer:** start with the speakers all the way down and bring them up while someone kicks doors with Q.
  That is the heaviest sound in the game. If the door booms, turn the bass down on the speakers first.
- It is normal that other sounds dip for a moment when a door is kicked in or a streak reaches five.
- Set it once: Windows at 50%, then raise the speakers until a gunshot is exciting but comfortable at the player's seat
  and someone 3 m away can talk normally. Mark the knob with tape. Start low if anyone wears headphones.
- **Crackle or distortion?** Turn the speakers' own volume down first. If it still crackles when quiet, check the cable,
  then restart the game.
- **No sound?** Check the speakers' power and mute, then the Windows sound output: plugging in a screen can switch sound to
  that screen. Choose the speakers and restart the game.

## When something goes wrong

| Problem | Do this |
|---|---|
| **Frozen** | Note the time and wait 10 seconds. Alt+F4. If that fails: Ctrl+Shift+Esc, choose **Breach9**, **End task**. Start the `.bat` again. Only the run in progress is lost; saved scores stay |
| **The `.bat` seems to do nothing** | An old copy may still be running. End every **Breach9** in Task Manager and try again |
| **Crowd's screen is empty** | Close the game, check the cable and **Extend**, start again |
| **Crowd's screen is broken or missing** | Unplug it, restart the game, press **F4** on the title and carry on with one screen |
| **Stutter** | Close browsers, check the power plug, check it is the 720p launcher |
| **Mouse does not turn the view** | Click once inside the game |
| **Game is stuck in a strange state** | Hold R for a second. If that fails, Alt+F4 and start again |

After a freeze, keep that day's file from `Logs\release-evidence` in the game folder, e.g. `stalls-2027-01-31.log`.

**At the end of the day:** Alt+F4, then open that same file. Its last line should say `0 freezes`.
To start the next day with an empty leaderboard, move `leaderboard.json` out of
`%USERPROFILE%\AppData\LocalLow\DefaultCompany\BREACH-9` while the game is closed.

## Recording the attract clip

Only **after** the checklist has passed and real people have played. Every second must be a real person playing this
build: no automated test runs, no staged scores, no edited numbers.

**Before**

- [ ] The booth is not open. Recording takes power from the game, so never record while visitors play or while checking smoothness.
- [ ] Power in, browsers closed, 720p launcher, notifications off. No names or private windows on the screen.
- [ ] The player agrees to be recorded. Record the screen only: no camera, no microphone.
- [ ] Recorder (OBS, or the Windows Game Bar with Win+Alt+R) set to 1280x720, 60 fps, **game sound only**, microphone off.
- [ ] Ten-second trial: picture smooth, game sound present, no voices. If it stutters, use a different recorder.

**Record**

- [ ] Three or four complete runs by someone who has already played a few. Keep the whole recordings.
- [ ] Write down the file, the time in it and what happens, for each good moment.

**Choose three or four beats, 8 to 12 seconds each**

- [ ] The door: from the lobby, through the kick, to the first shots.
- [ ] A streak: three or more quick kills, with the gold combo.
- [ ] An ambush or SHOWTIME, whichever was more exciting.
- [ ] The finish: the last seconds and the real result with its score.

Cut between the moments, never in the middle of a kill. Do not speed anything up.

**Cut it.** With [ffmpeg](https://ffmpeg.org), one line per beat (`-ss` is the start, `-t` the length):

```
ffmpeg -ss 00:00:05 -t 10 -i run.mp4 -c:v libx264 -crf 18 -pix_fmt yuv420p -c:a aac beat1.mp4
```

List the beats in `beats.txt`, one line each, such as `file 'beat1.mp4'`. Then join them, and make the silent copy:

```
ffmpeg -f concat -i beats.txt -c copy attract-game-audio.mp4
ffmpeg -i attract-game-audio.mp4 -an -c:v copy attract-mute.mp4
```

**Check**

- [ ] Two files: one with game sound, one silent. **No voiceover, and no music laid over the top.**
- [ ] The sound matches the picture: each shot is heard when the gun fires.
- [ ] It makes sense with the sound off, and from 3 m away.
- [ ] Someone who was not involved has watched both to the end.
- [ ] Play it on a separate device. A video player on the game PC takes power from the game.
