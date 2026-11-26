// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>A point in field space: three 32-bit coordinates with 8 fractional bits (script units are shifted left by 8).</summary>
using System;
public sealed class FieldPoint
{
    public int X, Y, Z;

    public void Set(int x, int y, int z) { X = x; Y = y; Z = z; }
    public void CopyFrom(FieldPoint other) { X = other.X; Y = other.Y; Z = other.Z; }
}

/// <summary>
/// The field camera: the retail camera block the native routines read and write (the block the overlays reach through
/// service-table entry 0x34). Every value has a <b>target</b>, which scripts set, and an <b>applied</b> copy the camera
/// actually uses; the camera eases the applied copy toward the target every frame using <see cref="PositionEase"/> and
/// <see cref="AngleEase"/>. A routine that "snaps" writes both. Offsets are the block's own, for cross-reference.
/// </summary>
/// <remarks>
/// Established from the native routines' code (the user's allowed last resort): cam_set_angles, cam_focus_actor,
/// cam_set_focus, cam_set_ease, cam_is_settled, cam_angles_to_vars and cam_push/pop_angles. The per-frame easing
/// itself runs in the executable and is not reproduced here: the field scene that renders the camera owns it.
/// </remarks>
public sealed partial class FieldCamera
{
    /// <summary>+0x04 (s16): the camera's distance from its focus, target. cam_set_angles writes 512 for -2.</summary>
    public short DistanceTarget;
    /// <summary>+0x06 (s16): the distance applied.</summary>
    public short DistanceApplied;
    /// <summary>+0x08 (s16): the easing divisor of the focus (scripts use 1, 6 and 8).</summary>
    public short PositionEase;
    /// <summary>+0x0A (s16): the easing divisor of the angles and distance.</summary>
    public short AngleEase;
    /// <summary>
    /// +0x14, +0x18, +0x1C (32-bit words): a point whose low halfwords slot 17's flake launcher reads as script units
    /// when field mode bit 2 is clear (it takes the focus target in map units otherwise). Its meaning is not established.
    /// </summary>
    public readonly FieldPoint Point14 = new();
    /// <summary>+0x34..+0x3C: the point the camera looks at, target.</summary>
    public readonly FieldPoint FocusTarget = new();
    /// <summary>+0x44..+0x4C: the focus applied.</summary>
    public readonly FieldPoint FocusApplied = new();
    /// <summary>+0x84..+0x8C: a second target vector; its meaning is not established. cam_is_settled compares it.</summary>
    public readonly FieldPoint AuxiliaryTarget = new();
    /// <summary>+0x94..+0x9C: the applied copy of <see cref="AuxiliaryTarget"/>.</summary>
    public readonly FieldPoint AuxiliaryApplied = new();
    /// <summary>+0xA4 (s16): pitch, target, in 4096ths of a turn.</summary>
    public short PitchTarget;
    /// <summary>+0xA6 (s16): yaw, target, in 4096ths of a turn.</summary>
    public short YawTarget;
    /// <summary>
    /// +0xAA (s16): the fourth half-word of the target angle vector (pitch, yaw, +0xA8, +0xAA). cam_set_angles clears it;
    /// nothing else in the native routines writes it. Its use is not established.
    /// </summary>
    public short TargetAngleFourth;
    /// <summary>+0xAC (s16): pitch applied.</summary>
    public short PitchApplied;
    /// <summary>+0xAE (s16): yaw applied.</summary>
    public short YawApplied;

    /// <summary>A field of cam_set_angles that keeps its current value.</summary>
    public const int Keep = -1;
    /// <summary>The cam_set_angles distance that means <see cref="DefaultDistance"/>.</summary>
    public const int DefaultDistanceRequest = -2;
    public const short DefaultDistance = 512;
    /// <summary>The flags bit of cam_focus_actor, cam_set_focus and cam_pop_angles that writes the target only (the camera eases).</summary>
    public const int TargetOnly = 0x8000;
    /// <summary>cam_is_settled treats a difference below this as arrived.</summary>
    public const int SettleTolerance = 24;

