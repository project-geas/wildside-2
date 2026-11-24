// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Frame timing: opcode 0x0E, the script's wait.
/// </summary>
/// <remarks>
/// <para><b>The script tick.</b> One <see cref="FlowRuntime{TWorld,TPresentation}.AdvanceTick"/> is one run of the
/// game's event interpreter, which happens once per field frame, at <see cref="TicksPerSecond"/> (two NTSC fields).
/// Established from code and footage together: the 0x0E countdown subtracts 2 per run, so its operand counts 1/60 s
/// units, and the reference footage (60 fps sections) shows the pause between closing one message box and opening the
/// next growing by one 60 Hz frame per unit of the wait: <c>04, 0E n, 03 …</c> takes 48 frames for n = 10, 58–60 for
/// 20, 68–72 for 30 and 98 for 60 (beats at 3488.6, 1267.3, 1694.6 and 1248.9 s).</para>
/// <para><b>How the interpreter yields.</b> Established from code. Each run executes instructions until one of them
/// blocks or ends the run; an instruction that blocks is entered again on the next run. Every handler other than a
/// blocking one lets the run continue, so the flow program's straight-line code between waits is exact.</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>Script ticks per second: the event interpreter runs once per 30 Hz field frame.</summary>
    public const int TicksPerSecond = 30;

    /// <summary>The 0x0E countdown unit: 1/60 s, two of which pass per tick.</summary>
    public const int WaitUnitsPerTick = 2;

    /// <summary>
    /// 0x0E s16 [u16]: waits. Established from code (the handler), with the unit confirmed by footage (see the class
    /// remarks); the data agrees on every case (8 distinct negative operands, 12,536 uses).
    /// <list type="bullet">
    /// <item><b>n ≥ 1</b>: the next instruction runs ⌈n/2⌉ + 1 ticks later: the first run sets the countdown and
    /// yields, each later run subtracts 2, and the run that takes it to 0 or below ends the run instead of continuing.
    /// So 0x0E 1, which ends 647 of the 665 0x0C loop bodies, re-tests the loop every second tick.</item>
    /// <item><b>0</b>: ends the run; the next instruction runs on the next tick.</item>
    /// <item><b>-1</b>: waits until no screen fade runs (the state opcode 0x15 starts), tested from the next tick on;
    /// the next instruction then runs two ticks after the tick the fade was seen finished.</item>
    /// <item><b>-4 actor</b>: until the actor's motion (opcode 0x1A) has played to its end. 48 of 49 follow a 0x1A on
    /// the same actor.</item>
    /// <item><b>-9</b>: until the leader runs no step list (569 of 610 follow a 0x1B on actor 0).</item>
    /// <item><b>-13 actor</b>: until the actor runs no step list (1,244 follow a 0x1B on the same actor). An id of
    /// 1000 or more names actor id - 1000 and first asks its repeating list to stop at its end. Actor 0 never occurs
    /// (the leader has -9).</item>
    /// <item><b>-16</b>: until the movement opcode 0x1F starts has finished (232 of 235 follow a 0x1F).</item>
    /// <item><b>-18</b>: until the sound sequence started by a 0x1C reaches its step (all 10 follow 0x1C 0x20 8).</item>
    /// <item><b>-19 id</b>: until scene object <c>id</c> (opcode 0x24's) has finished.</item>
    /// <item><b>-20</b>: until the resource opcode 0x25 requested has loaded (all 37 follow a 0x25).</item>
    /// </list>
    /// A condition is first tested on the tick after the 0x0E, and once it holds the next instruction runs in that
    /// same tick. The handler also knows -21, which no script uses; it and any other negative operand are rejected.
    /// </summary>
    [EventOpcode(0x0E, "wait")]
    private void Wait()
    {
        short value = S16();
        switch (value)
        {
            case 0:
                Emit(new Instruction(FlowOperation.Delay, 1));
                return;
            case > 0:
                Emit(new Instruction(FlowOperation.Delay, (value + 1) / WaitUnitsPerTick + 1));
                return;
            case -1:
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForScreenFade(receipt), OwnsCompletion: true)));
                Emit(new Instruction(FlowOperation.Delay, 2));
                return;
            case -4:
            {
                var actor = WaitedActor(U16(), out bool endLoop);
                if (endLoop) throw Fail(EventFault.BadOperand, "a motion wait names an actor id of 1000 or more");
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForActorMotion(actor, receipt), OwnsCompletion: true)));
                return;
            }
            case -9:
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForLeaderSteps(receipt), OwnsCompletion: true)));
                return;
            case -13:
            {
                var actor = WaitedActor(U16(), out bool endLoop);
                if (endLoop)
                    Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
                        stage.EndActorStepLoop(actor))));
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForActorSteps(actor, receipt), OwnsCompletion: true)));
                return;
            }
            case -16:
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForGuidedMove(receipt), OwnsCompletion: true)));
                return;
            case -18:
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForSoundSequence(receipt), OwnsCompletion: true)));
                return;
            case -19:
            {
                int id = U16();
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForSceneObject(id, receipt), OwnsCompletion: true)));
                return;
            }
            case -20:
                Emit(new Instruction(FlowOperation.Delay, 1));
                Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt receipt) =>
                    stage.WaitForRequestedResource(receipt), OwnsCompletion: true)));
                return;
            default:
                throw Fail(EventFault.BadOperand, $"0x0E {value} is not a wait any script uses");
        }
    }

    /// <summary>
    /// The actor operand of 0x0E -4 and -13: 0xFFFF is the running actor, 1..999 an actor id, and 1000 or more actor id
    /// - 1000 with <paramref name="endLoop"/>. 0 would name table entry 0 directly, which no script does, so it is
    /// rejected.
    /// </summary>
    private EventActor WaitedActor(ushort operand, out bool endLoop)
    {
        endLoop = operand is >= 1000 and not 0xFFFF;
        return operand switch
        {
            0 => throw Fail(EventFault.BadOperand, "a wait on actor table entry 0"),
            0xFFFF => EventActor.Current,
            >= 1000 => EventActor.WithId(operand - 1000),
            _ => EventActor.WithId(operand),
        };
    }
}
