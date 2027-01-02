# BREACH-9 booth checklist

Work through this on the real booth PC, with both screens and the real speakers, before opening.
Allow about 25 minutes and two people. Tick a line only when you have seen or heard it yourself.
Anything in **bold** must pass before visitors play.

Date: ____________  PC: ____________  Checked by: ____________

## 1. Set up the PC (game closed)

- [ ] Mains power connected; Windows power mode on **Best performance**. A laptop should be well charged first.
- [ ] **Browsers closed.** An open browser makes the game stutter, even when nobody is using it.
- [ ] The game folder is on the PC's SSD, not on a hard disk or a USB stick.
- [ ] Windows power options: **Turn off hard disk after** set to **Never**.
- [ ] Launchers, chat, update and recording programs closed. Task Manager shows the CPU under 5%.
- [ ] Notifications off (Do not disturb). Screen saver, sleep and screen-off set to **Never**.
- [ ] **Second screen plugged in and switched on before the game starts.** The game only looks for it once.
- [ ] Windows Settings > Display: **Extend these displays**, not Duplicate.
- [ ] The player's screen is display 1 and is ticked as **Make this my main display**.
- [ ] Both screens set to 100% scale and 60 Hz or more.
- [ ] Speakers chosen as the Windows sound output.

## 2. Start

- [ ] Start with `Play BREACH-9 (720p).bat`. Use the 1080p one only if section 7 passes with it.
- [ ] No black window saying **a web browser is running**. If it appears, close the game, close that browser and
      start again. The game starts anyway after five seconds, but it may stutter.
- [ ] **Player's screen: title, five controls, champion, and the lobby door behind them.**
- [ ] **Crowd's screen: BREACH-9 HOUSE CAM, the challenge, champion and three contract cards.**
- [ ] The crowd's screen is filled edge to edge, sharp, and nothing is cut off.
- [ ] No Windows taskbar, cursor or pop-up on either screen.

If the crowd's screen stays empty: close the game with Alt+F4, check **Extend**, start again.

Always start with the `.bat` file, not with `Breach9.exe`: it sets the right size and screen, gives the game
priority over background programs, and makes sure only one copy runs.

**Only one screen?** Press F4 on the title. The crowd's screen stays up between visitors, makes way by itself when
somebody presses Q, and comes back when their run is over. Press F4 on the title again to switch it off.

## 3. Reading distance

Stand where the crowd will stand.

- [ ] **From 3 m: the title, the challenge and the score can be read.**
- [ ] From 5 m: the title and the large countdown can be read.
- [ ] Someone who has never seen the game can say what to do within five seconds of looking.

Measured with ____ m on a ____ inch screen.

## 4. Contracts and first room

- [ ] **F1, F2 and F3 each lock their own card on both screens.** (Press R between tries.)
- [ ] Touch the mouse and choose nothing: a ten-second countdown runs, then a contract is picked.
- [ ] Press Q: the door is kicked in with a thump and splinters, and the clock starts at 60.
- [ ] In this first room they come at you one at a time, the big one last. Later rooms do not wait.
- [ ] The map on the crowd's screen follows the player, and the white marker turns with them.
- [ ] Red hostiles vanish from the map as they fall. Kills appear under KILL BROADCAST.
- [ ] **Headlines appear under the map, never over it.** Only the last-ten-seconds countdown and SHOWTIME may cross it.
- [ ] The player's screen has no map inset while the second screen is running.
- [ ] Kill three or more in quick succession: the combo turns gold and the screen edge glows with each kill. You can still see who to shoot.

## 5. Heat, SHOWTIME and the end

- [ ] Heat climbs QUIET > ALERT > LOCKDOWN > LAST CALL, and the room turns redder with it.
- [ ] Headshots, kicks and combos fill HOUSE HYPE; at 100% both screens show SHOWTIME.
- [ ] Last ten seconds: large countdown for the crowd, bell for the player.
- [ ] **Results on both screens show the same score, and name the score the next visitor has to beat.**
- [ ] Three initials can be typed and saved, and appear on the leaderboard.
- [ ] **PLAY AGAIN is easy to see on the results, and R or Space starts the next run at once.**
- [ ] The line above PLAY AGAIN names the next contract, and the next run has that contract.
- [ ] Get knocked out once: the view drops, and both screens say KNOCKED OUT.
- [ ] Leave the results alone: they return to the title by themselves after 15 seconds.

## 6. Sound (needs ears; nobody has signed this off yet)

- [ ] Set the Windows volume to 50% and raise the speakers until a gunshot is exciting but comfortable at the player's position.
- [ ] **Someone standing 3 m away can talk without shouting during a fight.**
- [ ] Gunshots, head shots, the ambush sting and the last-call bell can be told apart.
- [ ] A shot that misses gives a dull tick, clearly different from a hit, and it does not get on your nerves.
- [ ] The door kick is one short, heavy blow with splinters. It does not boom or rattle the speakers.
- [ ] The rest dips briefly for the kick and comes back. Enemy warnings can still be heard right through it.
- [ ] Five or more kills in a row: exciting, not shrill.
- [ ] The alarm does not become tiring over three runs in a row.
- [ ] No crackle or distortion at the loudest moment (Last Call with several hostiles).
- [ ] Mark the volume setting on the speakers with tape.

## 7. Smoothness

- [ ] Turn quickly in the lobby, in a fight, and while a door opens: no visible stutter or tearing.
- [ ] Play until Last Call with several hostiles alive: still smooth on **both** screens.
- [ ] If either screen stutters: use the 720p launcher and check again that other programs are closed.
- [ ] Close the game and open the newest file in `Logs\release-evidence` inside the game folder.
      **The last line says `0 freezes`.** `STARTING UP` lines are normal.

## 8. Changing visitors

- [ ] Tap R in the middle of a fight: it only reloads.
- [ ] Hold R for a second in the middle of a fight: a bar fills, then the title, score 0, heat QUIET, no contract chosen.
- [ ] **The leaderboard is still there after that.** Close and restart the game: it is still there.
- [ ] Eight quick visits in a row, mixing held R, PLAY AGAIN, knock-outs and full runs: every one starts clean.

## 9. Unplug test

- [ ] With the game running, unplug the second screen and plug it back in. Write down what happens: ____________
- [ ] Restart the game. Both screens are right again.

## Keys for the operator

| Key | Does |
|---|---|
| F1 / F2 / F3 | Bounty Hunt / Rush Hour / Protect the VIP, before the first door |
| F4 | Shows or hides the crowd's screen on the player's screen. Only for a PC with one screen |
| R, held for a second | Ends the run and returns to the title. A short press only reloads. The leaderboard is kept |
| R or Space, on the results | Starts the next run |
| Escape | Lets go of the mouse; click to take it back |
| Alt+F4 | Closes the game |

**If the game ever freezes:** note the time, wait ten seconds, then close it with Alt+F4 or Task Manager. Keep the
file for that day from `Logs\release-evidence` in the game folder, e.g. `stalls-2027-01-31.log`. It says when the game
froze, for how long and what was happening. If that folder is missing, look in the leaderboard's folder below.

To empty the leaderboard for a new day, close the game and delete `leaderboard.json` in
`%USERPROFILE%\AppData\LocalLow\DefaultCompany\BREACH-9`.

## Result

| | PASS / FAIL | Notes |
|---|---|---|
| Player's screen | | |
| Crowd's screen | | |
| Contracts, SHOWTIME, results | | |
| Sound | | |
| Smoothness | | |
| Changing visitors | | |

Signed: ____________
