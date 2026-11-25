// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Synthetic checks of the actor, timing and sound opcodes (0x0D, 0x0E, 0x19–0x1D): the tick on which execution
/// continues after each wait, and the typed stage calls each instruction makes.
/// </summary>
public partial class EventContracts
{
    /// <summary>
    /// The one recording stage of the event checks: records every <see cref="IFieldStage"/> call. A proxy, so the test
    /// keeps compiling as other families add stage members; a call's receipt (wherever it is among the arguments) is
    /// held for the test to complete, or completed at once when <see cref="Satisfied"/> is set.
    /// </summary>
    public class StageRecorder : DispatchProxy
    {
        public readonly List<(string Method, object?[] Arguments)> Calls = new();
        public readonly List<PresentationReceipt> Waits = new();
        public FlowRuntime<FieldWorld, EventCommand>? Runtime;
        public bool Satisfied;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            args ??= Array.Empty<object?>();
            Calls.Add((method!.Name, args));
            if (args.FirstOrDefault(argument => argument is PresentationReceipt) is PresentationReceipt receipt)
            {
                if (Satisfied) Runtime!.Complete(receipt);
                else Waits.Add(receipt);
            }
            return null;
        }
    }

    private sealed class RecordingPresentation(IFieldStage stage, FieldWorld world) : IFlowPresentation<EventCommand>
    {
        public FlowRuntime<FieldWorld, EventCommand>? Runtime;

        public void Present(in PresentationReceipt receipt, in EventCommand command)
        {
            command.Execute(stage, world, receipt);
            if (receipt.Awaited && !command.OwnsCompletion) Runtime!.Complete(receipt);
        }

        public void Cancel(in PresentationReceipt receipt) { }
    }

    private (FlowRuntime<FieldWorld, EventCommand> Runtime, StageRecorder Stage, FieldWorld World) Launch(Code code, bool satisfied = false)
    {
        var script = EventCompiler.Compile(code.Slot());
        Expect(script.Pending.Count == 0, "the program has no pending opcode");
        var world = new FieldWorld();
        var stage = DispatchProxy.Create<IFieldStage, StageRecorder>();
        var recorder = (StageRecorder)(object)stage;
        var presentation = new RecordingPresentation(stage, world);
        var runtime = new FlowRuntime<FieldWorld, EventCommand>(world, script.Programs, presentation);
        presentation.Runtime = runtime; recorder.Runtime = runtime; recorder.Satisfied = satisfied;
        Expect(runtime.Start(0), "the program starts");
        runtime.Drain();
        return (runtime, recorder, world);
    }

    /// <summary>Advances the runtime until var[1] is set and returns the tick it was set on (the program starts on tick 0).</summary>
    private long TickOfMarker(FlowRuntime<FieldWorld, EventCommand> runtime, FieldWorld world, int limit = 100)
    {
        while (world.Variables[1] == 0 && runtime.Tick < limit) runtime.AdvanceTick();
        Expect(world.Variables[1] == 1, "the marker after the wait is reached");
        return runtime.Tick;
    }

    private static Code Marked(Action<Code> wait) { var code = Main(); wait(code); return code.Set(c => c.Imm(1), c => c.Var(1)).B(0x00); }

    private static T Argument<T>(StageRecorder stage, string method, int index = 0) =>
        (T)stage.Calls.Single(call => call.Method == method).Arguments[index]!;

    private void ActorChecks()
    {
        // 0x0E n: the next instruction runs ceil(n/2) + 1 ticks later; 0 yields one tick.
        foreach (var (wait, ticks) in new[] { (0, 1L), (1, 2L), (2, 2L), (3, 3L), (10, 6L), (60, 31L), (30000, 15001L) })
        {
            var (runtime, _, world) = Launch(Marked(c => c.B(0x0E).H(wait)));
            Expect(TickOfMarker(runtime, world, 20000) == ticks, $"0x0E {wait} continues {ticks} ticks later, not {runtime.Tick}");
        }

        // A polling loop ending in 0x0E 1 re-tests every second tick.
        {
            var (runtime, _, world) = Launch(Main().B(0x0C, 0x04).Imm(3).Var(0).To("exit")
                .Set(c => c.B(0x0A).Imm(1).Var(0), c => c.Var(0)).B(0x0E).H(1)
                .At("exit").Set(c => c.Imm(1), c => c.Var(1)).B(0x00));
            Expect(TickOfMarker(runtime, world) == 6 && world.Variables[0] == 3, $"three iterations of a 0x0E 1 loop take 6 ticks, not {runtime.Tick}");
        }

        // Condition waits: tested from the next tick on; the script continues in the tick the condition holds.
        {
            var (runtime, stage, world) = Launch(Marked(c => c.B(0x0E).H(-13).H(5)));
            Expect(stage.Calls.Count == 0, "a step wait asks nothing on its own tick");
            runtime.AdvanceTick();
            Expect(stage.Waits.Count == 1 && Argument<EventActor>(stage, nameof(IFieldStage.WaitForActorSteps)) == EventActor.WithId(5), "0x0E -13 5 waits for actor 5's steps");
            for (int i = 0; i < 4; i++) runtime.AdvanceTick();
            Expect(world.Variables[1] == 0, "the wait holds while the actor runs its steps");
            runtime.Complete(stage.Waits[0]);
            runtime.AdvanceTick();
            Expect(world.Variables[1] == 1 && runtime.Tick == 6, "the script continues in the tick the steps end");
        }
        {
            var (runtime, _, world) = Launch(Marked(c => c.B(0x0E).H(-9)), satisfied: true);
            Expect(TickOfMarker(runtime, world) == 1, "a wait whose condition already holds continues on the next tick");
        }
        {
            var (runtime, stage, world) = Launch(Marked(c => c.B(0x0E).H(-13).H(1005)));
            Expect(Argument<EventActor>(stage, nameof(IFieldStage.EndActorStepLoop)) == EventActor.WithId(5), "an id of 1000 or more ends actor id - 1000's loop at once");
            runtime.AdvanceTick();
            Expect(Argument<EventActor>(stage, nameof(IFieldStage.WaitForActorSteps)) == EventActor.WithId(5), "and then waits for its steps");
            var (current, currentStage, _) = Launch(Marked(c => c.B(0x0E).H(-4).H(0xFFFF)), satisfied: true);
            current.AdvanceTick();
            Expect(Argument<EventActor>(currentStage, nameof(IFieldStage.WaitForActorMotion)) == EventActor.Current, "0xFFFF is the running actor");
        }
        {
            var (runtime, stage, world) = Launch(Marked(c => c.B(0x0E).H(-1)));
            runtime.AdvanceTick(); runtime.AdvanceTick();
            Expect(stage.Calls.Single().Method == nameof(IFieldStage.WaitForScreenFade), "0x0E -1 waits for the screen fade");
            runtime.Complete(stage.Waits[0]);
            runtime.AdvanceTick();
            Expect(world.Variables[1] == 0 && runtime.Tick == 3, "after the fade ends the wait holds");
            Expect(TickOfMarker(runtime, world) == 5, $"and the script continues two ticks after the fade was seen finished, not {runtime.Tick}");
        }
        foreach (var (operand, method, id) in new[] { (-16, nameof(IFieldStage.WaitForGuidedMove), -1), (-18, nameof(IFieldStage.WaitForSoundSequence), -1),
                     (-19, nameof(IFieldStage.WaitForSceneObject), 9), (-20, nameof(IFieldStage.WaitForRequestedResource), -1) })
        {
            var (runtime, stage, world) = Launch(Marked(c => { c.B(0x0E).H(operand); if (id >= 0) c.H(id); }), satisfied: true);
            Expect(TickOfMarker(runtime, world) == 1 && stage.Calls.Single().Method == method, $"0x0E {operand} waits with {method}");
            if (id >= 0) Expect(Argument<int>(stage, method) == id, "0x0E -19 names the object");
        }
        Rejects(Main().B(0x0E).H(-2), EventFault.BadOperand, Code.Start, 0x0E, "a negative wait no script uses");
        Rejects(Main().B(0x0E).H(-13).H(0), EventFault.BadOperand, Code.Start, 0x0E, "a wait on actor table entry 0");

        // 0x1B: typed step items; 0xFE repeats the list.
        {
            var (runtime, stage, world) = Launch(Marked(c => c.B(0x1B).H(0x30)
                .B(0x02).H(16).H(-1).H(32).H(512)
                .B(0x04).H(8).H(3).H(10)
                .B(0x00, 0x2F, 2)
                .B(0x01, 0xF4, 16, 1, 2, 5)
                .B(0xFE)));
            Expect(world.Variables[1] == 1 && runtime.Tick == 0, "0x1B does not block");
            Expect(Argument<EventActor>(stage, nameof(IFieldStage.RunActorSteps)) == EventActor.WithId(0x30), "0x1B names its actor");
            var list = Argument<ActorStepList>(stage, nameof(IFieldStage.RunActorSteps), 1);
            Expect(list.Repeats && list.Steps.Count == 4, "0xFE ends a repeating list of four items");
            Expect(list.Steps[0] == new ActorPlaceStep(new(ActorCoordinateKind.Value, 16), ActorCoordinate.Keep, new(ActorCoordinateKind.Value, 32), 512), "bit 1: a place item");
            Expect(list.Steps[1] == new ActorPoseStep(new(ActorFacingKind.Direction, 8), new ActorMotion(ActorMotionKind.Motion, 3010)), "bit 2: a pose item");
            Expect(list.Steps[2] is ActorMoveStep { FacingMask: 2, Walks: false, Ticks: 2, Motion: null }, "a two-byte item faces mask 2 and stands for 2 ticks");
            Expect(list.Steps[3] is ActorMoveStep { Item: 1, Heading: 4, Walks: true, Ticks: 16, Motion: { Mode: 1, Bank: 2, Sequence: 5 } }, "a high nibble 0xF carries a motion");
            var (_, leader, _) = Launch(Marked(c => c.B(0x1B).H(0).B(0x00, 0x11, 4).B(0xFF)));
            Expect(Argument<EventActor>(leader, nameof(IFieldStage.RunActorSteps)) == EventActor.Leader
                && !Argument<ActorStepList>(leader, nameof(IFieldStage.RunActorSteps), 1).Repeats, "actor 0 is the leader; 0xFF ends a list");
        }
        Rejects(Main().B(0x1B).H(1).B(0x00, 0xF0, 1, 2, 0, 0).B(0xFF), EventFault.BadOperand, Code.Start, 0x1B, "a step motion mode the skipping routine would read as an item");

        // 0x19: actor setup.
        {
            var (_, stage, _) = Launch(Marked(c => c.B(0x19).H(0x48).H(-1).H(-2).H(100).B(9).H(512).B(0xFF)
                .B(0x19).H(0).H(160).H(-1).H(-1).B(11).H(-1).B(0)));
            var setups = stage.Calls.Where(call => call.Method == nameof(IFieldStage.SetUpActor)).ToArray();
            Expect(setups.Length == 2 && (EventActor)setups[0].Arguments[0]! == EventActor.WithId(0x48)
                && (ActorSetup)setups[0].Arguments[1]! == new ActorSetup(ActorCoordinate.Keep, new(ActorCoordinateKind.Leader), new(ActorCoordinateKind.Value, 100),
                    new(ActorFacingKind.Direction, 2), 512, null), "0x19 sets up a field actor: -2 takes the leader's axis, mask 9 is direction 2");
            Expect((EventActor)setups[1].Arguments[0]! == EventActor.Leader
                && (ActorSetup)setups[1].Arguments[1]! == new ActorSetup(new(ActorCoordinateKind.Value, 160), ActorCoordinate.Keep, ActorCoordinate.Keep,
                    new(ActorFacingKind.Direction, 11), null, null), "for the leader the facing is a direction and the behaviour is ignored");
        }
        // 0x19 changes the world's actor state, the same entries the native actor routines use.
        {
            var world = new FieldWorld();
            world.Leader.Position.Set(5 << 8 | 0x40, 0, 0);
            world.Actors.Add(new FieldActor { Id = 1 }); world.Actors.Add(new FieldActor { Id = 0x48 }); world.Actors.Add(new FieldActor { Id = 0x48 });
            world.Actors[1].Position.Set(7, 7, 7);
            Present(Main().B(0x19).H(0x48).H(-2).H(-1).H(100).B(9).H(512).B(3)
                .B(0x19).H(0).H(160).H(-1).H(-1).B(11).H(-1).B(0).B(0x00), world);
            Expect(world.Actors.Skip(1).All(actor => actor.Position.X == 5 << 8 && actor.Position.Z == 100 << 8 && actor.Facing == new ActorFacing(ActorFacingKind.Direction, 2)
                && actor.Speed == 512 && actor.Behaviour == 3) && world.Actors[1].Position.Y == 7 && world.Actors[0].Position.X == 0,
                "0x19 sets up every actor with the id: the leader's whole-unit axis, a value in 24.8, the facing, speed and behaviour");
            Expect(world.Leader.Position.X == 160 << 8 && world.Leader.Facing == new ActorFacing(ActorFacingKind.Direction, 11), "0x19 actor 0 sets up the leader");
            world.RunningActor = 2;
            Expect(world.Actor(EventActor.Current) == world.Actors[2] && world.Actor(EventActor.Leader) == world.Leader && world.Actor(EventActor.WithId(99)) == world.Actors[0]
                && world.PositionOf(-1) == world.Leader.Position && world.PlacementOf(0) == world.Leader.Position,
                "one resolution: the running actor, the leader, an id (an unknown one names entry 0), and the natives' encodings of the leader");
        }
        Expect(ActorFacing.FromMask(0) == ActorFacing.Clear && ActorFacing.FromMask(3) == ActorFacing.Clear && ActorFacing.FromMask(5).Direction == 14, "masks map to directions");

        // 0x1A: motions.
        {
            var (_, stage, _) = Launch(Marked(c => c.B(0x1A).H(3).H(3010).B(1).B(0x1A).H(-1).H(-2).B(0)
                .B(0x1A).H(3).H(-3).B(0).B(0x1A).H(3).H(1000).B(0xFF).B(0x1A).H(0).H(1000).B(0)));
            Expect(string.Join(",", stage.Calls.Select(call => call.Method)) == "PlayActorMotion,PlayActorMotion,RestartActorMotion,ToggleActorMotionPause",
                "0x1A plays, restarts and pauses; actor 0 does nothing");
            Expect((ActorMotion)stage.Calls[0].Arguments[1]! is { Kind: ActorMotionKind.Motion, Bank: 3, Sequence: 10 } && (int)stage.Calls[0].Arguments[2]! == 1, "motion 3010 is bank 3, sequence 10");
            Expect((EventActor)stage.Calls[1].Arguments[0]! == EventActor.Current && ((ActorMotion)stage.Calls[1].Arguments[1]!).Kind == ActorMotionKind.OwnSecond, "-2 is the actor's own second motion");
        }

        // 0x0D: field entry.
        {
            Code Entries() => Marked(c => c.B(0x0D).H(-1).H(552).H(160).H(0).H(-32).B(8)
                .B(0x0D).H(3).H(-1).H(1).H(-2).H(1).B(0xFF).B(0x0D).H(-1).H(552).H(0).H(-2).H(0).B(0));
            var (_, held, _) = Launch(Entries());
            Expect(held.Calls.Count(call => call.Method == nameof(IFieldStage.EnterField)) == 1 && held.Waits.Count == 1,
                "the script waits at a 0x0D until the stage has loaded the field");
            var (_, stage, _) = Launch(Entries(), satisfied: true);
            var entries = stage.Calls.Select(call => (FieldEntry)call.Arguments[0]!).ToArray();
            ActorCoordinate At(int value) => new(ActorCoordinateKind.Value, value);
            Expect(entries.Length == 2 && entries[0] == new FieldEntry(null, 552, At(160), At(0), At(-32), new(ActorFacingKind.Direction, 8))
                && entries[1] == new FieldEntry(3, null, At(1), new(ActorCoordinateKind.Remembered), At(1), ActorFacing.Keep),
                "0x0D loads a field (slot -1 keeps the slot) or hands over to slot 3 in this field; -2 is the remembered axis; position 0 does nothing");
        }

        // 0x1C / 0x1D: sound and music.
        {
            var (_, stage, world) = Launch(Marked(c => c.B(0x1C).H(0x27).B(16)
                .B(0x1D).H(0).B(1).B(0x1D).H(5).B(0).B(0x1D).H(0x2000).B(0).B(0x1D).H(0xFF).B(0).B(0x1D).H(0x4000).B(0)));
            Expect(stage.Calls[0].Method == nameof(IFieldStage.PlaySound) && (int)stage.Calls[0].Arguments[0]! == 0x27 && (int)stage.Calls[0].Arguments[1]! == 16, "0x1C plays a sound");
            var music = stage.Calls.Where(call => call.Method == nameof(IFieldStage.ControlMusic)).Select(call => (int)call.Arguments[0]!).ToArray();
            Expect(music.SequenceEqual(new[] { 0x10000, 5, 5 }), "0x1D sends commands whose track is not 0xFF; 0x4000 recalls the remembered one");
            Expect(world.Music == 5 && world.RememberedMusic == 5, "a plain command becomes the current music; 0x2000 remembers it; 0xFF clears it");
        }
    }
}
