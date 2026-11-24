// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>
/// Scene-specific camera natives of the opening chapters, over the shared <see cref="FieldCamera"/> and the field
/// mode word. Each behaviour was established by reading the routine's code (the user's allowed last resort), written
/// independently, and checked against the scripts that call it.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// <c>cam_turn_yaw(delta)</c>: adds <c>delta</c> to the yaw target and to the applied yaw (16 bits each), so the
    /// camera turns at once. Script context: slot 1 +0x32D4..+0x34CB alternates +512 and -512 (an eighth of a turn
    /// either way) in Lilka's village.
    /// </summary>
    [EventNative("camera.turn_yaw", 0x70a96286c5d1c2df)]
    private void CameraTurnYaw(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        world.Camera.YawTarget = (short)(world.Camera.YawTarget + a[0]);
        world.Camera.YawApplied = (short)(world.Camera.YawApplied + a[0]);
    });

    /// <summary>
    /// <c>cam_yaw_sixteenth()</c>: the yaw target divided by 256 (a sixteenth of a turn), rounded towards zero.
    /// Script context: slot 1 +0x6327 stores it in var[0] and gives the leader a different step list for each value.
    /// </summary>
    [EventNative("camera.yaw_sixteenth", 0xa3080d1ff27fdb9c)]
    private void CameraYawSixteenth(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Camera.YawTarget / 256);

    /// <summary>
    /// <c>cam_set_auxiliary(x, y, z, flags)</c>: the camera's second target vector (<see cref="FieldCamera.AuxiliaryTarget"/>)
    /// becomes (x, y, z) as given, not shifted, and its applied copy too unless <c>flags</c> has
    /// <see cref="FieldCamera.TargetOnly"/>. Script context: slot 25 +0x4B31 restores it from var[1..3], which
    /// <see cref="CameraToVariables"/> saved at +0x4A95; slot 24 +0x5B65 sets (256, -32, 256).
    /// </summary>
    [EventNative("camera.set_auxiliary", 0x2f8638a18a3d206e)]
    private void CameraSetAuxiliary(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        world.Camera.AuxiliaryTarget.Set(a[0], a[1], a[2]);
        if ((a[3] & FieldCamera.TargetOnly) == 0) world.Camera.AuxiliaryApplied.Set(a[0], a[1], a[2]);
    });

    /// <summary>
    /// <c>cam_to_vars(base)</c>: var[base..base + 2] = the auxiliary target as stored, var[base + 3..base + 5] = the
    /// focus target in script units (divided by 256, rounded towards zero). Script context: slot 25 +0x4A95 saves the
    /// camera to var[1..6] (and its angles to var[7..9]) before a scripted camera move over actors 116 to 123, and
    /// +0x4B1C..+0x4B52 restores focus, auxiliary vector and angles from them.
    /// </summary>
    [EventNative("camera.to_vars", 0xa3d4aa5ceef7f035)]
    private void CameraToVariables(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var camera = world.Camera;
        world.Variables[a[0]] = camera.AuxiliaryTarget.X;
        world.Variables[a[0] + 1] = camera.AuxiliaryTarget.Y;
        world.Variables[a[0] + 2] = camera.AuxiliaryTarget.Z;
        world.Variables[a[0] + 3] = camera.FocusTarget.X / 256;
        world.Variables[a[0] + 4] = camera.FocusTarget.Y / 256;
        world.Variables[a[0] + 5] = camera.FocusTarget.Z / 256;
    });

    /// <summary>
    /// <c>camera_hold(on)</c>: sets (non-zero) or clears <see cref="FieldWorld.CameraHeld"/> in the field mode word.
    /// The eight fingerprints are copies linked into different slots that are word for word the same apart from slot
    /// addresses (checked by comparing the routines). Script context: in the Millennium Puzzle (slot 25 +0x3034 on,
    /// +0x30E3 off; +0x4AA7 on, +0x4B49 off) the bit brackets scripted camera moves; slot 24 sets it off at +0x45E6 and
    /// on at +0x5B5C.
    /// </summary>
    [EventNative("camera.hold", 0x3544a8e027a7a4f3, 0x65c5a6532e0b9874, 0x71b58e59a99527ba, 0x9568fc7fb7b7179f,
        0xc400691801a53fa4, 0xca042b7eb1fd1ef1, 0xd9f82eaf49be5750, 0xdb8ff6cdce5890ad)]
    private void CameraHold(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        if (a[0] != 0) world.FieldMode |= FieldWorld.CameraHeld;
        else world.FieldMode &= ~FieldWorld.CameraHeld;
    });
}
