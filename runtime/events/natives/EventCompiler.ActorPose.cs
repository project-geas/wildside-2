// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Actor pose natives: animation phase, model colour, scale and placement. The actors belong to the stage
/// (<c>IFieldStage.ActorPose.cs</c>), so each call is a presented command that the stage carries out at once; the
/// routines take no frames.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// <c>actor_animation_offset(actor, frames)</c>: restarts the actor's current animation <c>frames</c> frames in
    /// (<see cref="AnimationOffset"/>). Established from the routine's code (the user's allowed last resort). Script
    /// context: slot 2 +0x5BD8..+0x5C80 gives fifteen T'Bok villagers offsets of 0 to 40 frames one after another, and
    /// slot 24 +0x268E gives actors 58 and 52 the same 18, so idle animations do not run in step.
    /// </summary>
    [EventNative("actor.animation_offset", 0xf2e1f59c6feac73d)]
    private void ActorAnimationOffset(EventNativeCall call)
    {
        NativeArguments(call, 2);
        var actor = call.Arguments[0];
        var frames = call.Arguments[1];
        Emit(new Instruction(world =>
        {
            int who = actor(world), offset = frames(world);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                var (keyframe, framesLeft) = AnimationOffset(stage, who, offset);
                stage.SetActorKeyframe(who, keyframe, framesLeft);
            });
        }));
    }

    /// <summary>
    /// The keyframe and frames left that an offset of <paramref name="frames"/> frames into the actor's current
    /// animation gives: keyframe 0 for no offset, with its frames left untouched; otherwise the first keyframe whose
    /// end lies at or after the offset, with the frames from the offset to that end.
    /// </summary>
    internal static (int Keyframe, int? FramesLeft) AnimationOffset(IFieldStage stage, int actor, int frames)
    {
        int keyframe = 0;
        int? framesLeft = null;
        while (frames > 0)
        {
            int length = stage.ActorKeyframeFrames(actor, keyframe);
            framesLeft = length - frames;
            if (length >= frames) break;
            frames -= length;
            keyframe++;
        }
        return (keyframe, framesLeft);
    }

    /// <summary>
    /// <c>actor_toggle_anim_4000(actor)</c>: toggles bit 0x4000 of the actor's animation half-word. Established from the
    /// routine's code (the user's allowed last resort). Script context: it always follows actor_set_anim on the same
    /// actor, so it sets the bit on the animation just chosen; slot 1 +0x1BE9, +0x1C60 and +0x1CBD do this three times
    /// for actor 85, each after choosing its next animation, in a scene of slot 1 where the camera circles it.
    /// </summary>
    [EventNative("actor.toggle_anim_4000", 0x1536d9830166932d)]
    private void ActorToggleAnimation4000(EventNativeCall call) => ActorToggleAnimationBits(call, 0x4000);

    /// <summary>
    /// <c>actor_toggle_anim_8000(actor)</c>: toggles bit 0x8000 of the actor's animation half-word. Established from the
    /// routine's code (the user's allowed last resort). Script context: slot 72 +0x1A70 sets it on actor 6 and +0x1B20
    /// clears it again just before actor_set_anim(6, 0).
    /// </summary>
    [EventNative("actor.toggle_anim_8000", 0x383a15f2de4adf67)]
    private void ActorToggleAnimation8000(EventNativeCall call) => ActorToggleAnimationBits(call, 0x8000);

    private void ActorToggleAnimationBits(EventNativeCall call, int bits)
    {
        NativeArguments(call, 1);
        var actor = call.Arguments[0];
        Emit(new Instruction(world =>
        {
            int who = actor(world);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.ToggleActorAnimationBits(who, bits));
        }));
    }

    /// <summary>
    /// <c>actor_model_colour(actor, red, green, blue)</c>: sets the three colour bytes of the actor's model, or of the
    /// field itself for actor 0. Established from the routine's code (the user's allowed last resort), which writes
    /// three consecutive bytes of the model, or of the field state for actor 0. Script context: slot 2 +0x277D sets
    /// the Posse Leader's colour to (0, 0, 0) right after placing him (+0x2768).
    /// </summary>
    [EventNative("actor.model_colour", 0x7b9b91806ff3f708)]
    private void ActorModelColour(EventNativeCall call)
    {
        NativeArguments(call, 4);
        var actor = call.Arguments[0];
        var red = call.Arguments[1];
        var green = call.Arguments[2];
        var blue = call.Arguments[3];
        Emit(new Instruction(world =>
        {
            int who = actor(world);
            byte r = (byte)red(world), g = (byte)green(world), b = (byte)blue(world);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (who == 0) stage.SetFieldColour(r, g, b);
                else stage.SetActorModelColour(who, r, g, b);
            });
        }));
    }

    /// <summary>
    /// <c>actor_model_colour_clear(actor)</c>: sets the three colour bytes of the actor's model to 0 (with no special
    /// case for actor 0). Established from the routine's code (the user's allowed last resort). Script context: in the
    /// truck (slot 70 +0x24DC..+0x2546) each Musketeer, actors 13 to 16, is placed and then cleared, and actor 1 last.
    /// </summary>
    [EventNative("actor.model_colour_clear", 0x1a004328f81b5462)]
    private void ActorModelColourClear(EventNativeCall call)
    {
        NativeArguments(call, 1);
        var actor = call.Arguments[0];
        Emit(new Instruction(world =>
        {
            int who = actor(world);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.SetActorModelColour(who, 0, 0, 0));
        }));
    }

    /// <summary>
    /// <c>actor_scale(actor, x, y, z)</c>: sets the actor's scale per axis, 4096 being 1.0. Established from the
    /// routine's code (the user's allowed last resort): it stores the three values as half-words next to the actor's
    /// rotation, and the retail arguments are scale-like (slot 72 +0x2A30 gives Kalivos, actor 9, 6400 on every axis,
    /// 1.5625 times, before the corridor chase).
    /// </summary>
    [EventNative("actor.scale", 0x47a227d7db3e6826)]
    private void ActorScale(EventNativeCall call)
    {
        NativeArguments(call, 4);
        var actor = call.Arguments[0];
        var x = call.Arguments[1];
        var y = call.Arguments[2];
        var z = call.Arguments[3];
        Emit(new Instruction(world =>
        {
            int who = actor(world);
            short sx = (short)x(world), sy = (short)y(world), sz = (short)z(world);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.SetActorScale(who, sx, sy, sz));
        }));
    }

    /// <summary>
    /// <c>actor_place_at(actor, reference, dx, dy, dz)</c>: moves the actor to the reference actor's position plus an
    /// offset in map units; actor 0 on either side is the player. Established from the routine's code (the user's
    /// allowed last resort); two slots link it as separate copies with identical behaviour. Script context: slot 2
    /// +0x2768 places the Posse Leader (22) 24 units behind the player, and slot 24 +0x46A5 puts actor 52, just
    /// created with no position, where the player stands.
    /// </summary>
    [EventNative("actor.place_at", 0xca32e7023c7efac1, 0x1629ae34f17883ae)]
    private void ActorPlaceAt(EventNativeCall call)
    {
        NativeArguments(call, 5);
        var actor = call.Arguments[0];
        var reference = call.Arguments[1];
        var dx = call.Arguments[2];
        var dy = call.Arguments[3];
        var dz = call.Arguments[4];
        Emit(new Instruction(world =>
        {
            int who = actor(world), from = reference(world);
            var offset = FieldPosition.MapUnits(dx(world), dy(world), dz(world));
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
                stage.PlaceActor(who, stage.ActorPosition(from) + offset));
        }));
    }

    /// <summary>
    /// <c>player_beside_actor_50()</c>: moves the player to actor 50's position plus 8 map units along x. Established from
    /// the routine's code (the user's allowed last resort), which names actor 50 and the offset itself. Script context:
    /// slot 24 +0x572E, after the camera has followed actor 50, then focuses the camera on the player.
    /// </summary>
    [EventNative("player.beside_actor_50", 0xa7893eb8ce4e962e)]
    private void PlayerBesideActor50(EventNativeCall call)
    {
        NativeArguments(call, 0);
        Emit(new Instruction(static _ => new EventCommand(static (IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            stage.PlaceActor(0, stage.ActorPosition(50) + new FieldPosition(8 << 8, 0, 0)))));
    }

    /// <summary>
    /// <c>player_side_of_actor_68()</c>: which side of actor 68 the player stands on (<see cref="Quadrant"/>).
    /// Established from the routine's code (the user's allowed last resort), which names actor 68. Script context:
    /// slot 23 +0x32D9, when Ashley finds the fallen Musketeer (actor 68), stores the result in var[63] and walks
    /// Ashley to him along one of four paths; the footage shows her walk over and kneel as the room fades in (440.05 s),
    /// before the first line (0x3383, 443.2 s).
    /// </summary>
    [EventNative("player.side_of_actor_68", 0x4979fb6365d0ecd2)]
    private void PlayerSideOfActor68(EventNativeCall call)
    {
        NativeArguments(call, 0);
        Emit(new Instruction(static _ => new EventCommand(static (IFieldStage stage, FieldWorld world, in PresentationReceipt _) =>
            world.Result = Quadrant(stage.ActorPosition(68), stage.ActorPosition(0)))));
    }

    /// <summary>
    /// The side of <paramref name="reference"/> that <paramref name="player"/> is on: bit 1 when the reference is at a
    /// lower x, bit 0 when it is at a lower z, comparing whole map units (rounded towards zero).
    /// </summary>
    internal static int Quadrant(FieldPosition reference, FieldPosition player) =>
        (reference.X / 256 < player.X / 256 ? 2 : 0) | (reference.Z / 256 < player.Z / 256 ? 1 : 0);

    /// <summary>
    /// <c>player_point(x, y, z)</c>: sets the player's point (<see cref="IFieldStage.SetPlayerPoint"/>). Established
    /// from the routine's code (the user's allowed last resort). Script context: in the Millennium Puzzle every room
    /// change sets it right after starting the dash into the room (slot 25 +0x3ECC, +0x40F2, +0x4438).
    /// </summary>
    [EventNative("player.point", 0x884e10c9b892eeb0)]
    private void PlayerPoint(EventNativeCall call)
    {
        NativeArguments(call, 3);
        var x = call.Arguments[0];
        var y = call.Arguments[1];
        var z = call.Arguments[2];
        Emit(new Instruction(world =>
        {
            short px = (short)x(world), py = (short)y(world), pz = (short)z(world);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.SetPlayerPoint(px, py, pz));
        }));
    }
}
