// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>
/// Actor pose natives: motion offset, animation bits, model colour, scale, placement and the player's point. Each is
/// a synchronous change of <see cref="FieldWorld.Actors"/> or the player (state in <c>FieldWorld.ActorPose.cs</c>),
/// actors found with <see cref="FieldWorld.Actor"/>. Each behaviour was established by reading the routine's code (the
/// user's allowed last resort), written independently, and checked against the scripts that call it.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// <c>actor_motion_offset(actor, frames)</c>: see <see cref="FieldActor.MotionOffset"/>. Script context: slot 2
    /// +0x5BD8..+0x5C80 gives fifteen T'Bok villagers offsets of 0 to 40 frames one after another, and slot 24 +0x268E
    /// gives actors 58 and 52 the same 18, so idle motions do not run in step.
    /// </summary>
    [EventNative("actor.motion_offset", 0xf2e1f59c6feac73d)]
    private void ActorMotionOffset(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(a[0]).MotionOffset = a[1]);

    /// <summary>
    /// <c>actor_toggle_anim_4000(actor)</c>: toggles bit 0x4000 of <see cref="FieldActor.Animation"/> and returns the
    /// new animation word. Script context: it always follows actor_set_anim on the same actor, so it marks the
    /// animation just chosen; slot 1 +0x1BE9, +0x1C60 and +0x1CBD do this for actor 85 three times while the camera
    /// circles it. What the bit does is not established. The routine's own code (slot 7 +0xFCBC, read as the user's
    /// allowed last resort) finds the actor record by its id, flips the bit of the animation halfword at the record's
    /// +0x02 and returns that word: the scripts that call it for its value wait for it to be non-zero (slot 7
    /// +0x0C4A waits for <c>actor_toggle_anim_4000(128)</c>), so the word is what the wait sees.
    /// </summary>
    [EventNative("actor.toggle_anim_4000", 0x1536d9830166932d)]
    private void ActorToggleAnimation4000(EventNativeCall call) => NativeValue(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Animation = (short)(actor.Animation ^ 0x4000);
        return actor.Animation;
    });

    /// <summary>
    /// <c>actor_toggle_anim_8000(actor)</c>: toggles bit 0x8000 of <see cref="FieldActor.Animation"/> and returns the
    /// new animation word. Script context: slot 72 +0x1A70 sets it on actor 6 and +0x1B20 clears it again just before
    /// actor_set_anim(6, 0). What the bit does is not established. The routine's own code (slot 72 +0xE370, read as
    /// the user's allowed last resort) is the one of <see cref="ActorToggleAnimation4000"/> with the other bit, and it
    /// returns that word as well.
    /// </summary>
    [EventNative("actor.toggle_anim_8000", 0x383a15f2de4adf67)]
    private void ActorToggleAnimation8000(EventNativeCall call) => NativeValue(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Animation = (short)(actor.Animation ^ 0x8000);
        return actor.Animation;
    });

    /// <summary>
    /// <c>actor_6_clear_box_size()</c>: actor 6's box size (<see cref="FieldActor.BoxSizeX"/>…, the bytes actor_set_box_size
    /// writes) to 0; the routine names the actor itself. Script context: slot 72 +0x1EF3, just before a task is started
    /// with argument 9.
    /// </summary>
    [EventNative("actor.clear_box_size_6", 0x91e93a6a9a396ae4)]
    private void ActorClearBoxSize6(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(6);
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0;
    });

    /// <summary>
    /// <c>actor_flag50_40(actor, on)</c>: sets (non-zero) or clears bit 0x40 of the actor's
    /// <see cref="FieldActor.Flags50"/>, the word actor_change_flags also edits. What the bit does is not established.
    /// Script context: slot 23 +0x30DC sets it on Musketeer 67 as he says "That clumsy fool!" and +0x310D clears it after
    /// that page.
    /// </summary>
    [EventNative("actor.flag50_40", 0xc84dd5f8864c284a)]
    private void ActorFlag50Bit40(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Flags50 = (ushort)(a[1] != 0 ? actor.Flags50 | 0x40 : actor.Flags50 & ~0x40);
    });

    /// <summary>
    /// <c>actor_slot_yaw(index, yaw)</c>: <see cref="FieldActor.RotationY"/> of the actor at table index <c>index</c>
    /// (no lookup by id: the routine indexes the table directly) becomes <c>yaw</c>. Script context: slot 1 +0x1C69
    /// passes 85 and 3071 right after actor_set_anim(85, 1) and the animation toggle on actor 85, so the script uses
    /// the id as the index. Retail's table is a fixed array, so an index past the actors in use writes an unused entry,
    /// whose rotation the actor builder clears (0x8005E028..30) before any actor uses it: nothing here. Slot 1's field 54
    /// (after Lilka hears of the granary) holds two actors when +0x1C69 runs.
    /// </summary>
    [EventNative("actor.index_yaw", 0x23af72802d0d69aa)]
    private void ActorIndexYaw(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        if (a[0] < 0 || a[0] >= world.Actors.Count) return;
        world.Actors[a[0]].RotationY = (short)a[1];
    });

    /// <summary>
    /// <c>actor_model_colour(actor, red, green, blue)</c>: the actor's three model colour bytes, or the field's
    /// (<see cref="FieldWorld.FieldRed"/>…) for actor 0. Script context: slot 2 +0x277D sets the Posse Leader's to
    /// (0, 0, 0) right after placing him (+0x2768).
    /// </summary>
    [EventNative("actor.model_colour", 0x7b9b91806ff3f708, 0x02bc3261963db780)]
    private void ActorModelColour(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        if (a[0] == 0) { world.FieldRed = (byte)a[1]; world.FieldGreen = (byte)a[2]; world.FieldBlue = (byte)a[3]; return; }
        var actor = world.Actor(a[0]);
        actor.ModelRed = (byte)a[1]; actor.ModelGreen = (byte)a[2]; actor.ModelBlue = (byte)a[3];
    });

    /// <summary>
    /// <c>actor_model_colour_clear(actor)</c>: the actor's three model colour bytes to 0 (with no special case for
    /// actor 0). Script context: in the truck (slot 70 +0x24DC..+0x2546) each Musketeer, actors 13 to 16, is set up
    /// and then cleared, and actor 1 last.
    /// </summary>
    [EventNative("actor.model_colour_clear", 0x1a004328f81b5462)]
    private void ActorModelColourClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.ModelRed = actor.ModelGreen = actor.ModelBlue = 0;
    });

    /// <summary>
    /// <c>actor_scale(actor, x, y, z)</c>: <see cref="FieldActor.ScaleX"/>, Y and Z. The routine stores x and y with
    /// one 32-bit write of <c>y &lt;&lt; 16 | x</c> (as actor_set_rotation does), so a negative x also sets every bit
    /// of y. The arguments are scale-like: slot 72 +0x2A30 gives Kalivos, actor 9, 6400 on every axis (1.5625 times)
    /// before the corridor chase.
    /// </summary>
    [EventNative("actor.scale", 0x47a227d7db3e6826)]
    private void ActorScale(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        uint packed = (uint)(a[2] << 16) | (uint)a[1];
        actor.ScaleX = (short)packed; actor.ScaleY = (short)(packed >> 16); actor.ScaleZ = (short)a[3];
    });

    /// <summary>
    /// <c>actor_place_at(actor, reference, dx, dy, dz)</c>: the actor's position becomes the reference's plus the
    /// offset in script units (shifted left by 8); actor 0 on either side is the player
    /// (<see cref="FieldWorld.PlacementOf"/>). The 30 fingerprints are copies linked into different slots that are
    /// word for word the same apart from slot addresses (checked by comparing the routines). Script context: slot 2
    /// +0x2768 places the Posse Leader (22) 24 units behind the player, and slot 24 +0x46A5 puts actor 52, just set
    /// up with no position, where the player stands.
    /// </summary>
    [EventNative("actor.place_at",
        0x0a51767261935500, 0x13a34f993c5bdb6f, 0x1629ae34f17883ae, 0x18ab982536b6692c, 0x22666d59fb5d9e1d,
        0x2aad529780b125eb, 0x39e46e14fc407115, 0x49df36641125935a, 0x52b4a6c6eeb88b53, 0x7f1c14756b24be94,
        0x8239b7e0342f0327, 0x8709b61dbe1f2146, 0x890e8e54dcc5e8b3, 0x97fb4321cfabdb1e, 0x9fc94e8110de5df1,
        0xa14cdb4aba0d7f20, 0xa153c2f0a7ae8ac8, 0xab0853b00f6a621f, 0xaed75d10189dbbc3, 0xbfa16d4d4f9baf91,
        0xc50848cd7fe140d3, 0xca32e7023c7efac1, 0xd1fa8cbb4afe2018, 0xdacfc4f138823e40, 0xea8ede54e60e1a03,
        0xebe256efe0da8749, 0xf413b92be5edc5d3, 0xf601ab40ccd4a763, 0xf677fdba99af527a, 0xfffd6e83f98983ad)]
    private void ActorPlaceAt(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
    {
        var from = world.PlacementOf(a[1]);
        world.PlacementOf(a[0]).Set(from.X + (a[2] << 8), from.Y + (a[3] << 8), from.Z + (a[4] << 8));
    });

    /// <summary>
    /// <c>player_beside_actor_50()</c>: the player's position becomes actor 50's plus 8 map units (2048) along x; the
    /// routine names the actor and the offset itself. Script context: slot 24 +0x572E, after the camera has followed
    /// actor 50, then focuses the camera on the player.
    /// </summary>
    [EventNative("player.beside_actor_50", 0xa7893eb8ce4e962e)]
    private void PlayerBesideActor50(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var reference = world.Actor(50).Position;
        world.Leader.Position.Set(reference.X + 2048, reference.Y, reference.Z);
    });

    /// <summary>
    /// <c>player_side_of_actor_68()</c>: <see cref="FieldWorld.SideOf"/> actor 68; the routine names the actor itself.
    /// Script context: slot 23 +0x32D9, when Ashley finds the fallen Musketeer (actor 68), stores the result in
    /// var[63] and walks her to him along one of four paths; the footage shows her walk over and kneel as the room
    /// fades in (440.05 s), before the first line (0x3383, 443.2 s).
    /// </summary>
    [EventNative("player.side_of_actor_68", 0x4979fb6365d0ecd2)]
    private void PlayerSideOfActor68(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.SideOf(world.Actor(68).Position));

    /// <summary>
    /// <c>player_point(x, y, z)</c>: <see cref="FieldWorld.PlayerPointX"/>, Y and Z (16 bits each). Script context: in
    /// the Millennium Puzzle every room change sets it right after starting the dash into the room (slot 25 +0x3ECC,
    /// +0x40F2, +0x4438).
    /// </summary>
    [EventNative("player.point", 0x884e10c9b892eeb0)]
    private void PlayerPoint(EventNativeCall call) => NativeEffect(call, 3, (world, a) =>
    {
        world.PlayerPointX = (short)a[0]; world.PlayerPointY = (short)a[1]; world.PlayerPointZ = (short)a[2];
    });
}
