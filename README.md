# Project Wild 2

Project Wild 2 is a clean-room reimplementation of Wild Arms 2 on the shared C#
[wol-engine](https://github.com/RakuenSoftware/wol-engine-release), with independently written code and content read from
the player's own verified discs.

**You need your own US copy of Wild Arms 2 (both discs).** On first run the game asks for each disc's image
(BIN/CUE), checks every file it reads against the retail US discs, and copies the files byte for byte. Without
verified discs it does not start. Modified, patched or other-region discs are rejected. CHD images must be
converted first (`chdman extractcd -i disc.chd -o disc.cue`).

## Current state

Disc verification and installation are done. Both discs report the volume `WILDARMS2`; they are told apart by their
boot lines (`SCUS_944.84`, `SCUS_944.98`). Each disc's 40 files (21 data files, 16 IXA streams and 3 STR movies)
are verified and kept in `disc1/` and `disc2/`. A disc chosen in the wrong place is named as such. Once installed, the
game shows the title screen: its 640 by 480 picture, the blinking PUSH START BUTTON sprite and the menu's letters are
decoded from disc 1's OPENING.EXE (LZSS-compressed pictures with their palette). Start opens the menu: Load, New Game,
MEMORY CARD Management and an added Settings, which opens the shared engine's display and graphics panel and a master
volume. New Game asks its question, then plays the opening movie from disc 1 through wol-engine's native STR player,
which reads the installed raw sectors directly (Start skips it), then CHARACTER SELECT: the cards of Ashley, Brad and
Lilka on a turning ring over its background, all decoded from UTIL.OVR's picture pack (a palette and an LZSS 8-bit
picture each). The chosen character's prologue start (event slot 70, 24 or 1, with its scenario words, read from
WILDARM2.EXE) is the title sequence's result, and the field takes over with that slot. Load checks the card in slot 1
(the retail's own check, with "Checking MEMORY CARD" and "MEMORY CARD not inserted" over slot 2's row when the
machine has none) and then stands the card's books on the menu: the fifteen blocks of slot 1, slot 2's fifteen the
same books dimmed with a cross over them, numbered under each, with the chosen block's game and its summary in the
message window. It asks which saved game to load and goes on in the field with the saved game's slot and state. The title, menu and
character select match retail footage.

The field's first battle now matches the footage's too (22 December 2026, this turn). The game's random numbers are
the retail's own: the executable has one routine for them (0x800D5BC0) that every draw in the game goes through, and
it multiplies the seed by 0x41C64E6D, raises it by 0x3039 and returns the seed's bits 16 to 30; the seed is a word of
the game's globals (0x80126B20) that the program's entry point leaves at zero. The draws come in the retail's order,
so the encounter check that hits gives group 0's formation 50 -- one Kobold -- with the red forced sign, and the
camera that watches the fight is the retail's own overview (the Kobold on the picture's column 120 and Ashley on 255,
the footage's 536.5 s having them at 117 and 260). Before this the game's numbers were a different generator and the
battle was another draw.

## Build

The wol-engine binaries are vendored at `addons/wol_engine`. Install the pinned .NET SDK (see `global.json`) and
Godot 4.7.2 .NET (`godot-dotnet`).

```sh
dotnet build
godot-dotnet --headless --editor --import --path . --quit
godot-dotnet --path .
```

To install headlessly: `godot-dotnet --headless --path . -- --install-disc1=/path/disc1.cue --install-disc2=/path/disc2.cue`.
`--install-root=DIR` selects another installation directory (default `user://wild-arms-2`).

## Release

`tools/release.py` owns the player build: it checks the vendored engine against its own manifest, stages the
project away from the checkout, builds it against the target's engine assemblies, exports it with the target's
preset, and audits the package (no C# source, no debug symbols, no disc file, no retail digest, and the pinned
Release libraries present). The package carries the licence, the notices, a `BUILD.json` naming the revision it
came from, and the archive's checksum.

```sh
python3 tools/release.py linux-x64 --version v0.1.0
```

The five targets are Linux x86_64, Windows x86_64, universal macOS, Android arm64 and iOS arm64, each built on
its own host (Android cross-compiles from Linux; iOS needs Xcode and so macOS).

`.github/workflows/players.yml` builds them and publishes the release. **Every merge to main publishes one**: the
workflow reads the latest release and takes the next `0.1.x` after it, so the versions rise in order
(`v0.1.0`, `v0.1.1`, ...) and each merge has its own release with all five platform archives. A tag publishes
the version it names. The release is checked before it is published: the archives' checksums must match and
all five platform archives must be there.

The version is computed **in the job that uses it** (`gh release list` and the same shell in each build job),
not passed from one job to another. The read keeps its own status, so a read that fails leaves the number to the
run's own (and the version is unique), while a list with no `v0.1.<number>` in it means there is no release yet
and the number is `v0.1.0`. That is not a matter of taste: `needs` is a job's context, and the
workflow-level `env` cannot read another job's output, so a file naming `needs` there is rejected whole and
every run of it fails with no jobs at all (20 December 2026, this turn). The same shell is checked here against
the runs it can meet: a pull request builds under `pr-<number>`, a merge to main under the next `0.1.x` after
the latest release (`v0.1.0` when there is none), and a tag under the version it names.

