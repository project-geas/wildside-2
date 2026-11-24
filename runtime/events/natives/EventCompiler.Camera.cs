// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native camera routines: synchronous changes of <see cref="FieldWorld.Camera"/>. Each behaviour was established by
/// reading the routine's code (the user's allowed last resort, local disassembly from the native survey) and is
/// written independently as state changes of <see cref="FieldCamera"/>. Survey clusters are named for cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0001 cam_set_angles(pitch, yaw, distance, ease): see <see cref="FieldCamera.SetAngles"/>. 1,348 sites in 113 slots.</summary>
    [EventNative("cam_set_angles", 0x47f5651ec59953a3)]
    private void CameraSetAngles(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Camera.SetAngles(a[0], a[1], a[2], a[3]));

    /// <summary>
    /// C0002 cam_focus_actor(actor, flags, dx, dy, dz): focuses the camera on an actor's position plus the offsets in
    /// script units (shifted left by 8). Actor 0 and -1 name <see cref="FieldWorld.Player"/>; any other value is looked
    /// up with <see cref="FieldWorld.Actor"/>. Flags as <see cref="FieldCamera.Focus"/>.
    /// </summary>
    [EventNative("cam_focus_actor", 0x1258a05fbaeb62b7)]
    private void CameraFocusActor(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
    {
        var point = a[0] is 0 or -1 ? world.Player : world.Actor(a[0]).Position;
        world.Camera.Focus(point.X + (a[2] << 8), point.Y + (a[3] << 8), point.Z + (a[4] << 8), a[1]);
    });

    /// <summary>C0003 cam_set_ease(position, angle): see <see cref="FieldCamera.SetEase"/>.</summary>
    [EventNative("cam_set_ease", 0x4857bb9731709e61)]
    private void CameraSetEase(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Camera.SetEase(a[0], a[1]));

    /// <summary>
    /// C0004 cam_track_actor(task, actor, dx, dy, dz): toggles a task and stores what it follows; see
    /// <see cref="FieldOverlay.TrackCamera"/>. The task's per-frame handler (in 680 of 696 sites the same handler
    /// code) is not implemented yet.
    /// </summary>
    [EventNative("cam_track_actor", 0x749f994412ede94b)]
    private void CameraTrackActor(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.TrackCamera(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0008 cam_set_focus(x, y, z, flags): see <see cref="FieldCamera.SetFocus"/>.</summary>
    [EventNative("cam_set_focus", 0x4f0c9d63d08d148e)]
    private void CameraSetFocus(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Camera.SetFocus(a[0], a[1], a[2], a[3]));

    /// <summary>
    /// C0014 cam_angles_to_vars(base): var[base] = pitch target, var[base + 1] = yaw target rounded toward zero to an
    /// eighth of a turn, var[base + 2] = distance target.
    /// </summary>
    [EventNative("cam_angles_to_vars", 0xa7926f0e21984220)]
    private void CameraAnglesToVariables(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        world.Variables[a[0]] = world.Camera.PitchTarget;
        world.Variables[a[0] + 1] = FieldCamera.EighthTurn(world.Camera.YawTarget);
        world.Variables[a[0] + 2] = world.Camera.DistanceTarget;
    });

    /// <summary>C0022 cam_is_settled(): 1 while the camera is still moving, see <see cref="FieldCamera.Moving"/>.</summary>
    [EventNative("cam_is_settled", 0xeca7719f397884ea)]
    private void CameraMoving(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Camera.Moving());

    /// <summary>C0039 cam_push_angles(): see <see cref="FieldOverlay.PushAngles"/>.</summary>
    [EventNative("cam_push_angles", 0x3a22dbd173df382b)]
    private void CameraPushAngles(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.PushAngles(world.Camera));

    /// <summary>C0046 cam_pop_angles(flags): see <see cref="FieldOverlay.PopAngles"/>.</summary>
    [EventNative("cam_pop_angles", 0x488b68afc124138a)]
    private void CameraPopAngles(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.PopAngles(world.Camera, a[0]));
}
