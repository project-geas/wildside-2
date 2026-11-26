// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Actors and the leader: field entry (0x0D), actor setup (0x19), motions (0x1A) and step lists (0x1B).
/// </summary>
/// <remarks>
/// <para><b>Actor state.</b> <see cref="FieldWorld"/> owns the actors' state (<see cref="FieldWorld.Actors"/>, the
/// <see cref="FieldWorld.Leader"/>), which the native actor routines also read and write; every actor operand is an
/// <see cref="EventActor"/> resolved by <see cref="FieldWorld.Actor(EventActor)"/>. 0x19 updates that state and then
/// tells the stage; motions and step lists run over time on the stage, which moves the world's entries.</para>
/// <para>None of these block: each hands its command to the stage and the script runs on in the same tick; scripts wait for
/// the results with opcode 0x0E (see <see cref="Wait"/>). The operand layouts and their effects were established from
/// the game's code (the statement handlers and the actor routines they call), as the user allows when data and
/// footage cannot settle them; the retail data is consistent with every rule below. No code was translated: the
/// commands are typed descriptions of the effects.</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x0D s16 slot, s16 field, s16 x, s16 y, s16 z, s8 facing: the leader enters a field. A slot of -1 keeps the
    /// running event slot; otherwise that slot's programs take over (<see cref="FieldEntry.Slot"/>). A field of -1
    /// places the leader in this field; otherwise the field (map) is loaded with the leader at the position (3,466 of
    /// 3,477 uses load a field). A coordinate of -2 takes the remembered one (see <see cref="ActorCoordinateKind.Remembered"/>).
    /// A facing of -1 keeps the leader's; otherwise its low seven bits are a direction (the handler restores a
    /// remembered facing for -2, which no script uses, so that is rejected). A position whose axes are all 0 or -2
    /// makes the instruction do nothing (one retail use, at (0, 0, 0)).
    /// </summary>
    /// <remarks>
    /// The first operand was read as a "variant" handed to the field loader; it is the event slot. Slot 70 (Ashley's
    /// prologue) enters (23, 7) at +0x1E1F after the camp briefing, and the footage then shows the Withered Ruins, slot
    /// 23's scenes, in field 7 (longplay 4:38); it enters (72, 254) at +0x22BC, and slot 72 holds the scenes the footage
    /// shows next; its other entries keep the slot (-1) and change field (252 the truck outside, 249 inside, 253 the
    /// camp). The prologue start table pairs slot 70 with 252, the field of its first 0x0D.
    /// <para>The script waits until the field has loaded: a room change on a shown field first fades the screen out
    /// (the stage's field transition, see FieldHost.Transition.cs), and the instruction after a 0x0D already acts in the
    /// new room (slot 70 +0x185D places actors there).</para>
    /// </remarks>
    private readonly List<(int Slot, int Offset, int To, int Field)> _handOvers = new();
    /// <summary>The hand-overs to another slot (opcode 0x0D) compiled so far.</summary>
    public IReadOnlyList<(int Slot, int Offset, int To, int Field)> HandOvers => _handOvers;

    [EventOpcode(0x0D, "field.enter")]
    private void EnterField()
    {
        int at = _at;
        short slot = S16(), field = S16(), x = S16(), y = S16(), z = S16();
        sbyte facing = (sbyte)U8();
        if (slot >= 0 && slot != Slot.Index) _handOvers.Add((Slot.Index, at, slot, field));
        if (facing == -2) throw Fail(EventFault.BadOperand, "0x0D restores a remembered facing");
        if (field < -1) throw Fail(EventFault.BadOperand, $"0x0D field {field}");
        if (x is 0 or -2 && y is 0 or -2 && z is 0 or -2) return;
        ActorCoordinate Axis(short value) => value == -2 ? new ActorCoordinate(ActorCoordinateKind.Remembered) : new ActorCoordinate(ActorCoordinateKind.Value, value);
        var entry = new FieldEntry(slot < 0 ? null : slot, field == -1 ? null : field, Axis(x), Axis(y), Axis(z),
            facing == -1 ? ActorFacing.Keep : new ActorFacing(ActorFacingKind.Direction, facing & 0x7F));
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) => stage.EnterField(entry, receipt), OwnsCompletion: true)));
    }

    /// <summary>
    /// 0x19 s16 actor, s16 x, s16 y, s16 z, s8 facing, s16 speed, s8 behaviour: sets up an actor. Actor 0 is the
    /// leader, -1 the running actor, and any other id every actor with that id. A coordinate of -1 is kept; for a
    /// field actor -2 takes the leader's. For a field actor the facing is a mask 0..15 (see
    /// <see cref="ActorFacing.FromMask"/>); for an id, -2 clears it and other negatives keep it, while for the running
    /// actor the handler would look a negative value up as a mask, which no script does, so it is rejected. For the
    /// leader the facing is a raw direction (-1 keeps it). A speed or behaviour of -1 is kept. Data: field actors use
    /// only masks 0..10, -1, -2 and one -18; the leader uses directions 0..14, -1 and -2.
    /// </summary>
    [EventOpcode(0x19, "actor.setup")]
    private void SetUpActor()
    {
        short operand = S16(), x = S16(), y = S16(), z = S16();
        sbyte facing = (sbyte)U8();
        short speed = S16();
        sbyte behaviour = (sbyte)U8();
        var actor = operand switch
        {
            0 => EventActor.Leader,
            -1 => EventActor.Current,
            > 0 => EventActor.WithId(operand),
            _ => throw Fail(EventFault.BadOperand, $"0x19 actor {operand}"),
        };
        bool leader = actor.Kind == EventActorKind.Leader;
        ActorCoordinate Axis(short value) => value switch
        {
            -1 => ActorCoordinate.Keep,
            -2 when !leader => new ActorCoordinate(ActorCoordinateKind.Leader),
            _ => new ActorCoordinate(ActorCoordinateKind.Value, value),
        };
        ActorFacing turn;
        if (leader) turn = facing == -1 ? ActorFacing.Keep : new ActorFacing(ActorFacingKind.Direction, facing);
        else if (facing > 15) throw Fail(EventFault.BadOperand, $"0x19 facing mask {facing}");
        else if (facing >= 0) turn = ActorFacing.FromMask(facing);
        else if (actor.Kind == EventActorKind.Current) throw Fail(EventFault.BadOperand, $"0x19 facing {facing} for the running actor");
        else turn = facing == -2 ? ActorFacing.Clear : ActorFacing.Keep;
        var setup = new ActorSetup(Axis(x), Axis(y), Axis(z), turn, speed == -1 ? null : speed,
            behaviour == -1 || leader ? null : behaviour);
        Effect(world => world.SetUpActor(actor, setup));
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.SetUpActor(actor, setup))));
    }

    /// <summary>
    /// 0x1A s16 actor, s16 motion, u8 mode: plays an actor motion. Actor 0 makes the instruction do nothing (one
    /// retail use), -1 is the running actor; the handler reads other negative actors through variables, which no
    /// script does, so they are rejected. Motion -3 restarts the current motion; otherwise mode 0xFF toggles its pause
    /// and anything else plays the motion: -1 and -2 the actor's own two motions, others motion <c>bank × 1000 +
    /// sequence</c> (retail: 1000, 3000, 1010, 0, 3005, 4000, …).
    /// </summary>
    [EventOpcode(0x1A, "actor.motion")]
    private void ActorMotion()
    {
        short operand = S16(), motion = S16();
        byte mode = U8();
        if (operand == 0) return;
        var actor = operand switch
        {
            -1 => EventActor.Current,
            > 0 => EventActor.WithId(operand),
            _ => throw Fail(EventFault.BadOperand, $"0x1A actor {operand} is read through a variable"),
        };
        if (motion == -3)
        {
            Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.RestartActorMotion(actor))));
            return;
        }
        if (mode == 0xFF)
        {
            Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.ToggleActorMotionPause(actor))));
            return;
        }
        var played = motion switch
        {
            -1 => new ActorMotion(ActorMotionKind.OwnFirst),
            -2 => new ActorMotion(ActorMotionKind.OwnSecond),
            >= 0 => new ActorMotion(ActorMotionKind.Motion, motion),
            _ => throw Fail(EventFault.BadOperand, $"0x1A motion {motion}"),
        };
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.PlayActorMotion(actor, played, mode))));
    }

    /// <summary>
    /// 0x1B s16 actor, items…, 0xFF or 0xFE: gives an actor a step list; actor 0 is the leader (its scripted control),
    /// -1 the running actor. The list runs on the actor while the script continues; 0x0E -13 (or -9 for the leader)
    /// waits for it. Item layouts, from the routines that skip and run lists (all 6,298 retail lists decode the same
    /// way under both):
    /// <list type="bullet">
    /// <item>bit 1 set: 9 bytes, <see cref="ActorPlaceStep"/>: s16 x, y, z (-1 kept), s16 speed (-1 kept).</item>
    /// <item>else bit 2 set: 7 bytes, <see cref="ActorPoseStep"/>: s16 facing (a direction; -2 clears; other negatives
    /// keep), s16 bank, s16 sequence.</item>
    /// <item>otherwise: <see cref="ActorMoveStep"/>, u8 code, u8 ticks, and when the code's high nibble is 0xF three
    /// more bytes u8 mode, bank, sequence (6 bytes in all). The skipping routine reads those three bytes as a further
    /// item, which lands on the same end because the mode byte is always 0 or 1.</item>
    /// </list>
    /// 0xFF ends the list; 0xFE ends it too, but the actor then starts the list again (see <see cref="ActorStepList"/>).
    /// </summary>
    [EventOpcode(0x1B, "actor.steps")]
    private void ActorSteps()
    {
        short operand = S16();
        var actor = operand switch
        {
            0 => EventActor.Leader,
            -1 => EventActor.Current,
            > 0 => EventActor.WithId(operand),
            _ => throw Fail(EventFault.BadOperand, $"0x1B actor {operand}"),
        };
        var steps = new List<ActorStep>();
        byte item;
        while ((item = U8()) is not (0xFF or 0xFE))
        {
            if ((item & 0x02) != 0)
            {
                short x = S16(), y = S16(), z = S16(), speed = S16();
                ActorCoordinate Axis(short value) => value == -1 ? ActorCoordinate.Keep : new ActorCoordinate(ActorCoordinateKind.Value, value);
                steps.Add(new ActorPlaceStep(Axis(x), Axis(y), Axis(z), speed == -1 ? null : speed));
            }
            else if ((item & 0x04) != 0)
            {
                short facing = S16(), bank = S16(), sequence = S16();
                if (bank < 0 || sequence < 0 || sequence >= 1000) throw Fail(EventFault.BadOperand, $"0x1B motion {bank}/{sequence}");
                var turn = facing >= 0 ? new ActorFacing(ActorFacingKind.Direction, facing) : facing == -2 ? ActorFacing.Clear : ActorFacing.Keep;
                steps.Add(new ActorPoseStep(turn, new ActorMotion(ActorMotionKind.Motion, bank * 1000 + sequence)));
            }
            else
            {
                byte code = U8(), ticks = U8();
                ActorStepMotion? motion = null;
                if (code >> 4 == 0xF)
                {
                    byte mode = U8();
                    if (mode > 1) throw Fail(EventFault.BadOperand, $"0x1B motion mode {mode}: the skipping routine would read it as an item");
                    motion = new ActorStepMotion(mode, U8(), U8());
                }
                steps.Add(new ActorMoveStep(item, code, ticks, motion));
            }
        }
        var list = new ActorStepList(steps.ToArray(), Repeats: item == 0xFE);
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.RunActorSteps(actor, list))));
    }
}