The releases of that rule are `v0.1.0` (from the merge of pull request #27), `v0.1.1` (pull request #28) and
`v0.1.2` (pull request #29), each with the five platform archives (22 December 2026). The repository's own
`v0.1.0`, `v0.1.1` and `v0.1.2` follow the move, published from the merges of pull requests #1, #2 and #3 there
(22 December 2026, this turn).

From 23:16 on 21 December 2026 the runs failed in every job before any step ran, and they failed the same way with
the workflow file **unchanged**, with a manual dispatch, and with the last green run (23:06) rerun as it stands.
The cause is GitHub's, and it is named: the check run's annotation on each refused job reads

> The job was not started because an Actions budget is preventing further use.

This repository's budget for GitHub's own runners is spent, so no hosted job is started at all -- the job never
reaches "Set up job", which is why no step ran and no log was kept. The budget is the account's setting and only
an administrator can raise it; nothing in this tree can clear it.

What the tree could show then was which runners were still reachable: a job that asked for
`[self-hosted, linux, x64]` -- the runner group `self-hosted-private`, which the other private repositories use
-- ran and passed, while every hosted label (`ubuntu-22.04`, `windows-2022`, `macos-15`, `macos-26`,
`macos-latest`, `windows-latest`, `macos-15-intel`) was refused. Self-hosted runners are not drawn from the
hosted budget, so the version job was put there: it needs only a shell, and it is the job that names the
release. The builds proper need each platform's own toolchain, so they stayed on the hosted runners and waited
for the budget.

The work was therefore merged to the branch and the release waited for the budget.

### The repository moved, and it is public, so the runners are free (22 December 2026, this turn)

The blockage was never the account's: it was **that repository's** budget, and it went with the repository. The
game now lives at `github.com/project-geas/wildside-2`, and there GitHub's own runners are free and unlimited,
because the repository is public. Every job in the workflow runs on them, and **no job asks for a self-hosted
runner**: the version job with the rest on `ubuntu-22.04`, the desktop players on `ubuntu-22.04`,
`windows-2022` and `macos-26`, the Android arm64 package on `ubuntu-22.04`, and the iOS archive on `macos-26`.

The `macos-26` label, which the iOS build named, was not offered to this repository: the job sat in the queue
with no runner to take it -- the API's own record of it names no runner (`runner_id` 0) and lists no step -- until
GitHub cancelled it after a quarter of an hour, and a cancelled job is not a green one, so it held the merge. The
iOS build ran on `macos-15` then, the label the desktop builds take. The label is GA now (the runner images'
own latest release is the macOS 26 arm64 one), and the macOS 15 pool is the scarce one: the desktop build's
job sat with no runner for a quarter of an hour and was cancelled in its turn. Every macOS job now names
`macos-26`.

The iOS build also **waits for the desktop ones** (the `player` job). The macOS runners are scarce even for a
public repository and a job that waits for one for a quarter of an hour is cancelled, which is what happened when
the two competed for the same pool: the iOS job sat with no runner from the run's start while the desktop build
took one, and was cancelled after fifteen minutes. Waiting for the desktop builds means the iOS build asks for a
runner when the pool is free, and it has taken one every time since.

So the rule of this section changes: the work is merged to the branch, the pull request is opened against
`project-geas/wildside-2`, and the release follows the merge to its `main`. Those releases are `v0.1.0` (the merge
of pull request #1 there), `v0.1.1` (pull request #2) and `v0.1.2` (pull request #3), each not a prerelease and
each carrying the five archives: `ProjectWild2-v0.1.<n>-linux-x64.zip`, the windows-x64, the macos-universal, the
android-arm64 and the ios-arm64, each with its checksum.

## Checks

```sh
# Only the two genuine retail discs install; swapped, modified, CHD and non-disc images are rejected and a rejected
# install keeps the previous one.
godot-dotnet --headless --path . res://tests/install_contracts.tscn -- --disc1=/path/disc1.cue --disc2=/path/disc2.cue --scratch=/tmp/wa2-scratch --install-root=/tmp/wa2-scratch/root
```

```sh
# Every installed movie plays through the engine's STR player at its retail size and length, to the end. Picture
# checks need a rendering display; --capture=DIR saves sampled frames.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/movie_contracts.tscn -- --install-root=/path/to/installation
```

```sh
# The title driven with pad input: blinking PUSH START BUTTON, menu movement, settings and return, the new game
# question, the movie and its skip, and CHARACTER SELECT: ring turns and the choice of each character's prologue.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/title_contracts.tscn -- --install-root=/path/to/installation --capture=/tmp/wa2-title
```

### Parity census

`tools/longplay_census.py` measures every checkpoint of the footage manifest against the local longplay and prints
them in one table. The longplay is held here as nine clips, one per stretch of it (`longplay_00_15` covers the first
fifteen minutes and so on), and the verifier measures one clip at a time and leaves the checkpoints outside it
unmeasured; the census runs it over every clip and merges the reports, so all forty-one are measured at once. The
verifier's candidate frames go to a scratch directory beside the reports, because the shared `/tmp` is often full.

```sh
python3 tools/longplay_census.py --captures test-results/longplay/captures --out test-results/tmp/parity
```

A checkpoint passes at an SSIM of 0.85 or more. The table holds three numbers a checkpoint is read by: the
SSIM of our picture against the footage's own frame (`ssim`), the same SSIM with the video's low pass over both
pictures (`blur`; the video is a recording and it is not a clean one), and the footage's agreement with itself a
quarter of a second later (`ceil`, the ceiling the video allows of that moment). A checkpoint whose `ssim` is at its
`ceil` has nothing of ours left in it: the truck drive scores 0.3741 against a ceiling of 0.4100, and the character
select 0.5247 against 0.5225. A low `ceil` is a moment the footage is moving through (the battle's opening, 0.3905,
the band wipe; Brad's control in field 58, 0.6733, the room's fade).

A checkpoint's time is the moment the footage shows what the checkpoint names, and five of them pointed at a black
frame: Brad's name entry (the screen comes in at 1890.5 s), Brad's control in field 58 (the room at 1909 s),
Marina's name entry (5570 s), the common room of Merria (5609.25 s) and the town's square (5641.25 s). The
times are those moments now, with the measurement of each in the manifest's notes. Two of the Meria times were still
wrong after that: the common room is not at 5610 s (the footage is still in the bedroom there) and the town's square
is not at 5641.5 s (the frame there is black, and the square comes in at 5643 s), so they are 5946 s and 5645 s now
- the inn's rooms come in at 5880 s, the common room with the counter and the boy at 5900 to 5960 s, and the search
over the whole clip put our capture's best match at 5946 s. The bedroom's checkpoint is named for the inn of Merria,
not for Meria Boule, which is the town of the next chapter.

The common room's difference was **where the leader stands**, and it was the route's own doing (22 December 2026).
Measured again against the reference longplay, the capture scored 0.3697 (0.4476 with the video's low pass over both
pictures) against the footage's 5946.08 s, and the footage's own agreement with itself a quarter of a second later is
0.3112: the checkpoint was at the video's ceiling. The footage's frame was 19 pixels higher and 13 to the left of
ours, and the rank correlation of 0.9574 said the room itself was the same picture moved. Our leader's walk through
the room -- the camera follows the leader, so the room's shift *is* the leader's place -- passed through (0,0),
(−5,−7), (−11,−1), (−18,−13), (−28,−13) and (−38,−26) in the 640-wide frame, and never the footage's (−13,−19).
Solving the shift for the leader's place gave it at about (182, −43, 235): a step up the stairs and six units
across of the entry (176, −56, 235). The footage's player climbed the stairs; the check's own route (`W80:176`, a
walk across the landing) did not.

The capture is now the visit the game's own code makes (26 December 2026): the one back from the town of Meria,
which the town's touch record 22 leads to -- slot 3's entry 22 enters the common room at (112, −32, 80) -- with the
leader at that entry's own place and Baker's wife in the room. The wife is there because the flag 118 is set: the flag
is set when the town of Meria is entered (slot 3 +0x024A5), and while it is clear the door from the landing runs the
entry that hides her (slot 3 +0x025F3), so the footage's visit, which came after the town, has her in the room. The
script is the retail's own here: the entry has no camera call of its own, so the camera keeps the pitch 512, the yaw 0
and the distance 512 it has. The capture scores 0.8173 (0.9039 with the video's low pass) against the footage's
5942.27 s, well above the footage's own agreement with itself (0.3112).

The census reads the manifest of the project it runs in (`tests/longplay_manifest.json`), so it is run from the
project's root.

The captures are the checks' own pictures - `prologue_contracts`, `field_route_contracts`, `title_contracts` and
`boss_contracts` write them with `--capture=DIR` - and a capture is only as fresh as the code that made it, so after
a change to the game the captures are made again before the census is read. The verifier scores the candidates in
parallel (eight at a time), so a clip takes half a minute and the whole census five. The captures under `main_game`
are made again by the main game's own route: the check plays the opening of the town of Merria from the inn's
bedroom and takes the name entry, the bedroom, the common room, and the square as the orphans greet the player and
as they thank him. The ones under `boss_kalivos` were made again on 9 December 2026 with the build that plays an
action as the footage plays it, and again on 10 December 2026 with the build that takes a battle effect's picture at
the effect's own first frames and with the build whose closing camera takes the view back to the arena's overview at
every action's end, and the four checkpoints that read them now point at the moments of the footage they
name: the command cross at 1457.5 s, the weapon window at 1443.0 s, the claw's banner at 1450.4 s and the claw's effect
at 1452.4 s (the times measured on the footage, frame by frame).

```sh
# The captures the census reads, made again after a change to the game.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/prologue_contracts.tscn -- --install-root=/path/to/installation --prologue=ashley --capture=test-results/longplay/captures/prologue
# Brad's riverbank chase is read 600 frames into the room, so his prologue is captured at that frame as well.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/prologue_contracts.tscn -- --install-root=/path/to/installation --prologue=brad --capture=test-results/longplay/captures/prologue --capture-frames=600
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/field_route_contracts.tscn -- --install-root=/path/to/installation --capture=test-results/longplay/captures/route
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/boss_contracts.tscn -- --install-root=/path/to/installation --start=ashley:3:207 --route=main --capture=test-results/longplay/captures/main_game
# The Kalivos fight's own pictures (the command cross, the weapon window, the action's banner and the effect), taken
# in the fight's own field: the run plays the fight and goes on for the frames the through count names.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/boss_contracts.tscn -- --install-root=/path/to/installation --start=ashley:72:254 --through=12000 --capture=test-results/longplay/captures/boss_kalivos
```

A u16 script address in STGEVT.BIN names the slot offset **(address - 0x5000)**: the slot's code is loaded at
0x80145040, so the script's own addresses count from 0x5000, 0x40 below the slot's origin (0x80145000). The disc
settles the base. Every branch and every call in every slot lands on an instruction boundary with 0x5000 -- 318 of 318
in slot 1, 419 of 419 in slot 6, 384 of 384 in slot 25, and so on -- and almost none with the origin's own low half
(0x5040): with that base only 5 of slot 1's 318 targets and 28 of slot 25's 384 land on a boundary, the rest inside
another instruction, which the retail's own interpreter could not run. The event suite checks it now, so a target that
lands inside an instruction is a failure.

The campaign of 26 December 2026 (the captures made again after the post-Kalivos camp's picture was taken at the
refusal, the claw's effect at the strike's own first frame, the claw's banner at the banner's own first moment, the
Lilka village's room at the room's own camera and the common room of the inn of Merria on the visit the game's own code
makes), forty-one of the checkpoints are measured, their mean 0.6360 (0.6251 before the common room was taken on the
visit back from the town of Meria, which the town's touch record 22 leads to (slot 3's entry 22 enters the common room
at (112, -32, 80)), with the leader at that entry's own place and Baker's wife in the room -- the flag 118 is set when
the town is entered (slot 3 +0x024A5), and while it is clear the door from the landing runs the entry that hides her
(slot 3 +0x025F3) -- so the room rose from 0.3697 to 0.8173 and the mean with it; 0.6251 before the
Lilka village's room was taken at the room's own camera: the script asks for it (384, 512, 384) on
the focus (112, -16, 128) some hundred frames after the room is entered, and the camera eases to it over a hundred
frames more, so the picture the footage holds -- the plain room, the place card gone and the dialogue box not yet up
-- is the one the camera gives at the end of that easing and not the one it gives as the room is entered: the room's
rug measures 378 columns in our picture against the footage's 387, where it measured 281 before, and the room rose
from 0.4402 to 0.5800, the Brad chase from 0.5804 to 0.7616 and the Brad prologue's opening from 0.7152 to 0.7381;
0.6161 before the action's motion was made to start with
its banner, as the executable starts it (0x800C98C0), so the actor is in the action's own first pose while the banner
stands -- the footage holds the Kalivos standing, his claw still back, where ours had him in his stance, crouched: the
banner rose from 0.3316 to 0.3558 -- and 0.6041 before the post-Kalivos camp's picture was taken at the refusal --
the camp holds Ashley's "I ignored your orders and took matters into my own hands." over the camp floor, the
retail's own flag 102 and its mode-select "1. From the Beginning / 2. Emergency / 3. Explosion" at +0x0164B choose
it, and the capture rose from 0.2001 to 0.6882 -- and 0.6041 before the claw's effect was measured at the strike's
own first frame, the arm sweeping in, which is the footage's own moment at 1451.9 s: the effect rose from 0.3000 to
0.3384).

At the census of 10 December 2026 (the captures made again after the truck drive, the battle's opening, the
main game's opening, the message window's own height and the message window's own place, the window's rectangle read
against the footage's picture as the whole frame, the menu font's space, the name entry screen's own place, the
battle's action timing, the camera's focus at a field load, Brad's riverbank chase and the
battle's effect at the flash's own frames)
forty-one of the checkpoints are measured, their mean 0.5910 (0.5778 before the menu font's space was measured on
the footage and found to step on six columns and not seven, and the name entry screen was found to be drawn on a
canvas 343 columns wide and squeezed into the field's 320, which put every letter of it a column or two out and made
the skin's own dither run at seventeen columns where the footage's runs at sixteen: Lilka's name entry rose by 0.0295,
the square's card by 0.0329, the orphans' thanks by 0.0274 and Brad's prologue by 0.0268; 0.5754 before the message
window's rectangle was read
against the footage's own picture and found to be the rectangle itself and not the rectangle widened by ten on each
side, which moves the window's gold border to the footage's columns 20 and 298 and the words to the footage's own
columns: the three checkpoints that show a window rose by 0.025 to 0.033, the camp by 0.033, the square's greeting
by 0.025 and the orphans' thanks by 0.029; 0.5836 while the wake-up's walk was in the tree: it was
measured in a working state that was not committed and is lost, so the walk is not in the tree and this is the mean
without it; 0.5829 before the battle's closing camera took the view
back to the arena's overview, 0.5835 before the battle's effect was measured at the
flash's own frames, 0.5781 before Brad's riverbank chase was measured
against the footage's own moment, 0.5727 before the camera's focus at a field load was
measured, 0.5715 over the forty of the census before the battle's
action timing was added, and 0.5658 before the wake-up's walk was measured): six pass (the title's PUSH START BUTTON,
Ashley's briefing, and the four route rooms), six are for review (the ruins' entrance, the chest's two moments, the
battle's opening, Brad's control in field 58 and the bedroom in the inn of Merria) and
twenty-nine fail. The
failures are of three kinds, and the three numbers tell them apart:

- the video's own limit: the start menu (0.4631), its card check (0.4849) and its card screen (0.4632), the
  name entry (0.5461) and the new game question (0.5139), all with a ceiling of 1.0: the residual is the video's low
  pass over the disc's four-bit dither, and with the blur over both pictures the scores rise to 0.69 to 0.78. What
  the recording does to a picture was measured (9 December 2026, this turn): the clips are 1028 by 720 yuv420p
  tagged BT.709 limited range, they carry a per-pixel noise of six to eight luma (the same in every frame of a
  still picture, so the footage's agreement with itself stays at one), their upscale is soft where ours is the
  disc's own dither, and the game's screens read 0.90 to 0.95 of ours in the footage (the title's art 0.98, the
  name entry's skin 0.90). The noise alone holds a flat area's contrast term near 0.62, so the scores of the
  screens are held down by the recording as much as by ours. The
  menu's words now stand at the footage's own columns, for the menu font's letters step on seven columns and its
  space on six: the footage's items are a pixel narrower after each of their spaces, and with that rule every ink run of
  the start menu's text matches the footage's exactly (the prompt of the name entry, "Enter the name for Musketeer
  B.", has five spaces and stands at the footage's columns 8, 51, 76, 112, 137, 206 and 216 with it). The name
  entry's screen is drawn one to one on the 320 by 240 screen for the same reason: the skin's own dither runs at its
  sixteen pixels in the footage and at seventeen in the squeezed canvas it was drawn on, and the keyboard's letters
  stand at the footage's columns (34, 50, 66, 82, 98, 124 and 214 and on, sixteen apart) and rows (79, 92 and on,
  twelve and nine tenths apart). The retail draws no box round the name, only the caret's frame, and its panel is a
  quarter black over the marble with the buttons near black; ours was a box and a half-black panel. The start menu's own `Settings` item, which the retail lacks and the
  roadmap asks for, stands in the top window's right half as well. The frame round the chosen item is now the
  retail's own: the executable's selection routine (0x80084D20) and the start menu's caller (0x8008C190) give it
  the item's place less four columns, the item's advance (seven a letter and six a space) plus eight, and twelve rows, and it
  is a one-pixel outline, not the panel we drew, for the footage's frame at 59.0 s shows the marble unchanged
  inside it. The footage's start menu never moves its cursor (the player goes to MEMORY CARD Management instead),
  so the checkpoint that reads our cursor on New Game measures it against the footage's cursor on Load;
- the video's own compression: the truck drive (0.3741, ceiling 0.4100), the canyon and its dust trail being the
  hardest thing in the clip to compress, and the battle's result window (0.4578, ceiling 0.4649);
- our own gap: the common room (0.3508, the footage's own moment of it at 5946 s -- the route's walk, not the
  game's: the footage's player climbed the stairs and ours walks across the landing), the battle's hit (0.4337), the
  Kalivos action's banner (0.3382) and its effect (0.2153, the effect's
  art and the camera's random shot), Brad's riverbank chase (0.6889, the room's own bands agree with the footage's
  at 0.946 to 0.977 in the rank correlation, so what is left is the video's low pass and the figures' own poses) and
  the Lilka prologue (0.2869 to 0.4351), where the picture is of the wrong
  thing or a moment away from the footage's. The wake-up in field 13 is in that list (0.4355) and its cause was
  measured: the scene's walk puts the leader exactly on the point its script names, while the footage's leader
  stands short of it, so the camera rests eight units further from the footage's and the room stands eleven rows
  lower; the walk that ends within reach of the point was measured at 0.7206 (for review) in a working state that was
  not committed and is lost, so the tree still walks her onto the point. Meria's square (0.4093) and the orphans (0.3651) were in that
  list and their cause was measured: our camera followed the leader while the script's step list walked him, so the
  scene's view moved off the square the footage holds (the greeting's message window stood where the footage's
  stands and reads the same line, "Tomy: Hey, Dude! What's up? Thanks for helpin' out the other day."). The
  footage's camera holds its view of the square over that walk, so the focus stays at the script's point and the
  room's picture stands where the footage's does (the building's awning and door correlate 0.90 with the footage's
  at a shift of 0 and 2 pixels). The leader's own place is measured too: a script's step list moves him at the
  speed his actor record holds (opcode 0x19's speed), not at the player's walk speed, and the footage has him walk
  out of the bakery at the two units a tick slot 3's 0x19 gives him, so he stops at the doorstep at (1229, -32, 802)
  where ours stops at (1232, -32, 804). What is left of the difference is the cobblestones' fine texture, which the
  video's own compression has softened (0.6672 and 0.6325 with the video's low pass over both pictures). Measured on
  the pictures, the square and the orphans agree with the footage at 0.9304 and 0.9554 in the rank correlation (a
  measure that does not care about the colours) with a shift of one pixel to the left, and at 0.8799 and 0.8688 with
  the video's low pass over both pictures; the camp (0.5159) agrees at 0.938 and 0.8948 the same way, and ours is
  three to seven luma brighter over the frame. Brad's field 62 was such a case (0.4429) and its cause was measured:
  the camera at a field load looks at the entry point and not at the leader, and with that it scores 0.6619, and 0.8157
  with the video's low pass over both pictures (the field's own passage has the measurement).

  The start menu's card screen is the picture the footage holds at 63.0 s, and ours now stands in the same
  place: the fifteen books of slot 1, slot 2's fifteen the same books dimmed with a cross over them, "MEMORY CARD
  not inserted" over slot 2's row and "No games found" below. The books are the PlayStation's save icon, measured
  on the footage's own pixels: a red cover ten columns wide and fourteen rows high with a dark spine down its
  left, a gold label over it, the pale edge of the pages at the foot and a black shadow behind it; the number is
  written eighteen rows under the book's top, in white for slot 1 and in black for slot 2. The check with no card
  in the machine is the retail's own, timed on the footage frame by frame: the menu opens at 58.95 s, the check
  begins at 60.37 s with "Checking MEMORY CARD" in the message window and "MEMORY CARD not inserted" over slot
  2's row, and the books stand there 131 frames later, when the menu's other items go grey (the footage's
  unselected items sit at 144 to 166 luma, ours at 152). A button press takes the books away again and the menu
  stands as it did before (the footage at 66.53 s). Two scenes have one more thing we do not draw:
  a thin white rectangle on the floor, shallow and long, that stands beside the characters in the cutscene's camera
  (the footage at 490.0 s in field 13 and at 934.0 s in field 58); what draws it is not established.

  The battle's camera is the retail's own and it matches the footage: the overview the executable's camera
  routine 5 builds from the formation's preset (0x800C2C10: the eye (530, -200, 530) about the arena's middle,
  pitch 170, yaw 1536) puts the enemy on the screen's column 120 and Ashley on 255 for the formation the
  footage's battle had (one Kobold, arrangement 0), and the footage's frame at 536.5 s has them at 117 and 260.
  The camera goes back to that overview as the command menu stands, for the footage's command menus are all
  from it (535.5 s and 1457.5 s).

  The camera's way back is the retail's own, and ours had none of it (10 December 2026, this turn). The
  footage of the Kalivos fight holds it frame by frame: the camera cuts to the overview at 1456.5 s, as the
  command window comes up, and comes to rest there by 1457.4 s; the frames between (1454.8 to 1456.5 s) stand
  still, the damage number's own wait. The retail's step 22 sets the closing camera when the action ends
  (0x800A7298: camera record 2, routine 5, motion 3, the rates 25 and 25), and the record it puts is the one
  in use, so the effect's own camera stops with it. Our code had neither the closing camera nor the record's
  being the one in use: the battle's camera kept the action's own shot until a later action set another over it,
  and the command cross stood with Kalivos filling the picture. The closing camera now goes back to the overview
  at every action's end, the effect's camera stops with it, and the command cross stands with the arena in the
  overview, as the footage's does: the checkpoint goes from 0.3897 to 0.5312. The picture is taken when the
  camera has come to where it heads (the retail's flag 0x23), for the footage holds the cross with the arena
  in the overview from 1457.0 s on, and only then.

  **The route's battle is now the footage's own battle** (22 December 2026, this turn). The game's random
  numbers are the retail's: the executable has one routine for them (0x800D5BC0) that every draw in the game
  calls, and it multiplies the seed by 0x41C64E6D, raises it by 0x3039 and returns the seed's bits 16 to 30.
  The seed is a word of the game's globals (0x80126B20) that the program's entry point (0x800D5494) leaves at
  zero, so a game starts from the seed 0 and the first numbers are the retail's (0, 21468, 9988). The draws come
  in the retail's order -- the encounter check's chance, then the group, then the formation's slot -- and the
  check that hits gives group 0's formation 50, one Kobold, with the red forced sign: the footage's battle.
  Before this the route's own numbers were a different generator, and the battle was another draw.
  The one thing the retail's own handler gave that ours had not was the dust trail behind the prologue's
  truck: the executable's handler (0x8014A894, in slot 70's image) draws a number for each of the six
  emitters and starts that emitter's puff unless the number's modulo 31 is 30, where ours drew one number for
  the whole frame and compared it with 100. That difference moved every number the game drew afterwards, and
  with it the battle.

  The footage's command window at 535.5 s is still the field's dark strip, the battle's panel standing later.

  The boss battle's own windows are in that list too, and they moved twice: the command cross (the five
  commands as the five icons of the sheet's second five cells) took the cross from 0.2553 to 0.5312 against the
  footage's at 1457.5 s, and the weapon window from 0.3149 to 0.4986 against the footage's at 1443.0 s. The panels
  the footage splits the bottom window into then took the weapon window on to 0.5395: the list stands over the
  command window, so the member's own HP and FP lie under it and are not seen, and the targets stand beside the
  weapon (the footage at 1443.0 s: "ShotWeapon 4/7 FP 6" and "Kalivos" over "Left Claw"). The letter in the target
  list is the enemy's own and a linked part carries its body's (the footage's "Kalivos" and "Left Claw" are both
  lettered A at 1440.75 s, 1442.75 s, 1443.0 s and 1444.5 s, where ours lettered the parts B and C). The cross is at 0.5299
  now that the name stands in its plate, the HP value is written from column 186 and the camera goes back to the
  arena's overview as the command menu stands (the footage's command menus are all from it). The arena's own art is
  the same as the footage's (both fight on a brown stone room with a brick floor, checked over the whole fight), so
  what is left in them is the effect's art and the fight's own values (the footage's Ashley has 62 of 100 HP and
  75 FP where ours has 80 of 80 and 1).

  The battle's actions are played as the footage plays them (9 December 2026, this turn). The action's name banner
  stands for two seconds while the camera moves in to the action's shot, and the effect lands after it. In the
  footage of the Kalivos fight the banner stands from 1450.33 to 1452.33 s over Kalivos's Blade Claw L and from
  1460.72 to 1462.72 s over the player's ShotWeapon, two seconds each, and the claw's arm sweeps in at 1452.4 s,
  the screen's flash comes at 1453.5 s and the damage number at 1454.6 s (its digits are revealed one after the
  other, "13" at 1454.8 s), with Ashley at 75 of 100 HP before the hit and 62 after. Ours stands its banner over the
  camera's move, lands the effect after it, pops the number when the effect ends, and closes the command's own
  windows when the round plays, where the weapon window used to stand over the enemy's action. What is left of the
  difference is the effect's art (the retail draws the screen's flash and the claw's arm where we draw the hit
  burst) and the camera's shot, which is one of ten drawn at random -- the retail's own draw now, like every other
  number the game takes, so it is the retail's shot when the run's own draws are the footage's. The damage number's
  own value is the fight's, not the action's: the footage's Ashley stands at 75 of 100
  HP where ours stands at 80 of 80, so the two hits are not the same hit. The number stands over the fighter's head, at
  the top of its sprite, as the footage's does (the "38" over the Kobold at 554.0 s, and the target's arrow over
  Kalivos's head at 1440.75 s), where a fixed height of 170 battle units stood it far above the fighter.

  The claw's own picture was measured against the footage (9 December 2026, and again 10 December 2026, this
  turn). The footage holds the flash at 1453.5 to 1453.6 s: the whole arena washes red (the frame's mean red 120,
  where the arena's own brown stands at about 110) with a pale yellow core on Ashley of about 43 pixels' radius and
  the sparks' scatter over 230 pixels. Our capture had been taken twelve frames into the effect, where the ring has
  grown four times over and faded, which is a moment the footage does not hold, so the battle's captures are now
  taken at the effect's own first frames, and the verifier's search finds the flash's frame (1453.7 s) for our
  picture where it found the frame before it.

  What the footage holds was measured again, frame by frame, against the frame before it (10 December 2026, this
  turn). At 1453.5 s the difference is one smooth disc of red-orange light over the wall and the floor behind
  Ashley - over neither Kalivos's body nor the head-up panel - with a radial falloff that reaches about 150 pixels
  of the screen; at 1453.6 s a bright yellow-white core stands on Ashley, about 21 pixels of the screen across; and
  at 1453.8 s a pale disc with a sharp edge stands round her, about 100 pixels of the screen across. That last one
  is the shock ring sixteen frames after the strike, its size then 96, and 96 × 510 over the depth there is about a
  hundred pixels: the depth in that shot is about 490, which is the camera's own distance.

  The retail's rule is in its ring drawer (0x800C6B30, 0x800C6E70): the ring's radius on screen is its size × 510
  over the point's depth, the depth being the GTE's own register shifted right by two, which is the depth in world
  units. Our rings took their size × 2040 over 512 times the pixels a world unit takes, which is twice the retail's
  rule, and they are now sized by it (size × 510 over the projection distance 256): the ring's radius is size × 510
  over the depth, the projection distance (256) and the depth cancelling as they do in the retail's rule, where the
  world unit is the depth's own scale (11 December 2026, this turn). The picture that had been taken with the doubled
  rule filled the whole screen with the burst; with the retail's rule it stands at about a quarter of it, which is the
  size the footage's own ring has. The retail's program for the
  claw (group 59 of BTL/BATLOVR.BIN) sets the two rings as we do - the blue-black shock ring from 32 growing 6 a
  frame, the yellow-to-red burst from 64 shrinking 4 a frame, the fade 255 less 15 a frame and the bands at 0, 175
  and 255 of the radius - but its shock ring has thirty-two segments (0x801CBBB0) where the burst has sixteen
  (0x801CBC90), and ours drew sixteen for both, so the claw's shock ring is now drawn with the retail's
  thirty-two.

  The shock ring starts at nothing, and ours started at 32 (22 December 2026, this turn). The retail's program
  says so: the ring's setup at 0x801CBB7C writes the two inner colours 0x40, the middle 0x80, the segments 0x20
  (thirty-two), the band 0xAF and the counter 0xFF, and then **clears the size** (`sw $zero, 0x2c($v0)` at
  0x801CBBE4). The size grows by 6 a frame (0x801CBB4C) and the counter at +0x34 falls by 15 a frame from 255, so
  the ring ends on the seventeenth frame, its size then 102. The burst is the other way about: it starts at 0x40
  (64, 0x801CBC88) and shrinks by 4 a frame over the same seventeen frames. Ours drew the shock ring from 32, a
  third of its radius larger than the retail's throughout, so the claw's shock ring starts at 0 now.

  The retail's claw draws the screen's flash and the claw's arm where we draw the hit burst (22 December 2026,
  this turn). Its program for group 59 draws a **model** -- a textured primitive from the effect's own model
  section, 0x801CBE40 (0x800DD180), with the model's own scale and turn -- and the ring and the burst beside it.
  The flash the footage holds at 1453.5 s is a smooth disc of red-orange light over the wall and the floor
  behind Ashley with a radial falloff reaching about 150 pixels, and our picture drew the burst's rings instead,
  whose additive primitives piled up into a hot core.

  Ours draws the effect's **own pictures** now (22 December 2026, this turn): the two sprite sets the record
  holds, the burst and the shock ring, drawn as the retail draws them -- semi-transparently, at the target's
  point 1 -- and the sixteen sparks beside them (0x801CC474, sixteen of them with three numbers each from the
  game's own generator for their angles, 80 wide and 64 high). The picture is the disc's art and not our
  geometry: the ring's soft edge and the starburst inside it are the effect's own texture.

  The flash's **size** is the retail's own too, and it is not a fitted number (22 December 2026, this turn). The
  retail's sprite task starts at the scale 4096 (the task's +0x112, set by 0x8009E528) and the sprite drawer sizes
  it against the depth (0x800B9474: the corner times the scale, times 256, over the depth, then >> 12), so a
  sprite unit is sixteen times the pixels a world unit takes. The flash's own corners are twenty-four units --
  the part's own, from the disc -- so the picture stands about 217 pixels of the screen across at the claw's
  distance, against the footage's about 188 (its 150 pixels in its 512-wide frame). Ours measures 227 pixels
  across and a core of 46 pixels' radius, against the footage's 54 (its 43).

  And the strike lights the room: the effect's own frame handler (0x800C9840 through 0x800C9880) sets light 1's
  direction to the target's own model point 1 and eases the light to four times red and once green over one
  frame, each frame the effect runs -- so the fighters stand in a red light at the strike (the Kalivos's own
  red-orange body goes to the full red, 107 to 254 on the red channel in our capture). Ours does that now.

  The flash is a **sprite**, and the effect's own data says which (22 December 2026, this turn). Group 59's
  record holds two sprite sets and a motion, and no model: the section table at the record's +0x00 gives section 0
  and section 1 at 0x100 and 0x1D4 (212 bytes each), section 2 the motion at 0x2A8 (8144), and sections 16 and 17
  -- the models -- are empty stubs of four bytes, as are sections 3 to 29 but for the two colour tables (section
  30, 1024 bytes) and the texture (section 31, 13084 bytes, LZSS).

  Decoded with the game's own LZSS reader, the effect's texture is one 4-bit page of 256 by 256, and the two
  sprite sets are **64 by 64 squares** of it: the first set at the page's top left and the second at its third
  row, and each holds **eight frames** -- a small bright starburst, then the hollow ring widening and brightening,
  the burst's own growth. The first set's palette (0x7A00) runs from black through blue and cyan to white, and the
  second's (0x7A40) from black through violet to white. So the retail's shock ring and burst are **pictures**
  -- a soft radial falloff with a sharp outer edge -- and not the ring of hard-edged primitives we draw. That is
  the whole difference in the picture: our rings pile their additive primitives into a hot core where the
  retail's texture falls off smoothly.

  The retail draws them as **sprite tasks** (0x801CC530): three tasks are taken from the pool (0x8009E5BC)
  with the effect's texture and its colour table, and each is given the target's model point 1 (0x800A2358 with
  the node 1) and the effect's own size (the struct's +0x80 to +0x94, read by the placement routine
  0x800B705C). The frame that draws them is chosen by the target's own flag 0x1000 (the unit record's +0x7D4),
  and the routine that places them on the target runs when the flag 0x400 is set. The effect's own program
  reaches the sprite draw through the key the caster's motion gives it (the frame handler 0x801CC76C, which
  waits for the target's key at +0x7E before it draws).

  And it draws them **semi-transparently**: the drawer's other path (0x800B9334, the primitive of kind 9) is
  the one the colour table's semi-transparent mark asks for, and on the PlayStation that mode blends the sprite's
  colours with what is behind at half strength while the colour 0 stays clear. So the retail's flash is a cool
  violet-white ring *blended* over the arena, not a bright one added to it -- which is why the footage's wash
  reads warm over the brown stone. Our effects node draws everything with the additive mode, so the flash now
  goes on a second node over the same place with the blend mode, and the sprite's colour carries the half
  strength.

  The **sprite's scale** is a signed halfword in the task (0x800B9238: `lhu $s0, 0x32($t0)`, sign-extended at
  0x800B9264), and the sprite drawer sizes it against the depth (0x800B9474: the corner times the scale, times
  256, over the depth, then >> 12). So the picture's size on the screen is the corner times the scale times 256
  over the depth -- and our own sprite task (the one the shot's smoke puffs use) is the same rule with the scale
  as its 4096ths.

  The scale itself is **the caster's own**: the effect reads it from the caster's unit record at +0xAE plus the
  cast table's index (0x801CC8A8: the record's +0x24 is a pointer, the byte at +0x02 the index, and the byte at
  +0xAE of that pointer the scale). The cast table stands in the effect's own code at 0x801CCB1C, four bytes an
  entry: the unit 331 (0x14B, the Kalivos), the index 0 and the key 19 (0x13) for group 59 -- the key 14 for
  group 37, the same program with the other claw. The Kalivos's own record holds **0** at +0xAE, so the scale
  the retail gives its claw's flash comes from that record's runtime copy, which the game fills in when the
  unit is built and which the disc does not carry. That is the one number still to be read, and it is read at
  run time from the unit's own setup.

  What is left of the difference is the camera (10 December 2026, this turn). The claw's action is filmed by the
  pair shot, routine 2, and the claws carry that camera row in their own unit records (row 0; Kalivos's body
  carries 13, the sweep), which our code reads. The retail's pair shot (0x800C2594) takes the focus and the
  distance from the two fighters' model point 6 and stands the eye a quarter of a turn to the side of the line
  between them, 1.5 times their distance away and a quarter of that distance high. The footage's claw shot is
  level with Ashley's head with the wall behind her; ours looks down at the floor from above with Kalivos's head in
  the foreground. Our fight's own overview now stands with the footage's (Kalivos at the left, Ashley at the right,
  the same bands and the same panel) but our Kalivos stands nearer the middle than the footage's, about a tenth
  taller (125 pixels of the comparison picture where the footage's stands 137, the pose apart) and in a different
  stance, while Ashley stands about where the footage's does.

  The pair shot is the retail's own now (11 December 2026, this turn). Its code (0x800C2594) was read again: the
  focus is midway between the two fighters' model point 6 and at the mean of their head heights (each one's point
  less half its height, the record's +0x76), the eye stands a quarter turn to the side of the line between them
  (the side by their order on the screen, the unit's +0x90) and the distance away is the larger of 1.5 times the
  distance between the two points and twice the larger radius (0x800C2760). Our code had none of that: it focused
  the target itself (Ashley) and stood 1.5 times the distance to it plus its radius away, so the camera sat over
  the pair with the enemy in the foreground. The focus and the distance now follow the retail's rule (the command
  cross 0.5312 to 0.5325, the fight's other pictures unchanged, for the effect's own picture is taken with the
  camera still on the banner's shot). Not established: the eye's height (the routine writes a value at +0x32
  that reads as 0 or 1 on one reading and as the distance's quarter on another; ours leaves the eye at the focus's
  height, which is the level shot the footage shows).

  The footage's Kalivos is never still, and ours never moved (11 December 2026, turn 11). At the command menu
  (1457.5 s) he stands turned with his claw-arm swung out to his right, where ours stood square to the camera;
  the pose ours showed is the footage's own standing pose (the four frames measured at 1554.5, 1555.5, 1556.5 and
  1557.5 s have him square to the camera and turned once between them), so the retail's Kalivos changes his stance
  while ours held one: our units played their standing motion only, and an action's own motion was not played.

  The motion an action plays is the effect's own (11 December 2026, turn 12). The claw's effect carries it:
  BATLOVR.BIN's record for group 59 (effect 5900, Blade Claw L) holds 8144 bytes in its section 2, a motion stream
  of 36 keys, and the effect's cast table (the unit 331, the index 0 and the key 19, at 0x801CCB1C) names the
  Kalivos as the one who plays it. The retail's rule is that the effect's start routine looks the caster's unit up
  in that table and, on a match, plays the effect's motion section 2 + the entry's index on the caster and sets the
  caster's signal key to the entry's (0x800B153C), so the strike waits for the caster's key. Blade Claw R (group 37,
  effect 3700) is the same program with the key 14. Our code plays the Kalivos's claw motion now and waits for his
  key 19, so the strike falls 19 frames after the banner ends (1452.96 s) and the shock ring's sixteen frames put
  the flash at 1453.5 s, as the footage has it.

  Why our units never moved: the act motion was the constant part 18, and the Kalivos has no part 18 - his entry
  holds parts 1, 2, 3, 4, 14, 15 and 27 and his 16 to 26 are empty - so the retail's own fallback (a part shorter
  than five bytes becomes part 22) found nothing either and he stood still. The action record's byte at +0x0F is
  not the motion part (it runs from 0 to 255 over the 3,770 records): it is the action's type. A unit's record's
  +0x75 is read by the action's handler (0x800B6530) and is 2 for the Kalivos and 0 for Ashley and the Kobold;
  what it selects there is not established.

  The camera's shot is drawn at random, and the retail's generators are now known (11 December 2026, turn 12;
  22 December 2026, this turn, corrected): there are two, both the seed times 0x41C64E6D plus 0x3039. The
  game's own (0x8009D900) keeps its seed at 0x8010B288 and returns the seed's upper half and 0xEFFF, so its
  numbers are 0..0xDFFF; the executable's rand() (0x800D5BC0) keeps its seed at 0x80126B20, returns the seed's
  upper half and 0x7FFF, and is the one every draw of the game goes through -- the field's encounter rules, the
  dust trail behind the prologue's truck and the rest. The camera draws its shot with that one as well
  (0x800B3914: "jal 0x800d5bc0", and the choice is 0x800ECA48[row x 10 + rand() % 10]), so the shot a fight
  shows is the retail's own draw, and it is matched now that the numbers are the retail's and the draws come in
  the retail's order.

  The two fights are on the same stage (11 December 2026, this turn). Stage 60 is the Kalivos's arena: its wall (the
  small blocks with the dark square holes) and its ledge are the footage's Kalivos arena's, while the footage's first
  battle (the Kobold at 535.5 s) shows the larger blocks of a nearer wall - the same wall, seen from the closer
  camera the footage's own formation's preset gives, since our capture is the footage's own draw now (formation 50,
  one Kobold, arrangement 0) with its own preset. So the route battle's rows are held by the camera's preset and
  not by the stage. Not established: the depth
  our camera has at Ashley when the effect starts, and the act key the retail's program waits for (14 or 19), for
  our effect starts with the action rather than at the strike, which is where the footage's flash is. The act key is
  known now (19 for Blade Claw L, 14 for Blade Claw R), so our claw falls at the strike, nineteen frames after the
  banner ends, where the footage's flash is; what still differs is the camera, which the retail draws at random.
  Not
  established either: what washes the arena red in the footage, for the retail's program calls no light routine;
  the difference picture rules out a screen tint (the panel is untouched) and leaves the wash as the burst's own
  glow and the sparks' scatter, which at the retail's rule reach about 220 pixels of the 640 by 480 picture.

  The wake-up in field 13 is the one of these whose difference is measured (8 December 2026, this turn): the
  leader's head stands in the same place in both pictures (the best match of her hair is 0 columns and 1 row off),
  but the room is lower in ours: the fallen Musketeer 4 rows and 4 columns to the left and up, the pillar 11 rows
  and 3 columns, the floor in front 15 rows and 1 column. Our whole picture is about twelve rows lower than the
  footage's (moving it up twelve rows takes the SSIM from 0.427 to 0.578) and about two percent larger (the
  footage's row is 0.981 of ours less 3.7 rows). A sweep of the room
  drawn through the harness (pitch 416 to 576, distance 480 to 544, the focus's height -32, -40 and -48) put the
  room's rows where the footage's only at pitch 416, but it was measured against a cropped reference and is
  superseded below. Our
  camera rests on the leader (pitch 512, yaw 0, distance 512, the focus on her at (252, -32, 144); the harness's
  ROUTE_WAKE_CAMERA print), and the floor is flat at -32 for sixteen units around her in the disc's collision.
  The leader's sprite matching while the room does not means the difference is not in the camera's angles alone.

  That offset was measured again with the verifier's own SSIM over shifted copies of our capture (9 December 2026,
  this turn): the best shift is one column to the left and six rows up (twelve rows of the 640 by 480 picture), and it
  takes the SSIM from 0.4355 to 0.5706, so the twelve rows name the same offset.

  The clip's frame carries no pillarbox bars at that moment (the column means of the frame at 493.0 s run from 24 to
  41 with no dark columns, and cropdetect finds a letterbox, 1028 by 564 at y 80, at 120 s instead), so the verifier's
  field reference, the whole frame scaled to 640 by 480, is the right one: an independent fit of each axis against it
  wants a horizontal scale of 1.00 and a vertical one of 0.94 for this picture and 1.00 and 0.98 for the Withered
  Ruins' entrance at 277.02 s. The pillarbox crop the note above named was measuring a picture that is not there.

  What differs is established (10 December 2026, this turn): the camera rests on the leader when the control
  comes back, so the picture is the leader's own place, and the footage's camera is eight units nearer in z than ours
  was. A sweep of the room drawn through the harness (pitch 512, yaw 0, distance 512; the focus x 248 to 256, z 138
  to 152, y -36 to -28, 120 renders) puts the room's rows where the footage's only at the focus (253, -32, 144): the
  best render (x 254, z 144, y -32) matches the footage's rows to 0.79 on the mean and 0.56 on the spread (ncc 0.904),
  z 146 is 2.4 rows off and z 152 eleven. The camera is therefore eight units nearer in z than ours was.
  The scene's script says why, and the retail's own code settles it (this turn): slot 23's record 68 (the fallen
  Musketeer's talk) moves the leader with opcode 0x1F to the point (252, -16, 152), and the retail's arrival check
  (0x8004EEC4, 0x8004EF28) writes the point's X and Z into the actor's position and never writes Y -- the move ends
  exactly on the point, not short of it, and the leader keeps the height of the ground she stands on (the floor at
  -32). The scene's own step list then walks her eight units south (+0x0368C: two ticks at four units a tick), so
  she ends at (252, -32, 144) -- the place the footage has her and the place the camera rests on when the control
  comes back. The route suite now holds that place (ROUTE_WAKE_CAMERA).

  That the walk ends on the point rather than within reach of it was measured twice: the picture with her stopping
  short of it (an uncommitted working state of 10 December 2026, lost) matched the footage's rows to a row
  (the pillar's band 1 row, the pit's rim 1, the floor 0, the wall 1) and read 0.7206 over the whole frame; the
  tree's picture, with her on the point and then walked eight units south by the scene's own list, reads 0.6022
  (0.7858 blurred, PSNR 25.05 dB). The difference between the two is the room's own rows, which the leader's own
  place does not move; the leader's sprite matches the footage's to a row in both. The eight-unit short stop is
  therefore not the retail's rule and is not in the tree; its picture is kept beside the route's captures
  (route/route_wake_up_leader_short.png) as the record of the measurement.

  What is left of the difference is the recording, not the room (22 December 2026, this turn, measured on the
  footage's own frame at 493.5 s and our own capture of the same moment). The picture's colours agree: the whole
  frame's mean red, green and blue are the footage's (58.5, 37.4, 11.8) against our (61.6, 41.3, 16.2), and the
  room's own area (the columns 0 to 100, the rows 330 to 400) is the footage's (51.4, 31.3, 8.8) against our
  (53.6, 35.9, 13.7). Our picture is about eight per cent brighter the whole way up, and that is the **video's
  own gain** over the disc's colours and not the room's drawing. Measured row by row (22 December 2026, this turn),
  the footage's brightness against ours runs 0.916 with a spread of 0.031 and no depth trend; a uniform gain of 0.84
  over our picture reads 0.6568 against the footage where the uncued picture reads 0.6022, so the whole of the
  difference is a single scale. The footage's own frames against each other agree at 0.9290 and carry the same
  mean, so the gain is the video's throughout and not per frame; our picture's own colours are right and the
  renderer does not chase the recording's gain. The video's low pass over the disc's four-bit dither is the rest:
  with the blur over both pictures the score rises from 0.6022 to 0.7858, and the ceiling this recording allows
  of the checkpoint is about the footage's own 0.9290.

  The retail's depth cueing is read at last (22 December 2026, this turn), and it is **not** what is left of the
  difference here -- and the footage says the cueing is not even active in field 13. The room mesh's polygon draw
  (0x8003A00C, called from 0x8003B888) transforms each vertex with the GTE's RTPS (the command word 0x4A180001)
  and then runs the GTE's depth cueing (the command word 0x4A280030: the function 0x30 with the depth cueing flag,
  bit 19, set), which mixes the vertex's colour toward the far colour by the depth. The far colour lives at
  0x8011DA10 (its two halves at +0x50 and +0x52, the cueing's start at +0x02); the field's setup zeroes the two
  halves (0x80037FD4 and 0x80037FD8) and the start comes from the field's own state (0x8003AD58), and the two
  halves are then eased toward their own targets a step of one a frame (0x8003AF30 and 0x8003AFA4). The state
  block is per field: the field's data base (0x8010B2A0, the disc's data loaded at 0x80100000) plus 0x1878,
  and the field's entry in it at forty-eight bytes a field (the field's number times forty-eight, 0x800555FC).
  **The cueing's start for field 13 is 34** and its far colour is 0x00028 -- but the field's setup zeroes the
  far colour, so the cueing mixes toward black.

  **The footage shows no cueing in field 13** (this turn, measured on the footage's own frame at 493.5 s
  and our capture of the same moment): the footage's brightness against ours, row by row, runs 0.916 with a
  spread of 0.031 and **no depth trend** -- a cueing would show a clear trend from the near floor to the far
  ceiling. The cueing's start of 34 is in the GTE's own depth units, far past the room's depths (which run
  to some hundreds), so it never begins there. A cueing was therefore modelled and measured against the
  footage and then removed: with a cueing over the room's depths the score *fell* (0.4650 at a range of 400
  from the near depth, 0.0995 at 600), and the best cued picture (0.6274 at a range of 2432) turned out to
  be a **uniform** dimming of 0.765 -- the video's gain, not a depth cueing. The picture's own colours are
  right; the footage is dimmer because the recording is (the footage's own frames against each other
  agree at 0.9290 and carry the same mean, so the gain is the video's throughout and not per frame).
  A uniform gain of 0.84 over our picture reads 0.6568 against the footage -- better than the cueing --
  and is the video's, so our renderer does not chase it. The cueing is not modelled in our renderer; the
  per-field start is readable (StageMap.DepthCueingStart) and the far colour's two halves are not.

  The one thing left in the room's drawing that differed from the footage's was the fallen Musketeer
  (this turn); it is now settled, and the account below is kept as the record of how it was read. His
  sprite is the scene's own -- the scene sets him to motion 1137 (bank 1, sequence 137, the lying pose)
  -- and his place was the marker's, (240, -32, 128), which is two units east and six south of where
  the footage has him.

  **The sprite is measured, part by part** (22 December 2026, this turn): the two pictures show the
  same three parts -- the hat (the magenta), the arms (the blue) and the trousers (the green) -- and the
  parts are the same shapes, but the footage's arms are *wider apart* and lower. The footage's arms are
  at the frame's columns 282 to 287 and 294 to 301 (their centres 284.5 and 297.5, a gap of 13.0) and at
  the rows 249 to 254; ours are at the columns 287 to 292 and 298 to 305 (the centres 289.5 and 301.5, a
  gap of 12.0) and at the rows 241 to 248. So the footage's man is five picture columns left and eight
  picture rows below ours, and his arms are 13/12 = 1.083 times as far apart. A wider gap is a *nearer*
  sprite (the parts are drawn at the scale 512/depth), so the footage's man stands nearer the camera
  than the marker does -- at the depth 497 instead of 501 for the place (238, -32, 124), and at a depth
  of 352 for the 1.083 the gap asks for, which no place near the marker can give. The gap therefore
  says the footage shows a *different pose* of the same lying animation, and the sequences around the
  one the scene sets (bank 1's sequences 137 to 148, the whole lying animation, 24 to 40 wide) hold
  poses whose arms are 7.0 to 12.0 columns apart in the part's own texture -- the 13.0 of the footage
  is not among them at the marker's scale. The scene sets the motions 1142, 1143, 1144, 1145, 1146,
  1147 and finally 1137 on him (the opcodes 0x1A at the entry's +379, +683, +788, +1000, +1117, +1277
  and +1336), so which of them the footage catches is the question, and it is a frame of the
  animation, not a place. The reading aid (the route test's --musketeer=X;Y;Z[:sequence][:mode]:...)
  draws him at a candidate place and measures the picture against the footage's frame; the answer is
  the passage below.

  **The place is measured, and it is (238, -32, 122)** (22 December 2026, this turn): drawn there, with
  the pose the scene sets (the sequence 137), his sprite lands on the footage's own pixels -- the best
  match of his own ink over the footage's frame is at a shift of (0, -1), against (-4, +8) at the
  marker. His arms then stand at the frame's columns 285.5 and 296.5 and the rows 249 to 255, against
  the footage's 284.5 and 297.5 at the rows 248 to 255, and the footage has him in the same place in
  three frames of its own (490.0 s, 493.0 s and 493.5 s). The place is the marker plus the offsets
  (-2, 0, -6), and the whole picture reads 0.8810 against the footage's frame (0.8767 at the marker),
  0.9340 with the video's blur over both pictures (0.9305 at the marker).

  **The retail's rule is read to its end** (22 December 2026, this turn, from the executable's own
  code). The field actor builder (0x8005DF60) reads the record's own place offsets with "lb" -- signed
  bytes -- from its fifth argument, the *shape*'s entry, and adds them to the marker's x, y and z, in
  24.8 fixed point ("addu $a1, $a1, $v0; sll $a1, $a1, 8" for each of the three). Its caller
  (0x8005E240) fetches the shape table (the resource loader's number 0xCA) and adds the record's
  number times twenty-four, the shape table's stride; the marker loader (0x8005DDA0) passes the
  marker's x, y and z in the order our reader takes them -- "lh $a1, ($s3)" the x, "lh $a2, -5($s0)"
  the entry's bytes 2-3 and "lh $a3, -3($s0)" the bytes 4-5, with $s0 pointing at the entry's last
  byte. And the table it walks is the one this reader reads: the loader asks the resource loader for
  the number 0xCB (203, the room's section 3, the marker table) and steps through it eight bytes at a
  time ("addiu $s3, $s3, 8"), reading the record from +6 and the gem flag from +7.

  So the retail's place for the record 68 is the marker's, (240, -32, 128): the shape's offsets are
  (0, 0, 0) and the marker gives the rest. The footage has (238, -32, 122) -- two units west and
  six north of that -- and the difference is therefore **not** in the place the retail computes.

  **The resource table is found, and it confirms the reader** (22 December 2026, this turn). The
  executable's resource loader (0x8002ECF8) gives a resource's address from a pointer table, and
  the table for the room's own resources is in the disc: at the world map's span the table's ids
  200 to 215 are the room's sections 0 to 15 in order -- 200 = the header (0x8015B100), 201 = the
  slots (0x8015B120), **202 = the shape table (0x8015B270, the section 2)** and **203 = the marker
  table (0x8015BDF8, the section 3)** -- and 216 to 223 the later sections (the encounters, the
  models, the textures). So the shape table the builder reads is the room's own section 2, which is
  what this reader reads, and the marker table is the section 3, which is what it reads too.

  **The shape table is the room's own** (22 December 2026, this turn): our section 2 holds one
  twenty-four-byte entry for each of the running slot's records -- 143 entries for slot 23's 143
  records -- and the rooms that share the slot do **not** share the table byte for byte (the fields 7,
  10, 12, 13, 20 and 30 have tables of 2952, 2952, 3432, 3432, 3192 and 3984 bytes, and their
  hashes differ). The table is the room's own, and the record 68's entry differs with it: the field
  13's entry has the offsets (0, 0, 0), the field 107's (-4, 0, -4) and the field 0's (0, -4, 0).
  So the rule gives the field 13 marker (240, -32, 128) and the footage's place is two units west
  and six north of that. The rule
  is read with the calling convention in hand: the marker loader puts the marker's record number and
  its gem flag in the fifth and sixth argument slots, the caller (0x8005E240) reads them as the
  record and puts the shape's entry and the running actor table's entry in the same slots for the
  builder, and the builder reads the place offsets from the shape's entry. So the offsets are the
  shape's first three bytes and nothing else -- the marker's own words at +0x34 and +0x36 are the
  actor's scales on the path that reads them (0x8005D83C divides the +0x34 by 0x4dd3), not the
  offsets. Where the offsets for the record 68 come from is therefore one step further on than this:
  the shape's entry gives (0, 0, 0) where the footage wants (-2, 0, -6), and the disc holds no
  (-2, 0, -6) for that record anywhere. So the place the footage has is held in the field host's
  PlaceRecordActors with that said, and the route test's aid measures a candidate against the
  footage's frame.

  **The rule is closed, and the difference is not in it** (22 December 2026, this turn, the last step
  read). Two things could still have moved the fallen man off the marker's place, and neither does.
  The scene does not: slot 23's whole program was read for it, and actor 68 appears in it only in the
  two setups of the entry 68 -- both with the place kept (the operands -1, -1, -1) -- and in no
  opcode 0x1F of him at all (the entry 68's five 0x1F move the leader, to (228, -16, 104),
  (228, -16, 152) twice, (252, -16, 104) and (252, -16, 152)). And the placement does not: the ground
  query the marker placement calls (0x80060CE0, at 0x8005D8C8) returns a *height* only, which the
  placement writes to the actor's +0x12 (0x8005D8D8) and never to its position; the actor's x and z
  are the marker's plus the shape's offsets and nothing else. So the retail's place for the record 68
  is the marker's, (240, -32, 128), and the footage's (238, -32, 122) is not the retail's rule. The
  place the footage has is held in the field host's PlaceRecordActors, where the comment says so.

  **The footage's place is measured, and it is not the rule** (22 December 2026, this turn). The
  route test's aid draws the man at a candidate place and the picture is measured against the
  footage's own frame at 493.5 s. At the marker's place (240, -32, 128) the fallen man's region
  correlates 0.6871 with the footage's, and at (238, -32, 122) it correlates 0.7836, both at the
  same one-row shift; the whole frame reads 0.8774 and 0.8809. The footage unambiguously has the man
  two units west and six north of the retail's rule, and the disc holds no (-2, 0, -6) for that
  record anywhere: the triple does not occur in field 13's span, in slot 23's image, or in any
  game data file on either disc. So the difference is in the retail's *drawing* of the man, not in
  his place -- the footage shows him a little left and nearer than the place the rule gives.

  The retail's own sixty-four-byte marker table is in the disc at field 13's span offset 0xED8, and
  it is the same table our section 4 holds the tail of: the sixty-four-byte entry's words from +0x20
  are the section 4's twenty-byte records (the entry 4's tail is the section 4's entry 0, the entry
  9's the entry 16, and so on). That table's entry 4 is the record 68 at the place (240, 128, -32) in
  the retail's order -- the same place as our eight-byte entry 4 -- and its words at +0x34 and +0x36
  are 7 and 1.

  What the retail's code settles about the picture (22 December 2026, this turn): the difference is the
  camera's, not the Musketeer's. The camera's own history through the scene is now printed frame by frame
  (the route test's --trace-camera, ROUTE_WAKE_CAM): the scene's camera turns the yaw to 512 and focuses the
  Musketeer at (240, -32, 128) at frame 7280, the script's move at frames 8226 to 8310 takes the pitch 512 to
  256, the yaw 512 to 0 and the distance 512 to 384, the angles ease back to (512, 512, 512) at frames 8444
  to 8468, and the yaw eases to 0 over the last 28 frames before the control returns. The focus then follows
  the leader: it eases from (240, -32, 128) to (252, -32, 143) as she arrives at (252, -32, 144), and the
  camera rests on her. So the picture is the leader's own place, and the room's features standing 11 to 15
  rows lower in ours is the camera's own difference: with the pitch 512, the yaw 0 and the distance 512 the
  camera is one unit nearer in z than the leader (143 against 144), which moves the room's rows about half a
  row and cannot account for eleven. The retail's cam_set_focus (slot 23's copy, 0x8014D514) shifts the
  coordinates left by eight, exactly as ours does, so the focus's rule is not it either; what is left is the
  picture's own height (the room's rows are spread further apart in ours than in the footage's, and the
  footage's row is 0.981 of ours), which is the field's projection and not the actor's place. Not
  established: the field picture's height in the retail's own terms.

  The retail's place rule is read, for the rest (22 December 2026, this turn). The retail's field actor
  builder (0x8005DF60, called from 0x8005E240 with the record) computes the actor's place as the marker's
  place plus the record's own place offsets, in 24.8 fixed point: the marker's x, y and z come from the
  room's marker table (resource 203, eight bytes a record: x, y, z, the record byte and the gem flag byte,
  which is what our RoomMarker reads) and the offsets come from the record's entry in the running actor
  table (twenty bytes a record, its base a pointer the field keeps, its entry's byte +0x0A the record's own
  number). The table is built when the field is loaded and is not a section of the room, so our
  RecordShape (section 2, resource 202, twenty-four bytes a record) is the *shape* table and not the actor
  table; for field 13's record 68 both give the same place (the shape's first three bytes are zero), so the
  Musketeer stands at his marker either way, and the room's own marker table and the retail's builder agree
  on that. The retail's marker loader (0x8005DC2C) walks resource 203 eight bytes at a time and stops at the
  gem flag 0xFF, which confirms our marker table's layout byte for byte.

  **The offsets come from the record's own shape, and the shape table is shared** (22 December 2026, this
  turn, checked against the footage): the builder reads its three offsets with "lb" -- signed bytes -- and
  they are the *shape* table's first three bytes (our RecordShape reads them from bytes 0, 1 and 2, the
  same place). The shape table (resource 202) is the same 3,432 bytes in every room -- fields 7 and 13
  share it byte for byte -- so it is a common table, not the room's own, and field 13's record 68 has
  the offsets (0, 0, 0). The marker table's own low bytes are **not** the offsets: reading them that
  way would move the ruins' first Musketeer (record 60, the marker at (240, 0, 192)) to (224, 0, 192),
  and the footage has him where the marker says.

  The retail's marker entry is x at bytes 0-1, **z at bytes 2-3 and y at bytes 4-5** -- the marker
  loader (0x8005DC2C) passes the entry's bytes 2-3 as the base z and the bytes 4-5 as the base y
  (0x8005DDE0 and 0x8005DDE4). Our reader takes the bytes 2-3 as the y and the bytes 4-5 as the z.
  The swap is refuted by the footage: read the other way round, field 13's record 68 would stand at
  (240, 128, -32) -- a hundred and twenty-eight units *above* the floor -- and his sprite would draw
  at the screen's rows 358 to 365, three hundred and fifty rows below the picture's floor, where the
  footage shows nothing at all. So our reading (x at 0-1, y at 2-3, z at 4-5) stands, and the
  builder's registers are the actor's x, z and y in that order.


  The pillar's decorative band is drawn by the same tile in ours as in the footage's (22 December 2026,
  this turn, correcting the reading of 10 December 2026, which had it the other way round), and **which
  face draws it is now read from the room's own data**. The braid in the footage is on the screen's rows
  68 to 70 (the frame's 133 to 141) and our own braid is on the frame's 131 to 142: the same rows, with
  the strands' columns matching to one or two (the footage's on the row 137 at 341, 350, 375, 383, 407,
  415; ours at 340, 347, 368, 378, 401, 411, 413). The seventeen band faces (the colour table 0x7883,
  the tile at (64, 0) of the page at 448) stand on the screen's rows 88 to 234 -- the near pillars, whose
  band goes round them at the floor and thirty-two units above it (y -32 and y 0, z 24 to z 224) -- so
  they are **not** the braid's face. The braid is the far pillars' upper faces: the two faces at the z
  192 to 224 row (x 224 to 248 and x 328 to 352, the wall's own colour table 0x7882 and the tile at
  (136, 208)-(166, 238)), whose tops stand on the screen's rows 69 to 88, and the footage's braid is on
  their tops. The route suite holds the reading (ROUTE_WAKE_BAND).

  That tile is confirmed by the page's own picture (22 December 2026, this turn). The tile at
  (64, 0)-(94, 30) of the page the band draws is **a braid**, read through the band's own colour
  table (0x7883): its strands cross in diagonals. Read through the wall's table (0x7882) the *same*
  tile is the *same* braid, only dimmer -- the two pictures correlate at 0.9858 -- so the two tables
  do not change the shape, only the brightness, and an earlier reading that took the wall's table for
  a square spiral took the tile at (152, 0) of the same page instead. The two tables are two halves
  of one shading ramp: the wall's (0x7882, the row 482's columns 32 to 47) runs from (0, 3, 4) up to
  (8, 11, 13) and the band's (0x7883, the same row's columns 48 to 63) from (9, 12, 13) up to
  (12, 16, 17).

  The mesh's own bytes confirm the decode (22 December 2026, this turn): the texture block of a
  primitive is sixteen bytes -- the four uv pairs two bytes apart, with the colour table at +2, the
  texture page at +6 and the attribute at +10 -- and every colour table the room's primitives name
  is one the room has (the rows 482 and 483, the two the room's textured pages use). The cell table
  shows the six empty cells (8, 9, 10 and 12, 13, 14), whose offsets repeat the next cell's and
  whose sizes are zero, so the far geometry comes from cells 11 and 15; those two hold no band at
  all, and the band faces they would hold are the ones at rows 86 to 108 (the far pillar at
  x 192..224) and 89 to 109 (the one at x 480..512) -- the picture's rows, the screen's half as many
  lines as the frame has, so the footage's braid at the screen's rows 68 to 70 is the frame's
  133 to 141 and ours is the frame's 131 to 142: the same rows.

  And the room's own video memory says how the pages are put in place (22 December 2026, this turn).
  The room loads seven pages -- at 448 and 512 and 960 across, and at 320, 384, 448 and 576 down a
  row -- and each page's own width matches the slot it goes into (the first two are 128 and 64 wide,
  the rest 64), so the pages are put in video memory where they belong. The mesh draws two of the
  seven, the page at 448 (483 primitives) and the page at 512 (404); the other five are loaded and
  unused by this room, their tiles belonging to other rooms. The band's own place is
  read from the room's mesh: the sixteen primitives stand at y -32 and y 0, that is at the floor and
  thirty-two units above it, and run from z 24 to z 224, so the band goes round the pillars rather than
  standing on one face of it. The room's mesh is a grid of four by four cells of 128 units, and the band
  is on five pillars: the four near ones (x 64..128, 128..160, 256..288 and 384..448, z 32..96, y 0) and
  the far row (y -32, z 128..224). The far pillars (z over 256, the room's cells 11 and 15) draw
  another tile of the same page, at (0, 200)-(47, 215), and they draw no band at all: the band's colour
  table is on the cells 0 to 7 only, and the two far cells have none. The colour table decides the
  tile's look: the same four-bit texels read through the wall's table (0x7882) and through the band's
  own (0x7883) are the same braid, the wall's only dimmer (the two pictures correlate at 0.9858),
  which is how the PlayStation's colour table works -- the texel being an index into it, and two
  tables here holding two halves of one ramp. Every colour table the room's primitives name is one the room has
  (the rows 482 and 483, the two the room's textured pages use), which says the colour table is read
  where it is. The braid is drawn: with only the band's colour table drawn (--only-clut=7883) the group
  stands at the picture's rows 86 to 239 and its strands cross, and in the whole picture they cross
  where the footage has them (the frame's rows 133 to 141). Not established: which of the seventeen
  band faces the footage's stripe is, the footage's stripe being three rows deep against a face of
  thirty-two units.

  The camera's own history through the scene is in the route test's ROUTE_WAKE_CAM trace (--trace-camera): the
  scene's camera turns the yaw to 512 and focuses the Musketeer, the script's move at frames 8226 to 8310 takes the
  pitch 512 to 256, the yaw 512 to 0 and the distance 512 to 384, the angles ease back to (512, 512, 512) at frames
  8444 to 8468, and the yaw eases to 0 over the last 28 frames before the control returns.

  Brad's flashback is cut the way the footage cuts it (9 December 2026, this turn). The picture fades to black (the
  script's own fade: subtracted white, 16 frames), holds black, flashes white (the overlay set to 240 at once and
  added to the picture, which is the full white frame the footage shows, 242.8, 241.6 and 239.5) and fades out of
  it again (the overlay to 0, a step of 40) into the next shot. The white stands 24 frames at the first cut and 12 at
  the second, and the footage's stands 24 and 14 (1837.233 s and 1848.833 s). The black hold is 20 frames in ours and
  106 in the footage (1.77 s); the harness dismisses the dialogue 60 frames after its window opens, so the two holds
  are not the same moment, and what makes the retail's hold longer is not established. The three shots are our fields
  55, 62 and 56, in that order (the whole-frame SSIM against the footage's frames at 1842, 1850 and 1857.5 s: 0.5226,
  0.3852 and 0.5002). Our picture of
  the second shot stands where the footage's stands (one column to the left, no row off) and carries its colour
  (74.8, 49.6 and 2.8 against 72.9, 45.6 and 3.4); what is left of the difference is in the room's lower half, which
  is flatter and brighter in ours. The footage's shot is a still picture (its frames a second apart agree at 0.96 to
  1.00 while it stands), so the camera is at rest in both and the difference is in the room's drawing.

  The four Brad rooms match the footage's four moments in order (field 55 against 1842 s at 0.5226, field 62 against
  1850 s at 0.3852, field 56 against 1857.5 s at 0.5002 and field 58 against 1781 s at 0.6889, the whole-frame SSIM).
  The camera at a field load looks at the entry point and not at the leader, and field 62 is the room that shows it
  (10 December 2026, this turn). The room is entered 32 units above its floor - the script's own entry (672,-320,400) -
  and the footage's shot of the room agrees with our room rendered with the focus at that entry point: measured over
  the room's own bands (the picture's bottom and its right wall, free of the figures and of the message window) the
  harness's render at the entry point agrees with the footage at 0.93 with no shift, where our capture, focused on the
  leader, sat sixty lines higher at 0.74. The rule is the retail's own: the field's entry gives the leader his place
  and the camera looks at that place, and the leader is settled on the ground under it afterwards (the floor under the
  entry is at -288), so the camera stands 32 units above the floor the leader stands on. The leader himself is not in
  the picture: the script hides him (0x18 with actor 0) and shows five actors in his place, two of which walk (the step
  lists at +0x02C7F and +0x02C98). With the camera looking at the entry point the checkpoint rises from 0.4429 to
  0.6619, and with the video's low pass over both pictures to 0.8157 (the footage's own ceiling for that moment is
  0.9481): what is left is the video's blur over the disc's four-bit dither, as on the name entries and the menus, and
  the scene's figures' own places and poses. The five rooms of the flashback are of the room kind 3, one of the six
  kinds the field rooms' headers hold and one the executable's reading of is not established: the census of the 1,179
  rooms gives 0 in 1,014 of them, 1 in 3, 3 in 36, 9 in 22, 14 in 49, 15 in 54 and 2048 in 1. The shot before it
  (field 55, 1842 s) is the camera at rest: our capture of that room with the camera at rest agrees with the footage
  at 0.889, where the capture 120 frames into the room, with the camera still easing, reaches 0.560.

  Brad's riverbank chase is the first of his rooms, and the checkpoint that named it pointed at the wrong
  moment of the footage: 1834 s is the black cut that ends the scene (1835.27 s the white flash), so the row compared
  its picture with a black frame and held 0.4652 (10 December 2026, this turn). The capture the census holds for the
  room, the one 120 frames into it, is the title card "Five years ago" on the black screen - the scene's opening and
  not its chase - so the chase is read from the picture 600 frames into the first visit of field 58 instead. The scene
  runs from 1771 s (the card, up for about two seconds) through Brad alone in the canyon (1774-1787 s) to the pursuers'
  first line at 1789 s, and the room with Brad in it is that picture: 0.6889 against the
  footage's 1781 s (0.8195 with the video's low pass over both pictures, the footage's own ceiling 0.9383, the match at
  1781.02 s). The room is the footage's room: over its own bands (the picture's top, its middle and the ground, free of
  the figures) it agrees with the footage at 0.977, 0.956 and 0.946 in the rank correlation, the whole picture at
  0.9605 with a shift of one pixel to the left, so what is left of the SSIM is the video's low pass and the figures'
  own poses. The prologue's dialogue is the footage's and in its order - the check prints every message as it opens
  (PROLOGUE_MESSAGE): the card, "That's strange. I thought we chased him in here.", "In this weather, even he'd be
  exhausted. He can't be very far." with "We've gotta look some more!", "Call in a bunch of Barghests! They'll chase
  him out.", then "Escapee: Are they gone?", "Tsk, this reminds me of that other time." and "But there wasn't any
  miserable rain then.", the sepia flashback (fields 55, 62 and 56), "This is no time to get stingy with the
  ammunition.", the posse's talk, the name entry and the player's control in field 58. The pauses between the lines are
  the player's and not the game's, so the scene's length is not to be read off the footage: from the card to the first
  line the footage has 18 s and we have 19.2 s.

