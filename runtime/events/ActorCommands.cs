// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>How an instruction names an actor.</summary>
public enum EventActorKind : byte
{
    /// <summary>The party leader, the player's character. Opcodes 0x19 and 0x1B address it with actor 0 and drive it
    /// through its own controller, not through the actor table.</summary>
    Leader,
    /// <summary>
    /// The actor whose script is running (actor operand -1 / 0xFFFF): the retail's script context holds its
    /// table index at +0x0E while an actor's program runs and -1 otherwise, so this names nobody while the
    /// field's own program runs, and a statement that names it does nothing then.
    /// </summary>
    Current,
    /// <summary>A field actor by its script id. Opcode 0x19 applies to every actor with the id; the others to the
    /// first one the field finds.</summary>
    Id,
}

/// <summary>
/// The one actor reference: how an opcode operand or a native argument names an actor (see <see cref="EventActorKind"/>).
/// Opcodes decode it at compile time, natives from their argument at run time; <see cref="FieldWorld.Actor(EventActor)"/>
/// resolves it to the actor's state.
/// </summary>
public readonly record struct EventActor(EventActorKind Kind, int Id = 0)
{
    public static EventActor Leader => new(EventActorKind.Leader);
    public static EventActor Current => new(EventActorKind.Current);
    public static EventActor WithId(int id) => new(EventActorKind.Id, id);
}

/// <summary>Where one axis of an actor's position comes from.</summary>
public enum ActorCoordinateKind : byte
{
    /// <summary>The axis is left as it is (operand -1).</summary>
    Keep,
    /// <summary>The axis is set to <see cref="ActorCoordinate.Value"/>, in field units.</summary>
    Value,
    /// <summary>The axis is set to the leader's (operand -2; opcode 0x19 on a field actor only).</summary>
    Leader,
    /// <summary>
    /// The leader takes the coordinate the last field entry remembered on this axis (operand -2 of opcode 0x0D, used
    /// twice: slot 89 +0x013B2 and slot 109 +0x013D4, both on the y axis). The entry then remembers 0 on that axis.
    /// </summary>
    Remembered,
}

/// <summary>One axis of an actor placement, in field units (the actor table keeps them as 24.8 fixed point).</summary>
public readonly record struct ActorCoordinate(ActorCoordinateKind Kind, int Value = 0)
{
    public static ActorCoordinate Keep => new(ActorCoordinateKind.Keep);
}

/// <summary>What a placement does to an actor's facing.</summary>
public enum ActorFacingKind : byte
{
    /// <summary>The facing is left as it is.</summary>
    Keep,
    /// <summary>The facing is cleared: the actor holds no direction (the actor table stores 0xFF).</summary>
    Clear,
    /// <summary>The actor faces <see cref="ActorFacing.Direction"/>.</summary>
    Direction,
}

/// <summary>
/// An actor facing. A direction is 0..15 in sixteenths of a turn, as the actor table stores it.
/// </summary>
public readonly record struct ActorFacing(ActorFacingKind Kind, int Direction = 0)
{
    public static ActorFacing Keep => new(ActorFacingKind.Keep);
    public static ActorFacing Clear => new(ActorFacingKind.Clear);

    /// <summary>
    /// A facing given as a four-bit mask of the cardinal directions, the form opcode 0x19 and the moving items of
    /// opcode 0x1B use for field actors: bit 0 is direction 0, bit 3 direction 4, bit 1 direction 8 and bit 2
    /// direction 12, and a mask of two neighbouring bits is the direction between them. Any other mask (0, opposite
    /// bits, three or four bits) clears the facing. Established from the game's code (the handlers turn the mask into a
    /// direction before storing it); the data agrees: field actors are given only these eight masks, 0, -1 and -2.
    /// </summary>
    public static ActorFacing FromMask(int mask) => mask switch
    {
        0b0001 => new(ActorFacingKind.Direction, 0),
        0b1001 => new(ActorFacingKind.Direction, 2),
        0b1000 => new(ActorFacingKind.Direction, 4),
        0b1010 => new(ActorFacingKind.Direction, 6),
        0b0010 => new(ActorFacingKind.Direction, 8),
        0b0110 => new(ActorFacingKind.Direction, 10),
        0b0100 => new(ActorFacingKind.Direction, 12),
        0b0101 => new(ActorFacingKind.Direction, 14),
        _ => Clear,
    };
}

