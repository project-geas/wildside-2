// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The camera tasks: their launchers' parameters (overlay globals), the launchers and the per-frame handlers. Each was
/// established by reading the launcher's and the handler's code (the user's allowed last resort) and is written
/// independently. They move the camera's targets; the per-frame easing of the applied values toward the targets is the
/// field scene's (see <see cref="FieldCamera"/>), and only the handlers that write applied values here do so.
/// </summary>
/// <remarks>Integer division truncates toward zero, as the R3000's does; values the routines keep as halfwords are
/// <see cref="short"/>.</remarks>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The halfword each counting handler keeps in its own record: the frame counter of rotate_frames (record +0x0C) and
    /// of move_frames (record +0x04).
    /// </summary>
    public readonly short[] TaskFrames = new short[TaskCount];

    /// <summary>True when the camera reaches its targets at once: either ease divisor is 1 (camera +0x08, +0x0A).</summary>
    private static bool FollowsAtOnce(FieldCamera camera) => camera.PositionEase == 1 || camera.AngleEase == 1;

    // ---- camera.rotate_frames (C0012) ----------------------------------------------------------------------------------

    /// <summary>One 36-byte keyframe of cam_rotate_frames: current values and steps (8 fraction bits), end values, frames.</summary>
    public sealed class RotationKey
    {
        public int Pitch, Yaw, Distance;
        public int PitchStep, YawStep, DistanceStep;
        public short EndPitch, EndYaw, EndDistance;
        public short Frames;
    }

    /// <summary>The keyframe queue, the number not yet finished and the one playing (overlay globals).</summary>
    public readonly List<RotationKey> RotationKeys = new();
    public int RotationPending, RotationIndex;

    /// <summary>
    /// cam_rotate_frames(task, pitch, yaw, distance, frames, mode), 340 reached sites: queues a keyframe that turns the
    /// camera's pitch, yaw and distance targets (-1 keeps one) over <paramref name="frames"/> frames.
    /// </summary>
    /// <remarks>
    /// <para>When no keyframe is pending the queue restarts: the task starts in the first free record (its counter
    /// cleared) and the keyframe starts at the camera's targets; otherwise it starts at the previous keyframe's end
    /// values. Steps are (end - start) / frames in 1/256 units. Pitch takes the shorter of the direct way and the way to
    /// end - 4095. Yaw by <paramref name="mode"/>: 0 always upwards (to end + 4095 unless the end is above the start), 1
    /// always downwards (to end - 4095 unless it is below), 2 the shorter of the two, except that an end equal to the
    /// camera's current yaw target means no turn. Retail wraps by 4095, not 4096. Any other mode leaves the yaw step
    /// unset in retail and is rejected, as is 0 frames (a division by zero).</para>
    /// </remarks>
    public void RotateCamera(FieldCamera camera, int task, int pitch, int yaw, int distance, int frames, int mode)
    {
        if ((short)frames == 0) throw new InvalidOperationException("cam_rotate_frames over 0 frames divides by zero");
        if ((short)yaw != -1 && (short)mode is not (0 or 1 or 2)) throw new InvalidOperationException($"cam_rotate_frames mode {mode} leaves the yaw step unset");
        short startPitch, startYaw, startDistance;
        if (RotationPending == 0)
        {
            int record = StartTask(task);
            if (record >= 0) TaskFrames[record] = 0;
            RotationKeys.Clear(); RotationIndex = 0;
            startPitch = camera.PitchTarget; startYaw = camera.YawTarget; startDistance = camera.DistanceTarget;
        }
        else
        {
            var previous = RotationKeys[^1];
            startPitch = previous.EndPitch; startYaw = previous.EndYaw; startDistance = previous.EndDistance;
        }
        short wantPitch = (short)pitch, wantYaw = (short)yaw, wantDistance = (short)distance;
        var key = new RotationKey
        {
            Frames = (short)frames,
            EndPitch = wantPitch == -1 ? startPitch : wantPitch,
            EndYaw = wantYaw == -1 ? startYaw : wantYaw,
            EndDistance = wantDistance == -1 ? startDistance : wantDistance,
            Pitch = startPitch << 8, Yaw = startYaw << 8, Distance = startDistance << 8,
        };
        int count = key.Frames;
        if (wantYaw != -1)
        {
            int upwards = ((startYaw < wantYaw ? wantYaw : wantYaw + 4095) << 8) - key.Yaw;
            int downwards = ((wantYaw < startYaw ? wantYaw : wantYaw - 4095) << 8) - key.Yaw;
            switch ((short)mode)
            {
                case 0: key.YawStep = upwards / count; break;
                case 1: key.YawStep = downwards / count; break;
                default:
                    if (wantYaw == camera.YawTarget) { key.Yaw = wantYaw << 8; break; }
                    int up = upwards / count, down = downwards / count;
                    key.YawStep = Math.Abs(down) < Math.Abs(up) ? down : up;
                    break;
            }
        }
        if (wantPitch != -1)
        {
            int direct = ((wantPitch << 8) - key.Pitch) / count, wrapped = ((wantPitch << 8) - 0xFFF00 - key.Pitch) / count;
            key.PitchStep = Math.Abs(wrapped) < Math.Abs(direct) ? wrapped : direct;
        }
        if (wantDistance != -1) key.DistanceStep = ((wantDistance << 8) - key.Distance) / count;
        RotationKeys.Add(key);
        RotationPending++;
    }

    /// <summary>
    /// The cam_rotate_frames handler. While the record's counter is below the keyframe's frames: the current values
    /// move by their steps; a pitch at or below 0 (1/256 units) wraps up by 0x100000 and sets the applied pitch to the
    /// target + 4096, one above 0xFFFFF becomes 0x100000 minus itself and sets the applied pitch to 4096 - the target;
    /// the targets take the current values; the counter counts. Then the targets take the keyframe's end values, the
    /// counter clears, and the next keyframe plays from the next frame; after the last, var[0] = 0 and the task ends.
    /// The handler code is linked separately into each slot that has it, with different slot-global addressing, hence
    /// one fingerprint per slot.
    /// </summary>
    [FieldTaskHandler("camera.rotate_frames", 
        0x004a5097a1594779ul, 0x032cfc47ac708f2ful, 0x07399d9aa79b5ff2ul, 0x0b44ed60962980faul,
        0x0c67b972335c598eul, 0x22eea5d5e91b5cb3ul, 0x27baf198745d1accul, 0x2f85520305029985ul,
        0x361b14531250d98bul, 0x3dd930e229f6402aul, 0x431712577ca7fb76ul, 0x49cae04274363a28ul,
        0x4f0a8754a979ec77ul, 0x4f39dee09ddaaf71ul, 0x598db5c22c2ecbd4ul, 0x5ad6439969cfed3aul,
        0x5b7efeadbe1c93f9ul, 0x6055057821e21098ul, 0x692befa3f3059a8bul, 0x6c125b2c81245d67ul,
        0x6e794b741f0b675ful, 0x700bf31284dfe357ul, 0x82988eb0576c64c1ul, 0x82ded07a6f2783b5ul,
        0x84b8f53866ccd9eful, 0x86be0f5f29354486ul, 0x8a34dc5d30606d2aul, 0x8ca096ecf4653091ul,
        0x91504d22df9f7f53ul, 0x9269298e744b110ful, 0xa366537d97cae362ul, 0xb578415ef22d983aul,
        0xbcf649655f53455cul, 0xc221bf83d7948897ul, 0xc7cae894c89691a7ul, 0xd048a4c7044c0e67ul,
        0xd5d47ac540471ab1ul, 0xddc842d854ecfb74ul, 0xde83d44f47e535bbul, 0xeb1504925e5cb57bul,
        0xec393dc7ac29fbb7ul, 0xf0adb4490a0f248cul, 0xf9c47bc28f6472a7ul)]
    internal bool CameraRotateHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if (RotationIndex >= RotationKeys.Count) throw new InvalidOperationException("cam_rotate_frames runs with no keyframe queued");
        var key = RotationKeys[RotationIndex];
        if (TaskFrames[record] < key.Frames)
        {
            key.Pitch += key.PitchStep; key.Yaw += key.YawStep; key.Distance += key.DistanceStep;
            if (key.Pitch <= 0) { key.Pitch += 0x100000; camera.PitchApplied = (short)(camera.PitchTarget + 4096); }
            else if (key.Pitch > 0xFFFFF) { key.Pitch = 0x100000 - key.Pitch; camera.PitchApplied = (short)(4096 - camera.PitchTarget); }
            camera.PitchTarget = (short)(key.Pitch >> 8);
            camera.YawTarget = (short)(key.Yaw >> 8);
            camera.DistanceTarget = (short)(key.Distance >> 8);
            TaskFrames[record]++;
            return true;
        }
        camera.PitchTarget = key.EndPitch; camera.YawTarget = key.EndYaw; camera.DistanceTarget = key.EndDistance;
        TaskFrames[record] = 0;
        if (--RotationPending != 0) { RotationIndex++; return true; }
        world.Variables[0] = 0;
        return false;
    }

    // ---- camera.rotate_speed (C0019) -----------------------------------------------------------------------------------

    /// <summary>cam_rotate_speed's block: which values change (bit 0 pitch, 1 yaw, 2 distance), starts, ends, blend and step.</summary>
    public int EaseMask;
    public short EaseStartPitch, EaseStartYaw, EaseStartDistance, EaseEndPitch, EaseEndYaw, EaseEndDistance, EasePosition, EaseStep;

    /// <summary>The completion bit cam_rotate_speed holds while it runs.</summary>
    public const int EaseBit = 0;

    /// <summary>
    /// cam_rotate_speed(task, pitch, yaw, distance, step, mode), 166 reached sites: toggles the task; starting sets
    /// completion bit 0 and blends the camera's pitch, yaw and distance targets (-1 leaves one alone) from their current
    /// values to the given ones, advancing by <paramref name="step"/> 4096ths per frame.
    /// </summary>
    /// <remarks>The yaw is made to turn the requested way: mode 0 always downwards (the start is raised by 4096 unless
    /// the end is below it), mode 1 always upwards (lowered by 4096 unless the end is above it), mode 2 the shortest way
    /// (the end moves by -4096, or else +4096, when that is strictly closer to the start). Any other mode leaves the
    /// yaw's start unset in retail and is rejected when a yaw is given.</remarks>
    public void EaseCamera(FieldCamera camera, int task, int pitch, int yaw, int distance, int step, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (yaw != -1 && (short)mode is not (0 or 1 or 2)) throw new InvalidOperationException($"cam_rotate_speed mode {mode} leaves the yaw start unset");
        if (StartTask(task) < 0) return;
        SetBit(EaseBit);
        EaseMask = (pitch != -1 ? 1 : 0) | (yaw != -1 ? 2 : 0) | (distance != -1 ? 4 : 0);
        if (pitch != -1) EaseEndPitch = (short)pitch;
        if (yaw != -1) EaseEndYaw = (short)yaw;
        if (distance != -1) EaseEndDistance = (short)distance;
        EasePosition = 0; EaseStep = (short)step;
        EaseStartPitch = camera.PitchTarget; EaseStartDistance = camera.DistanceTarget;
        short start = camera.YawTarget;
        EaseStartYaw = start;
        switch ((short)mode)
        {
            case 0: if (EaseEndYaw >= start) EaseStartYaw = (short)(start + 4096); break;
            case 1: if (start >= EaseEndYaw) EaseStartYaw = (short)(start - 4096); break;
            case 2:
                int direct = Math.Abs(EaseEndYaw - start);
                short below = (short)(EaseEndYaw - 4096), above = (short)(EaseEndYaw + 4096);
                if (Math.Abs(below - start) < direct) EaseEndYaw = below;
                else if (Math.Abs(above - start) < direct) EaseEndYaw = above;
                break;
        }
    }

    /// <summary>
    /// The cam_rotate_speed handler: t is clamped to 0..4096; at 4096 the task ends, bit 0 clears and the chosen
    /// targets take their end values; below, each becomes ((4096 - t) * start + t * end) / 4096 and t grows by the
    /// step. Every target written is also applied when the camera follows at once.
    /// </summary>
    [FieldTaskHandler("camera.rotate_speed", 0x2e6ada9ef0846031ul)]
    internal bool CameraEaseHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        EasePosition = (short)Math.Clamp((int)EasePosition, 0, 4096);
        bool done = EasePosition == 4096;
        if (done) { Tasks[record] = 0; ClearBit(EaseBit); }
        int t = EasePosition, rest = 4096 - t;
        short Blend(short start, short end) => done ? end : (short)((rest * start + t * end) / 4096);
        bool atOnce = FollowsAtOnce(camera);
        if ((EaseMask & 1) != 0) { camera.PitchTarget = Blend(EaseStartPitch, EaseEndPitch); if (atOnce) camera.PitchApplied = camera.PitchTarget; }
        if ((EaseMask & 2) != 0) { camera.YawTarget = Blend(EaseStartYaw, EaseEndYaw); if (atOnce) camera.YawApplied = camera.YawTarget; }
        if ((EaseMask & 4) != 0) { camera.DistanceTarget = Blend(EaseStartDistance, EaseEndDistance); if (atOnce) camera.DistanceApplied = camera.DistanceTarget; }
        if (done) return false;
        EasePosition = (short)(EasePosition + EaseStep);
        return true;
    }

    // ---- camera.move_frames (C0026) ------------------------------------------------------------------------------------

    /// <summary>cam_move_frames' block: start and end focus (1/256 units), frames, eased or linear, and the blend step.</summary>
    public readonly FieldPoint MoveStart = new(), MoveEnd = new();
    public short MoveFrames, MoveStep;
    public bool MoveEased;

    /// <summary>
    /// cam_move_frames(task, x, y, z, frames, mode), 106 reached sites: starts the task in the first free record (it
    /// never toggles) and moves the camera's focus target to a point over <paramref name="frames"/> frames: modes 0
    /// and 2 by an offset from the focus target, 1 and 3 to an absolute point (script units, shifted left by 8); 0 and
    /// 1 linearly (step 4096 / frames), 2 and 3 easing out along a quarter sine (step 1024 / frames, in 4096ths of a
    /// turn). Other modes leave the block unset in retail and are rejected, as is 0 frames.
    /// </summary>
    public void MoveCamera(FieldCamera camera, int task, int x, int y, int z, int frames, int mode)
    {
        short kind = (short)mode;
        if (kind is not (0 or 1 or 2 or 3)) throw new InvalidOperationException($"cam_move_frames mode {mode} leaves its block unset");
        if ((short)frames == 0) throw new InvalidOperationException("cam_move_frames over 0 frames divides by zero");
        int record = StartTask(task);
        if (record >= 0) TaskFrames[record] = 0;
        MoveStart.CopyFrom(camera.FocusTarget);
        if (kind is 0 or 2) MoveEnd.Set(camera.FocusTarget.X + (x << 8), camera.FocusTarget.Y + (y << 8), camera.FocusTarget.Z + (z << 8));
        else MoveEnd.Set(x << 8, y << 8, z << 8);
        MoveFrames = (short)frames;
        MoveEased = kind >= 2;
        MoveStep = (short)((MoveEased ? 1024 : 4096) / MoveFrames);
    }

    /// <summary>
    /// The cam_move_frames handler. Frame n below the frame count blends with f = step * n (cut to 16 bits), or for the
    /// eased modes f = sin(step * n) with 4096 = 1: focus = (start * (4096 - f) + end * f) / 4096 per axis, the products
    /// wrapping at 32 bits as the R3000's <c>mflo</c> does. After the last frame the focus takes the end point, var[1] = 0
    /// and the task ends. Every frame the applied focus is set to the target. Sine is computed exactly and rounded; the
    /// executable's table may differ by one in places. One fingerprint per slot, as for rotate_frames.
    /// </summary>
    [FieldTaskHandler("camera.move_frames", 
        0x0461779a24776368ul, 0x0606e80337360e1eul, 0x0e16e423818310b6ul, 0x1330a285b6a6a44aul,
        0x1461239bcdaa1115ul, 0x1a52ffeef8c2b2d8ul, 0x1c1290b258dccca4ul, 0x1c3c63ae1bd6ab99ul,
        0x208208bd3b6f8178ul, 0x23dc4a8db18f09f9ul, 0x27c789dd6744c134ul, 0x3908f237226a0c2eul,
        0x4824b110cd4f4112ul, 0x50cb722813c87720ul, 0x56209370bff9d940ul, 0x572705c4f9ba3563ul,
        0x7b58a9c72e96eb5bul, 0x7c6263db4abafc91ul, 0x8f5d0ecdded21dedul, 0x9187cad4050a19a6ul,
        0xa1764bcda9c97bbeul, 0xa1f420482bde183eul, 0xa27fe68e38023d65ul, 0xbccda336f2fb71edul,
        0xc113755dba6d9ce3ul, 0xc3e28a65d7ddf04aul, 0xc486c9b580810668ul, 0xda6d4ac229faa976ul,
        0xde665583805a415aul, 0xe8bfd3b921f052bcul, 0xea948040a4fbcec9ul, 0xf5fc84549e2c9f6ful,
        0xf687755f8977a168ul)]
    internal bool CameraMoveHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        bool going = TaskFrames[record] < MoveFrames;
        if (going)
        {
            int f = (short)(MoveStep * TaskFrames[record]);
            if (MoveEased) f = (int)Math.Round(Math.Sin(f * Math.PI / 2048) * 4096);
            int rest = 4096 - f;
            static int Blend(int start, int end, int rest, int f) => unchecked(start * rest + end * f) / 4096;
            camera.FocusTarget.Set(Blend(MoveStart.X, MoveEnd.X, rest, f), Blend(MoveStart.Y, MoveEnd.Y, rest, f), Blend(MoveStart.Z, MoveEnd.Z, rest, f));
            TaskFrames[record]++;
        }
        else
        {
            camera.FocusTarget.CopyFrom(MoveEnd);
            world.Variables[1] = 0;
        }
        camera.FocusApplied.CopyFrom(camera.FocusTarget);
        return going;
    }

    // ---- camera.move_speed (C0031) -------------------------------------------------------------------------------------

    /// <summary>cam_move_curve's block: start and end focus in whole script units, blend position and step.</summary>
    public short GlideStartX, GlideStartY, GlideStartZ, GlideEndX, GlideEndY, GlideEndZ, GlidePosition, GlideStep;

    /// <summary>
    /// cam_move_curve(task, actor, x, y, z, step, mode), 88 reached sites (the survey's name; it moves in a straight
    /// line): toggles the task; starting moves the focus target from where it is (whole script units, truncated) to,
    /// by mode, 0: the actor's position (the player's for actor 0) plus the offset, 1: the start plus the offset, 2: the
    /// offset as a point, advancing by <paramref name="step"/> 4096ths per frame. Other modes leave the end unset in
    /// retail and are rejected.
    /// </summary>
    public void GlideCamera(FieldWorld world, int task, int actor, int x, int y, int z, int step, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (mode is not (0 or 1 or 2)) throw new InvalidOperationException($"cam_move_curve mode {mode} leaves the end unset");
        if (StartTask(task) < 0) return;
        var focus = world.Camera.FocusTarget;
        GlideStartX = (short)(focus.X / 256); GlideStartY = (short)(focus.Y / 256); GlideStartZ = (short)(focus.Z / 256);
        GlidePosition = 0; GlideStep = (short)step;
        switch (mode)
        {
            case 0:
                var point = world.Actor(actor == 0 ? EventActor.Leader : EventActor.WithId(actor)).Position;
                GlideEndX = (short)(point.X / 256 + x); GlideEndY = (short)(point.Y / 256 + y); GlideEndZ = (short)(point.Z / 256 + z);
                break;
            case 1: GlideEndX = (short)(GlideStartX + x); GlideEndY = (short)(GlideStartY + y); GlideEndZ = (short)(GlideStartZ + z); break;
            default: GlideEndX = (short)x; GlideEndY = (short)y; GlideEndZ = (short)z; break;
        }
    }

    /// <summary>
    /// The cam_move_curve handler: the focus target becomes ((4096 - t) * start + t * end) / 4096 script units, then t
    /// grows by the step; once it reaches 4096 the task ends in that frame and var[0] = 0, so the last focus written is
    /// the one for the previous t. The applied focus is left to the camera's easing.
    /// </summary>
    [FieldTaskHandler("camera.move_speed", 0x7b422f2709900987ul)]
    internal bool CameraGlideHandler(FieldWorld world, int record)
    {
        int t = GlidePosition, rest = 4096 - t;
        world.Camera.FocusTarget.Set((rest * GlideStartX + t * GlideEndX) / 4096 << 8, (rest * GlideStartY + t * GlideEndY) / 4096 << 8,
            (rest * GlideStartZ + t * GlideEndZ) / 4096 << 8);
        short next = (short)(GlidePosition + GlideStep);
        GlidePosition = (short)Math.Clamp((int)next, 0, 4096);
        if (next < 4096) return true;
        world.Variables[0] = 0;
        return false;
    }
}