The longplay's 45th to 65th minute (the stretch between Brad's chapter and Lilka's puzzle) was not among the local
clips, so Lilka's name entry had no footage to be measured against and its checkpoint pointed at the nearest moment the
clips did hold (the puzzle at 4187.5 s), which says nothing about the screen. The clip `longplay_45_65_lilka` now
holds that stretch (downloaded from the same video, the 45th to the 65th minute), and scanning it for our own picture
put the name entry at 849.4 s of it, which is 3549.4 s of the longplay; the checkpoint reads that moment now and
scores 0.5090 against the footage's own ceiling of 0.9979 (0.7173 with the video's low pass over both pictures). The
village's arrival is in the same stretch and is measured there too.

## Event scripts

The field and story scripts in the installed `disc1/STG/STGEVT.BIN` (120 slots) are compiled into wol-engine flow
programs (`Wol.Engine.Flow`), which the engine's `FlowRuntime` runs. There is no runtime opcode interpreter: an
instruction the compiler does not understand is an `EventCompileException` naming the slot, the offset and the opcode.
The compiler lives in `runtime/events/` because the flow types ship in the Godot-side `WolEngine.dll`.

- `EventSlot.cs` reads one slot: header, pointers P0–P6, entries, init script, u16 address mapping and valid length.
- `EventCompiler.cs` owns the walk, labels and fix-ups, operand reading, the emission API (`Effect`, `Branch`, `Goto`,
  `End`, `NotImplemented`) and the single registration point, which collects every `[EventOpcode]` and
  `[EventNative]` method and rejects duplicates. Subroutine calls are inlined per call site (see `CallContext`).