/// <summary>Which motion an actor animation plays.</summary>
public enum ActorMotionKind : byte
{
    /// <summary>The motion <see cref="ActorMotion.Id"/>: bank <c>Id / 1000</c>, sequence <c>Id % 1000</c>.</summary>
    Motion,
    /// <summary>The first of the two motions the actor's own record names (opcode 0x1A operand -1).</summary>
    OwnFirst,
    /// <summary>The second of the two motions the actor's own record names (opcode 0x1A operand -2).</summary>
    OwnSecond,
}

/// <summary>An actor motion (animation sequence).</summary>
public readonly record struct ActorMotion(ActorMotionKind Kind, int Id = 0)
{
    /// <summary>The motion bank: the game loads banks below 10 from resources 400 + bank, others from 490 + bank.</summary>
    public int Bank => Id / 1000;
    /// <summary>The sequence inside its bank.</summary>
    public int Sequence => Id % 1000;
}

/// <summary>One item of an actor step list (opcode 0x1B).</summary>
public abstract record ActorStep;

/// <summary>
/// The motion a moving step switches to (the six-byte form of a moving item): <paramref name="Mode"/> is 0 or 1
/// (0 in 1,330 uses, 1 in 896; its effect is not established), then bank and sequence.
/// </summary>
public readonly record struct ActorStepMotion(int Mode, int Bank, int Sequence);

/// <summary>
/// A step that lasts <see cref="Ticks"/> script ticks (0 counts as 1): its <see cref="Code"/> byte gives the facing in
/// its high nibble (a mask, see <see cref="ActorFacing.FromMask"/>; 0xF instead switches to <see cref="Motion"/>) and
/// in its low nibble a heading the actor walks along for the step (0xF: the actor stands).
/// </summary>
/// <remarks>
/// For the leader the list is its scripted control input: the leader's items never use 0xF and their codes are small
/// bit sets (0x11, 0x01, 0x12, 0x02, 0x08, 0x18, 0x14, …), which suggests pad bits; that reading is not established,
/// so the stage receives the code as it is. Bit 0 of <see cref="Item"/> sets a per-actor flag whose effect is not
/// established.
/// </remarks>
public sealed record ActorMoveStep(byte Item, byte Code, int Ticks, ActorStepMotion? Motion) : ActorStep
{
    /// <summary>The facing mask, or 0xF when the step switches motion instead.</summary>
    public int FacingMask => Code >> 4;
    /// <summary>The heading nibble, 0xF when the actor does not walk during the step.</summary>
    public int Heading => Code & 0xF;
    public bool Walks => Heading != 0xF;
}

/// <summary>An instant step that places the actor and sets its walking speed (null: kept).</summary>
public sealed record ActorPlaceStep(ActorCoordinate X, ActorCoordinate Y, ActorCoordinate Z, int? Speed) : ActorStep;

/// <summary>An instant step that turns the actor and starts a motion.</summary>
public sealed record ActorPoseStep(ActorFacing Facing, ActorMotion Motion) : ActorStep;

/// <summary>
/// A whole step list. When <paramref name="Repeats"/> is set (the list ends in 0xFE, not 0xFF) the actor starts it
/// again from the first item each time it reaches the end, until a wait (opcode 0x0E -13 with an id of 1000 or more)
/// asks it to stop at the end.
/// </summary>
public sealed record ActorStepList(IReadOnlyList<ActorStep> Steps, bool Repeats);

/// <summary>
/// An actor setup (opcode 0x19). <paramref name="Speed"/> is the walking speed (field units × 256 per tick, scaled
/// by 1/4096 with the heading's sine and cosine); <paramref name="Behaviour"/> sets the actor's controller mode
/// (0: idle; 1B sets 2 while a step list runs; other values select behaviours not established) and restarts its timer.
/// For the leader <paramref name="Facing"/> is a raw direction, not a mask, and <paramref name="Behaviour"/> is ignored.
/// </summary>
public readonly record struct ActorSetup(ActorCoordinate X, ActorCoordinate Y, ActorCoordinate Z, ActorFacing Facing, int? Speed, int? Behaviour);

/// <summary>
/// Where the leader enters (opcode 0x0D). <paramref name="Slot"/> is the event slot whose programs take over, or null
/// (3,081 of 3,477 uses) to keep the running one; <paramref name="Field"/> is the field (map) to load, or null to stay
/// in this one. Each axis is a <see cref="ActorCoordinateKind.Value"/> in field units or
/// <see cref="ActorCoordinateKind.Remembered"/>; the entry remembers its position for the next one. The facing is a raw
/// direction.
/// </summary>
public readonly record struct FieldEntry(int? Slot, int? Field, ActorCoordinate X, ActorCoordinate Y, ActorCoordinate Z, ActorFacing Facing);
