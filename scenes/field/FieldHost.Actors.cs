// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>What a held condition wait waits for.</summary>
public enum WaitKind : byte
{
    ActorMotion, ActorSteps, LeaderSteps, ScreenFade, GuidedMove, SoundSequence, SceneObject, SharedAnimations, SoundLoad,
}

/// <summary>A condition wait the host holds until its condition holds at a tick boundary.</summary>
public readonly record struct FieldWait(PresentationReceipt Receipt, WaitKind Kind, EventActor Actor, int Id);

/// <summary>
/// A step list an actor is running (opcode 0x1B): the item it is at, the ticks left of a moving item, and whether a
/// repeating list should stop at its end.
/// </summary>
public sealed class FieldStepRun(ActorStepList list)
{
    public readonly ActorStepList List = list;
    public int Item;
    public int TicksLeft;
    public ActorMoveStep? Moving;
    /// <summary>The moving item the last tick ran (null when none did): for the leader, the input its control frame takes.</summary>
    public ActorMoveStep? Ran;
    public bool StopAtEnd;
}

/// <summary>Actors: the table, step lists and the condition waits of opcode 0x0E.</summary>
public partial class FieldHost
{
    private readonly List<FieldWait> _waits = new();
    private readonly Dictionary<FieldActor, FieldStepRun> _stepRuns = new();

    /// <summary>The condition waits held now, for the checks.</summary>
    public IReadOnlyList<FieldWait> Waits => _waits;

    /// <summary>True when the actor runs a step list.</summary>
    public bool RunsSteps(FieldActor actor) => _stepRuns.ContainsKey(actor);

    /// <summary>
    /// A fingerprint of every running step list's position (item, ticks left and the moving step), so a stall detector
    /// can tell a list that is still walking from one that has stopped: a script waits on a step list's completion, so
    /// a list that still moves is progress, not a stall.
    /// </summary>
    public int StepRunProgress
    {
        get
        {
            int hash = 0;
            foreach (var (actor, run) in _stepRuns)
                hash = unchecked(hash * 31 + run.Item * 257 + run.TicksLeft * 17 + (run.Moving is { } m ? m.Code : 0) + actor.Id);
            return hash;
        }
    }

    /// <summary>
    /// Opcode 0x17 (show) and 0x18 (hide) of an actor: the actor joins the table when it is not there (0x17) and is shown
    /// or hidden. An object actor (a record of kind bit 7) that joins this way is active (+0x1E), as the room's own
    /// objects are when it places them (FieldHost.Control.cs, PlaceRecordActors): the retail's objects' handler loop
    /// runs only the entries whose bit is set (FieldOverlay.RunObjects), the room's objects are drawn only while their
    /// entry's bit is set (FieldHost.Objects.cs) and the room's collision counts them as solids while it is set
    /// (FieldHost.Tools.cs). The truck of the prologue's opening (slot 70's record 17, the room model of the truck's
    /// body) is such an object and has no marker at all: its actor joins by the slot's script and drives it across the
    /// field, and the footage has it driving (longplay 182.8–203.6 s).
    /// </summary>
    public void ShowActor(EventActor actor, bool shown)
    {
        if (actor.Kind == EventActorKind.Id && !World.Actors.Exists(entry => entry.Id == actor.Id))
        {
            var added = new FieldActor { Id = (byte)actor.Id };
            TakeShape(added);
            World.Actors.Add(added);
            _actors.Add(added, actor.Id < Slot.Records.Length ? Slot.Records[actor.Id] : null);
            if (added.Id < Slot.Records.Length && (Slot.Records[added.Id].Kind & 0x80) != 0) added.Word1E = 1;
        }
        // The running actor is nobody while no actor's script runs, and the retail's statement does nothing then.
        if (World.Actor(actor) is not { } entry) return;
        _actors.Show(entry, shown);
    }

    /// <summary>The world has applied the setup (<see cref="FieldWorld.SetUpActor"/>); the actor nodes follow it every frame.</summary>
    public void SetUpActor(EventActor actor, in ActorSetup setup) { }

    public void PlayActorMotion(EventActor actor, ActorMotion motion, int mode)
    {
        if (World.Actor(actor) is { } entry) _actors.PlayMotion(entry, motion, mode);
    }
    public void RestartActorMotion(EventActor actor)
    {
        if (World.Actor(actor) is { } entry) _actors.RestartMotion(entry);
    }
    public void ToggleActorMotionPause(EventActor actor)
    {
        if (World.Actor(actor) is { } entry) _actors.ToggleMotionPause(entry);
    }
    public void StartGuidedMove(in GuidedMove move) => _actors.StartGuidedMove(move);
    public void SetSceneObjectRate(in SceneObjectRate rate) => _actors.SetSceneObjectRate(rate);
    public void PlaySceneObjectAnimation(in SceneObjectAnimation animation) => _actors.PlaySceneObjectAnimation(animation);
    public void RequestSharedAnimations(int set) => _actors.RequestSharedAnimations(set);
    public void PlaceWorldObject(in WorldObject placement) => _actors.PlaceWorldObject(placement);