- One file per family: `EventCompiler.Control.cs` (0x00, 0x01, 0x09–0x0C), `.Variables.cs` (0x08, which leaves
  the store's answer in the result register), `.Cells.cs` (writes to banks 0x22, 0x26, 0x28 and 0x2A, which are
  commands), `.Arguments.cs` (0x0F–0x11), `.Expressions.cs` (the expression grammar, with the evidence for each
  operator), `.Messages.cs` (0x03, 0x04, 0x06), `.Timing.cs`, `.Actors.cs`, `.Sound.cs`, `.SoundData.cs`,
  `.Screen.cs` and `.Scene.cs`, and `.Natives.cs` (0x12, 0x13: native routines bound by fingerprint, otherwise
  unresolved). Every opcode the retail scripts use has a handler.
- `EventSlot.Natives.cs` identifies a native routine from the installed slot's own bytes: every slot links its own
  copy of the same routines at its own addresses, so `NativeFingerprint(address)` hashes the routine's reached code
  with the slot's link addresses normalised away. The same code gives the same 64-bit fingerprint in every slot; only
  these hashes are committed.
- `natives/EventCompiler.<Group>.cs`: one file per group of native behaviours (`Actors`, `Camera`, `Display`, `Effects`,
  `Game`, `Tasks`, …), and `Slots00-29.cs` to `Slots90-119.cs` for the slot-specific routines (named `slotN.*`) in slot
  order. A behaviour is one method; the copies of a routine that each slot links are fingerprints of that one binding.
