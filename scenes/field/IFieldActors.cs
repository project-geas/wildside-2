// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The field actors' seam. The field host owns the actor table (<see cref="FieldWorld.Actors"/>, the leader) and every
/// change the scripts make to it, including where step lists take an actor; the actor layer shows each entry and plays
/// its motions. WA2's field actors are 2D sprites of textured quads (ActorSprite, one per actor, playing a motion by
/// number: bank × 1000 + sequence, on a SpriteMotionClock of 30 Hz game frames), so the implementation is a node that
/// keeps one ActorSprite per <see cref="FieldActor"/> under <see cref="FieldHost.ActorLayer"/>, advances their clocks
/// and chooses their pictures in <see cref="Frame"/>, and places each at its projected foot point
/// (<see cref="IFieldCamera.Project"/>) in <see cref="Place"/> (<see cref="FieldActors"/>); the seam is handed to
/// <see cref="FieldHost.Attach"/>.
/// </summary>
public interface IFieldActors
{
    /// <summary>
    /// A field was entered (opcode 0x0D with a field): motions resolve in <paramref name="banks"/> (the room's banks and
    /// the leader's character record) from now on, and every actor but <paramref name="leader"/> has left the field.
    /// On a <paramref name="fresh"/> start (a prologue begun, the game restarted from its progress words) the leader
    /// starts afresh too, without a motion a script gave it.
    /// </summary>
    void EnterRoom(ActorMotionBanks banks, FieldActor leader, bool fresh = false);

    /// <summary>Drops cached sprite textures so a colour-table edit (<see cref="IFieldRoom.EditClut"/>) shows on actors on the next frame.</summary>
    void InvalidateTextures() { }

    /// <summary>Replaces the leader's motion bank in place (when cycling party leader on the field) without clearing room actors.</summary>
    void SwapLeaderBank(ActorMotionBanks banks) { }

    /// <summary>
    /// The room's marker sprites (<see cref="EventRecord.MarkerSprite"/>): a motion played at each point, whole field
    /// units, in place of those placed before, until the next <see cref="EnterRoom"/>.
    /// </summary>
    void PlaceMarkerSprites(System.Collections.Generic.IEnumerable<(int Motion, int X, int Y, int Z)> sprites);
    /// <summary>Effect sprites playing <paramref name="motion"/> at the points this frame (the gems' sparkles).</summary>
    void ShowEffectSprites(int motion, System.Collections.Generic.IReadOnlyList<(int X, int Y, int Z)> points);

    /// <summary>
    /// <paramref name="actor"/> joined the table (opcode 0x17 of an id no actor had). <paramref name="record"/> is the
    /// slot's record of that id (its model, <see cref="EventRecord.Model"/>), or null when the slot has none.
    /// </summary>
    void Add(FieldActor actor, EventRecord? record);

    /// <summary>Opcodes 0x17 / 0x18: the actor is shown or hidden.</summary>
    void Show(FieldActor actor, bool shown);

    /// <summary>Whether the actor is shown (opcodes 0x17 and 0x18).</summary>
    bool Shown(FieldActor actor);

    /// <summary>Opcode 0x1A (see <see cref="IFieldStage.PlayActorMotion"/>).</summary>
    void PlayMotion(FieldActor actor, ActorMotion motion, int mode);

    /// <summary>Opcode 0x1A -3: the current motion starts again from its first frame.</summary>
    void RestartMotion(FieldActor actor);

    /// <summary>Opcode 0x1A 0xFF: the motion pauses, or resumes when paused.</summary>
    void ToggleMotionPause(FieldActor actor);

    /// <summary>
    /// True once the actor's motion has played to its end (opcode 0x0E -4 waits for it): a sequence that stops on a
    /// holding key has ended there; for a looping one, which ending the retail wait means (its first wrap is the
    /// reading the 75 uses of mode 1 followed by the wait suggest) is not established.
    /// </summary>
    bool MotionEnded(FieldActor actor);

    /// <summary>Opcode 0x1F: the actor starts the guided move to a field point.</summary>
    void StartGuidedMove(in GuidedMove move);

    /// <summary>True while the guided move runs (opcode 0x0E -16 waits for its end).</summary>
    bool GuidedMoveRunning { get; }

    /// <summary>Opcode 0x23: a scene object's animation rate.</summary>
    void SetSceneObjectRate(in SceneObjectRate rate);

    /// <summary>Opcode 0x24: a scene object plays a clip.</summary>
    void PlaySceneObjectAnimation(in SceneObjectAnimation animation);

    /// <summary>True once scene object <paramref name="id"/> has finished its clip (opcode 0x0E -19 waits for it).</summary>
    bool SceneObjectDone(int id);

    /// <summary>Opcode 0x25: the shared animation set is requested.</summary>
    void RequestSharedAnimations(int set);

    /// <summary>True once the requested shared animation set has loaded (opcode 0x0E -20 waits for it).</summary>
    bool SharedAnimationsLoaded { get; }

    /// <summary>Opcode 0x29: a world object is shown or hidden.</summary>
    void PlaceWorldObject(in WorldObject placement);

    /// <summary>
    /// Once per game frame (30 Hz), after the scripts and tasks: the motion clocks advance one frame and each actor's
    /// picture is chosen (its facing and its visibility).
    /// </summary>
    void Frame(FieldWorld world);

    /// <summary>
    /// Once per display frame (60 Hz), after the camera has moved: each sprite is placed at its entry's projected
    /// position (<paramref name="camera"/>) and the sprites are ordered by their distance, so that nearer ones cover
    /// farther ones.
    /// </summary>
    void Place(IFieldCamera camera);
}
