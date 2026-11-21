# Project Wild 2

Project Wild 2 is a clean-room reimplementation of Wild Arms 2 on the shared C#
[wol-engine](https://github.com/RakuenSoftware/wol-engine), with independently written code and content read from
the player's own verified discs.

**You need your own US copy of Wild Arms 2 (both discs).** On first run the game asks for each disc's image
(BIN/CUE), checks every file it reads against the retail US discs, and copies the files byte for byte. Without
verified discs it does not start. Modified, patched or other-region discs are rejected. CHD images must be
converted first (`chdman extractcd -i disc.chd -o disc.cue`).

## Current state

Disc verification and installation are done. Both discs report the volume `WILDARMS2`; they are told apart by their
boot lines (`SCUS_944.84`, `SCUS_944.98`). Each disc's 40 files (21 data files, 16 IXA streams and 3 STR movies)
are verified and kept in `disc1/` and `disc2/`. A disc chosen in the wrong place is named as such. Once installed, the
game plays the opening movie from disc 1 (Start skips it) through wol-engine's native STR player, which reads the
installed raw sectors directly. The title screen follows: its 640 by 480 picture, the blinking PUSH START BUTTON
sprite and the menu's letters are decoded from disc 1's OPENING.EXE (LZSS-compressed pictures with their palette).
Start opens the menu: NEW GAME, CONTINUE and an added SETTINGS, which opens the shared engine's display and graphics
panel and a master volume. NEW GAME and CONTINUE go no further yet. PUSH START BUTTON's place and blink rate and the
menu's place, size and colours have not been compared with the retail game yet.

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
# The title driven with pad input: movie skip, blinking PUSH START BUTTON, menu movement, settings and return.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --fixed-fps 60 --audio-driver Dummy --path . res://tests/title_contracts.tscn -- --install-root=/path/to/installation --capture=/tmp/wa2-title
```

## License

AGPL-3.0-only. See [LICENSE](LICENSE). Wild Arms 2 is © Sony Interactive Entertainment; this project contains none
of its data.