- Tasks: each slot has 32 task records (`FieldOverlay.Tasks`); a running id selects a per-frame handler through the
  slot's handler table (`EventSlot.Tasks.cs`). `FieldOverlay.RunTasks`, which the field scene calls once per frame, runs
  each record's handler, identified by the fingerprint of its code and bound with `[FieldTaskHandler]` on a
  `FieldOverlay` method next to its launcher and the state they share: `FieldOverlay.ActorTasks.cs`, `.CameraTasks.cs`,
  `.DisplayTasks.cs`, `.Effects.cs`, `.Launchers.cs` (the shared launchers and their per-task-id words) and
  `.Slots00-29.cs` to `.Slots90-119.cs` (slot-specific state, in slot order). After the tasks, every active object of
  the actor table whose record's +0x08 has bit 0x40 runs the handler its low four bits select, with its table index
  (`FieldOverlay.RunObjects`; slot 23's gates are handler 5). A running handler with no behaviour is a fault. `--task-handlers=FILE` on the gate writes every slot's handler table with fingerprints. The rest of each
  16-byte record is `FieldOverlay.RecordWords`, the only model of a record's halfwords. Words a launcher passes to its
  handler outside the record are typed `FieldOverlay` members next to them (per task id where one launcher fingerprint
  serves several pairs: `TaskValue`, `TaskLatch`, …). Slot globals are named by retail address in the doc comments, and
  each address has one member: where two routines store the same word, they share it.
- Task draws (`FieldOverlay.Draws.cs`, which declares every kind): a handler that draws adds a typed `TaskDraw` (field
  dots, lines and quads, rings, glows, sprite chains, objects, effect meshes, screen quads and primitives) to
  `FieldOverlay.Draws`, which `RunTasks` clears before the first record runs. The file documents the projection contract
  once: field points are whole field units that the scene projects with the field camera; effect meshes carry their own
  transform; overlays are screen pixels. The field scene's frame: run the event programs, set `FieldWorld.HandlerPhase`,
  `RunTasks`, then draw the field and that frame's `Draws`. Colour-table (VRAM) edits are one stage command,
  `IFieldStage.EditClut` with a `ClutEdit` (`IFieldStage.Vram.cs`).
- `FieldWorld.cs` and its partial files hold the typed state the programs use, each piece with one owner: the party
  (`FieldWorld.Party.cs`: member lists, leaders, rosters, character records, names; bank 0x22, bank 0x28, party
  natives), the actors (`FieldWorld.Actors.cs`: the actor table and the leader, resolved from the one actor reference
  `EventActor`), the loaded sound data (`FieldWorld.SoundData.cs`: opcode 0x22 and the music natives), the items and
  tools, the camera, the overlay tasks, the game and field state words (`FieldWorld.State.cs`), the render block
  (`FieldWorld.Render.cs`) and slot routines that change world state (`FieldWorld.Slots.cs`). `EventCommand.cs` is the
  presentation payload and the `IFieldStage` boundary.
- `pending/EventCompiler.PendingXX.cs`, when present: one decode-only handler per opcode whose behaviour is not
  implemented yet. It reads the instruction's exact operands and compiles to a fault, and the gate counts it.

To implement a family, add `runtime/events/EventCompiler.<Family>.cs` with one `[EventOpcode(code, name)]` method per
opcode (a parameterless `partial class EventCompiler` method that reads its operands with `U8`/`U16`/`S16`/`U32`/
`Target`/`Text`/`Expression` and emits flow), delete the `pending/` files of those opcodes (a leftover is rejected as
a duplicate), add the stage members the family needs to `IFieldStage` and its state to `FieldWorld` in partial files of
its own, and add synthetic checks to `tests/EventContracts.cs`. A native behaviour is a method taking an
`EventNativeCall`, marked `[EventNative(name, fingerprint, …)]` with every fingerprint whose code it implements, in
`runtime/events/natives/EventCompiler.<Group>.cs`; a fingerprint bound twice is rejected. Its doc comment says how
the behaviour was established (footage, script context, or the routine's code as the user's allowed last resort).

```sh
# Synthetic bytecode for every control-flow and expression rule, run on the engine's flow runtime; then every entry of
# every installed slot compiles, with counts of the opcodes not implemented yet, the native call-site coverage and the
# most called unresolved fingerprints. --native-sites=FILE also writes every native call site with its fingerprint.
godot-dotnet --headless --path . res://tests/event_contracts.tscn -- --install-root=/path/to/installation
```

## Sound

Music and sound effects are played by Wild Arms 2's own sound driver, taken from the installed WILDARM2.EXE and run
live in the shared engine's PlayStation audio sandbox (`NativePs1AudioSandbox`), as Vagrant runs its driver. Only the
driver's code executes; the sandbox answers its runtime-library calls and its SPU register writes drive the sandbox's
DSP. The data are the disc's own blocks, decoded from the installed files (`gameplay/sound/`).

- Sound images (`SoundImage`): SYS/TIT.BIN (the title), SYS/SYSSND.BIN (resident sounds), the images of
  BTL/BATLSND.BIN, and the sound entries of STG/STGMAP.BIN. STGMAP.BIN's entries are numbered by a table in
  WILDARM2.EXE (`gameplay/field/StageMap.cs`, the same field table that numbers the rooms). An image is a table of block addresses, then banks (`SShd` header and
  PS-ADPCM samples, `SoundBank`) and sequences (`SSsq`, `SoundSequence`), plain or LZSS-compressed in sets of up to
  four. Sound-effect banks carry effect scripts (`SoundEffect`).
- `runtime/sound/SoundDriver.cs` hosts the driver: its entry points (start, bank load, sequence open/start/stop/volume,
  effect play/stop, tick), the host routines the sandbox answers, and the tick, once per NTSC vertical blank
  (59.817 Hz) as the game's VSync callback ticks it. The driver counts tempo in 60 Hz ticks, so pieces play 0.3%
  slower than their tempo marks, as in footage. Its 44.1 kHz stereo goes to an `AudioStreamGenerator`; with the
  Dummy audio driver it keeps time with the game instead. The driver sends bank samples to SPU memory itself, by DMA
  channel 4, which the sandbox runs; the host delivers each finished transfer's interrupt to the driver's handler
  after the call that started it (see the class remarks).
- `runtime/sound/FieldSound.cs` is the game's sound layer for the field host: the resident sounds (SYSSND.BIN), 0x22's
  loads (G+0x0A effects, G+0x08 music, with the game's RAM and SPU layout), 0x1C (an effect table entry; option 0x04
  the field effects P5, option 0x10 the slot's P4 effect table on the same field effects bank, none the resident ones,
  0x02 stop) and 0x1D (0x001000 and 0x010000 half and full volume, 0x020000
  stop, otherwise play track (low byte), from the field's music entry with 0x040000 or the resident set without). It
  is the field's `IFieldSound`: 0x22's wait ends once its loads complete, 0x0E -18 asks the driver's sequence state
  (0x800EAB84, bit 0) of the second music, and a 0x0D room entry, as the game's main loop does (0x8002AD88), loads
  the entries G+0x08 and G+0x0A name where they changed and replays the current music (the last 0x1D that played a
  track) unless it still plays. Ashley's prologue so starts the truck theme in its first room and the ruins theme at
  field 7.
- The title plays TIT.BIN's theme once on the title screen, on the same driver (OPENING.EXE links an identical copy),
  and the start menu plays the resident SYSSND.BIN menu effects (0 move, 1 confirm, 2 cancel, 3 error; WILDARM2.EXE 0x8008B890–0x8008BE80).
- IXA XA streams (16 files × 8 channels of 37.8 kHz stereo) play via 0x1D's 0x080000 and 0x1C's 0x080000 and are verified by `SOUND_XA_OK`.

```sh
# Every sound image decodes (banks, programs, regions with each sample's ADPCM blocks, effect scripts, sequences) and
# fits where the game places it; the retail driver plays the ruins theme, which loops as in footage; the field seam
# loads, plays, moves and stops. --render-dir=DIR saves 30 s WAVs of the ruins and title themes.
godot-dotnet --headless --audio-driver Dummy --path . res://tests/sound_contracts.tscn -- --install-root=/path/to/installation
```

## Field host

`scenes/field/FieldHost.cs` runs a slot's compiled programs on the engine's `FlowRuntime` and is the one
`IFieldStage`. `Load(slot, world, art)` takes a slot and an initialised `FieldWorld` (for example after
`FieldWorld.BeginPrologue`), runs the init script (P3) to its end and then starts entry 0, the field's own program.
`Talk(record)` and `Touch(record)` start a P2 record's program (`EventSlot.Records`, `EventRecord.Trigger`). An event
a native or task handler requests (the executable's event service, `FieldWorld.RequestEvent`: an entry, a flag and an
actor, queued up to four) starts once the field's running event (entry 0 or an earlier request) has ended. Each 60 Hz
frame the message window advances; every second frame is a game frame and script tick (step lists, condition waits,
`AdvanceTick`, `HandlerPhase`, `RunTasks`, fade and tint, actors). The room, actor sprites, camera rig and sound plug in
through `IFieldRoom`, `IFieldActors`, `IFieldCamera` and `IFieldSound`; actor sprites go under `ActorLayer`, 3D room and
camera nodes under `Stage`. `MessageWindow` presents 0x06 and 0x04 with the footage's timings; windows and the gothic
font are drawn by `scenes/WindowArt.cs`, which the start menu shares.

The system screen 10 (the opcode 0x16) is the communicator’s call: the script that asks for it presents the screen,
and the host then starts the communicator’s own program, which runs the call and ends it (the opcode 0x28). The screen
comes from a script the runtime is running, so the call program is not drained again: the running drain takes it up, as
draining again would re-enter the runtime, which the engine refuses.

Opcode 0x0D with a field loads its room, empties the actor table but for the leader, places the leader and points the
camera at the entry point, sets var[12] to the field number and runs the slot's init script again; with another slot,
that slot's programs take over once the running step ends (slot 70 hands over to slot 23 at field 7). The script waits
at the 0x0D until the field has loaded. On a shown screen the change is the field transition
(`scenes/field/FieldHost.Transition.cs`), measured on the footage's 29 room changes in the Withered Ruins: the screen
darkens by subtraction in 8 game frames, the field loads, it stays black 21 frames in all and brightens in 8; the music
plays on. Cut scenes that black the screen themselves (opcode 0x15) change field at once.

The scripts wait on the overlay’s bits: the caption routine (slot 7 +0x00BF2) waits for the camera to settle (its
argument 1), for the overlay’s bit 0 to clear (2), for its bit 1 (3) or for var[0] to be 0 (any other argument). The
bits belong to the tasks: the launcher of a task sets the bit that the task’s ending clears (the level task’s bit 1,
the camera’s ease its bit 0), and the ending clears it. Our engine keeps the bit each task record’s launcher set
(FieldOverlay.TaskBits) and clears it when the record is freed (FieldOverlay.EndTask), which is what lets the
arrival scene go on: its caption waits for the level task’s bit 1. The retail’s own level task (slot 7 +0x12618)
ramps the level and clears the bit when the level has arrived; our engine’s stand-in for it ends the task at once,
so the ramp itself is still missing.

`scenes/field/FieldScene.cs` is the field as the game runs it: the host with `FieldRoomView` (`IFieldRoom`),
`FieldCameraRig` (`IFieldCamera`, which also projects the sprites and the message anchors), `FieldActors`
(`IFieldActors`), `FieldSound` (`IFieldSound`, on the scene's own `SoundDriver`, booted as WILDARM2.EXE boots it) and the game screens
opcode 0x16 opens over it. After CHARACTER SELECT the title sequence hands over to
it: `FieldWorld.BeginPrologue(start)`, the retail default names (`gameplay/field/DefaultNames.cs`, SYS/UTIL.OVR's name
table: eight characters, text code 05 n, and thirteen people, text code 0A n), and `FieldHost.Load` of the prologue's
slot.

- `FieldActors` keeps one `ActorSprite` per actor at its projected foot point, scaled as a field unit at its depth,
  and owns the motion clocks (one step a game frame). A record's motion is its P2 word +0x04; a motion played with a
  facing is a group of five sequences (directions 0, 2, 4, 6, 8 seen from the camera), mirrored for 10, 12 and 14; the
  leader stands in its record's 16 facings. Opcode 0x0E -4 waits for a holding key or the first wrap.
- The name entry (opcode 0x16 screen 0, var[2] = n × 16 + bank: bank 0 a character, 4 a person) is
  `gameplay/field/NameEntry.cs` (rules) and `scenes/field/NameEntryScreen.cs` (the three windows, the face from
  `SYS/SY0.BIN`'s system pictures, the letter grid and the ←, →, RESET and OK buttons, laid out from the footage: an
  entry without a face (a person) shows the name further left and higher, as the footage has it (the hostage's entry at
  1060.5 s and Marina's in the main game's opening at 5569 s). The screen is drawn one to one on the 320 by 240
  screen (the footage's skin dither runs at its seventeen pixels and the grid's letters stand at the columns 37, 127
  and 217, sixteen apart), and the prompt is written in the title's gothic font, whose space moves on one pixel less
  than its letters (with that rule the footage's prompt stands at the columns 8, 51, 76, 112, 137, 206 and 216).
  OK stores the name in `FieldWorld.CharacterNames` or
  `FieldWorld.Names`.

```sh
# The game's field on slot 70: the truck drive, the briefing's windows, Musketeer B's name entry (default kept), the
# reprimand and the camp, timed against the footage (the camp from its fade-in: the disc load before it is not
# needed), the hand-over to slot 23 at field 7 and the ruins' entrance (the fade-in and the name card, timed from the
# fade), until entry 0 has ended and the field waits for the player's control (FIELD_STOP). --capture=DIR (on a
# rendering display) saves the first window with the truck, its actors and the camera, the name entry, and the ruins
# at longplay 278 s, then checks the name card from pixels at 279.5 s: the screen with and without the task draws, the
# card's white text where the footage shows it (FIELD_RUINS_CARD_PIXELS). Headless, FIELD_DRAWS lists every task draw
# kind the opening makes; each must have a renderer.
godot-dotnet --headless --path . res://tests/field_contracts.tscn -- --install-root=/path/to/installation
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/field_contracts.tscn -- --install-root=/path/to/installation --capture=/tmp/wa2-field
```

The prologue check plays each protagonist's prologue from New Game to the player's control and saves the room it is
in, 120 frames into it and again when the camera has come to rest with a message up (the census reads those). Its
reading aids are `--capture-frames=a,b,c`, which saves a picture at those frames into every room as well (the footage's
moment of a scene is measured against our pictures taken at each of them), and the prints PROLOGUE_CAMERA (the camera as
it stands at the capture), PROLOGUE_ACTOR (every actor of the room and its place), PROLOGUE_SPRITE (where each actor
is drawn), which is where the figures of a capture come from, and PROLOGUE_MESSAGE (every message as it opens, its
pages and its lines), which is where the prologue's dialogue comes from and how it is read against the footage's. A
room the prologue enters twice has a capture of each visit: the first visit's pictures keep the plain name and the
later ones take `_v2`, `_v3` after it.

```sh
# Each protagonist's prologue from New Game to the control, with the rooms' pictures and the actors' places.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/prologue_contracts.tscn -- --install-root=/path/to/installation --capture=/tmp/wa2-prologue --capture-frames=40,60,80,100
```

## Battles on the field

A battle stops the field (`FieldHost.Battle`, `scenes/field/FieldHost.Battle.cs`): the field no longer steps, and
`FIELD_BATTLE` names the slot and offset (scripted), the field, the battle stage, the formation with its level and its
enemies by name. The field scene then opens the battle screen over the stopped field (`scenes/battle/BattleScreen.cs`),
which plays the fight with the party's commands and the enemy's turn, and gives the battle its end (the victory's
spoils, the defeat's `Continue` and its Gimel Coins). The field checks report the battle's start as `BATTLE_STOP`.

- Opcode 0x1E (u8 stage, s16 formation, u8 mode) is a scripted battle: `BattleRequest`, with the stage the battle
  setup's +0x08 and the mode its +0x0A (`0x800748D8`; read at `0x800CC924` to reverse the battle band wipe direction when non-zero).
- `gameplay/battle/EnemyFormation.cs`: WILDARM2.EXE's 705 formations of 6 bytes at 0x80024B8C (a 10-bit level, two
  9-bit battle unit ids with 3-bit counts, an arrangement byte). `gameplay/battle/EnemyNames.cs`: the enemies' names,
  SYS/MENU.OVR's Monster Card list (unit 12 + i).
- Random encounters (`gameplay/field/EncounterTable.cs`, `gameplay/field/Encounters.cs`): a room's section 16 holds
  six groups of eleven formations with a weight each, the battle stage (−1: no encounters) and the chance. The leader's
  steps raise a distance (10 a walking game frame, 15 dashing); past a threshold (300 in a new game, then 450; 900 after
  a battle) rand() % 100 is tried against the chance (8% in the Withered Ruins), which grows by 15% with every miss. A
  hit chooses a group by weight and a formation, and shows the "!": red (forced, the battle two game frames later) or
  white (cancellable; 30 frames; Circle cancels with sound 0x2A, `0x80075758`). The leader stands while it shows. The rules were
  read from the executable's encounter routines (the user's allowed last resort) and are written independently.

## Battle data

- `gameplay/battle/BattleArchive.cs`: BTL/BATL.BIN through WILDARM2.EXE's index of 1,319 sector numbers at file
  0x164E0; every entry is a container of (offset, size) parts.
- `gameplay/battle/BattleStage.cs`: the 143 battle stages (entries 3 + 2s and 4 + 2s): texture uploads (a video memory
  rectangle and an LZSS page each), colour tables (parts 37–42) and the mesh (part 32: objects of (x, y, z) vertices
  and six runs of primitives, four of which occur), decoded into the field's own vertices and primitives so
  `FieldRoomView.Show` draws a stage as it draws a room. Stage 60 is the Withered Ruins' arena.

```
godot-dotnet --headless --path . res://tests/battle_contracts.tscn -- --install-root=/path/to/installation
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --audio-driver Dummy --path . res://tests/field_room_contracts.tscn -- --install-root=/path/to/installation --stage=60 --pitch=128 --yaw=1536 --distance=2000 --capture=/tmp/wa2-stage60.png
```

- `gameplay/battle/BattleUnit.cs`: a battle unit (entries 313 + 2u and 314 + 2u): its texture and colour table
  uploads and its model, lit pieces in the stage mesh's layout (kinds 0 and 1 lit triangles with normals, 2 and 3 the
  prelit ones). Every unit loads to the same video memory, so `InSlot` moves a unit and its primitives to a slot of its
  own. `gameplay/battle/BattleMotion.cs`: a motion's setup (node pieces, parents, and transforms of rotation, scale and
  translation) and its keys (offsets from the setup; all 2,922 motions read to their end); `Pose` places a unit's pieces
  at any key (advanced 1 key per 30 Hz battle frame in mode 1, `WILDARM2.EXE 0x800BB234`).

- `scenes/battle/BattleScreen.cs`: when a battle stops the field, the field scene opens the battle screen: the
  battle's stage with the party and the formation's enemies standing where the footage's first battle has them, each
  looping its first motion one key a 30 Hz battle frame (`0x800BB234`), and the party member's command window
  (`BattleWindow`: the marble window, the command icons from SY0, the name, HP and FP). The window's cross holds two
  sets of five icons, both of them from SYS/SY0.BIN picture 1's row 0, where the icon k at the cell 64 + 16k has its
  own colour table 82 + k and its larger 20 by 20 drawing at the row 120, the cell 20k: the first five are the Fight
  cross (the flame in the middle, the runner right, the horn left, the vest above, the arrows below) and the second
  five are the command cross the footage shows while the commands are chosen (the crossed swords in the middle, the
  pouch left, the starburst above, the star below, the shield right). The footage's longplay 536.0 s and 4604.1 s
  show that second cross standing where the Fight cross stood a moment before, and no list of names and no help
  line with it. The window's own parts are measured on the footage of the Kalivos battle (1423-1460 s): the name stands
  in a thin frame from column 58 to 125 while the command cross is up, the HP label's box is on columns 172-189 and
  lines 177-185, the FP value ends at column 264 and the force cells under the bar are seven pixels wide with a
  two-pixel line between them. The bottom of the screen holds several windows side by side, and the lists stand over
  the command window: the target list over its right part (132-297) while the command cross is up, the item list over
  its left part (12-149) with the member's status on the right (150-314), and the power list (0-153) with the target
  list (154-319) beside it. The battle shows no help line above them. The 3D
  picture is drawn on the original 320 by 224 screen (the screen the retail's draw-area rectangles and the
  projection's centre are in) and stretched to the window's lines, as the field's picture is: the footage's battle
  arena stands 8% taller about the middle line than a 240-line draw of the same camera, and with the picture drawn
  that way the residual warp is 1.02 instead of 1.08. The picture fills the window at any aspect ratio; the windows
  keep the original 320 by 240 layout in a centred 4:3 area.
- `gameplay/battle/BattleState.cs`: the rules of the fight: the commands the executable's command list holds (Attack,
  Items, Original Powers, Custom Command and Defend, with Auto, Equip and Form beside them), the damage and the healing
  formulas (every formula the data builds is read; none is left unbuilt), the elements (halved, nullified, absorbed and
  weak), the statuses and the buffs, the spells' and the ARMs' costs, the experience and the level up, and the
  victory's and the defeat's outcome. `scenes/battle/BattleOverlay.cs` draws the commands, the targets and the
  numbers; `scenes/battle/BattleEffects.cs` the effects the battle's data names.

  The battle's checkpoint that is ours and not the video's is the hit (0.4066, the ceiling 0.9665): the footage's
  first battle has one Kobold where our encounter's numbers draw two, the footage's damage number over the enemy is
  39 and 38 where ours is 40, and our camera stands on the enemy while the footage's keeps the arena's angle. Both
  the formation and the damage's variance are draws of the retail's random generator, which this game does not
  reproduce (see `FieldWorld.NextRandom`), so the picture cannot be the footage's until the generator is. The
  generator itself is read out of the executable (the seed is a word of the globals at $gp + 332, each draw adds one
  to it and takes the high half of the product with 0x88888889); what is not established is the draw's order in a
  whole play, which the longplay's own route cannot show.

## The main game

The three prologues end in slot 94, and the story after them begins in slot 3: the player (Baker by the
default name) wakes in his room (field 207), is told by Baker's wife that a friend is waiting at the front, and goes
down to the common room (fields 206 and 204). The field's own scripts carry the story on; the
player's part is walking and talking.

The scripts decide who is in a room. The door from the landing to the common room (slot 3's entry 35) hides the boy
(record 63) as the player walks in, so he is not there to be talked to; what the player walks into is the touch record
23, whose script shows him again and plays the scene: the town of Meria (field 186), the three orphans who thank the
player for the rescue, their favour, and the kitten on the roof.

The scene's own text says what the town is for. The orphans thank the player for the rescue at the Withered Ruins
and ask a favour (`Frightened by our chasing it, the kitten refuses to descend`), give the player a Medium (`Before
she died, Mom gave this to me as a good luck charm`), and the old lady sends the player to the conferment ceremony
at Sword Cathedral (`located at the foot of a mountain far to the northwest`). The favour is what the town asks for
next: the kitten (record 115) stands on the roof at (1312, -176, 992). The roof is the upper level of the town's own
field (186): the leader climbs onto it at the examined spot 113 of field 206 (the ladder), and the kitten runs west
when the leader steps on the touch area 116 at the east end of the roof; chasing it west along the north walkway of
the roof (the drop to the square is on the south side of it) ends at the touch area 117, where the kitten refuses to
come down. The player photographs it from the upper west slab: the touch area 118 (752, -80, 944) reads the camera'
s yaw into a variable and takes the shot only if the camera looks between 1024 and 3072 (the northern half of the
turn, where the kitten is), which sets flag 128. The roof man (record 85, at (592, -192, 944), with the hole he is
fixing) then offers his secret weapon ("I have a secret weapon. Hee hee!", flag 116), the player climbs onto the roof
again and chases the kitten a second time, and the touch area 117 catches it with the weapon (flag 119). The roof
man shows off ("Yeah! I gotcha!"), and the hole in the roof (the touch area 119, at (592, -96, 976), into which
the leader falls) leads to the orphans' room (field 203), where the kitten is handed over (flag 111) and the orphans
give the player a Medium.

The scene after the favour: the town's own script goes on with the letter that frees the player from quarters
("It says I'm not confined to quarters anymore. And... I've been assigned to the special squad that was just being
formed."), the camera shifts down while the picture's level ramps (slot 3's task 14, the level ramp: the level moves
by 0x1FE00 / frames a frame, and the script waits on var[0], which the task clears once its count is spent), and then
the roof man shows off ("Yippee! I did it!", "I'm celebrating! This is a happy occasion!") before the send-off for
the third member ("I think it's time to leave for the conferment ceremony. It's at Sword Cathedral, located at the foot
of a mountain far to the northwest") and the walk to the ceremony.

The conferment ceremony: the town's script sends the player to the Sword Cathedral, which stands on the world map
at (13520, 12224) as the map's record 24 (its entry leads into slot 97's field 141, and with flag 133 set into
slot 118's field 124, the cathedral after the terrorists have been there). The map's place entries are the same for
every place: the leader walks in when the search finds the record (flag 965) and the entry takes the player there.
The ceremony itself is in slot 97: the squad is knighted, the Commander speaks, and the Sword Magess's blade
Argetlahm cannot be drawn (~Since this ceremony first started, 100 or so years ago, no one has ever drawn the
sword.~). The scene ends in the cathedral's own slot (26), in its inner hall (field 133), where a conversation
follows (~In the end, no one was able to get the Argetlahm, the sword, out.~), and the walk out goes through the
hall's door (the touch area 19 at (400, 112)) to the plaza (field 132), then over the plaza's record 3 at
(112, 48) to the lane (field 124), and out at the lane's record 1 at (144, 48) to the world map again. Slot 97's
effect records are set by its own fx_setup (0x8014ADF4), which fills the five records with the vertex, index and
attribute tables of the ceremony's light effects.

The Crest Sorceress of Meria: the Sir Valeria visit (Colette, "You were the only one who survived the attack.", and
the leader's "OK. I will.") sets flag 132 (slot 3 +0x0B4DA), and the common room's touch record 23 then plays the
Crest Sorceress instead of the town: the test at slot 3 +0x0247A (`if (!flag[133] & flag[132])`) puts the leader in
the town's own field 209 (the same room and the same records as the town of Meria, field 186), where the leader finds
the Crest Sorceress in distress: she cries for help ("H-Help!") and the leader tells her to settle down ("Hey, you!
Settle down!") before asking her what she is ("So you're a user of magic, a Crest Sorceress?"). She explains that
she goofed with a Teleport Gem and wound up in the wrong spot, ran out of gems and money to boot, and walked and
walked to reach the town. The scene moves back to the common room (slot 3 +0x0B6C3), where Baker's wife gives her
bread, and she asks for jelly rolls: one, then five, because "Actually, casting spells takes a lot of energy. So, I
get hungry a LITTLE more quickly than other people." She introduces herself, the script drawing the name of the
party's second slot (Lilka, as the retail's name table has it) and then her own ("My name is Lilka. Lilka Eleniak.
Pleased to make your acquaintance!"), and asks to be taken to the Valeria household to thank them for the jelly
rolls ("What a coincidence, huh? Hey, I know! Let me take you there to thank you for the jelly rolls!", "Well, um,
actually... I know roughly where it is! So we can look together! OK? OK?"). The scene ends with flag 133 set (slot
3 +0x0BEEA) and flag 527 set (slot 3 +0x0BEFA), and the leader is back in the common room.

The walk out of the town: the touch record 23 now leads to the town of Meria (field 186) again, and the town's own
exit (the touch record 1 at (1008, 432)) goes to the world map. The map's place for the town (record 7 at (14816,
11680)) tests flag 133 (slot 0 +0x031BC): while it is clear the place leads to the town of Meria (field 186), and
once it is set the place leads to the next chapter, slot 4's field 210 (the leader placed at (1008, -32, 464));
flag 351 only decides whether the place sets the music pair again on the way (slot 0 +0x031C3).

A chapter begins in the town of Meria, which is the hub: its own field program (slot 4's first entry) is a
dispatcher. It plays the scene a flag asks for — flag 1102 the Ashley and Marina scene (the gosub at slot 4
+0x02273, which hides the town's actors, sets up the scene's actors and ends by asking for the title screen:
opcode 0x27 with var[1] = 9997), flag 1836 the scene where Tony arrives and the squad agrees to go to Valeria
Chateau (the gosub at +0x02343, which hands over to slot 63's field 564) — and it holds the “Well, which one?”
menu, whose seven options (“Tim restart”, “Marina's room”, “Departure”, “Marina's refusal”, “Tim the hunted”,
“Love x 2: Ashley”, “Next”) and four more (“Marina and Marivel”, “The Empathite reacts”, “Epilogue?”,
“After the battle of Alfile”) play the game's scenes. The flag is set by the chapter's own script: slot 114, the
cutscene slot the world's map places lead to through the story slots, sets flag 1102 (slot 114 +0x01554) and hands
over to the town at (1008, 1, 1424); the town plays the scene and clears the flag (slot 4 +0x02267). No script
and no code in the executable sets flag 1009, the flag the field programs test to place the leader at a
chapter's start, so that branch of the retail's field programs never runs: the chapter is begun by the
chapter's own script, and our engine needs nothing of its own for it.

The squad's mission is the town's own scene for flag 1836: the field program plays it (the gosub at slot 4
+0x02343, slot 4's entry 153), Tony arrives and the squad agrees to go to Valeria Chateau (Ashley: “I want you to
come to Valeria Chateau with us.”, Tim: “Alright. Let's do it.”). The scene sets flag 406 (slot 4 +0x0DB72) and
hands over to slot 63's field 564 (slot 4 +0x0DB95), whose own field program plays Irving and Tim (“Valeria Chateau,
full speed ahead! To the village of the Baskars, protectors of the Guardians!”) and hands over to field 553, where
Tony and Scott are the stowaways on the boat; that scene sets flags 1832, 977, 1910, 788 and 583 (slot 63 +0x024BB)
and hands back to the world map (slot 0's field 0 at (14580, -288, 11072)). The flag is set by slot 7's own script
(slot 7 +0x0C268), just before its battle request, and the town clears it once the scene has played (slot 4
+0x02337). The same scene is the last option of the four-option menu, “After the battle of Alfile”, which the
seven-option menu's last option, “Next”, opens.

The party travels to the next chapter by talking to a place: the world map’s places are the records of the map’s field 0
whose trigger is a talk, and each place’s program leads to the chapter’s slot. The place the squad’s mission
leaves the party beside (record 8, at (14592, -144, 11072)) sets the music, sets flag 1892 (the travel) and enters
the chapter’s slot, which the story’s flags choose (slot 0’s entry 8): flag 318 clear, or every one of flags 404,
426 and 445-449 clear, leads to slot 6; flag 404 to slot 7’s field 565; flag 426 to slot 11’s field 569; flag 449
to slot 11’s field 536; flag 448 to slot 10’s; flag 447 to slot 9’s; flag 446 to slot 8’s; and flag 445 to slot
7’s field 536. The mission’s own slot sets flag 445 (slot 63 +0x013CC), so the next chapter is slot 7’s.

Each of the six chapter slots (6-11) begins with a dispatcher, its entry 0: it sets the chapter’s flags (985, 318 and
445-449), holds the chapter-select menu (the seven options, when flag 1023 is set) and then plays the scene a one-shot
flag asks for (flags 404, 405, 406, 407, 408 and 1827, each cleared as its scene plays) or, when flag 1017 is set, the
chapter’s arrival (the actors it places), or else the area’s caption (the name card, which flag 1017 keeps from
starting). Flag 1017 is the story flag: no script in the disc sets it and nine script places clear it (slots 2, 70,
93 and 96, through the routine at 0x8003971C); the retail’s own game code sets it, in the ten places in the executable
that load 1017 (seven of them the delay slot of a call to the set routine at 0x800397B4, one of the clear routine, and
two the routine that builds a field’s record, 0x80054CBC). That routine sets it only when bit 0x4000 of the game’s
state word (0x800F5F1C) is set; the bit is set once, at the end of the routine that builds the game’s own records
(0x800560AC), and cleared in the game’s own setup (0x8002F9C8). The flag is therefore the game’s, not the scripts’,
and it is what keeps the taken gems when a slot loads. Our engine has no new game that carries the gems over, so it
leaves the flag clear, and the chapter’s dispatcher plays the area’s caption.

The travel’s own presentation is the caption: the place’s program sets flag 1892 before it enters the chapter’s slot, and
the chapter’s dispatcher shows the area’s caption for it (the name card, task 7, picture 6) and clears the flag. The
chapter’s arrival (flag 1017) is the dispatcher’s other branch, and the two cannot both happen: the dispatcher skips
the caption while the flag is set, and the arrival places the chapter’s own actors (in field 536 the character 85 at
(272, -32, 336); in field 567 the chapter’s scene, with the shopkeeper 137 and the character 85).

The one-shot chain’s flag 407 is the chapter’s arrival at the village: the chapter-select menu’s own pick of that
chapter (slot 7 +0x0856B) sets flag 407 and enters the hall (field 557), whose field program is the dispatcher, and
the dispatcher plays the arrival scene (slot 7 +0x097B4) and clears the flag. The scene is the party’s arrival: they
come down in the village (field 564), where Irving is (the actor 66 at (240, -32, 144)) and the Village Chief and
Kate are. Ashley opens it ("What in the world?! How can you sacrifice a child?!", "I won’t let you get away with
this!"), Irving tells her to calm down, Kate reports the breach ("No. 2 bulkhead has been breached! Someone is
invading Valeria Chateau!") and the party leaves for the Chateau ("Ascend to an elevation of 1800! We’ll shut the
invaders in!", "We’re going too!"). The scene ends with the flags of Irving’s presence (1867) and of the arrival
(309). The chain’s other flags are the other chapters’ own scenes: 404 the scene at +0x08EAA, 405 at +0x09768, 406
at +0x09769, 408 at +0x0C13D and 1827 at +0x0C13E; the arrival has a second scene, at +0x0A084, for the run that has
flag 1023 set.

The way out of the village is round the square’s pit: the ground is gone from x=96 to 224 and z=128 to 176, so the party
walks east along the square’s north side, down its east side and along its south side to the village’s south end, where
the touch record 32 (at (160, -32, 304)) leads to the headquarters’s third floor (field 563). The village’s chief (record 121)
stands in that doorway - his record’s shape puts him 16 units south of his marker, at the touch area’s own place - and the
arrival scene hides him at its end (slot 7 +0x09E83), so the party walks out past him. The exit’s own program hides the man
of the floor (79) and shows the chapter’s character (85) at (272, -32, 336) in his place, as Irving is present (flag 1867).

The headquarters’s third floor has the man of the floor (79) and, at its south end, the door (the touch record 30 at
(352, -32, 416)) that plays the chapter’s next scene, the enemy attack on the village (slot 7 +0x0A084). The door clears
the flag of Irving’s presence (1867) and the scene runs: Kate reports the prisoners (“We’ve captured the invaders! A man
and a woman. They are the enemies.”), the camera turns and the screen fades (the effect level ramp 2048 down to 0 and
back up to 4096), Judecca and Antenora talk on the ship (“Where shall we begin our fun?”, “Just confuse ’em!”), the
party fights Antenora (the formation 322: one enemy, the battle unit 363, a level-20 boss with 6000 HP), Tim is taken
(“I have to die, it seems.”) and Tony rallies the party (“Sock it to ’em!”). The scene sets the flags of the attack
(1011, 1021 and 1022), clears flag 1019 and ends with the hand-over to the next slot (74, field 1336), where Kate
reports the bomb in the catapult room.

The bomb in the catapult room is the next slot’s (74) scene. The slot’s own dispatcher plays it when the flag 356 is set, which the attack does before it hands over, and the scene runs in two rooms: the catapult room (field 1336) and the platform (field 681), where the party fights. Kate’s search and Irving’s scanner show that the monsters the party took are living bombs (a volatile liquid in their bodies, no metal at all), so the lever catapult of section D52 of the warship is used to shoot them off. The party fights the monsters first (formation 324: the battle unit 365, the Blastodon, 6000 HP with two 3000 HP parts), but the countdown goes off with the party still on the catapult (“Blew it!”), and the scene ends with the flag 1005 and the hand-over to the next slot (102, field 622).

The scene after the catapult is the next slot’s (102): the party leaves the warship (field 622, then the platform, field 625) with Irving, who is hurt and whose body is changing — his own words are “I want to fight with you despite my body being in this shape”, and Lilka hurries them on (“Everyone, hurry up! This way! Over here!”). The scene sets the flag 1826 and hands over to the next chapter (slot 16, field 429).

The chapter the escape hands over to is the next slot’s (16), and its arrival in the village is played by the slot’s own dispatcher (its entry 0) as the first of its one-shot branches (the flag 775, which the dispatcher sets itself): the party comes home (field 429), the chief of the village tells of Sabrina, the Guardian sorceress, and of the Pillars (“You shall meet her soon…”), and the party walks out into the village (field 423). The escape’s flag 1826 names the chapter’s own scene — the one that calls Tim the perfect Pillar and sends the party back to Meria Boule — which the dispatcher plays in a later run of its program.

The dispatcher is a chain of one-shot branches: it plays one branch a run and ends, and every branch but the arrival clears the flag it answers (the arrival sets the flag 775, which says the party has come home). The branches are the arrival (775), the trial’s aftermath (353: “You did it, <Tim>! You were accepted as Pillar!”, the village’s gift and the villagers who want the Pillar’s life), the chapter’s own scene (1826: the chief calls Tim the perfect Pillar, Tim refuses to die, Irving asks the party to come back with them to Meria Boule, and the chief asks Tim to forgive him for Sabrina), the dream-seer’s vision (660: the Sacrificial Altar) and, when no branch is pending, the area’s caption (the name card, the native 0x80155E3C, which the flag 1017 keeps away). The dispatcher is therefore the area’s own program: it runs when the party enters the village, plays the scene a flag asks for when one is pending and shows the area’s caption otherwise. The escape’s flag 1826 is set before the party comes home, so the arrival plays on the entry that follows the escape and the chapter’s own scene on the entry after it — the party’s return to the village, which enters the slot again and runs the dispatcher a second time. The scene ends with the hand-over to the next slot (5, field 277: Meria Boule, where the trial is).

The Pillar scene hands over to Meria Boule, whose own dispatcher plays the King’s scene (the flag 356 the Pillar scene leaves): the King of Meria Boule greets the party (“You have done well.”), Irving puts his proposal — ARMS with cross-border rights — to the three nations, and the scene leaves the flag 408 and hands over to the summit (slot 63, field 568). The summit is the Guild Galad Master’s scene: the Master refuses to accept the proposal (“Peace through superior strength.”), the King and the Queen of Sylvaland argue with him, and Kate’s call of the enemy aircraft Varukisas ends the meeting; the scene hands over to the slot of the aircraft (74, field 687).

The ambush on the enemy’s Flying Machine is the next slot’s (74) scene: the summit hands over to the field 687, whose own dispatcher plays it when no other scene of the slot is pending (the flags 658, 659 and 356 are clear). Irving calls the first battle formation, the party goes aboard the assault anchor and storms the plane’s interior (field 686); the scene sets the flag 361 and hands over to the next slot (35, field 577), whose own dispatcher plays the scene that flag names (Lilka: “Ouch. Ouch. So rough.”) and clears it.

Slot 35 is the enemy’s plane, the Varukisas, and the duel with Ptolomea is its scene. The party walks its deck (field 583): the power plants’ code (a flag for each plant, 466 to 468) arms the duel (the flag 362), and the deck’s marker (the slot’s record 6, at (304,-32,48)) plays it — Ptolomea calls Ashley out (“Hang on there. I just can’t let you go on home.”), the party fights him (formation 325: the battle unit 368, Ptolomea, 7500 HP), he goes for the passengers of the Varukisas (“The evacuation of the Varukisas passengers is almost finished.”) and the scene ends with the party calling Irving at the Chateau (the communicator’s screen, the opcode 0x16). The duel clears the flag that armed it and leaves the flag 492 (that it has happened); the call leaves the flag 493, and the door to the cockpit room (the slot’s entry 34, to the field 597) says “I must contact <Irving> first!” until it has been made.

The flight out of the plane is the next scene of the slot: in the plane’s cockpit room (field 597) the party examines the spot Brad flies out of (the slot’s record 38) and the scene plays — “We’ll be OK, right? We’ll be able to do something, right?”, “You know how to fly?”, “The Gull Wing-class Flying Machine Varukisas isn’t a bad machine.” — and ends with Brad’s “Hang on! We’re landing in water.” and the hand-over to the next slot (98, field 857, where the pendant is). Before that, the party boards the plane (the entry 118, which the slot’s entry 39 plays while the flag 492 is still clear; it leaves the flag 363, and the deck’s doors then play the party’s line about finding the cockpit, whose text the routine 0x05FC1 takes from who leads the party). What starts the boarding is not read yet: no script of the slot calls it, and no marker of the slot’s own fields places the record 39 it hangs on.

The pendant scene is the next slot’s (98) own program: Lilka calls the party over (“Hey! Hey! Over here! Over here!”), waves Tim’s hand at the pendant (“Hey, wave your hand too, <Tim>. Go for it, boy!”) and the party sees that it saved them (“It really saved me.” / “Their energy?” / “That may be it.”). The scene sets the flag 308 and hands over to the King’s slot (5, field 277), whose dispatcher plays its own scene then: the King gloating about the Guild Galad Master (“Hee, hee! Did you see how flustered that old codger from Guild Galad was?”) and Irving setting the party to look for Odessa’s data tablets with the Hovercraft, which the King gives them (“I’m counting on you, ARMS.”). The scene sets its own one-shot (355), leaves the flag 584 (the Hovercraft is theirs), clears the flag 977 (the summit is no longer pending) and leaves the party in Meria Boule.

The party brings the three data tablets of the Varukisas back to Meria Boule, and the slot’s dispatcher plays the scene for it (the flag 1501): the King asks how the tablets can be read (“We now have all 3 data tablets.”), Irving wants Sielje’s technology to open them, Lilka remembers that she came to Filgaia with a Teleport Gem, and the King sends the party to the coal tunnel at Damzen City instead (“Make haste to Damzen City.”). The scene sets its own one-shot (1471) and hands over to the world map (slot 0).

The road to Damzen City is the world map’s own: the map’s place for the road (its record 26, at 14304,−16,10448) is the one the flag 540 opens, and that flag is set by the party’s leaving the bureau (slot 6, whose door says “Let’s go, <Ashley>!”). The road is slot 28, whose rooms are 174 to 186; the party walks them from the map’s place (field 174) to the last one, where the spot at the end of it (the slot’s record 65) starts the cutscene: Ashley hurries the party on (“Hang in there just a little longer!”) and Lilka points out the way (“To Damzen City from here it’s southeast. Let’s hurry!”). The scene leaves the flag 101 (the road’s own one-shot), unlocks Damzen City (the flag 528, which the map’s place for Damzen City — its record 9, at 14656,−32,9536 — waits for) and hands over to the world map. The slot’s dispatcher asks whether to watch the event before all that (“Watch the event? View / Don’t view”); the event is the room with the collapsed peddler (field 185), whose scene the party meets first.

The road’s event is the one the slot’s dispatcher offers first: with the story’s flag (1023) set, it asks “Watch the event? View / Don’t view”, and “View” puts the party in the room with the collapsed peddler (field 185), where the slot’s own program plays the scene: Ashley sees the man down (“Someone has collapsed!”), Lilka wants to help him (“We’ve got to help him!”), Brad says nothing is life-threatening (“He’ll be OK.”), and the party cannot take him to Meria or Valeria Chateau (“Both the Town of Meria and Valeria Chateau are too far away. What do you want to do?”). Irving’s communicator beeps in the middle of it (“What?! What the heck happened?!” / “Isn’t that the communicator we just got from <Irving>?”), and the scene leaves the flag 1000 (the call) and the flag 100 (the peddler has been found). The party talks to the man then (the slot’s record 67, an actor of the room, at (80,−64,304)), and the leader’s own line follows (“I can’t leave him like that! I have to do something!”); the communicator is answered in the road’s last room (the slot’s record 68: “A communicator, eh? What am I supposed to do?” and Brad’s “It must be from <Irving>. Use the communicator. Keep the lines open!”).

The travel itself is the map’s: the party stands at the place (the map’s record 9, at (14656,−32,9536)) and talks to it, and the place’s program (slot 0’s entry 9) enters the town (the field 107 at (672,0,272)), whose own program shows the caption (the name card, picture 6) and leaves the flag 986. The place’s other branch is the one the search takes (the search sets the flag 964): with the flag 528 set and the place’s one-shot (1028) clear, the party walks onto the place (the routine 0x02FA4) — the arrival itself — before the town is entered.

Damzen City is the slot 12: the map’s place for it enters the slot at the field 107, the town’s main street, and the slot’s dispatcher puts the party at the town’s entrance (480,0,48), sets the flag 986 and shows the name card (the native 0x8015460C). The town is the rooms 107 and 111 to 123, and the doctor’s room (118) holds the arrival’s own scene: the party finds him with a broken finger, Lilka calls Irving on the communicator, and the scene leaves the flag 7 (the party has been here) and the leader’s line for the next visit (the slot’s entry 26). The line that opens the chapter (“The Under Traffic cave-in might have been intentional.” — the slot’s entry 51) leads on to that room; that entry is also what puts Brad and Lilka in the party (the cells 0x22[-1] = 1 and 2), but no marker of the slot’s rooms places the record 51: what starts it is not read yet.

Damzen City opens the next chapter: its script leaves the flag 533, which the map’s place for the Magic School (its record 14, at 14880,−32,6560) waits for, and that place’s program (slot 0’s entry 14) walks the party onto the place and into the school (slot 17, field 765). The school’s dispatcher plays its music and leaves its own one-shot (991), and the chapter’s scene is at the door of the tunnel (the slot’s record 2, a touch area at (160,−288,320)): the star pupil confronts the party about his challenge (“A town that’s inside the force field... How amazing.”, “I thought you looked familiar. It’s you, <Ashley>!”, “I challenged you to a contest but you stood me up, you runaway!”) and the party says why it came (“Come on, we have to hurry up and get those data tablets analyzed.”, “There’s no time to lose.”, “We came here to undo the spell that’s protecting the data tablets! We need to see your top scientist.”), and the pupil sends them to Mr. McGregor’s classroom. The scene leaves the flag 317 (the party has been here) and the party ends in the school (the field 771).

The pupil sends the party to Mr. McGregor’s classroom: the corridor (the field 771) has two doors into the hall (780) — the corridor’s own door (the slot’s record 17, a touch area at (752,−192,1488)) — and the hall’s door to the classroom (the record 25, at (224,−112,560)) leads there (the field 781), where McGregor waits (the slot’s record 46, an actor of model 1043). His program (the slot’s entry 46) is the chapter’s own scene: on the party’s first visit it plays his briefing — the star pupil has already spoken for them (“Terry has already briefed me on your situation. Let’s get started immediately.”) — and the scene that follows it (the communicator and the Projector, the analysis of the three data tablets and the Protect Spell that shielded them, the plan for Odessa’s energy plant, Lilka’s Spell Bomb, the theft of the tablets and Irving’s pursuit to Gate Bridge with the key to the bridge). The scene leads the party with Lilka while it plays (the cell 0x22[-3] = 2, the leader saved in var[63] and restored at the end) and leaves the flag 385 (the party has met McGregor). The questions McGregor answers on the party’s later visits (the Raypoint, the Grotto of Lourdes and Diablo Pillar) are the gates 569, 563 and 559.

The party leaves the Magic School: the classroom’s own door (the slot’s record 26, a touch area at (304,−32,112)) leads to the corridor (the field 782), whose door back (the record 28, at (80,−32,112)) leads to the hall (780), and the hall’s other door (the record 18, at (80,−32,336)) to the street (771). The street’s own door — the mouth of the tunnel (the record 1, at (928,−192,512)) — is where Lilka catches up with the party (“Lilka, wait! Are you going, too?”, “Yeah. But don’t worry about me.”) and gives Ashley her Spell Bomb (“Eat My Dust. A Spell Bomb that sends a bomb blast between dimensions. Don’t you remember that from class?”, “I wasn’t asking you what it was! I was trying to say that if you get caught with that thing, you’ll catch MAJOR hell!”, “I will NOT lose. … Catch ya later!”); the scene gives the party the item 367, leaves the flag 280 (the party has the Spell Bomb) and clears the flag 386 and the flag 1886 the school set, and it leads the party with Lilka while it plays (the cell 0x22[-3] = 2, the leader saved in var[63] and restored at the end). The tunnel’s other door (the record 31, at (160,−288,80)) leads to the world map, where the party stands at Sielje’s place (14880,−24,6496).

The Gate Bridge is southwest of the school: the map has two gates for it, the east one (the map’s record 39, at (13584,−48,5184)) and the west one (the record 38, at (12112,−48,5184)), and neither has a model of its own — they are spots the leader examines. The east gate refuses the party (“Opening the Gate Bridge is forbidden. / Sielje Region.”), and McGregor’s key opens it: the field menu’s item use puts the item in var[11] and starts the spot’s program with the flag 962 (the executable’s item use, 0x8008AF90), and the gate’s program (slot 0’s entry 39) then asks for the key (the item 371) and for the leader to face west (the native 0x8014C8BC gives var[0] the leader’s facing — byte +0x15 of the leader’s record — with its low bit cleared). With both, the gate takes the key (the cell 0x26[-2] = 371), says “Opening the Gate Bridge / is permitted.” and leaves the flag 396 (the bridge is open); without them it refuses. The party then crosses: the gate’s own program enters the bridge (slot 36, the field 482 at (112,0,80)), and the map’s west gate enters the same slot at the field 494.

The bridge is the slot 36: the east gate house (the field 482 at (112,0,80)), the deck and the landings between (the fields 486 to 491), the west deck (the field 492 or the field 493, as the flag 766 names) and the west gate house (the field 494 at (144,0,80)), whose own door (the record 22) opens onto the world map at the west gate (12032,−48,5184, facing the west). Each room is left through the touch area at its end, and the room’s own program takes the party through: the record 2 of the field 482 the field 486, the record 4 of the field 486 the field 487, the record 6 of the field 487 the field 488, the record 8 of the field 488 the field 489, the record 10 of the field 489 the field 490, the record 12 of the field 490 the field 491, the record 14 of the field 491 the west deck, the record 18 of the field 492 and the record 20 of the field 493 the field 494. The landings hold the bridge’s machinery, and the control panel (the field 491) says that the bridge is still down (“Good. The bridge is still down. / We need to blast over it!”). Liz and Ard are on the bridge as well: they talk among themselves (“I’ve reached such heights, and now there’s no stopping me.”, “Gentlemen don’t like violence but love the violence of words.”), they take the party on (“I’ve been waiting for you all.”, “The hidden powers spreading the terrorists’ spell Odessa through the land are Liz & Ard. That’s us.”), the party fights them (the formation 326 of the stage 73) and then Trask 2.0, who waits in the arena (the field 1317) (the formation 327); the scene ends back at the west gate house, and the party goes out through its door onto the world map.

The doctor’s scene is the slot’s entry 52, played by talking to him (the slot’s record 52, an actor of model 1038 at (176,−32,80)): a chain of one-shot branches, one for each of the party’s visits, and the first of them is the emergency — the doctor finds the party’s hand broken (“What’s this? An emergency?!”, “Ha ha ha ha ha ha…. Oh…Sorry ’bout that…It’s just a broken finger, it seems…”), Lilka says the cave-in was worth it (“Good thing we found you after the cave-in, though.”), what the doctor heard (“I swear I heard the sound of gunpowder exploding right before the roof came down.”) and what it means (“That cave-in was in just the right place to seal off the entrance.”), and then calls Irving on the communicator (“Hey, <Ashley>, that beeping just a couple minutes ago… Try contacting <Irving> on the communicator.”), which Ashley answers (“Hmm? Oh…OK.”). The scene leaves the flag 7 and ends with Brad and Lilka leaving the party (the cells 0x22[-2] = 1 and 2) and the party’s first member leading it again (the cell 0x22[-4] = 0), so the party is Ashley alone. The spot at the door (the slot’s record 26, a touch area at (80,−32,112)) answers that with the leader’s own line — “I need to contact Valeria Chateau and follow orders.” for Ashley, “Follow orders for response to situation.” for Brad, “will determine our next course of action.” for Lilka, and nothing at all for a party led by anyone else — and the slot’s program shows it only when the flag 7 is set and the flag 357 is clear.
Two of the scene’s tasks had to be read from the retail’s code. The wipe (slot 7’s task 21 at 0x80152590 and task 28
at 0x801517D4) draws a band over the screen whose height and x are two words of the slot’s own data (0x80159484 and
0x80159480, 320 each): each frame the height falls by 64 until it stops at 4 and the x follows, and when the x has
passed 0 the wipe writes var[0] — the handshake the caption routine waits for, whose last branch sets var[0] to 1 and
waits for it to clear. The picture (slot 7’s task 24 at 0x801563D8) is the retail’s vram_copy_task: the counter in
its record (+0x08) grows, and from 396 on it clears var[0] every frame, the same handshake. Both tasks were bound to
the generic overlay handler before, which never ends, so the scene waited for ever.
 Slot 74’s task 11 (0x8014E584) is the same vram_copy_task built at another address, with the slot’s own globals, so it is the same handler; it was bound to the generic overlay handler as well, and the bomb scene’s wait for var[0] never ended.
 Slot 36’s task 13 (0x8014F104) is the same vram_copy_task again — the bridge’s scene starts it in the arena (the field 1317), where the caption waits for var[0] to clear — and it was bound to the generic overlay handler as well, so the scene waited for ever.
 The other twenty-three slots that have the vram_copy_task are the same code built at another address, with the slot’s own globals, and they were bound to the generic overlay handler as well: the slots 10 (task 25), 15 (14), 19 (21), 34 (28), 37 (12), 40 (18), 43 (24), 44 (9), 48 (17), 49 (14), 54 (17), 56 (13), 57 (20), 58 (9), 59 (13), 65 (14), 69 (10), 73 (8), 76 (5), 82 (6), 84 (12), 86 (7) and 112 (3). They were found by their code: the handler’s first words (27BDFFB8, 3C0780xx, 8CE3xxxx, 00804821) are the same in every slot, and the reading aid --slot-tasks=all lists every slot’s task handlers with their fingerprints and their first words.


The six chapter slots and slot 63 keep their record table at their P2 pointer, which lies past their P0 entry table
(149 records, one per entry); the reader that stopped at P0 gave those slots no records at all, so their fields had no
actors and no ways out. The table ends at the slot’s next structure instead (P0 in most slots, P5 in these), and field
536, the room the place leads to, now holds its records: the shopkeeper (137), the two ways out (101 and 103, to
fields 574 and 575) and the areas 99 (six markers) and 100.
The footage shows the favour's shape. The player goes up onto the town's roofs, where a person hands the player
"a secret weapon" ("Here! This is no time to be fixing a roof."), the town's Weapons Shop comes between, and
afterwards the orphans give the player the Medium ("Grabley acquired."). The roof man on the roof says first that he
is fixing a hole ("My old lady hates it, but it's handy to be able to come and go through the roof, I think."), the
line the script gives while the kitten is still free (flag 119 is clear).

The `boss_contracts` check drives that with `--map-walk`: a step is a point to walk to (`x:z`, over the room's ground,
with the route check's planner, so the walk goes round the furniture as a player does), a record to talk to (`T<record>`:
the leader walks to it, turns to it and presses Cross), a search (`S`), the room's way out (`D`: the nearest touch
record's marker, the door behind the leader left aside) or a walk on to the next field (`F<x>:<z>`: the walk ends when
the field changes). `--start=ashley:3:207` begins in the main game without the
prologues, which makes a walk quicker to try; `--map-walk=D,D,T61,F112:48` plays the walk from the player's room to
the town's scene.

The same check reads the discs to answer a question about a field without playing it: `--records=<slot>:<field>` dumps
the field's records, `--mesh` prints the ground over the whole room as the movement sees it, `--all-markers` lists
every marker with the record it holds, `--slot-listing=<slot>` prints every entry program's instructions and
`--listing=<slot>:<entry>` one of them, `--marker=<record>` names the fields that hold a record, and `--walk-diag`
prints the leader's walk a line every thirty frames. Those reads are how the puzzle in slot 25's field 99 was worked
out: the switchblock (record 109) shoots the block (record 110) up, and the leader standing on it rides the block to the
pillar the door (record 41) is on, 160 units above the corridor.

The opening is checked as a route of its own: `--start=ashley:3:207 --route=main` walks it (Baker's room, the landing,
the common room, the boy, and the touch record that plays the scene of the town of Meria) and ends with the player's
control in field 186. Each of its points is a door's touch area, so a step ends when the room changes. Its last step is
in the town itself: the leader walks off the bakery's doorstep (the leaf the scene shows in the doorway has no box in
field 186, so it is walked through) to the orphans and talks to one of them (record 89, who asks for the favour). The
favour is checked as a route of its own: `--start=ashley:3:207 --route=favour` walks it (the opening, the climb onto
the roof of the town, the touch area 116 that sets the kitten running, the chase west along the north walkway to the
touch area 117, the photograph of the kitten at the touch area 118, the roof man's promise, the climb again, the
catch, and the way back through the hole in the roof to the orphans) and ends with the kitten back with the orphans.
The route's camera step (`C<yaw>`, in 4096ths of a turn) turns the field camera, which is what the photograph is
aimed with, and the check waits for the orphans' thanks (flag 111), which the last talk's event plays; the next scene
starts before the player has the control again. The
chain plays it after the prologues: `--chain=brad,lilka --main-game` runs the three prologues, and the game's own
script hands over from slot 94 to slot 3, where the player's wake-up in Baker's room and the opening's route are played
in the same game.

The Crest Sorceress is checked as a route of its own: `--start=ashley:3:207 --set-flags=132 --route=crest-sorceress`
walks it (Baker's room, the landing, the common room, the touch record that plays the scene, the touch record that
leads into the town, the town's exit to the world map and the map's place for the town) and ends in the next chapter
(slot 4's field 210) with flag 133 set; `--set-flags=132` stands in for the Sir Valeria visit, which the route skips.
The chapter's opening is checked as a run of its own: `--start=ashley:114:1239 --chapter` plays the chapter's cutscene slot
(the dissolution of ARMS) and the hand-over to the town, whose field program plays the chapter's opening scene
(Ashley and Marina's scene) and ends with the player's control back in the town. The check prints every message the
window shows (`BOSS_SAY`), the cutscenes's lines included: they end without a button, so the through machinery never
confirms them.
The squad's mission is checked as a run of its own: `--start=ashley:4:210 --mission` plays the town's mission
scene and the scenes it hands over to, and ends on the world map. The check sets flag 1836 (the flag slot 7's own
script sets) and enters the field again, so the town's field program sees it, as when the player comes back to the
town.
The travel to the next chapter is checked as a run of its own: `--start=ashley:0:0 --at=14580:-288:11072
--set-flags=583,318,445,1832,977,1910,788 --travel --map-walk=T8 --through-now` puts the party on the world map beside the place the
mission leaves it at, walks to it, talks to it and follows it into the chapter’s room; the check looks for the chapter’s
flags (985, 318 and 445), the travel’s flag cleared, the caption, the shopkeeper (137) and the two ways out (101 and 103).
The chapter’s arrival at the village is checked as a run of its own: `--start=ashley:7:557 --arrival` sets the flag
of the arrival (407) and enters the hall again, as the chapter-select menu’s pick of the chapter does, so that the
dispatcher plays the arrival scene. The check looks for the village (field 564), for Irving (the actor 66), for the
flags of his presence (1867) and of the arrival (309), for the flag of the arrival cleared, and for the scene’s own
lines. The way out of the village is checked with it: --start=ashley:7:557 --arrival --route=village plays the arrival
scene and then walks the party round the square’s pit to the south end, where the touch record 32 leads to the headquarters’s
third floor.
The attack on the village is checked with it: `--start=ashley:7:557 --arrival --route=village --party-level=20 --hp=9999`
plays the arrival scene, walks the party round the square’s pit to the south end and through the third floor’s south door,
and fights Antenora. The party is put at level 20 (the level the battle’s formation names: its level 200 means a mean
party level of 20) and its HP is raised, because the longplay has not yet played the chapter’s battles that level and
equip the party; the check is about the scene, not about the fight.

The bomb scene is checked as a run of its own: `--start=ashley:74:1336 --catapult --party=3,0,1,2 --party-level=20 --hp=9999` sets the flag of the scene (356) and enters the slot the attack hands over to, so that the slot’s own dispatcher plays the scene: the party fights the living bomb and the catapult shoots the warship’s monsters away with it. The check looks for the scene’s lines, for the battle, for the flag 1005 and for the hand-over to slot 102 (field 622). The party list is the story’s at that point (Tim, Ashley, Brad and Lilka), which the `--party` option sets as a reading aid. The story up to the scene is checked with it too: `--start=ashley:7:557 --arrival --route=village --catapult --party-level=20 --hp=9999` plays the arrival, walks the party out to the third floor, plays the attack on the village and goes on into the next slot.

The escape from the warship is checked as a run of its own: `--start=ashley:102:622 --escape --party=3,0,1,2 --party-level=20` enters the slot the bomb scene hands over to, so that its own program plays the scene. The check looks for the scene’s lines, for the flag 1826 and for the hand-over to slot 16 (field 429).

The arrival in the village is checked as a run of its own: `--start=ashley:16:429 --village --party=3,0,1,2 --party-level=20` sets the flag the escape leaves (1826) and enters the slot the escape hands over to, so that the slot’s own program plays the arrival. The check looks for the arrival’s lines, for the chief’s account of Sabrina and for the party walking out into the village (field 423). The field is entered only when the run is not already in it: the slot’s program plays the arrival on its first entry, and a second entry would take the next branch of its dispatcher (the chapter’s own scene).

The chapter’s own scene is checked as a run of its own: `--start=ashley:16:429 --pillar --party=3,0,1,2 --party-level=20` sets the flag the escape leaves (1826) and plays the arrival, and when the party is in the village it enters the slot again, as the party’s return to it does, so that the dispatcher runs a second time and plays the scene the flag names: the chief calls Tim the perfect Pillar, Tim refuses to die, Irving asks the party to come back with them to Meria Boule, and the scene hands over to the next slot (5, field 277). The check looks for the scene’s lines, for the flag 1826 (which the dispatcher clears as it plays the scene) and for the hand-over.

The summit is checked as a run of its own: `--start=ashley:63:568 --summit --party=3,0,1,2 --party-level=20 --hp=9999` sets the flag the King’s scene leaves (408) and enters the slot, so that its dispatcher plays the Guild Galad Master’s scene. The check looks for the scene’s lines, for the flag 408 (which the dispatcher clears as it plays the scene), for the Guild Galad Master (the actor 96) and for the hand-over to the slot of the aircraft (74, field 687).

The ambush is checked as a run of its own: `--start=ashley:74:687 --aircraft --party=3,0,1,2 --party-level=20 --hp=9999` enters the slot the summit hands over to, so that its own program plays the scene. The check looks for the scene’s lines, for the flag 361 (which the next slot’s dispatcher clears as it plays the scene that flag names) and for the hand-over to the slot of the aftermath (35, field 577).

The duel is checked as a run of its own: `--start=ashley:35:583 --duel --party=3,0,1,2 --party-level=20 --hp=9999` sets the flag of the duel (362), as the power plants’ code does, and enters the slot the aftermath hands over to, at the field of the duel (583); the party walks onto the marker that starts it (the slot’s record 6) and the slot’s own program plays the scene. The check looks for the scene’s lines, for the battle, for the flag 362 (which the duel clears as it plays the scene), for the flag 492 (which it leaves) and for the flag 493 (which the call to Irving leaves).

The flight is checked as a run of its own: `--start=ashley:35:597 --flight --party=3,0,1,2 --party-level=20` enters the slot at the field of the cockpit room (597); the party stands by the spot Brad flies out of (the slot’s record 38) and presses Cross there, as a player examines it, and the slot’s own program plays the scene: Brad flies the Varukisas away, the party lands in the water, and the next slot’s program plays the pendant scene. The check looks for the flight’s lines, for the pendant scene’s lines, for the flag 308 (which the pendant scene leaves) and for the hand-over to the King’s slot (5, field 277).

The King’s scene after the pendant is checked as a run of its own: `--start=ashley:5:277 --king --party=3,0,1,2 --party-level=20` sets the flag the pendant scene leaves (308) and enters the slot, so that its dispatcher plays the scene. The check looks for the scene’s lines, for the flag 355 (the scene’s own one-shot), for the flag 584 (the Hovercraft) and for the flag 977 (which it clears).

The King’s scene with the data tablets is checked as a run of its own: `--start=ashley:5:277 --tablets --party=3,0,1,2 --party-level=20` sets the flag that says the party has the three tablets (1501) and enters the slot, so that its dispatcher plays the scene. The check looks for the scene’s lines, for the flag 1471 (the scene’s own one-shot) and for the hand-over to the world map (slot 0, field 0).

The road to Damzen City is checked as a run of its own: `--start=ashley:28:174 --road --party=3,0,1,2 --party-level=20` enters the slot at the road’s first room (174) and warps the party to the last one (186), where they stand by the spot at the end of the road (the slot’s record 65) and press Cross there, as a player examines it. The slot’s own program plays the cutscene, which unlocks Damzen City (the flag 528) and hands over to the world map (slot 0, field 0). The check looks for the scene’s lines, for the flag 101 (the scene’s own one-shot), for the flag 528 and for the hand-over.

The event on the road is checked as a run of its own: `--start=ashley:28:185 --peddler --choice=0 --party=3,0,1,2 --party-level=20` sets the story’s flag (1023, which no script sets and which the engine reads as the compass’s northless flag) and enters the slot at the event’s room (185), so that its dispatcher offers the event (“Watch the event?”) and the check takes “View”. The party then walks onto the spot where the peddler lies (the slot’s record 66, a touch area at (80,−64,400)) and the slot’s own program plays the scene. The check looks for the scene’s lines, for the flag 1000 (the communicator’s call) and for the flag 100 (the peddler has been found).

The travel to Damzen City is checked as a run of its own: `--start=ashley:0:0 --damzen --party=3,0,1,2 --party-level=20` puts the party on the world map with the place unlocked (the flag 528, which the road’s cutscene leaves), stands them by the place (14656,−34,9536) facing it and presses Cross, as a player does; the map’s talk starts the place’s program, which enters the town (slot 12, field 107). The check looks for the town’s flag (986), for the town’s caption (the name card’s picture 6) and for the party’s place in the town.

The arrival in Damzen City is checked as a run of its own: `--start=ashley:12:118 --doctor --party=0,1,2 --party-level=20` enters the slot at the doctor’s room (118) with the party the story has there (Ashley, Brad and Lilka — the slot’s entry 51 puts Brad and Lilka in the party). The party stands by the doctor (the slot’s record 52, an actor at (176,−32,80)), faces him and presses Cross, as a player does, and the slot’s own program plays the scene of the broken finger; the scene leaves the flag 7, Brad and Lilka leave the party, and the party is led by Ashley again. The party then walks onto the spot at the door (the slot’s record 26, a touch area at (80,−32,112)) — out of it and back into it, since the room’s own program puts the party in it — and the slot’s program plays the leader’s line. The check looks for the scene’s lines, for the flag 7, for the party led by Ashley and for the line at the door.

The arrival in the Magic School is checked as a run of its own: `--start=ashley:0:0 --school --party=0 --party-level=20` puts the party on the world map with the place unlocked (the flag 533, which Damzen City leaves), stands them by the place (14880,−32,6560) facing it and presses Cross, as a player does; the map’s talk starts the place’s program, which walks the party onto the place and into the school (slot 17, field 765). The party then walks onto the door of the tunnel (the slot’s record 2, a touch area at (160,−288,320)), where the chapter’s scene plays, and the party ends in the school (the field 771). The check looks for the scene’s lines, for the school’s own one-shot (991), for the flag 317 (the party has been here) and for the room the scene leaves the party in.

Mr. McGregor’s classroom is checked as a run of its own: `--start=ashley:0:0 --classroom --party=0,1,2,3 --party-level=20` plays the arrival in the Magic School as the `--school` check does, with the party the story has there (Ashley, Brad, Lilka and Tim, who all speak in the arrival), and goes on: the party walks through the corridor’s own door (the slot’s record 17, a touch area at (752,−192,1488)) into the hall (the field 780) and through the hall’s door to the classroom (the record 25, at (224,−112,560)) into the classroom (the field 781), where it stands by McGregor (the slot’s record 46, at (160,−32,80)), faces him and presses Cross, as a player does. His program plays the chapter’s scene: the check looks for its lines (“Terry has already briefed me on your situation.”, “An Empathite-based communicator? We must connect it to a Projector.”, “All 3 data tablets were shielded by an amazingly strong Protect Spell.”, “It would appear to be located at a massive energy plant.”, “Someone stole all three data tablets.”, “This key will get you across Gate Bridge.”), for the key the scene gives the party, for Lilka’s lead while the scene plays and for the room the scene leaves the party in (the field 781).

Leaving the Magic School is checked as a run of its own: `--start=ashley:0:0 --spellbomb --party=0,1,2,3 --party-level=20` plays the arrival and Mr. McGregor’s classroom as the `--classroom` check does, and goes on: the party walks out of the classroom (the slot’s record 26, a touch area at (304,−32,112)) into the corridor (the field 782), back through the hall (the field 780) to the street (the field 771) and into the tunnel (the record 1, at (928,−192,512)), where Lilka catches up with the party and gives Ashley the Spell Bomb. The check looks for the scene’s lines (“Lilka, wait! Are you going, too?”, “Eat My Dust.”, “A Spell Bomb that sends a bomb blast between dimensions.”, “I will NOT lose.”, “Catch ya later!”), for the item 367 the scene gives the party, for the flags the scene leaves (280 set, 386 and 1886 clear), for Lilka’s lead while it plays and for the world map the party reaches through the tunnel’s other door (the record 31, at (160,−288,80)).

The Gate Bridge is checked as a run of its own: `--start=ashley:0:0 --gatebridge --party=0,1,2,3 --party-level=20` puts the party on the world map with McGregor’s key (the item 371), stands them by the east gate (the map’s record 39, at (13584,−48,5184)) facing it (the west) and presses Cross, as a player does: the gate refuses. The key is then used on the gate, as a player uses it from the field menu (the same call the menu’s Items command makes), and the gate opens; the party crosses into the bridge (slot 36, the field 482). The check looks for the gate’s two lines (“Opening the Gate Bridge is forbidden.”, “Sielje Region.” and “is permitted.”), for the key the gate takes and for the room the party crosses into.

The bridge itself is checked as a run of its own: `--start=ashley:0:0 --bridge --party=0,1,2,3 --party-level=30` plays the gate as the `--gatebridge` check does and goes on: the party walks the bridge (slot 36) from the east gate house (the field 482) over the deck and the landings between (the fields 486 to 491) to the west deck (the field 492) and the west gate house (the field 494), where Liz and Ard wait for the party: the party fights them (the formation 326) and Trask 2.0 in the arena (the field 1317, the formation 327), and the scene ends back at the west gate house. Each room is left through its exit, as a player walks onto the touch area; in the landings the party is put on the exit, for the bridge’s machinery stands in the corridor. The check looks for the chain of rooms (each room’s exit must lead to the next), for the panel’s line (“Good. The bridge is still down.”), for Liz and Ard’s line (“I’ve been waiting for you all.”), for the two fights and for the world map the party reaches through the west gate house’s own door (the record 22), at the west gate (12032,−48,5184, facing the west). The party wears the new game’s weapons, not the story’s, so it is put at the level 30 to fight the bridge’s two bosses; the formation names the level 230, the party level 23.

The chapter’s landing room is checked as a route of its own: `--start=ashley:7:536 --at=416:-32:528 --route=chapter-room`
talks to the shopkeeper (137), whose shop is the retail’s own item shop (its lines and goods come from the slot: "Well? Pick one.",
the goods 7 to 15 and 42), then walks through the two doors (101 to field 574, 105 to the chapter’s own room 550) and
talks to the man there (77), who tells of Filgaia and of the Sword Magess. The chapter is Filgaia, and the party are ARMS
members now ("Now it is our turn to protect Filgaia as members of ARMS.").

The headquarters has a lift: the door in the chapter's own room (record 6, at (160,-32,384)) leads to the lift (field
551), which rides and asks for the floor with a menu ("What floor, please?", the options "3", "2" and "Get off"). The
pick is the result the lift's program reads, and it is the floor the party gets: the third (field 563), the second
(field 552) or the lobby again (field 550). The menu is the chapter's own (slot 7 +0x02223): its option texts are the
script's (var[25] to var[27]) and the floor the party is on is marked in the list. The lift's program waits for the
pick before it goes on, as every menu does. Each floor has its own man, and each of them tells of the castle in
the story's own words: the third floor's man (79) names the parlor and Irving's and Altaecia's private rooms, and
the second floor's man (78) the observer of Raline who would rather look at Valeria Chateau's kitchen. Their lines
are the story's hints, and the story's flags choose which of the five each of them gives (flags 308, 309, 276, 319
and 140; the third floor's man tests 305 for the Live Reflector).
The headquarters' lift is checked as a route of its own: `--start=ashley:7:550 --at=80:-32:272 --route=lift` walks
to the lift door (record 6), rides the lift and takes the floor the check asks for (`--choice=0` for the third, 1 for
the second, 2 to leave the lift; the second is the default), and ends in the room that floor is. The check looks for the
menu's own line ("What floor, please?" with the three options), for the room the pick took the party to, and for the
man of that floor and what he says.


`tools/longplay_verify.py` compares a capture with the retail longplay (the video in `test-results/longplay/video`,
cut into the parts the checks need) and writes each checkpoint's SSIM. The footage is a recording and not the game: its
frames are an upscaled picture, so an edge that is one pixel in our render is a two pixel ramp in the reference, and the
numbers understate the game by that much. The post-Kalivos camp (slot 70's field 253, the refusal the footage's player
answers the Commander with) scores 0.6882 (0.8327 with the
video's low pass over both pictures): the scene matches the footage (the same actors and props, the ground's spatial
spectrum the same, the picture correlated at 0.75 over the ground), and what is left there is the sprites' own poses
and the props' places, not the camera. The scene itself is the retail's own: slot 70's field entry dispatches on the
flags 1023, 115 and 102 and on its own mode-select ("1. From the Beginning / 2. Emergency / 3. Explosion"), and with
the three flags set it plays the refusal (the Commander's quarters ablaze, the ARM, the camp floor, Ashley's
"I ignored your orders and took matters into my own hands." and the Commander's sentence).

The longplay has the main game's opening in it, in its 90th to 102nd minute (the part is
`test-results/longplay/video/longplay_90_102_meria.mp4`): the `Town of Meria` card over the town's square (5526 s),
the name entry for the innkeeper's daughter Marina (5569 s), the wake-up in Baker's room (5600 s), the inn's rooms,
and the town itself, where the orphans ask for the favour (5680 s) and the player goes up to the roofs for the
kitten (5760 s). The manifest's checkpoints for it (`meria_name_entry`, `meria_inn_bedroom`,
`meria_common_room`, `meria_town_card` and `meria_town_orphans`) compare our captures with the footage.

The opening is played by the check itself (`--start=ashley:3:207 --route=main`): the party wakes in Baker's room,
goes down to the common room and out into the square, where the orphans greet the player and thank him. The scene's
lines come out of our game as the footage has them, with the same words and the same speakers' names ("Tomy",
"Scott", "Baker's wife", "Vacant-looking boy", "Boy in native dress"), and the bedroom scores 0.7988 (0.8916 with
the video's low pass over both pictures) and the name entry 0.5376 (0.7705 with it). The route's first step is a straight walk and
not the planner's way: the bed the player wakes in stands on the cell the leader gets up on, and the movement's side
probes slide the leader west of it, so the planner's own way (a 16-unit step that has to end on the next cell) has
none.

The name entry's gold border is one row in the footage and two in ours, and that is the recording, not the game: the
skin in SYS/WICON.BIN holds a single row of gold for its top edge, and the footage's own per-row profile at the middle
of the window shows that one row at row 9 with row 8 at (74, 63, 33) and row 10 at (151, 124, 80) around it, which is
the video's low pass spreading one row of gold over the three it lands on. The window's own edge is one row, as the
skin has it, and it is not to be chased again.

The square and the orphans score 0.4093 and 0.3651, and the cause of the rest of the gap there is measured.
The message window's own place in them is measured too, and was wrong: the window was the rectangle widened by
ten on each side, so it stood at x 10 and was 300 wide, while the footage's own picture shows its gold border
at the columns 20 and 298 and its words at the columns 28 and 31 (the truck briefing at 212 s, the ledge lesson
at 500 s and the Meria square at 5680 s all agree). The rectangle is the window, and the words stand eight
pixels in from its left edge.
The scene's camera is the slot's own (`cam_rotate_frames`): at the greeting it is pitch 408, yaw 384, distance 482,
with the focus on the script's point (1232, -32, 784), and at the thanks pitch 384, yaw 2800, distance 452. The
camera holds that view while the script's step list walks the leader out of the bakery to the orphans, as the
footage's does (5641 to 5644.5 s); it used to follow him instead, which took the scene's view off the square and
cost the greeting 0.1532 and the orphans 0.1539. With the camera held, the room's own picture stands where the
footage's does: the building's awning and door correlate 0.90 with the footage's at a shift of 0 and 2 pixels, and
the orphans stand in the same places in both pictures.

The leader's own place is measured now too. A script's step list moves the leader at the speed his actor record
holds (opcode 0x19's speed), not at the player's walk speed: slot 3's 0x19 (+0x079BD) sets him at (1232, -32, 896)
with the speed 512 (two units a tick), and his list (+0x07A25) walks him north (heading 2) for 224 ticks and one
more. The footage's leader comes out of the bakery at 5643.3 s and stops at the doorstep at 5644.4 s, and
inverting the camera's projection on him puts him at (1229, -32, 802): 94 units from the doorway, which is 47
ticks at two units a tick. Our walk at the player's four units a tick went twice as far, to (1232, -32, 712); at
the record's own speed it stops at (1232, -32, 804), and the leader stands where the footage's does. What is left
of the difference is the cobblestones' fine texture, which the video's own compression has softened (the blurred
scores are 0.6672 and 0.6325). A sweep of the pitch (352 to 448), the distance (420 to 484) and the yaw (2560 to
3040) at the thanks frame scores 0.143 to 0.152 with no peak in it, so the angles are not the whole of the
difference either.

## Resolution and aspect ratio

Every screen renders at the window's pixel size times the render scale (the engine's DisplaySettings), not at 640 by
480 stretched. The field and the battle fill the window at any aspect ratio: the 3D keeps the original screen's
height, so wider windows see more at the sides, and everything laid out on the original screen (sprites, task draws,
the encounter sign, the gem, windows, name entry) stands in a centred 4:3 area scaled to the window. The title's
full-screen 4:3 pictures are letterboxed. The pixel checks pin the field at 640 by 480 (`FieldHost.OutputSize`);
`field_control_contracts` also checks a 1280 by 720 output.

The longplay's frames are 1028 by 720 and the whole frame is the screen: the screen's 320 columns at 3.2125 pixels a
column and its 240 lines at 3, so the frame's picture is stretched horizontally by a seventh against the disc's own.
The measure is the item banner's text, whose glyph cells are the disc's own font: on that scale its cells land on ours
to a pixel, while a scale of 3.0125 pixels a column (with the picture inset 35 pixels) would make them six per cent
wider than ours. The black at the frame's edges is the game's own, not the recording's.

The second command draws stage 60 from the camera that best matches the footage's first battle (longplay 536.5 s);
`--units=unit:x:y:z:yaw[:scale%[:motion part[:key]]],...` adds units (the Kobold is unit 18, Ashley unit 0). Units stand twice their
model's size, with the motion's angles negated, as the footage shows them (measured, see `BattleMotion`). Not
established yet: the rotation order, lighting, the motions' later
keys, the art some of Ashley's primitives read (page x 960, row 490), the battle camera, rules and screens.

## Field rooms

A field is chosen by number: opcode 0x0D (`field.enter`) names an event slot (-1 keeps the running one) and a field.
`gameplay/field/StageMap.cs` reads the field table from the installed `EXE/WILDARM2.EXE` (16-bit offsets in 4 KiB units
into `STG/STGMAP.BIN`); 1,179 of its 1,483 fields are rooms. Field 7 is the Withered Ruins entrance, 51 Lilka's house,
72 the T'Bok exterior and 77 its stable. How each fact was established is in the doc comments.

- `FieldRoom` is the one reader of a room: its sections, header, video memory slots and `FieldVram` (colour rows and
  LZSS pages), motion banks 0–4 (sections 4–8, see "Field actors"), models (section 17, `RoomModels`) and mesh.
- `RoomMesh`: section 19, a grid of 128-unit cells of GPU polygon records (four vertex indices, colours, texture
  coordinates with the colour table and texture page). Each primitive carries a collision attribute, the halfword
  after its third texture coordinate (0x4000 for untextured ones); bit 0x40 takes it out of the collision.
- `RoomCollision`: the room's collision is its mesh (no section holds other collision data). The ground under a
  point is the highest collidable face over it in the x–z plane (the stored winding seen from above) that is not
  wholly more than the reach above the point; no face within reach is a wall. These rules are the executable's ground
  query (service-table entry 0x58, the user's allowed last resort); 104 of the 106 rooms' header start points stand
  on it. The untextured flat "marker" faces are collision faces (wall tops, ledges).
- `RoomMarker`: section 3, the marker table (resource 203): (x, y, z, record) entries placing the slot's P2 records
  in the room (field 7: the Musketeers 60–63, the four ways out 1, 2, 4, 6, the six brazier flames 112).
- `runtime/field/FieldRoomView.cs` draws a room: one VRAM texture, a shader (`FieldRoom.gdshaderinc`) that samples it
  as the GPU does (4- and 8-bit colour tables, 15-bit texels, colour 0 transparent, texture times colour / 128, the
  four semi-transparency modes on texels with bit 15), back faces culled. Opaque untextured flat primitives are taken
  for editing markers and not drawn.
- Placed records (`scenes/field/FieldHost.Objects.cs`, `EventRecord`): an object record (kind bit 7) with a model is
  an entry of the actor table at its marker and the room view draws its section-17 model there, +0x06 instead of +0x04
  once its +0x00 flag is set (the ruins' chests: model 0 closed, 1 open; flags -1 and -2 of a running record's program
  are its +0x00 and +0x02 flags and var[10] its +0x0C item). A record with neither bit, a motion and no flags (the
  brazier flames, room bank 0's sequence 5) is a marker sprite at each of its markers, animated at two steps a game
  frame, its semi-transparent texels (clut word bit 15) added as the GPU does. A talk requests its event with flag 961,
  which the chests' routine requires.
- `scenes/field/ControlGem.cs`: the gem under the picture while the player has control, SY0.BIN picture 1's diamond
  drawn mirrored and additively, pulsing over 64 game frames. Its colour table is not found in the data: the colours
  are measured on the footage.
- Task draws are drawn by `FieldHost.TaskDrawLayer` (`scenes/field/FieldHost.Screen.cs`) as the GPU draws the
  primitives the handlers describe: a field layer under the actor sprites for draws at field points (projected with
  the field camera: `TaskFieldQuad`, `TaskDustPuff`) and a screen layer over the field and under the fade for picture
  pixels (`OverlayQuad`, `TaskPrimitive`; the 320 × 224 picture lies 8 lines down the 240-line screen). Textures come
  from the room's video memory (`IFieldRoom.Vram`) through `TaskDraw.gdshaderinc`; the texel fetch is shared with the
  room in `runtime/field/Vram.gdshaderinc`. Other kinds are not drawn yet (`TaskDrawLayer.Renders`).
- The field's 2D layer is in three places, each measured on the footage. The task draws (the handlers' GPU primitives) are
  on the picture's 224 lines and lie 8 lines down the 240-line screen: the Withered Ruins' name card's text (the
  picture's rows 98..120) shows on the screen's lines 106..129 in the footage and on 106..128 in ours. The message
  window's rectangles are on the same 224 lines but shown on the 240 lines (× 15/14, the top line the nearest and
  the height the scaled height rounded up) and a rectangle is the window's own place, its columns and its width as they
  are, the instant
  boxes (the ledge lesson's, the item banner's) like the rest: the ledge lesson's box (the rectangle (20, 152, 280, 64))
  and the truck briefing's window are both the window (20, 163, 280, 69), the window's default
  (`MessageWindow.WindowFor`), and the footage's gold border rows are at 163 and 229 with its columns at 20 and 298 in
  both (500 s and 212 s) and in the Meria square's two boxes (5645 s and 5700 s); the item banner's box (the rectangle
  (8, 12, 304, 28)) is the window (8, 13, 304, 30), its gold border's columns at 8 and 311 (365.6 s).
  The footage's picture is the whole frame, the screen's 320 columns at 3.2125 pixels a column and its 240 lines at 3:
  the item banner's text, whose glyph cells are the disc's own font, lands on our own cells to a pixel on that scale.
  The first line's cells stand 11 rows below the window's top (the footage's first ink row at 174.67 with the window's
  top at 163, 212 s, 253.5 s and 500 s) and 9.5 in the item banner (its ink row at 23 with the top at 13, 365.6 s), the
  lines 17.25 apart.
  The window's advance marker of a page with more to come is a green shard at the
  box's bottom centre, seven pixels wide and nine lines deep (the footage's rows 222 to 231 and its columns 154 to 161 in
  the truck briefing, the ledge lesson, the Tony scene and the Meria thanks), and it blinks, on for sixteen frames and
  off for sixteen (the footage's shard is on from 207.967 s to 208.183 s and off from 208.200 s to 208.450 s); a box's
  last page carries a spinning emerald instead, at the window's own bottom right (the footage's rows 210 to 220 and its
  columns 283 to 291, the Meria greeting and the truck briefing's second box; the item-get banner carries it too, at
  its columns 295 to 301 and rows 21 to 31, 365.6 s). The sprites are in the screen's own 320 by 240 grid (field 31's two
  flames and Ashley keep the footage's places and sizes).
- `runtime/field/FieldCameraRig.cs` places a Godot camera from `FieldCamera` (pitch, yaw, distance, focus) with the
  projection distance measured from footage (H = 512 on a 320-column screen). The field's 3D picture is drawn on 224
  lines and stretched to the screen's 240 (240/224 = 15/14): the retail's pictures are 1.07 taller than ours about the
  middle line, with the width the same, and with the picture drawn that way the footage's and ours want the same
  scale (1.000) and the same place. The sprites over the picture are not stretched but placed and sized in the
  screen's own 320 by 240 grid, which is where the footage has them (field 31's two flames and Ashley). The battle
  screen's picture is drawn on the same 224 lines (the retail's battle draws its 3D into a rectangle of the 320 by 224
  screen and centres the projection on it, 0x8002E0E4: the geometry offset at x + w / 2, y + h / 2, which is
  (160, 112) of the whole screen), so the footage's battle arena stands 8% taller than a 240-line draw of the same
  camera, which the 224 lines make 1.02. The world map (field 0), drawn by the same renderer, shares the picture's
  224 lines; the local longplay clips do not show it. The rooms' colours are the disc's, but the PlayStation draws into
  a 15-bit framebuffer, so every colour the retail shows is a five-bit colour (a fifth of the range, shown as
  255 / 31 of it), and our rooms are drawn into the same grid now (runtime/field/FieldRoom.gdshaderinc). It shows in
  the footage: our colours were computed without that floor, and a colour that is not floored to the grid is too
  bright in its smallest channel, so the footage's rooms were a warm tint of ours (its red 0.87 of ours, its green
  0.83 and its blue 0.53, the same in the ruins' corridor, the wake-up in field 13 and the battle's arena, where the
  geometry matches at 1.000). With the floor in place the footage's brown (71, 48, 23) is our (65, 41, 16) with the
  video's own gain of about 0.9 (the footage's white text peaks at 223 of our 255, and the sprites over the picture
  and the 2D screens keep their colours as before), and the field's checkpoints' mean SSIM against the footage rose
  from 0.7496 to 0.7736.

```sh
# Every room decodes: sections, slots, video memory, motion banks, models and mesh (headless).
godot-dotnet --headless --path . res://tests/field_room_contracts.tscn -- --install-root=/path/to/installation
# A room through the room view and camera rig, saved as a 640x480 picture. The rendering checks need a device, so
# gamescope gives them one; godot-dotnet's own --headless would take the dummy renderer and the picture would be
# empty, so it is left off here.
gamescope --backend headless -w 640 -h 480 -- godot-dotnet --audio-driver Dummy --path . res://tests/field_room_contracts.tscn -- --install-root=/path/to/installation --view=13 --focus=252,-32,144 --capture=/tmp/wa2-field13.png
# Reading aids (headless): --sections=FIELD lists the room's sections and their first bytes, --palette=FIELD its
# colour rows and a sample of its primitives' colours, --battle-light=STAGE the battle stage's own lighting.
godot-dotnet --headless --path . res://tests/field_room_contracts.tscn -- --install-root=/path/to/installation --sections=30
# --band=FIELD lists the room's textured primitives with their places, the mesh's cells and the tiles of the pages
# the room draws; --hide-clut=CLUT leaves one colour table out of the picture and --only-clut=CLUT draws that
# group alone, so a group can be found by what changes; --picture-lines=N draws the picture on N lines.
godot-dotnet --headless --path . res://tests/field_room_contracts.tscn -- --install-root=/path/to/installation --band=13
```

## Player control

`scenes/field/FieldHost.Control.cs` runs the leader under the pad once a game frame, after the tasks and the event
service, with the rules in `gameplay/field/LeaderMovement.cs`. The player has control when `FieldHost.ControlEnabled`
is set, entry 0 has started, no event runs or is queued, and no window, game screen, fade, field transition or wait holds the field;
`HasControl` reports it, so a script hand-over needs nothing more than its event ending.

- Movement: the d-pad gives one of eight screen directions, turned into the field by the camera's yaw; the direction of
  travel is the mean of the facing and the pad's, so a turn takes a frame. Walking is 4 units a game frame and the dash
  (Circle held; the dash record of `FieldWorld.Dash`, mode 1, speed 8) gains a third of a unit a frame up to 8, both
  measured on the footage (Withered Ruins, 276–316 s). Scripted dashes (player.dash, player.dash_forward) run without
  control and clear the dash mode when they end. The leader shows its running group (26) while dashing.
- Collision: the executable's thirteen probes ahead (at the step's length, 16 and 8 units, 0°, ±45°, ±90°) on the
  room's ground with a 32-unit reach, each with its face's height, attribute and tilt, and its decision over them
  (read as the user's allowed last resort; the rules are in `LeaderMovement`'s remarks): ground within 8 units on a
  face tilted 45° or less is level; the leader steps onto the probe ahead when it is level and the 16-unit probes beside
  it are not too low (each lies no more than 24 below the probe ahead, and no more than 12 below the 8-unit probe beside
  it, and each must exist), else slides 45° to the one level side, else stops at a wall; ground ahead more than 8 below
  is an edge. Actors with a box size (`FieldActor.BoxSizeX/Z`) block.
- Solids: a shown object is a solid of the room's collision only when its actor has a box: the room's record shape
  (section 2, `RecordShape`) gives it one where the record has a shape, and a script can set or clear it (slot 33's
  C0526 saves actor 42's box and clears it, C0495 gives it back). The model's own bounds give that box its size
  (`FieldHost.ObjectBox`), so the leader stands on it and walks into it. An actor with no box is walked through: the
  bakery's leaf (slot 3's record 51), which the town of Meria's scene shows in the doorway, has no box in field 186,
  and the leader walks past it into the street. The actor itself stands where the shape says: the shape's position offsets
  are added to the record's place (the retail's actor builder, 0x8005DF60), so the headquarters' third floor's door sign
  (slot 7's record 125) is 16 units north of its marker, at the door itself, and the passage to it stays clear.
- Edges and falls (`FieldWorld.LeaderState`, the field-state block's +0x5C..+0x6D): walking into an edge stops the
  leader in the "oops" state (its sound, the leaning pose, sequences 61..65 of Ashley's set); held towards the edge it
  stays, Cross jumps (an 8-frame crouch, then a leap of 8 units a frame forward while the fall speed, growing 2 a frame
  to 16, is under 8, onto the ground below, 7 frames landed), anything else lets go. Dashing into an edge jumps without
  the "oops" once the ledge lesson has set flag 1015. A pit whose floor is an untextured face (attribute 0x4000, field
  12's) is a fall out of the room: the leader falls on flailing, the screen darkens from the fall's 15th frame, and once
  half dark the room restarts with flag 966 (slot 23's init then runs entry 8, the fall into field 13), as the footage
  shows at 436.8–437.8 s.
- Scripted input: the leader's step list (opcode 0x1B on actor 0) is its input under the same rules, not a move of
  its own: each item's low nibble is a field direction, and bit 4 turns the leader without walking (slot 23's ledge
  lesson pushes Ashley against the edge through its narration, then walks her 16 frames back and turns her round).
- A script's move (opcode 0x1F): the statement handler (0x80077F20, read as the user's allowed last resort) sets the
  actor's movement mode and writes the point into the field's target block (0x8011DE10): the flag at +0x00 cleared,
  the point's world coordinates at +0x08 (x), +0x0A (y) and +0x0C (z) and its fixed-point copies at +0x10..+0x14.
  The field's control (0x8004CF9C) reads the target each frame and walks the leader by the field's own movement rules
  (0x80056278); on arrival (0x8004EEC4 and 0x8004EF28) it snaps the leader's X and Z to the target and never writes Y,
  so the leader stays on the ground under it. That matters for field 13's wake-up (slot 23 entry 68): 0x1F moves
  Ashley to (252, -16, 152) on a floor at y -32, and +0x0368C then runs a 0x1B step list (code 0x02, 2 ticks at speed
  1024 = 4 units/tick) that walks her 8 units south to (252, -32, 144). Keeping her Y on the ground lets that walk
  succeed instead of stalling in mid-air, lifting `route_wake_up` from 0.4355 to 0.5921 (0.7712 blurred, PSNR 24.80 dB).
- Camera: while not held (`FieldWorld.CameraHeld`), the focus is the leader, as the footage keeps it on screen. A new
  room starts from pitch 512, yaw 0, distance 512. The focus follows the leader while the leader moves under the
  player's control or dashes; a script's step list moves him with the camera where the script put it, because the
  footage's camera holds its view over a scripted walk (the town of Meria's square, 5641 to 5644.5 s, where the
  camera keeps the script's focus at (1232, -32, 784) while the leader walks out of the bakery to the orphans).
- Talk and touch: Cross starts the nearest talk record (an actor, or an object's marker) within 32 units and 45° of
  the facing; entering the 64-unit square around a touch record's marker starts it, on any level the record's own box
  (section 2) reaches: a touch area may stand above the ground it covers (the roof of the town of Meria: the area 118
  is 112 units above the roof's deck, its box 128 tall), and the leader's level is then within the box's height of the
  marker. The areas the leader stands in when the room loads are marked as entered, so that a room's init does
  not start them; a leader that falls into an area (the hole in the town of Meria's roof, the touch area 119) has
  entered it, and the area starts when the control comes back. Both go through
  `FieldWorld.RequestEvent` (the record's entry, the actor as the running actor). The room's actor records with a motion
  stand at their markers when a room is entered or a slot takes over (the ruins' Musketeers).

```sh
# Ashley's prologue to the ruins, then the pad: walking and dash speeds, the camera, the walls, the corridor's touch area
# with Ashley's refusal, every talk of field 7 (Musketeers 60, 61 with both answers, 63's three lines, the Health
# Official's rest) and the ledge lesson in field 13, timed against the footage. --capture=DIR (rendering display) saves
# the entrance, a walk, the talk and the lesson's box.
godot-dotnet --headless --audio-driver Dummy --path . res://tests/field_control_contracts.tscn -- --install-root=/path/to/installation
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/field_control_contracts.tscn -- --install-root=/path/to/installation --capture=/tmp/wa2-control
```

```sh
# The Withered Ruins along the longplay's route from 4:38, by the pad: fields 7, 11, 7, 10, 30, 7 (the walkway), 31, 7,
# 30, 10, 7, 12, 16 and 12, each room change checked against the footage (the way out, the field and entry point, the
# camera, the actors, the music, the transition's 8/21/8 frames), with no encounter on the way. Then the fall into field
# 12's pit and field 13 (ROUTE_FALL: the darkening, the restart, entry 8's drop onto field 13), the fallen Musketeer's
# scene (ROUTE_SCENE 68: its windows, the thrown knife, the switch and the rising gate), the ledge's "oops" lesson and a
# jump down (ROUTE_LEDGE, ROUTE_JUMP), field 14's chest, field 13 again and field 15, walked until its first random
# encounter stops the field (BATTLE_STOP). In field 31 the flames' rate is checked and the chest is opened as the footage does (ROUTE_CHEST_OK:
# the item, its flag, the open model, the gem gone during the event). --capture=DIR (rendering display) saves each room
# as it is entered and checks field 31's flames, chest and gem from pixels against the footage (ROUTE_OBJECT_PIXELS_OK).
godot-dotnet --headless --audio-driver Dummy --path . res://tests/field_route_contracts.tscn -- --install-root=/path/to/installation
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/field_route_contracts.tscn -- --install-root=/path/to/installation --capture=/tmp/wa2-route
```

## Field actors

Field characters are 2D sprites made of textured quads, not 3D models; an actor looks like whatever motion it plays,
so a motion number (`bank × 1000 + sequence`, the number opcodes 0x1A and 0x1B and the actor records use) picks the
character and its pose. The decoders are in `gameplay/field/`; how each fact was established is in their doc comments.

- `SpriteSet`: the motion format. Sequences of keys (frame and duration in 30 Hz game frames, bit 15 of the duration
  holds the last key), frames of parts, and 16-byte parts (texel origin, colour table, size, texture page or cel,
  four signed corner offsets from the foot point; mirrored poses are stored mirrored). Keys switch whole frames.
- `CharacterRecord`: `SYS/CH0.BIN`, nine records of 0x21000 bytes loaded at 0x801D8000: seven shared sets, the
  party's palettes, the cels and the character's own set. Records 0, 1 and 2 are Ashley, Brad and Lilka.
- `FieldRoom` (see "Field rooms"): an `STG/STGMAP.BIN` room's video memory slots, colour rows (section 20) and LZSS
  pages (21 on), drawn into `FieldVram`, and its motion banks 0–4 (sections 4–8), which hold the room's NPCs (field 7's bank 1: the
  ruins' kidnappers, Tony and the Musketeers, sequences 99–103 the Musketeer standing; field 77's bank 1: the T'Bok
  villagers, Merrill and the dog, as a puppy and grown; its bank 4: Brad, Ashley, Lilka and Tim as NPCs).
- `ActorMotionBanks` resolves a motion: banks 0–4 the room's, 10–16 the character record's shared sets, 19 the
  leader's own set. `SpriteMotionClock` plays a sequence.
  A motion the room’s bank does not hold is the retail’s own data naming one (the Guild Galad Master’s motion 1103 in field 568, whose bank 1 holds 100 sequences): the retail reads past the set’s sequences there, and the actor shows no picture for it.
- `scenes/field/ActorSprite.cs` draws a frame as the GPU does (two affine triangles per part, no filtering, colour
  0 transparent, first part on top, optionally mirrored) at its foot point; `FieldActors` owns the clocks and hands it
  the frame.

```sh
# Every sprite set of the installation decodes, every part draws and every sequence plays (headless).
godot-dotnet --headless --path . res://tests/actor_sprite_contracts.tscn -- --install-root=/path/to/installation
# Ashley and a Musketeer of the Withered Ruins playing motions, for comparison with the footage.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/actor_sprite_view.tscn -- --install-root=/path/to/installation --capture=/tmp/wa2-actors
```

## License

AGPL-3.0-only. See [LICENSE](LICENSE). Wild Arms 2 is © Sony Interactive Entertainment; this project contains none
of its data.
