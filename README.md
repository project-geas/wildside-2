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
  `.Slots00-29.cs` to `.Slots90-119.cs` (slot-specific state, in slot order). A running handler with no behaviour is a
  fault. `--task-handlers=FILE` on the gate writes every slot's handler table with fingerprints. The rest of each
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
  WILDARM2.EXE (`formats/StageArchive.cs`). An image is a table of block addresses, then banks (`SShd` header and
  PS-ADPCM samples, `SoundBank`) and sequences (`SSsq`, `SoundSequence`), plain or LZSS-compressed in sets of up to
  four. Sound-effect banks carry effect scripts (`SoundEffect`).
- `runtime/sound/SoundDriver.cs` hosts the driver: its entry points (start, bank load, sequence open/start/stop/volume,
  effect play/stop, tick), the host routines the sandbox answers, and the tick, once per NTSC vertical blank
  (59.817 Hz) as the game's VSync callback ticks it. The driver counts tempo in 60 Hz ticks, so pieces play 0.3%
  slower than their tempo marks, as in footage. Its 44.1 kHz stereo goes to an `AudioStreamGenerator`; with the
  Dummy audio driver it keeps time with the game instead. The driver's SPU transfer is answered by the host (see the
  class remarks).
- `runtime/sound/FieldSound.cs` is the game's sound layer for the field host: the resident sounds (SYSSND.BIN), 0x22's
  loads (G+0x0A effects, G+0x08 music, with the game's RAM and SPU layout), 0x1C (an effect table entry; option 0x04
  the field effects, none the resident ones, 0x02 stop) and 0x1D (0x001000 and 0x010000 half and full volume, 0x020000
  stop, otherwise play track (low byte), from the field's music entry with 0x040000 or the resident set without).
- The title plays TIT.BIN's theme once on the title screen, on the same driver (OPENING.EXE links an identical copy).
- Not played yet: the IXA XA streams (16 files × 8 channels of 37.8 kHz stereo; 0x1D's 0x080000), the second music
  of 0x8011A548, 0x1C's option 0x10 table and the title's menu sound effects.

```sh
# Every sound image decodes (banks, programs, regions with each sample's ADPCM blocks, effect scripts, sequences) and
# fits where the game places it; the retail driver plays the ruins theme, which loops as in footage; the field seam
# loads, plays, moves and stops. --render-dir=DIR saves 30 s WAVs of the ruins and title themes.
godot-dotnet --headless --audio-driver Dummy --path . res://tests/sound_contracts.tscn -- --install-root=/path/to/installation
```

## License

AGPL-3.0-only. See [LICENSE](LICENSE). Wild Arms 2 is © Sony Interactive Entertainment; this project contains none
of its data.