    /// <summary>
    /// cam_set_angles(pitch, yaw, distance, ease): clears <see cref="TargetAngleFourth"/>; then each of pitch, yaw and
    /// distance that is not <see cref="Keep"/> is stored (16 bits) as its target, and also as its applied value unless
    /// its bit of <paramref name="ease"/> is set (bit 0 pitch, bit 1 yaw, bit 2 distance). A distance of
    /// <see cref="DefaultDistanceRequest"/> stores <see cref="DefaultDistance"/>.
    /// </summary>
    public void SetAngles(int pitch, int yaw, int distance, int ease)
    {
        TargetAngleFourth = 0;
        if (pitch != Keep)
        {
            PitchTarget = (short)pitch;
            if ((ease & 1) == 0) PitchApplied = (short)pitch;
        }
        if (yaw != Keep)
        {
            YawTarget = (short)yaw;
            if ((ease & 2) == 0) YawApplied = (short)yaw;
        }
        if (distance != Keep)
        {
            short value = distance == DefaultDistanceRequest ? DefaultDistance : (short)distance;
            DistanceTarget = value;
            if ((ease & 4) == 0) DistanceApplied = value;
        }
    }

    /// <summary>cam_set_ease(position, angle): the two easing divisors, stored as 16 bits.</summary>
    public void SetEase(int position, int angle) { PositionEase = (short)position; AngleEase = (short)angle; }

    /// <summary>
    /// cam_set_focus(x, y, z, flags): the focus target becomes (x, y, z) in script units (shifted left by 8), and the
    /// applied focus too unless <paramref name="flags"/> has <see cref="TargetOnly"/>.
    /// </summary>
    public void SetFocus(int x, int y, int z, int flags) => Focus(x << 8, y << 8, z << 8, flags);

    /// <summary>
    /// cam_set_auxiliary(x, y, z, flags): the second target vector (<see cref="AuxiliaryTarget"/>) becomes (x, y, z) as
    /// given, not shifted, and its applied copy too unless <paramref name="flags"/> has <see cref="TargetOnly"/>.
    /// </summary>
    public void SetAuxiliary(int x, int y, int z, int flags)
    {
        AuxiliaryTarget.Set(x, y, z);
        if ((flags & TargetOnly) == 0) AuxiliaryApplied.Set(x, y, z);
    }

    /// <summary>Sets the focus target, and the applied focus unless <paramref name="flags"/> has <see cref="TargetOnly"/>, to a point already in field units.</summary>
    public void Focus(int x, int y, int z, int flags)
    {
        FocusTarget.Set(x, y, z);
        if ((flags & TargetOnly) == 0) FocusApplied.Set(x, y, z);
    }

    /// <summary>
    /// cam_is_settled: 0 when every target is within <see cref="SettleTolerance"/> of its applied value (focus,
    /// auxiliary vector, pitch, yaw, distance), otherwise 1. Scripts wait while it is 1. Differences are 32-bit.
    /// </summary>
    public int Moving()
    {
        static bool Far(int target, int applied) => unchecked(target - applied) is >= SettleTolerance or <= -SettleTolerance;
        return Far(FocusTarget.X, FocusApplied.X) || Far(FocusTarget.Y, FocusApplied.Y) || Far(FocusTarget.Z, FocusApplied.Z)
            || Far(AuxiliaryTarget.X, AuxiliaryApplied.X) || Far(AuxiliaryTarget.Y, AuxiliaryApplied.Y) || Far(AuxiliaryTarget.Z, AuxiliaryApplied.Z)
            || Far(PitchTarget, PitchApplied) || Far(YawTarget, YawApplied) || Far(DistanceTarget, DistanceApplied) ? 1 : 0;
    }

    /// <summary>The yaw rounded toward zero to a multiple of 512 (an eighth of a turn), as cam_angles_to_vars and cam_push_angles store it.</summary>
    public static int EighthTurn(int yaw) => (yaw < 0 ? yaw + 511 : yaw) >> 9 << 9;
}

public sealed partial class FieldWorld
{
    /// <summary>The field camera the native camera routines drive.</summary>
    public readonly FieldCamera Camera = new();
}

public sealed partial class FieldCamera
{
    /// <summary>+0xB4..+0xB6: a colour in the layout of a GPU primitive's colour bytes, which slot 25's palette flash sets
    /// to white (with +0xB7 = 33, as the actors' shade takes it). How the camera uses it is not established.</summary>
    public byte ShadeRed, ShadeGreen, ShadeBlue;

    /// <summary>+0xB7 (byte): slot 86's toggle clears it when it stops its task; slot 25's palette flash sets it to 33
    /// with the colour before it. Its meaning is not established.</summary>
    public byte ByteB7;
}
