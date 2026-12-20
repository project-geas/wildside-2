// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Field scene control: halting the event (0x02), game screens and modes (0x16, 0x27), actors (0x17, 0x18, 0x1F),
/// battle requests (0x1E), markers (0x20), scene objects (0x23, 0x24, 0x25) and world objects (0x29).
/// </summary>
/// <remarks>
/// <b>How these were established.</b> Data inspection fixed the operand layouts and the values' ranges; the retail
/// statement handlers (table at EXE 0x800EB920, read as the user's allowed last resort) settled what each one does and
/// whether the script waits. A handler that returns "continue next frame" is compiled with a one-tick delay after its
/// command; one that holds the event scripts until the game answers is an awaited command.
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x02: ends the event at once, from any subroutine depth.
    /// </summary>
    /// <remarks>
    /// <b>Code</b>: the handler clears the script pointer, the call depth and the "event running" bit, like 0x00 at the
    /// top level, but without returning through the subroutine stack. <b>Data</b>: 24 sites in 15 slots, 23 of them
    /// right after a 0x01 call (a scene's last subroutine, then the end of the event).
    /// </remarks>
    [EventOpcode(0x02, "halt")]
    private void Halt() => End();

    /// <summary>
    /// 0x16: opens game screen var[0] with parameters var[1], var[2], var[3] (<see cref="SystemScreen"/>) and waits
    /// until it closes. Screen 9 is the chapter-end save request instead: the script does not wait.
    /// </summary>
    /// <remarks>
    /// <b>Data</b>: all 148 sites set var[0..3] just before. var[0] = 7 follows the Memory Service menu ("Save my
    /// game.", slot 1 +0x16B7); var[0] = 3 follows "Pick the level of spell to create" with the chosen level in var[2];
    /// 0, 1, 2, 4, 8 and 10 are other screens not identified yet; var[0] = 9 ends a chapter (slot 70 +0x1732, before
    /// the save screen the footage shows after Ashley's prologue, 1745.9). <b>Code</b>: the handler reads var[0]; for 9
    /// it raises the same request as 0x27 with 9999 and continues next frame; otherwise it starts the screen and holds
    /// the event scripts until the screen ends.
    /// </remarks>
    [EventOpcode(0x16, "system.screen")]
    private void OpenScreen()
    {
        Emit(new Instruction(static world =>
        {
            var screen = new SystemScreen(world.Variables[0], world.Variables[1], world.Variables[2], world.Variables[3]);
            if (screen.Kind == SystemScreen.ChapterSave)
                return new EventCommand(static (IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.RequestChapterSave());
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) => stage.OpenSystemScreen(screen, receipt), OwnsCompletion: true);
        }));
        Emit(new Instruction(FlowOperation.Delay, static world => world.Variables[0] == SystemScreen.ChapterSave ? 1 : 0));
    }

    /// <summary>0x17 s16 actor: shows actor <c>actor</c>, adding it to the field when it is not there.</summary>
    /// <remarks>See <see cref="ShowOrHide"/>.</remarks>
    [EventOpcode(0x17, "actor.show")]
    private void ShowActor() => ShowOrHide(shown: true);

    /// <summary>0x18 s16 actor: hides actor <c>actor</c>.</summary>
    /// <remarks>See <see cref="ShowOrHide"/>.</remarks>
    [EventOpcode(0x18, "actor.hide")]
    private void HideActor() => ShowOrHide(shown: false);

    /// <summary>
    /// The one decoder of opcodes 0x17 and 0x18, which share one retail handler that tests its opcode.
    /// </summary>
    /// <remarks>
    /// <b>Code</b>: actor 0 is the player (0x17 sets, 0x18 clears its shown bit); -1 is the actor running the script;
    /// any other number names an actor by its model number, and 0x17 adds the actor to the field when none has it. When
    /// flag 964 is set, every non-zero actor number is replaced by the low 16 bits of var[13] first. <b>Data</b>: 0x17
    /// 3,135 sites, 0x18 2,772; 0x18 0xFFFF (self) is common after a scene (349 sites).
    /// </remarks>
    private void ShowOrHide(bool shown)
    {
        int number = S16();
        Emit(new Instruction(world =>
        {
            int id = number != 0 && world.Flags[964] != 0 ? (short)world.Variables[13] : number;
            var actor = id switch { 0 => EventActor.Leader, -1 => EventActor.Current, _ => EventActor.WithId(id) };
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.ShowActor(actor, shown));
        }));
    }

    /// <summary>
    /// 0x1E u8 stage, s16 formation, u8 mode: starts a battle with enemy formation <c>formation</c> on battle stage
    /// <c>stage</c> (<see cref="BattleRequest"/>) and continues next frame, when the battle has taken over.
    /// </summary>
    /// <remarks>
    /// <b>Code</b> (read as the allowed last resort): the handler, 0x80077EA0, passes its operands to the formation loader
    /// 0x800747B0 (formation, stage, group 0, mode), which unpacks record <c>formation</c> of WILDARM2.EXE's table at
    /// 0x80024B8C (<see cref="Battle.FormationTable"/>: a level, two enemy kinds and their counts) into the battle setup at
    /// 0x8011A690 with the stage at +0x08 and the mode at +0x0A, then sets bit 0x20 of the game state word 0x800F5F1C,
    /// the bit the random encounters set when their battle starts (<see cref="Field.EncounterState"/>). The first operand
    /// is so the stage the encounter tables give their rooms' battles (60 in the Withered Ruins); the loader stores it as
    /// a byte, so it is read unsigned (0x8E is stage 142). <b>Data</b> (113 sites in 52 slots): <c>1E 40 46 00 00</c> and
    /// <c>1E 40 47 00 00</c> (stage 64, formations 70 and 71) in slots 26 and 118; elsewhere a stage of 3..142 with its
    /// own formation, mostly with mode 1 (bosses, by the formations' single enemies and high levels). The mode is not
    /// established. Not verified against footage of a scripted battle yet.
    /// </remarks>
    private readonly List<BattleRequest> _battles = new();
    /// <summary>The scripted battles (opcode 0x1E) compiled so far.</summary>
    public IReadOnlyList<BattleRequest> Battles => _battles;

    [EventOpcode(0x1E, "battle.request")]
    private void RequestBattle()
    {
        int at = _at;
        int stage = U8(), formation = S16();
        var request = new BattleRequest(stage, formation, U8(), Slot.Index, at);
        _battles.Add(request);
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.RequestBattle(request))));
        Emit(new Instruction(FlowOperation.Delay, 1));
    }

    /// <summary>
    /// 0x1F s16 actor, s16 x, s16 y, s16 z: sends an actor to a field point (<see cref="GuidedMove"/>); the script does
    /// not wait (232 of 237 sites are followed by the 0x0E wait 0xFFF0).
    /// </summary>
    /// <remarks>
    /// <b>Code</b> (the statement handler, 0x80077F20, read as the user's allowed last resort): actor 0 is the player
    /// and -1 the running actor; another negative number reads the actor number from var[20 + n]. A coordinate of -3
    /// reads var[0], var[1] or var[2] (low 16 bits), -1 keeps the actor's own and -2 takes the player's. The handler
    /// sets the actor's movement mode (byte +0x48 of its record: 2, the guided move) and writes the point into the
    /// field's target block (0x8011DE10): the flag at +0x00 cleared, the point's world coordinates at +0x08 (x),
    /// +0x0A (y) and +0x0C (z) and its fixed-point copies at +0x10..+0x14.
    /// <para><b>The arrival</b> (the field control, 0x8004CF9C, and the actor's own update, 0x8005F1FC): the field
    /// reads the target's x and z each frame, and the difference between the actor's place and the target's is
    /// multiplied by the frame's step; when that product is not positive the actor is put exactly on the point
    /// (0x8004EEC0 and 0x8004EF28 write the target's coordinates into the actor's position) and the target's flag is
    /// cleared, which is what the 0x0E wait -16 waits for. The two axes are settled on their own: the x is checked
    /// and written first (0x8004EEC4), then the z (0x8004EF28), each against the target's own value, and neither
    /// writes the actor's y. So the move ends on the point, not short of it, and the actor keeps the height of the
    /// ground it stands on: field 13's wake-up (slot 23 entry 68) moves Ashley to (252, -16, 152) on a floor at
    /// y -32, and +0x0368C then runs a 0x1B step list (code 0x02, 2 ticks at speed 1024 = 4 units/tick) that walks her
    /// 8 units south to (252, -32, 144), the place the footage has her (the longplay at 493 s).</para>
    /// <para><b>The step</b> (the same routine, 0x8004DA0C and 0x8004DA40): the frame's step for each axis is the
    /// target block's words at -0x21E8 and -0x21E4, which opcode 0x19's speed sets. The arrival test is therefore
    /// <c>step × (actor − target) ≤ 0</c> on each axis: the axis is settled when the step covers the rest of the
    /// distance, and it is then written to the target exactly.</para>
    /// <b>Data</b>: 219 sites move the player (<c>1F 00 00 C0 00 D0 FF EF 01</c>); <c>1F 00 00 FD FF FD FF FD FF</c>
    /// takes the point from var[0..2].
    /// </remarks>
    [EventOpcode(0x1F, "actor.move")]
    private void MoveActor()
    {
        short actor = S16(), x = S16(), y = S16(), z = S16();
        Emit(new Instruction(world =>
        {
            var mover = actor switch
            {
                0 => EventActor.Leader,
                -1 => EventActor.Current,
                < -1 => EventActor.WithId((short)world.Variables[20 + actor]),
                _ => EventActor.WithId(actor),
            };
            var move = new GuidedMove(mover, Axis(world, x, 0), Axis(world, y, 1), Axis(world, z, 2));
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.StartGuidedMove(move));
        }));
    }

    /// <summary>
    /// One coordinate operand of 0x1F and 0x29: -1 keeps the axis, -2 takes the leader's, -3 (0x1F only) reads var[0],
    /// var[1] or var[2] for the axis (low 16 bits); anything else is the coordinate.
    /// </summary>
    private static ActorCoordinate Axis(FieldWorld? world, short value, int axis) => value switch
    {
        -1 => ActorCoordinate.Keep,
        -2 => new ActorCoordinate(ActorCoordinateKind.Leader),
        -3 when world != null => new ActorCoordinate(ActorCoordinateKind.Value, (short)world.Variables[axis]),
        _ => new ActorCoordinate(ActorCoordinateKind.Value, value),
    };

    /// <summary>
    /// 0x20 s16 marker, s8 use: uses a marker of the room's marker table (<see cref="FieldMarker"/>). Marker -1 reads the
    /// marker number from var[13]; use 1 focuses the camera on it, use 2 takes the player's position, anything else
    /// sets the field's point request with var[20].
    /// </summary>
    /// <remarks>
    /// <b>Code</b>: the handler looks the marker up in game resource 203 (eight-byte records: x, y, z, number); use 1
    /// writes the camera focus, the others call the routine that stores a point request (x, y, z, value). <b>Data</b>:
    /// 93 sites, all in slot 0: <c>20 FF FF 01</c> (46), <c>20 FF FF FF</c> (46) and <c>20 FF FF 02</c> (1). What the
    /// point request does is not established.
    /// </remarks>
    /// <summary>
    /// 0x28 u8 code: ends a communicator call (System's Call): the field status bit 0x100 (0x800F5F14) that the
    /// communicator's module waits for to hang up, and the code kept at gp+0x486 (0x8007888C). The program goes on.
    /// Only the communicator's program (<c>RetailContent.Communicator</c>) uses it.
    /// </summary>
    [EventOpcode(0x28, "call.end")]
    private void EndCall()
    {
        int code = U8();
        Effect(world => world.CallEnded = code);
    }

    [EventOpcode(0x20, "marker")]
    private void UseMarker()
    {
        short marker = S16();
        int use = (sbyte)U8();
        Emit(new Instruction(world =>
        {
            int number = marker == -1 ? (short)world.Variables[13] : marker;
            var used = use switch
            {
                1 => new FieldMarker(number, FieldMarkerUse.Camera, 0),
                2 => new FieldMarker(number, FieldMarkerUse.PlayerPoint, 32),
                _ => new FieldMarker(number, FieldMarkerUse.Point, world.Variables[20]),
            };
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.UseMarker(used));
        }));
    }

    /// <summary>0x23 s16 object, u16 rate: sets a scene object's animation rate (<see cref="ObjectAnimationRate"/>).</summary>
    /// <remarks>
    /// <b>Code</b>: the handler finds the scene object whose number is <c>object</c> and stores the rate in its
    /// animation player. <b>Data</b>: 15 sites, always rate 0x0800 and always followed by 0x24 on the same object
    /// (<c>23 78 01 00 08</c>, <c>24 78 01 80 01</c>).
    /// </remarks>
    [EventOpcode(0x23, "object.rate")]
    private void SetObjectRate()
    {
        var rate = new SceneObjectRate(S16(), U16());
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.SetSceneObjectRate(rate))));
    }

    /// <summary>
    /// 0x24 s16 object, u8 clip, u8 repeat: plays a clip on a scene object (<see cref="SceneObjectAnimation"/>). Bit 7 of the
    /// clip byte selects the shared set of 0x25.
    /// </summary>
    /// <remarks>
    /// <b>Code</b>: with bit 7 the clip is taken from the shared animation buffer 0x25 loads, otherwise from the
    /// object's own clips; the repeat byte goes to the animation player. <b>Data</b>: 110 sites; objects 0, 1, 4, 9, 10, 11
    /// and 0x156..0x1B3, clips 0x80..0x87 (shared), 0x01 and 0x06 (own), repeat 0 or 1.
    /// </remarks>
    [EventOpcode(0x24, "object.animate")]
    private void AnimateObject()
    {
        short target = S16();
        byte clip = U8();
        var animation = new SceneObjectAnimation(target, clip & 0x7F, (clip & 0x80) != 0, U8());
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.PlaySceneObjectAnimation(animation))));
    }

    /// <summary>0x25 u8 set: loads shared animation set <c>set</c> (game resource 1255 + set) and continues next frame.</summary>
    /// <remarks>
    /// <b>Code</b>: the handler loads resource 1255 + set into the shared animation buffer that 0x24 reads with bit 7.
    /// <b>Data</b>: 37 sites, sets 0..0x1A; it follows a 0x1E battle request (<c>1E 53 4D 01 01</c>, <c>25 07</c>) or a
    /// wait, and is followed by the 0x0E wait 0xFFEC.
    /// </remarks>
    [EventOpcode(0x25, "animation.load")]
    private void LoadAnimations()
    {
        int set = U8();
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.RequestSharedAnimations(set))));
        Emit(new Instruction(FlowOperation.Delay, 1));
    }

    /// <summary>
    /// 0x27: leaves the field for the game mode var[1] names, and continues next frame. 9999 is the chapter-end save
    /// request (as 0x16 with screen 9); 9998 switches the scenario to var[0] with var[2] as its leader; 9997 asks for
    /// mode 1000, the title screen; any other value is the mode itself.
    /// </summary>
    /// <remarks>
    /// <b>Data</b>: 73 sites, 62 of them in the same place in their slots after <c>var[52] = 1</c>: after the Memory
    /// Service's "Do you want to continue your game?" (slot 1 +0x1873) the answer "No" sets var[1] = 9997 (or 999 when
    /// flag 1018 is set) and runs 0x27: the game returns to the title screen. Slot 0 uses 700, slots 115 and 119 use 999
    /// and 998; slot 49 uses 9998 with var[0] = var[2] = 0. <b>Code</b>: the handler stores the mode in the field's
    /// transition request (9997 as 1000), raises the chapter request for 9999, and for 9998 sets the scenario index and
    /// that scenario's leader before requesting the switch.
    /// </remarks>
    [EventOpcode(0x27, "game.mode")]
    private void LeaveForMode()
    {
        Emit(new Instruction(static world =>
        {
            int request = world.Variables[1];
            if (request == 9999) return new EventCommand(static (IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.RequestChapterSave());
            if (request == 9998)
            {
                int scenario = (ushort)world.Variables[0];
                world.SwitchScenario(scenario, (sbyte)world.Variables[2]);
                return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.SwitchScenario(scenario));
            }
            int mode = request == 9997 ? 1000 : (short)request;
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.RequestGameMode(mode));
        }));
        Emit(new Instruction(FlowOperation.Delay, 1));
    }

    /// <summary>
    /// 0x29 s8 index, s8 shown, s16 x, s16 y, s16 z, s8 heading: shows world object <c>index</c> at a point, or hides
    /// it (<see cref="WorldObject"/>). For object 1 it also sets flag 532 to <c>shown</c>.
    /// </summary>
    /// <remarks>
    /// <b>Code</b>: the handler writes a three-entry table of world objects (shown byte, heading × 256, x, y, z; -1
    /// keeps a value, -2 takes the player's coordinate) and, for entry 1, sets or clears flag 532. A negative shown
    /// byte makes the retail handler stop after two bytes; no site does that, so it is rejected. <b>Data</b>: 48 sites
    /// in 11 slots, coordinates in the thousands (<c>29 01 01 48 39 F0 FE 40 2B 04</c>), headings 0, 4, 8, 0x0C, 0x0E
    /// (quarter and eighth turns).
    /// </remarks>
    [EventOpcode(0x29, "world.object")]
    private void PlaceWorldObject()
    {
        int index = (sbyte)U8();
        int shown = (sbyte)U8();
        if (shown < 0) throw Fail(EventFault.BadOperand, $"0x29 with a negative shown byte {shown} has a shorter retail form that no script uses");
        short x = S16(), y = S16(), z = S16();
        if (x == -3 || y == -3 || z == -3) throw Fail(EventFault.BadOperand, "0x29 has no -3 coordinate form");
        var placement = new WorldObject(index, shown != 0, Axis(null, x, 0), Axis(null, y, 1), Axis(null, z, 2), (sbyte)U8());
        if (index == 1) Effect(world => world.Flags[532] = shown);
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.PlaceWorldObject(placement))));
    }
}
