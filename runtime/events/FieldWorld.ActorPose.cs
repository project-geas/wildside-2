// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The pose members of an actor that the actor pose natives (<c>natives/EventCompiler.ActorPose.cs</c>) write: a motion
/// offset for the motion player, the model colour and the scale. Established from those routines' code (the user's
/// allowed last resort); offsets are those of the blocks the entry points to (+0x04 the motion player, +0x08 the model).
/// </summary>
public sealed partial class FieldActor
{
    /// <summary>Motion player +0x1D, +0x1E, +0x1F: three colour bytes of the model; what they do is not established.</summary>
    public byte ModelRed, ModelGreen, ModelBlue;

    /// <summary>Model +0x10, +0x12, +0x14 (s16): the scale per axis, 4096 being 1.0.</summary>
    public short ScaleX = 4096, ScaleY = 4096, ScaleZ = 4096;

    /// <summary>
    /// actor_motion_offset(frames), waiting for the field scene: the motion player restarts the current motion that many
    /// frames in (<see cref="Wol.Games.Wild2.Field.SpriteMotionClock.Offset"/>). The scene's motion clock is the one owner
    /// of playback; it takes the request when the actor's motion is shown and clears it. Null: none.
    /// </summary>
    public int? MotionOffset;
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// Three colour bytes of the field state (G+0x818 block +0x29..+0x2B) that the model colour routine writes for
    /// actor 0. What they do is not established.
    /// </summary>
    public byte FieldRed, FieldGreen, FieldBlue;

    /// <summary>
    /// Three half-words of the player's record after its position (+0x28..+0x2C), in map units. What the field code
    /// does with them is not established; see <c>player.point</c>.
    /// </summary>
    public short PlayerPointX, PlayerPointY, PlayerPointZ;

    /// <summary>
    /// The position the placement routines name: the <see cref="Leader"/>'s for actor 0 (they read the player's record
    /// through the game state for 0), otherwise the id's.
    /// </summary>
    public FieldPoint PlacementOf(int actor) => Actor(actor == 0 ? EventActor.Leader : EventActor.WithId(actor)).Position;

    /// <summary>
    /// The side of <paramref name="reference"/> that the player is on: bit 1 when the reference is at a lower x, bit 0
    /// when it is at a lower z, comparing whole map units (rounded towards zero).
    /// </summary>
    public int SideOf(FieldPoint reference) =>
        (reference.X / 256 < Leader.Position.X / 256 ? 2 : 0) | (reference.Z / 256 < Leader.Position.Z / 256 ? 1 : 0);
}