    public void RunActorSteps(EventActor actor, ActorStepList steps)
    {
        if (World.Actor(actor) is { } entry) _stepRuns[entry] = new FieldStepRun(steps);
    }

    public void EndActorStepLoop(EventActor actor)
    {
        if (World.Actor(actor) is { } entry && _stepRuns.TryGetValue(entry, out var run)) run.StopAtEnd = true;
    }

    public void WaitForActorMotion(EventActor actor, in PresentationReceipt receipt) => Wait(receipt, WaitKind.ActorMotion, actor);
    public void WaitForActorSteps(EventActor actor, in PresentationReceipt receipt) => Wait(receipt, WaitKind.ActorSteps, actor);
    public void WaitForLeaderSteps(in PresentationReceipt receipt) => Wait(receipt, WaitKind.LeaderSteps);
    public void WaitForScreenFade(in PresentationReceipt receipt) => Wait(receipt, WaitKind.ScreenFade);
    public void WaitForGuidedMove(in PresentationReceipt receipt) => Wait(receipt, WaitKind.GuidedMove);
    public void WaitForSceneObject(int id, in PresentationReceipt receipt) => Wait(receipt, WaitKind.SceneObject, default, id);
    public void WaitForRequestedResource(in PresentationReceipt receipt) => Wait(receipt, WaitKind.SharedAnimations);

    /// <summary>Completes the wait at once when its condition holds, otherwise holds it for <see cref="ResolveWaits"/>.</summary>
    private void Wait(in PresentationReceipt receipt, WaitKind kind, EventActor actor = default, int id = 0)
    {
        var wait = new FieldWait(receipt, kind, actor, id);
        if (Holds(wait)) Runtime.Complete(receipt);
        else _waits.Add(wait);
    }

    /// <summary>At a tick boundary, before the runtime advances: completes every held wait whose condition now holds.</summary>
    private void ResolveWaits()
    {
        for (int i = 0; i < _waits.Count; i++)
        {
            if (!Holds(_waits[i])) continue;
            var receipt = _waits[i].Receipt;
            _waits.RemoveAt(i--);
            Runtime.Complete(receipt);
        }
    }

    private bool Holds(in FieldWait wait) => wait.Kind switch
    {
        WaitKind.ActorMotion => World.Actor(wait.Actor) is not { } entry || _actors.MotionEnded(entry),
        WaitKind.ActorSteps => StepsEnded(wait.Actor),
        WaitKind.LeaderSteps => !_stepRuns.ContainsKey(World.Leader),
        WaitKind.ScreenFade => !FadeRunning,
        WaitKind.GuidedMove => !_actors.GuidedMoveRunning,
        WaitKind.SoundSequence => _sound is not { SequenceRunning: true },
        WaitKind.SceneObject => _actors.SceneObjectDone(wait.Id),
        WaitKind.SharedAnimations => _actors.SharedAnimationsLoaded,
        WaitKind.SoundLoad => _sound is not { Loaded: false },
        _ => throw new InvalidOperationException($"unknown wait {wait.Kind}"),
    };

    /// <summary>0x0E -13: the actor runs no step list, or, when no actor has the id, no actor runs one.</summary>
    private bool StepsEnded(EventActor actor)
    {
        if (actor.Kind == EventActorKind.Id && !World.Actors.Exists(entry => entry.Id == actor.Id))
        {
            foreach (var running in _stepRuns.Keys) if (running != World.Leader) return false;
            return true;
        }
        return World.Actor(actor) is not { } runner || !_stepRuns.ContainsKey(runner);
    }

    /// <summary>
    /// One script tick of every running step list. Placing and posing items take no time; a moving item lasts its
    /// <see cref="ActorMoveStep.Ticks"/> (0 counts as 1), facing its mask and, when it walks, moving the actor by its
    /// speed each tick along its heading. A list ends after its last item, or starts again when it repeats and no
    /// 0x0E -13 asked it to stop.
    /// </summary>
    /// <remarks>
    /// The walk's direction convention is not established: a heading nibble is read as a facing mask
    /// (<see cref="ActorFacing.FromMask"/>), direction d as d/16 of a turn, and the step as speed × sin on x and speed ×
    /// cos on z. The ticks a list takes, which the scripts' waits depend on, follow the data.
    /// </remarks>
    private void StepActors()
    {
        var finished = new List<FieldActor>();
        foreach (var (actor, run) in _stepRuns)
            if (!Step(actor, run)) finished.Add(actor);
        foreach (var actor in finished) _stepRuns.Remove(actor);
    }

