// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>
/// A field position in the game's fixed point: 256 units are one map unit, as actor positions are kept (the natives
/// shift a map-unit offset left by 8 before adding it). Y grows downwards.
/// </summary>
public readonly record struct FieldPosition(int X, int Y, int Z)
{
    public static FieldPosition operator +(FieldPosition a, FieldPosition b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    /// <summary>An offset of whole map units.</summary>
    public static FieldPosition MapUnits(int x, int y, int z) => new(x << 8, y << 8, z << 8);
}

/// <summary>
/// The actor pose members of the stage, used by <c>natives/EventCompiler.ActorPose.cs</c>. An actor is named by the
/// script's actor number; the stage resolves it as the game does (the actor whose number matches, otherwise the first
/// actor). Actor 0 is the player: the placement routines read and write the player's own position record for
/// number 0.
/// </summary>
public partial interface IFieldStage
{
    /// <summary>The length in frames of keyframe <paramref name="keyframe"/> of the actor's current animation.</summary>
    int ActorKeyframeFrames(int actor, int keyframe);

    /// <summary>
    /// Puts the actor's current animation at <paramref name="keyframe"/> with <paramref name="framesLeft"/> frames left
    /// in it; null leaves the frames left as they are.
    /// </summary>
    void SetActorKeyframe(int actor, int keyframe, int? framesLeft);

    /// <summary>
    /// Toggles <paramref name="bits"/> (0x4000 or 0x8000) of the half-word that actor_set_anim sets on the actor's
    /// model. What the two bits do is not established.
    /// </summary>
    void ToggleActorAnimationBits(int actor, int bits);

    /// <summary>Sets the three colour bytes of the actor's model.</summary>
    void SetActorModelColour(int actor, byte red, byte green, byte blue);

    /// <summary>Sets the three colour bytes of the field itself, which the model colour routine writes for actor 0.</summary>
    void SetFieldColour(byte red, byte green, byte blue);

    /// <summary>Sets the actor's scale per axis; 4096 is 1.0.</summary>
    void SetActorScale(int actor, short x, short y, short z);

    /// <summary>The actor's position.</summary>
    FieldPosition ActorPosition(int actor);

    /// <summary>Moves the actor to <paramref name="position"/>.</summary>
    void PlaceActor(int actor, FieldPosition position);

    /// <summary>
    /// Sets the player's point: three half-words in map units in the player's record, after its position. What the
    /// field code does with it is not established.
    /// </summary>
    void SetPlayerPoint(short x, short y, short z);
}
