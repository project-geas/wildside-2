// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Native camera routines: synchronous changes of <see cref="FieldWorld.Camera"/>. Each behaviour was established by
/// reading the routine's code (the user's allowed last resort, local disassembly from the native survey) and is
/// written independently as state changes of <see cref="FieldCamera"/>. Survey clusters are named for cross-reference.
/// </summary>
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using System;
using Wol.Engine.Flow;
public sealed partial class EventCompiler
{
    /// <summary>C0001 cam_set_angles(pitch, yaw, distance, ease): see <see cref="FieldCamera.SetAngles"/>. 1,348 sites in 113 slots.</summary>
    [EventNative("cam_set_angles", 0x47f5651ec59953a3)]
    private void CameraSetAngles(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Camera.SetAngles(a[0], a[1], a[2], a[3]));

    /// <summary>C0002 cam_focus_actor(actor, flags, dx, dy, dz): see <see cref="FieldWorld.FocusCamera"/>.</summary>
    [EventNative("cam_focus_actor", 0x1258a05fbaeb62b7)]
    private void CameraFocusActor(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.FocusCamera(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0003 cam_set_ease(position, angle): see <see cref="FieldCamera.SetEase"/>.</summary>
    [EventNative("cam_set_ease", 0x4857bb9731709e61)]
    private void CameraSetEase(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Camera.SetEase(a[0], a[1]));

    /// <summary>
    /// C0004 cam_track_actor(task, actor, dx, dy, dz): toggles a task and stores what it follows; see
    /// <see cref="FieldOverlay.TrackCamera"/>. The task's per-frame handler is <see cref="FieldOverlay.TrackStep"/> (in
    /// 680 of 696 sites the id selects that handler code); <see cref="FieldOverlay.RunTasks"/> runs it every frame.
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

    /// <summary>cam_yaw_to_var(index): writes camera +0xA6 (YawTarget) to var[index] (slots 3 and 38).</summary>
    [EventNative("cam_yaw_to_var", 0xbb75220324a43976)]
    private void CameraYawToVariable(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.Camera.YawTarget);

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

public sealed partial class EventCompiler
{
    /// <summary>Slot 56 cam_save(), 4 sites: see <see cref="FieldOverlay.SaveCamera"/>.</summary>
    [EventNative("camera.save", 0xccdc5edb1cded005)]
    private void CameraSave(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SaveCamera(world.Camera));

    /// <summary>Slot 56 cam_restore(), 4 sites: see <see cref="FieldOverlay.RestoreCamera"/>.</summary>
    [EventNative("camera.restore", 0xc7af57c9ccb21c17)]
    private void CameraRestore(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.RestoreCamera(world.Camera));

    /// <summary>Slot 57 rotation stop(task), 1 site: see <see cref="FieldOverlay.StopCameraRotation"/>.</summary>
    [EventNative("camera.rotate_stop", 0x2853c0afeded0209)]
    private void CameraRotateStop(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StopCameraRotation(a[0]));

    /// <summary>C0534 cam_chase_actor(task, actor, frames, mode, dx, dy, dz): see <see cref="FieldOverlay.ChaseCamera"/>.</summary>
    [EventNative("camera.chase_actor", 0x6339131d9edf10ca)]
    private void CameraChaseActor(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.ChaseCamera(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>C0100 cam_shift(task, dx, dy, dz, frames): see <see cref="FieldOverlay.ShiftCamera"/>.</summary>
    [EventNative("camera.shift", 0x7121b75c4f03c50d)]
    private void CameraShift(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ShiftCamera(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// camera_path(task, keys) (4 sites in slots 2, 3, 66 and 70): see <see cref="FieldOverlay.StartCameraPath"/>. The
    /// keys are read at the script address (expression 0x15): a count n, n keys of six halfwords and the speed, when the
    /// task starts, as the routine reads them.
    /// </summary>
    [EventNative("camera.path_start", 0xf52c107c18a7e056)]
    private void CameraPathStart(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            if (world.Overlay.FindTask(a[0]) >= 0) return;
            int count = Math.Clamp((int)BinaryPrimitives.ReadInt16LittleEndian(slot.ScriptData(a[1], 2, halfwords: true, "camera.path_start")), 0, FieldOverlay.CameraPathCapacity);
            var bytes = slot.ScriptData(a[1], 2 * (2 + 6 * count), halfwords: true, "camera.path_start");
            var path = new short[2 + 6 * count];
            for (int i = 0; i < path.Length; i++) path[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes[(2 * i)..]);
            world.Overlay.StartCameraPath(a[0], path);
        });
    }

    /// <summary>camera.glide(task, actor, frames, mode): see <see cref="FieldOverlay.ToggleGlide"/>. 9 sites in slot 3.</summary>
    [EventNative("camera.glide", 0x4eb01062b9cca4d3)]
    private void CameraGlide(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.ToggleGlide(world, a[0], a[1], a[2], a[3]));

    /// <summary>Slots 52 and 59 camera flag (0x9f7151cf072a49fb, 2 sites): sets camera +0x64 = 1.</summary>
    [EventNative("camera.flag_100", 0x9f7151cf072a49fb)]
    private void CameraFlag100(EventNativeCall call) => NativeEffect(call, 0, (_, _) => { });
}