    /// <summary>Advances one tick; false when the list has ended.</summary>
    private bool Step(FieldActor actor, FieldStepRun run)
    {
        int instant = 0;
        run.Ran = null;
        while (true)
        {
            if (run.Moving is { } moving)
            {
                // The leader's moving items are its input, which the control frame runs (ListedInput).
                run.Ran = moving;
                if (!ReferenceEquals(actor, World.Leader)) Walk(actor, moving);
                if (--run.TicksLeft <= 0) run.Moving = null;
                return true;
            }
            if (run.Item >= run.List.Steps.Count)
            {
                if (!run.List.Repeats || run.StopAtEnd || instant > run.List.Steps.Count) return false;
                run.Item = 0;
            }
            var step = run.List.Steps[run.Item++];
            instant++;
            switch (step)
            {
                case ActorPlaceStep place:
                    actor.SetUp(new ActorSetup(place.X, place.Y, place.Z, ActorFacing.Keep, place.Speed, null), World.Leader.Position);
                    break;
                case ActorPoseStep pose:
                    if (pose.Facing.Kind != ActorFacingKind.Keep) actor.Facing = pose.Facing;
                    _actors.PlayMotion(actor, pose.Motion, 0);
                    break;
                case ActorMoveStep move:
                    if (move.FacingMask == 0xF && move.Motion is { } motion)
                    {
                        if (!ReferenceEquals(actor, World.Leader)) actor.Facing = ActorFacing.Clear;
                        _actors.PlayMotion(actor, new ActorMotion(ActorMotionKind.Motion, motion.Bank * 1000 + motion.Sequence), motion.Mode);
                    }
                    else if (move.FacingMask != 0 && !ReferenceEquals(actor, World.Leader)) actor.Facing = ActorFacing.FromMask(move.FacingMask);
                    run.Moving = move;
                    run.TicksLeft = Math.Max(1, move.Ticks);
                    break;
            }
        }
    }

    /// <summary>
    /// One tick of a moving step: the actor moves its speed along the heading. The two masks of opposite bits move it
    /// up and down instead: 0x3 up, 0xC down (inferred from slot 25's puzzles, the executable's mover was not read:
    /// the first strike of field 87's switch 75 gives block 76, flush in the column's dip, 0x3 and so lifts Lilka on it
    /// to switch 77's height, whose first strike gives block 78, a step above the crossing, 0xC and so sinks it flush).
    /// </summary>
    /// <remarks>An object carries the leader standing on its top (inferred from slot 25's puzzles: field 87's block 74
    /// carries Lilka from the right arm to the inner floor as switch 73 slides it 64 units west; no other position of it
    /// joins the two).</remarks>
    private void Walk(FieldActor actor, ActorMoveStep step)
    {
        int dx = 0, dy = 0, dz = 0;
        if (step.Walks && step.Heading is 0x3 or 0xC) dy = step.Heading == 0x3 ? -actor.Speed : actor.Speed;
        else if (step.Walks && ActorFacing.FromMask(step.Heading) is { Kind: ActorFacingKind.Direction } heading)
        {
            double angle = heading.Direction * Math.PI / 8;
            dx = (int)Math.Round(actor.Speed * Math.Sin(angle));
            dz = (int)Math.Round(actor.Speed * Math.Cos(angle));
        }
        else return;
        if (Carries(actor)) { World.Leader.Position.X += dx; World.Leader.Position.Y += dy; World.Leader.Position.Z += dz; }
        actor.Position.X += dx; actor.Position.Y += dy; actor.Position.Z += dz;
    }

    /// <summary>Whether the leader stands on the top of object <paramref name="actor"/> (its box, <see cref="ObjectBox"/>).</summary>
    private bool Carries(FieldActor actor)
    {
        if (Slot == null || actor.Id >= Slot.Records.Length || (Slot.Records[actor.Id].Kind & 0x80) == 0 || Movement.InAir) return false;
        var (halfX, halfZ, height) = ObjectBox(actor, Slot.Records[actor.Id], body: true);
        var at = World.Leader.Position;
        int x = at.X >> 8, z = at.Z >> 8, ox = actor.Position.X >> 8, oz = actor.Position.Z >> 8;
        return x >= ox - halfX && x < ox + halfX && z >= oz - halfZ && z < oz + halfZ && Math.Abs((at.Y >> 8) - ((actor.Position.Y >> 8) - height)) <= 2;
    }
}
