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
WILDARM2.EXE) is the title sequence's result, and the field takes over with that slot. Load reads the card in slot 1, asks which of
its saved games to load and goes on in the field with the saved game's slot and state. The title, menu and
character select match retail footage.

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
# The title driven with pad input: blinking PUSH START BUTTON, menu movement, settings and return, the new game
# question, the movie and its skip, and CHARACTER SELECT: ring turns and the choice of each character's prologue.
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
  the field effects, none the resident ones, 0x02 stop) and 0x1D (0x001000 and 0x010000 half and full volume, 0x020000
  stop, otherwise play track (low byte), from the field's music entry with 0x040000 or the resident set without). It
  is the field's `IFieldSound`: 0x22's wait ends once its loads complete, 0x0E -18 asks the driver's sequence state
  (0x800EAB84, bit 0) of the second music, and a 0x0D room entry, as the game's main loop does (0x8002AD88), loads
  the entries G+0x08 and G+0x0A name where they changed and replays the current music (the last 0x1D that played a
  track) unless it still plays. Ashley's prologue so starts the truck theme in its first room and the ruins theme at
  field 7.
- The title plays TIT.BIN's theme once on the title screen, on the same driver (OPENING.EXE links an identical copy).
- Not played yet: the IXA XA streams (16 files × 8 channels of 37.8 kHz stereo; 0x1D's 0x080000), the second music
  of 0x8011A548, 0x1C's option 0x10 table and the title's menu sound effects.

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
  1060.5 s and Marina's in the main game's opening at 5569 s). OK stores the name in `FieldWorld.CharacterNames` or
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

## Battles on the field

A battle stops the field (`FieldHost.Battle`, `scenes/field/FieldHost.Battle.cs`): the field no longer steps, and
`FIELD_BATTLE` names the slot and offset (scripted), the field, the battle stage, the formation with its level and its
enemies by name. The field scene then opens the battle screen over the stopped field (`scenes/battle/BattleScreen.cs`),
which plays the fight with the party's commands and the enemy's turn, and gives the battle its end (the victory's
spoils, the defeat's `Continue` and its Gimel Coins). The field checks report the battle's start as `BATTLE_STOP`.

- Opcode 0x1E (u8 stage, s16 formation, u8 mode) is a scripted battle: `BattleRequest`, with the stage the battle
  setup's +0x08 and the mode (not established) its +0x0A.
- `gameplay/battle/EnemyFormation.cs`: WILDARM2.EXE's 705 formations of 6 bytes at 0x80024B8C (a 10-bit level, two
  9-bit battle unit ids with 3-bit counts, an arrangement byte). `gameplay/battle/EnemyNames.cs`: the enemies' names,
  SYS/MENU.OVR's Monster Card list (unit 12 + i).
- Random encounters (`gameplay/field/EncounterTable.cs`, `gameplay/field/Encounters.cs`): a room's section 16 holds
  six groups of eleven formations with a weight each, the battle stage (−1: no encounters) and the chance. The leader's
  steps raise a distance (10 a walking game frame, 15 dashing); past a threshold (300 in a new game, then 450; 900 after
  a battle) rand() % 100 is tried against the chance (8% in the Withered Ruins), which grows by 15% with every miss. A
  hit chooses a group by weight and a formation, and shows the "!": red (forced, the battle two game frames later) or
  white (cancellable; 30 frames; the cancel press is not implemented). The leader stands while it shows. The rules were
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
  at any key. When a key is shown is not established yet.

- `scenes/battle/BattleScreen.cs`: when a battle stops the field, the field scene opens the battle screen: the
  battle's stage with the party and the formation's enemies standing where the footage's first battle has them, each
  looping its first motion one key a game frame (not established), and the party member's command window
  (`BattleWindow`: the marble window, the command icons from SY0 in colour tables 82–86, the name, HP and FP). The 3D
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
numbers understate the game by that much. The post-Kalivos camp (slot 70's field 253) is the clearest case: the scene
matches the footage (the same actors and props, the ground's spatial spectrum the same, the picture correlated at 0.75
over the ground), and a Gaussian blur of two pixels on both sides takes its score from 0.30 to 0.48. What is left there
is the camera: our picture is five to fifteen per cent smaller than the footage's, the near ground twelve pixels too
high and the cliff fourteen too low, as a camera a little further away would put it.

The longplay has the main game's opening in it, in its 90th to 102nd minute (the part is
`test-results/longplay/video/longplay_90_102_meria.mp4`): the `Town of Meria` card over the town's square (5526 s),
the name entry for the innkeeper's daughter Marina (5569 s), the wake-up in Baker's room (5600 s), the inn's rooms,
and the town itself, where the orphans ask for the favour (5680 s) and the player goes up to the roofs for the
kitten (5760 s). The manifest's checkpoints for it (`meria_name_entry`, `meria_boule_bedroom`,
`meria_common_room`, `meria_town_card` and `meria_town_orphans`) compare our captures with the footage: the wake-up
in Baker's room scores 0.73 and the name entry 0.52, and the town's square and the common room score lower (0.15 and
0.31), because the footage's camera is on the leader and ours stands a little further away, and because the player
in the footage is a step or two from where ours is when the scene plays.

## Resolution and aspect ratio

Every screen renders at the window's pixel size times the render scale (the engine's DisplaySettings), not at 640 by
480 stretched. The field and the battle fill the window at any aspect ratio: the 3D keeps the original screen's
height, so wider windows see more at the sides, and everything laid out on the original screen (sprites, task draws,
the encounter sign, the gem, windows, name entry) stands in a centred 4:3 area scaled to the window. The title's
full-screen 4:3 pictures are letterboxed. The pixel checks pin the field at 640 by 480 (`FieldHost.OutputSize`);
`field_control_contracts` also checks a 1280 by 720 output.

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
  window's rectangles are on the same 224 lines but shown on the 240 lines (× 15/14): the ledge lesson's box (the
  rectangle (20, 152, 280, 64)) is at the screen's lines 163..229.5 in the footage (494.5 s) and the truck briefing's
  window's gold border's top row is at line 163 (212 s), which is the widened rectangle (10, 163, 300, 68) and the
  window's default (`MessageWindow.WindowFor`). The sprites are in the screen's own 320 by 240 grid (field 31's two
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
# A room through the room view and camera rig, saved as a 640x480 picture.
gamescope --backend headless -w 1280 -h 960 -- godot-dotnet --audio-driver Dummy --path . res://tests/field_room_contracts.tscn -- --install-root=/path/to/installation --view=7 --focus=288,-16,160 --capture=/tmp/wa2-field7.png
# Reading aids (headless): --sections=FIELD lists the room's sections and their first bytes, --palette=FIELD its
# colour rows and a sample of its primitives' colours, --battle-light=STAGE the battle stage's own lighting.
godot-dotnet --headless --path . res://tests/field_room_contracts.tscn -- --install-root=/path/to/installation --sections=30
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
- Camera: while not held (`FieldWorld.CameraHeld`), the focus is the leader, as the footage keeps it on screen. A new
  room starts from pitch 512, yaw 0, distance 512.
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
