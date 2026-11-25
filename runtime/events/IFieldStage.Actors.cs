// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>Actors, the leader and field entry (opcodes 0x0D, 0x19, 0x1A, 0x1B), and the waits of opcode 0x0E.</summary>
public partial interface IFieldStage
{
    /// <summary>
    /// 0x0D: the leader enters <paramref name="entry"/>'s field, or is placed in this one. The stage completes
    /// <paramref name="receipt"/> once the field has loaded.
    /// </summary>
    void EnterField(in FieldEntry entry, in PresentationReceipt receipt);

    /// <summary>0x19: places, turns and configures <paramref name="actor"/> (every actor with the id). The world has
    /// already applied <paramref name="setup"/> to its entries (<see cref="FieldWorld.SetUpActor"/>); the stage shows it.</summary>
    void SetUpActor(EventActor actor, in ActorSetup setup);

    /// <summary>
    /// 0x1A: <paramref name="actor"/> turns at once to the heading it is turning towards and plays
    /// <paramref name="motion"/>; <paramref name="mode"/> is the low seven bits (0 in 2,692 uses; 1, after which a
    /// wait for the motion's end usually follows, in 75) and bit 7 (238 uses) is a second option. Neither is
    /// established beyond that. An actor whose table entry is locked (flag 0x8000) ignores this and the two below.
    /// </summary>
    void PlayActorMotion(EventActor actor, ActorMotion motion, int mode);

    /// <summary>0x1A with motion -3: <paramref name="actor"/>'s current motion starts again from its first frame.</summary>
    void RestartActorMotion(EventActor actor);

    /// <summary>0x1A with mode 0xFF: pauses <paramref name="actor"/>'s motion, or resumes it when paused.</summary>
    void ToggleActorMotionPause(EventActor actor);

    /// <summary>0x1B: <paramref name="actor"/> starts running <paramref name="steps"/> (replacing any list it runs). The
    /// stage moves the actor's entry of <see cref="FieldWorld.Actors"/> (or the <see cref="FieldWorld.Leader"/>) as it goes.</summary>
    void RunActorSteps(EventActor actor, ActorStepList steps);

    /// <summary>0x0E -13 with an id of 1000 or more: <paramref name="actor"/>'s repeating list stops at its end.</summary>
    void EndActorStepLoop(EventActor actor);

    // ---- waits (0x0E). The stage completes the receipt during the call when the condition already holds, otherwise
    // at the first tick boundary where it holds, before the runtime's next AdvanceTick. ----

    /// <summary>0x0E -4: completes when <paramref name="actor"/>'s motion has played to its end.</summary>
    void WaitForActorMotion(EventActor actor, in PresentationReceipt receipt);

    /// <summary>0x0E -13: completes when <paramref name="actor"/> runs no step list (or, when no such actor is on the
    /// field, when no actor runs one).</summary>
    void WaitForActorSteps(EventActor actor, in PresentationReceipt receipt);

    /// <summary>0x0E -9: completes when the leader runs no step list.</summary>
    void WaitForLeaderSteps(in PresentationReceipt receipt);

    /// <summary>0x0E -1: completes when no screen fade (opcode 0x15) is running.</summary>
    void WaitForScreenFade(in PresentationReceipt receipt);

    /// <summary>0x0E -16: completes when the movement opcode 0x1F starts has finished (both of its counters are 0).</summary>
    void WaitForGuidedMove(in PresentationReceipt receipt);

    /// <summary>
    /// 0x0E -18: completes at once unless the sound system is in its sequence state (a flag the sound driver keeps), in
    /// which case it completes when that sequence reaches step 4. It always follows a 0x1C with sound 0x20, mode 8.
    /// </summary>
    void WaitForSoundSequence(in PresentationReceipt receipt);

    /// <summary>0x0E -19: completes when the scene object with id <paramref name="id"/> (the one opcode 0x24 drives)
    /// has finished its sequence (its state is 0).</summary>
    void WaitForSceneObject(int id, in PresentationReceipt receipt);

    /// <summary>0x0E -20: completes when the resource opcode 0x25 requested has loaded.</summary>
    void WaitForRequestedResource(in PresentationReceipt receipt);
}
