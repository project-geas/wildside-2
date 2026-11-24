// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>
/// Task launchers: natives that start, stop or toggle a task record and fill the parameters its handler reads. The
/// launchers and their handlers live on <see cref="FieldOverlay"/>; <see cref="FieldOverlay.RunTasks"/> runs the
/// handlers every frame. Each behaviour was established by reading the routine's code (the user's allowed last resort)
/// and is written independently. Survey clusters are named for cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0012 cam_rotate_frames(task, pitch, yaw, distance, frames, mode): see <see cref="FieldOverlay.RotateCamera"/>.</summary>
    [EventNative("cam_rotate_frames", 0x5ad89e469246c68e)]
    private void CameraRotateFrames(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.RotateCamera(world.Camera, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0019 cam_rotate_speed(task, pitch, yaw, distance, step, mode): see <see cref="FieldOverlay.EaseCamera"/>.</summary>
    [EventNative("cam_rotate_speed", 0x60045603d4f2d408)]
    private void CameraRotateSpeed(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.EaseCamera(world.Camera, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0026 cam_move_frames(task, x, y, z, frames, mode): see <see cref="FieldOverlay.MoveCamera"/>.</summary>
    [EventNative("cam_move_frames", 0x4bab67d8fcab3ee1)]
    private void CameraMoveFrames(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.MoveCamera(world.Camera, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0031 cam_move_curve(task, actor, x, y, z, step, mode): see <see cref="FieldOverlay.GlideCamera"/>.</summary>
    [EventNative("cam_move_curve", 0x866149b0d0bacd38)]
    private void CameraMoveCurve(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.GlideCamera(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>C0042 cam_track_actor_simple(task, actor): see <see cref="FieldOverlay.TrackCameraSimply"/>.</summary>
    [EventNative("cam_track_actor_simple", 0x945e4b9635932832)]
    private void CameraTrackActorSimple(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Overlay.TrackCameraSimply(a[0], a[1]));

    /// <summary>Slot 70's effect.dust_trail(task, actor): see <see cref="FieldOverlay.ToggleDustTrail"/>.</summary>
    [EventNative("effect.dust_trail", 0xf83fa9e431b7e472)]
    private void DustTrail(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleDustTrail(a[0], a[1]));

    /// <summary>C0011 screen_shake(task, x, y): see <see cref="FieldOverlay.Shake"/>.</summary>
    [EventNative("screen_shake", 0x9dd55d4b867d3f37)]
    private void ScreenShake(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.Shake(world, a[0], a[1], a[2]));

    /// <summary>C0018 task_start_data(task, x, y): see <see cref="FieldOverlay.ShakePattern"/>.</summary>
    [EventNative("task_start_data", 0x891e698f9a9c0bfe)]
    private void ShakePattern(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 3, (world, a) => world.Overlay.ShakePattern(slot, a[0], a[1], a[2]));
    }

    /// <summary>C0036 actor_arc_move(task, actor, step, height, from, to): see <see cref="FieldOverlay.ArcMove"/>.</summary>
    [EventNative("actor_arc_move", 0xb3a69056d00fa7fc)]
    private void ActorArcMove(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 6, (world, a) => world.Overlay.ArcMove(world, slot, a[0], a[1], a[2], a[3], a[4], a[5]));
    }

    /// <summary>
    /// C0102 task_start_inline(task) and slot 10's C0258: start the task in the first free record without looking for a
    /// running one (none: nothing); see <see cref="FieldOverlay.StartTask"/>. The two are codings of the same behaviour.
    /// </summary>
    [EventNative("task_start_inline", 0x5e1f0925e05e2308, 0x1b2711b8d3ee3014)]
    private void TaskStartInline(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartTask(a[0]));

}
