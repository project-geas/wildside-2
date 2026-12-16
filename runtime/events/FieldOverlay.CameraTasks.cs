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
            if (record >= 0) RecordWords[record, 6] = 0;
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
        if (RecordWords[record, 6] < key.Frames)
        {
            key.Pitch += key.PitchStep; key.Yaw += key.YawStep; key.Distance += key.DistanceStep;
            if (key.Pitch <= 0) { key.Pitch += 0x100000; camera.PitchApplied = (short)(camera.PitchTarget + 4096); }
            else if (key.Pitch > 0xFFFFF) { key.Pitch = 0x100000 - key.Pitch; camera.PitchApplied = (short)(4096 - camera.PitchTarget); }
            camera.PitchTarget = (short)(key.Pitch >> 8);
            camera.YawTarget = (short)(key.Yaw >> 8);
            camera.DistanceTarget = (short)(key.Distance >> 8);
            RecordWords[record, 6]++;
            return true;
        }
        camera.PitchTarget = key.EndPitch; camera.YawTarget = key.EndYaw; camera.DistanceTarget = key.EndDistance;
        RecordWords[record, 6] = 0;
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
    /// <summary>Diagnostic: how many times the camera ease handler has run (a stall dump reads it).</summary>
    public static int EaseHandlerCalls;
    /// <summary>Diagnostic: how many times cam_rotate_speed has been called (a stall dump reads it).</summary>
    public static int EaseStartCalls;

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
        EaseStartCalls++;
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
        EaseHandlerCalls++;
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
        if (record >= 0) RecordWords[record, 2] = 0;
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
        bool going = RecordWords[record, 2] < MoveFrames;
        if (going)
        {
            int f = (short)(MoveStep * RecordWords[record, 2]);
            if (MoveEased) f = Sine(f);
            int rest = 4096 - f;
            static int Blend(int start, int end, int rest, int f) => unchecked(start * rest + end * f) / 4096;
            camera.FocusTarget.Set(Blend(MoveStart.X, MoveEnd.X, rest, f), Blend(MoveStart.Y, MoveEnd.Y, rest, f), Blend(MoveStart.Z, MoveEnd.Z, rest, f));
            RecordWords[record, 2]++;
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
                var point = (actor == 0 ? world.Leader : world.Actor(actor)).Position;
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

public sealed partial class FieldOverlay
{
    // The keyed camera path of slots 2, 3, 66 and 70 (launcher 0xf52c107c18a7e056, handler 0x5095d2188fa25769).
    // Established by reading both routines (the user's allowed last resort) and written independently; offsets are slot
    // 2's block at 0x80154208 (six 256-byte key arrays, then +0x600 progress, +0x604 speed, +0x606 end, +0x608 count).
    /// <summary>The most keys an array holds (256 bytes of time and value words).</summary>
    public const int CameraPathCapacity = 32;

    /// <summary>The key times (each array holds the same times), in 4096ths of the path.</summary>
    public readonly int[] CameraPathTimes = new int[CameraPathCapacity];
    /// <summary>The key values: focus x, y, z (field units), yaw, pitch and distance.</summary>
    public readonly int[,] CameraPathValues = new int[6, CameraPathCapacity];
    /// <summary>The progress (word +0x600), the speed (+0x604) and end (+0x606) per frame, and the key count (+0x608).</summary>
    public int CameraPathProgress;
    public short CameraPathSpeed, CameraPathEnd, CameraPathCount;

    /// <summary>Diagnostic: how many times the camera path handler has run (a stall dump reads it).</summary>
    public static int CameraPathHandlerCalls;

    /// <summary>
    /// camera_path(task, keys) (4 sites, one each in slots 2, 3, 66 and 70): unless the task runs, starts it in the first
    /// free record (none: nothing) and reads the path at the script address: a count n, then n keys of six halfwords
    /// (focus x, y, z in script units, stored shifted left by 8; yaw, pitch and distance), then the speed. Key k's time is <c>(4096 / (n - 1)) * k</c> held to
    /// 0..4095, the last key's 4096; the end is <c>(4096 / (n - 1)) * (n - 2)</c>, the second last key's time, and the
    /// progress starts at 0. More keys than the arrays hold would overwrite the next array in retail; that is rejected.
    /// </summary>
    public void StartCameraPath(int task, ReadOnlySpan<short> path)
    {
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        int count = path[0];
        if (count < 2 || count > CameraPathCapacity) throw new InvalidOperationException($"a camera path of {count} keys is outside 2..{CameraPathCapacity}");
        CameraPathCount = (short)count;
        int step = 4096 / (count - 1);
        for (int k = 0; k < count; k++)
        {
            CameraPathTimes[k] = k == count - 1 ? 4096 : Math.Clamp(step * k, 0, 4095);
            for (int v = 0; v < 6; v++) CameraPathValues[v, k] = v < 3 ? path[1 + 6 * k + v] << 8 : path[1 + 6 * k + v];
        }
        CameraPathSpeed = path[1 + 6 * count];
        CameraPathEnd = (short)(step * (count - 2));
        CameraPathProgress = 0;
    }

    /// <summary>
    /// The camera path handler: each of the six values at the progress, through the quadratic that passes through the
    /// keys before and after it (<see cref="CameraPathValue"/>), goes to both the target and the applied camera: the
    /// focus, the yaw, the pitch and the distance. Then the progress grows by the speed, held to 0..end; on reaching the
    /// end var[0] becomes 0 and the task ends.
    /// </summary>
    [FieldTaskHandler("camera.path", 0x5095d2188fa25769ul)]
    internal bool CameraPathHandler(FieldWorld world, int record)
    {
        CameraPathHandlerCalls++;
        var camera = world.Camera;
        int x = CameraPathValue(0), y = CameraPathValue(1), z = CameraPathValue(2);
        camera.FocusApplied.X = camera.FocusTarget.X = x;
        camera.FocusApplied.Y = camera.FocusTarget.Y = y;
        camera.FocusApplied.Z = camera.FocusTarget.Z = z;
        int yaw = CameraPathValue(3), pitch = CameraPathValue(4), distance = CameraPathValue(5);
        camera.YawTarget = camera.YawApplied = (short)yaw;
        camera.PitchTarget = camera.PitchApplied = (short)pitch;
        camera.DistanceTarget = camera.DistanceApplied = (short)distance;
        int progress = CameraPathProgress + CameraPathSpeed;
        CameraPathProgress = progress < 0 ? 0 : Math.Min(progress, (int)CameraPathEnd);
        if (CameraPathProgress != CameraPathEnd) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>
    /// Value array <paramref name="array"/> at the progress t: the first key i with t below its time, and the Lagrange
    /// quadratic through keys i - 1, i and i + 1, each term computed as the routine does in 32-bit integers (products
    /// wrap, divisions round toward zero, left to right). At the end the progress equals key n - 2's time, where the
    /// routine's formula (which reads past the last key) reduces exactly to key n - 2's value, which is returned.
    /// </summary>
    private int CameraPathValue(int array)
    {
        int t = CameraPathProgress, count = CameraPathCount;
        int i = 0;
        while (i < count && t >= CameraPathTimes[i]) i++;
        if (i == 0 || i >= count) throw new InvalidOperationException($"the camera path's progress {t} lies outside its keys");
        if (i + 1 >= count) return CameraPathValues[array, i - 1];
        int t0 = CameraPathTimes[i - 1], t1 = CameraPathTimes[i], t2 = CameraPathTimes[i + 1];
        int v0 = CameraPathValues[array, i - 1], v1 = CameraPathValues[array, i], v2 = CameraPathValues[array, i + 1];
        int first = unchecked(v0 * (t - t1)) / (t0 - t1);
        first = unchecked(first * (t - t2)) / (t0 - t2);
        int second = unchecked(v1 * (t - t0)) / (t1 - t0);
        second = unchecked(second * (t - t2)) / (t1 - t2);
        int third = unchecked(v2 * (t - t0)) / (t2 - t0);
        third = unchecked(third * (t - t1)) / (t2 - t1);
        return first + second + third;
    }

    // ---- actor.sequence (C0056) camera sequence ------------------------------------------------------------------------

    /// <summary>
    /// The handler of actor.sequence (<see cref="SequenceActorTask"/>), 36 slots: a scripted camera move around
    /// <see cref="SequenceActor"/>, chosen by <see cref="SequenceMode"/> (1 to 4; any other mode does nothing and the
    /// task runs on). <see cref="SequenceCounterA"/> is the phase and <see cref="SequenceCounterB"/> the phase's frame
    /// counter or its blend t (0..4096). The data (<see cref="SequenceData"/>, a script address) holds s16 values: the
    /// focus offsets (script units) at +0, +2, +4, the angles (pitch, yaw, distance) at +8, +10, +12, the end angles at
    /// +16, +18, +20 and a 32-bit rise at +24. Every frame of a phase calls cam_focus_actor(actor, 0, …) and
    /// cam_set_angles(…, 0) (the slot's own copies, bound as <see cref="FieldWorld.FocusCamera"/> and
    /// <see cref="FieldCamera.SetAngles"/>):
    /// <list type="bullet">
    /// <item>mode 1: hold the start for 121 frames; then t rises by 32 a frame, the focus y is offset by t·rise/4096,
    /// pitch and distance blend to their ends and the yaw turns by 9t/8;</item>
    /// <item>mode 2: hold for 61 frames; then t rises by 64 and the focus y is offset by -t·rise/4096 (angles not set);
    /// then 81 frames with no call; then t rises by 64 again and the three angles blend from start to end (focus not
    /// set);</item>
    /// <item>mode 3: hold for 181 frames; then t rises by 64, the focus y rises by t·rise/4096, pitch and distance blend
    /// and the yaw turns by t/8;</item>
    /// <item>mode 4: four held shots of 81, 61, 61 and 31 frames, shot k with its focus at +16k and angles at +16k + 8;
    /// then t rises by 128 from the fourth shot: focus y offset by t·(32-bit at +72)/4096 and the angles blend to
    /// +64, +66, +68.</item>
    /// </list>
    /// A blend whose t reaches 4096 advances the phase and, except mode 2's focus rise, ends the task. A held phase counts its frame after the calls
    /// and advances when the count reaches the length (the counter is then cleared). Blends are
    /// ((4096 - t)·start + t·end) / 4096 with an arithmetic shift, products taken in 32 bits.
    /// </summary>
    [FieldTaskHandler("camera.sequence", 0xe846945056ac6b1aul)]
    internal bool CameraSequenceHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the camera sequence handler runs outside RunTasks");
        short D(int byteOffset) => DataHalfOf(slot, SequenceData, byteOffset / 2);
        int Word(int byteOffset) => (ushort)D(byteOffset) | D(byteOffset + 2) << 16;
        void Focus(int at, int dy = 0) => world.FocusCamera(SequenceActor, 0, D(at), D(at + 2) + dy, D(at + 4));
        void Angles(int at) => world.Camera.SetAngles(D(at), D(at + 2), D(at + 4), 0);
        int Blend(int start, int end, int t) => ((4096 - t) * D(start) + t * D(end)) >> 12;
        bool Hold(int length)
        {
            SequenceCounterB++;
            if (SequenceCounterB < length) return false;
            SequenceCounterB = 0; SequenceCounterA++;
            return false;
        }
        int Rise(int step) => SequenceCounterB = (short)Math.Clamp((int)(short)(SequenceCounterB + step), 0, 4096);
        bool Finish()
        {
            if (SequenceCounterB != 4096) return false;
            SequenceCounterB = 0; SequenceCounterA++;
            return true;
        }

        bool done = false;
        switch (SequenceMode)
        {
            case 1:
                if (SequenceCounterA == 0) { Focus(0); Angles(8); Hold(121); }
                else if (SequenceCounterA == 1)
                {
                    int t = Rise(32);
                    Focus(0, t * Word(24) >> 12);
                    world.Camera.SetAngles(Blend(8, 16, t), D(10) + (9 * t >> 3), Blend(12, 20, t), 0);
                    done = Finish();
                }
                break;
            case 2:
                if (SequenceCounterA == 0) { Focus(0); Angles(8); Hold(61); }
                else if (SequenceCounterA == 1) { int t = Rise(64); Focus(0, -(t * Word(24) >> 12)); Finish(); }
                else if (SequenceCounterA == 2) Hold(81);
                else if (SequenceCounterA == 3)
                {
                    int t = Rise(64);
                    world.Camera.SetAngles(Blend(8, 16, t), Blend(10, 18, t), Blend(12, 20, t), 0);
                    done = Finish();
                }
                break;
            case 3:
                if (SequenceCounterA == 0) { Focus(0); Angles(8); Hold(181); }
                else if (SequenceCounterA == 1)
                {
                    int t = Rise(64);
                    Focus(0, t * Word(24) >> 12);
                    world.Camera.SetAngles(Blend(8, 16, t), D(10) + (t >> 3), Blend(12, 20, t), 0);
                    done = Finish();
                }
                break;
            case 4:
                switch (SequenceCounterA)
                {
                    case 0: Focus(0); Angles(8); Hold(81); break;
                    case 1: Focus(16); Angles(24); Hold(61); break;
                    case 2: Focus(32); Angles(40); Hold(61); break;
                    case 3: Focus(48); Angles(56); Hold(31); break;
                    case 4:
                        int t = Rise(128);
                        Focus(48, t * Word(72) >> 12);
                        world.Camera.SetAngles(Blend(56, 64, t), Blend(58, 66, t), Blend(60, 68, t), 0);
                        done = Finish();
                        break;
                }
                break;
        }
        return !done;
    }

    // ---- slot 3's camera glide -----------------------------------------------------------------------------------------

    /// <summary>
    /// The glide's step per frame (0x80157578, +4, +8: the camera focus target's x, y and z, in field units) and its
    /// mode (+0x0C, s16): 0 follows the actor, otherwise the glide ends after its frames.
    /// </summary>
    public int GlideStepX, GlideStepY, GlideStepZ;
    public short GlideMode;

    /// <summary>
    /// The slot 3 glide launcher (0x4eb01062b9cca4d3; 9 sites, task 12): stops the task when it runs. Otherwise it starts
    /// it in the first free record; the record's +0x0A = <paramref name="frames"/>, +0x0C = 0 and +0x0E =
    /// <paramref name="actor"/> (with no free record retail writes them past the table, which is not modelled);
    /// <see cref="GlideMode"/> = <paramref name="mode"/> and the step is (the actor's position - the focus target) /
    /// frames per axis, toward zero, with frames taken as 16 bits. Actor -1 is the leader here.
    /// </summary>
    public void ToggleGlide(FieldWorld world, int task, int actor, int frames, int mode)
    {
        int record = FindTask(task);
        if (record >= 0) { Tasks[record] = 0; return; }
        record = StartTask(task);
        var at = actor == -1 ? world.Leader.Position : world.Actor(actor).Position;
        if (record >= 0)
        {
            RecordWords[record, 5] = (short)frames; RecordWords[record, 6] = 0; RecordWords[record, 7] = (short)actor;
        }
        GlideMode = (short)mode;
        var focus = world.Camera.FocusTarget;
        GlideStepX = (at.X - focus.X) / (short)frames;
        GlideStepY = (at.Y - focus.Y) / (short)frames;
        GlideStepZ = (at.Z - focus.Z) / (short)frames;
    }

    /// <summary>
    /// The glide handler (slot 3 task 12). It looks the record's actor (+0x0E) up in the table, so -1 names entry 0 here.
    /// In mode 0 the step is computed again from that actor every frame and added to the focus target, and the task
    /// never ends: the focus closes 1/frames of the distance per frame. Otherwise, while the count (+0x0C) is below the
    /// frames (+0x0A), the step is added and the count grows; at the end the task ends and var[0] = 0.
    /// </summary>
    [FieldTaskHandler("camera.glide", 0x13fa8788a478e865ul)]
    internal bool GlideHandler(FieldWorld world, int record)
    {
        var at = world.Actor(RecordWords[record, 7]).Position;
        var focus = world.Camera.FocusTarget;
        if (GlideMode == 0)
        {
            short frames = RecordWords[record, 5];
            GlideStepX = (at.X - focus.X) / frames;
            GlideStepY = (at.Y - focus.Y) / frames;
            GlideStepZ = (at.Z - focus.Z) / frames;
        }
        else if (RecordWords[record, 6] >= RecordWords[record, 5])
        {
            Tasks[record] = 0;
            world.Variables[0] = 0;
            return false;
        }
        else RecordWords[record, 6]++;
        focus.Set(focus.X + GlideStepX, focus.Y + GlideStepY, focus.Z + GlideStepZ);
        return true;
    }

    // ---- slot 97: the camera snapshot task (0xd640743a81e73f3f) -----------------------------------------------------

    /// <summary>Slot 97's task value and the camera values it keeps, each times 16: the auxiliary target's z, the pitch target and the distance target.</summary>
    public int Slot97Value, Slot97AuxiliaryZ, Slot97Pitch, Slot97Distance;

    /// <summary>
    /// Slot 97's camera_task(task, value) (3 sites, (11, 4) and (11, 6)): stops the task when it runs. Otherwise, with a
    /// free record, starts it with record +0x04..+0x0C cleared, stores the value and keeps 16 × the camera's
    /// <see cref="FieldCamera.AuxiliaryTarget"/> z (+0x8C), <see cref="FieldCamera.PitchTarget"/> (+0xA4) and
    /// <see cref="FieldCamera.DistanceTarget"/> (+0x04).
    /// </summary>
    public void StartSlot97Camera(FieldWorld world, int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        for (int word = 2; word <= 6; word++) RecordWords[record, word] = 0;
        var camera = world.Camera;
        Slot97AuxiliaryZ = camera.AuxiliaryTarget.Z << 4;
        Slot97Value = value;
        Slot97Pitch = camera.PitchTarget << 4;
        Slot97Distance = camera.DistanceTarget << 4;
    }

    /// <summary>
    /// The focus slide handler (fingerprint 0xd9804ae97eff7666; slots 93, 94 and 97, ids 3, 4 and 5): every frame the
    /// camera's focus x, target and applied (<see cref="FieldCamera.FocusTarget"/>, <see cref="FieldCamera.FocusApplied"/>,
    /// field units), grows by 4096 (16 map units); when the target passes 0x6FFFF both go back to 0x10000. It never ends
    /// its task and reads no record.
    /// </summary>
    [FieldTaskHandler("camera.focus_slide", 0xd9804ae97eff7666ul)]
    internal bool FocusSlideHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        camera.FocusTarget.X += 4096;
        camera.FocusApplied.X += 4096;
        if (camera.FocusTarget.X > 0x6FFFF) { camera.FocusTarget.X = 0x10000; camera.FocusApplied.X = 0x10000; }
        return true;
    }

    // ---- slot 56: saving and restoring the camera (C 0xccdc5edb1cded005, 0xc7af57c9ccb21c17) --------------------------

    /// <summary>The camera targets slot 56 saved: pitch, yaw, distance and the focus in map units.</summary>
    public short SavedCameraPitch, SavedCameraYaw, SavedCameraDistance, SavedFocusX, SavedFocusY, SavedFocusZ;

    /// <summary>cam_save(), 4 sites: the pitch, yaw and distance targets and the focus target in map units (rounded toward zero).</summary>
    public void SaveCamera(FieldCamera camera)
    {
        SavedCameraPitch = camera.PitchTarget; SavedCameraYaw = camera.YawTarget; SavedCameraDistance = camera.DistanceTarget;
        SavedFocusX = (short)(camera.FocusTarget.X / 256); SavedFocusY = (short)(camera.FocusTarget.Y / 256); SavedFocusZ = (short)(camera.FocusTarget.Z / 256);
    }

    /// <summary>cam_restore(), 4 sites: the saved pitch, yaw and distance become both target and applied; the saved focus becomes the focus target only.</summary>
    public void RestoreCamera(FieldCamera camera)
    {
        camera.PitchTarget = camera.PitchApplied = SavedCameraPitch;
        camera.YawTarget = camera.YawApplied = SavedCameraYaw;
        camera.DistanceTarget = camera.DistanceApplied = SavedCameraDistance;
        camera.FocusTarget.Set(SavedFocusX << 8, SavedFocusY << 8, SavedFocusZ << 8);
    }

    /// <summary>Slot 1's iris (task 5, <see cref="IrisHandler"/>): its progress (0x80151E1C, 0..4096), cleared on start, and
    /// whether it runs backwards (0x80151E20, the launcher's value).</summary>
    public int Slot1IrisProgress, Slot1IrisReverse;

    /// <summary>The slot 1 toggle(task, value), 4 sites: a running task stops; otherwise, when a record is free, it starts
    /// with the iris progress 0 and the value as its direction.</summary>
    public void ToggleSlot1Task(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot1IrisProgress = 0; Slot1IrisReverse = value;
    }

    /// <summary>
    /// Slot 1's iris, task 5 (0x7f7b89b63c77f4d8): a white iris around the picture's centre. The progress p (kept within
    /// 0..4096, then 4096 - p when running backwards) gives a radius r = p × 352 / 4096. Once p is 4096 the handler clears
    /// var[0] and ends its task, still drawing that frame; otherwise p grows by 64. It draws 32 segments k of 128ths of
    /// a turn: an additive gouraud quad (GP0 0x3A under draw mode 0xE1000220) from black at radius max(0, min(320,
    /// r - 64)) to white at r, and an opaque white quad (GP0 0x28) from r out to 352; a point at angle a and radius q is
    /// (160 + q sin a, 112 - q cos a) of the picture (the draw environment's offset added to its centre). Established
    /// from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot1.iris", 0x7f7b89b63c77f4d8ul)]
    internal bool IrisHandler(FieldWorld world, int record)
    {
        Slot1IrisProgress = Math.Clamp(Slot1IrisProgress, 0, 4096);
        int p = Slot1IrisReverse != 0 ? 4096 - Slot1IrisProgress : Slot1IrisProgress;
        int radius = p * 352 >> 12, inner = Math.Clamp(radius - 64, 0, 320);
        bool running = true;
        if (Slot1IrisProgress == 4096) { Tasks[record] = 0; world.Variables[0] = 0; running = false; }
        Slot1IrisProgress += 64;
        var black = new ScreenColor(0, 0, 0);
        var white = new ScreenColor(255, 255, 255);
        ScreenVertex At(int angle, int q, ScreenColor colour) =>
            new((short)(160 + (Sine(angle) * q >> 12)), (short)(112 - (Cosine(angle) * q >> 12)), colour);
        for (int k = 0; k < 32; k++)
        {
            int a0 = k * 128, a1 = (k + 1) * 128;
            Draws.Add(new ScreenColourQuad(At(a0, inner, black), At(a1, inner, black), At(a0, radius, white), At(a1, radius, white), ScreenBlend.Add));
            Draws.Add(new ScreenColourQuad(At(a0, radius, white), At(a1, radius, white), At(a0, 352, white), At(a1, 352, white), null));
        }
        return running;
    }

    /// <summary>Slot 1's task 16 (0xf851a7bf8c93ec80): an opaque white quad over the whole picture (0, 0)..(320, 240) each
    /// frame (with a draw-mode word 0xE1000200 linked after it, so met first); the task runs on. Established from the
    /// handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot1.white_screen", 0xf851a7bf8c93ec80ul)]
    internal bool WhiteScreenHandler(FieldWorld world, int record)
    {
        var white = new ScreenColor(255, 255, 255);
        Draws.Add(new ScreenColourQuad(new(0, 0, white), new(320, 0, white), new(0, 240, white), new(320, 240, white), null));
        return true;
    }

    // ---- camera.chase_actor ---------------------------------------------------------------------------------------------

    /// <summary>The chase's record words (<see cref="RecordWords"/>): the eased mode's angle step (+0x04), its frames (+0x0A), frames done (+0x0C) and the actor (+0x0E).</summary>
    private const int ChaseRate = 2, ChaseFrames = 5, ChaseDone = 6, ChaseActor = 7;
    /// <summary>
    /// Overlay globals of the chase: +0x00..+0x08 the per-frame step (modes 0 and 1) or the end point (mode 2), field
    /// units; +0x0C..+0x14 the start point (mode 2); +0x18..+0x1C the offset from the actor in script units; +0x1E the mode.
    /// </summary>
    public readonly FieldPoint ChaseStep = new(), ChaseStart = new();
    public short ChaseX, ChaseY, ChaseZ, ChaseMode;

    /// <summary>
    /// cam_chase_actor(task, actor, frames, mode, dx, dy, dz), 81 reached sites in 21 slots. A running task is stopped.
    /// Otherwise the task starts in the first free record, and the camera's focus target is moved toward the actor's
    /// position plus the offset (script units): mode 2 eases along a quarter sine from the current focus target to that
    /// point; any other mode keeps a per-frame step of (point - focus target) / frames. Actor -1 is the leader; any other
    /// value is an id.
    /// </summary>
    /// <remarks>With no free record the retail routine writes the record's fields over its own globals; here nothing
    /// starts. A frame count of 0 divides by zero in retail and is rejected.</remarks>
    public void ChaseCamera(FieldWorld world, int task, int actor, int frames, int mode, int x, int y, int z)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if ((short)frames == 0) throw new InvalidOperationException("cam_chase_actor with 0 frames divides by zero");
        int record = StartTask(task);
        if (record < 0) return;
        var point = ChasePoint(world, actor);
        var focus = world.Camera.FocusTarget;
        RecordWords[record, ChaseFrames] = (short)frames; RecordWords[record, ChaseDone] = 0; RecordWords[record, ChaseActor] = (short)actor;
        ChaseMode = (short)mode;
        int ex = point.X + ((short)x << 8), ey = point.Y + ((short)y << 8), ez = point.Z + ((short)z << 8);
        if ((short)mode == 2)
        {
            RecordWords[record, ChaseRate] = (short)(1024 / (short)frames);
            ChaseStep.Set(ex, ey, ez);
            ChaseStart.CopyFrom(focus);
            return;
        }
        ChaseStep.Set((ex - focus.X) / (short)frames, (ey - focus.Y) / (short)frames, (ez - focus.Z) / (short)frames);
        ChaseX = (short)x; ChaseY = (short)y; ChaseZ = (short)z;
    }

    private static FieldPoint ChasePoint(FieldWorld world, int actor) =>
        (actor == -1 ? world.Leader : world.Actor(actor)).Position;

    /// <summary>
    /// The cam_chase_actor handler. Mode 0 recomputes the step toward the actor every frame and adds it to the focus
    /// target, never ending (the camera follows until the task is stopped). Mode 1 adds the launch step for its frames.
    /// Mode 2 sets the focus target to <c>(start * (4096 - s) + end * s) / 4096</c> with s the sine of
    /// <c>rate * done</c> (4096ths of a turn), so the last frame stops short of the end. Modes 1 and 2 then end the task
    /// with var[0] = 0. Other modes do nothing. Only the target moves; the camera eases the applied focus after it.
    /// Sine is the shared <see cref="Sine"/>.
    /// </summary>
    [FieldTaskHandler("camera.chase_actor", 0x770563fba5a59b5eul)]
    internal bool CameraChaseHandler(FieldWorld world, int record)
    {
        var focus = world.Camera.FocusTarget;
        short frames = RecordWords[record, ChaseFrames];
        ref short done = ref RecordWords[record, ChaseDone];
        switch (ChaseMode)
        {
            case 0:
            {
                var point = ChasePoint(world, RecordWords[record, ChaseActor]);
                ChaseStep.Set((point.X + (ChaseX << 8) - focus.X) / frames, (point.Y + (ChaseY << 8) - focus.Y) / frames,
                    (point.Z + (ChaseZ << 8) - focus.Z) / frames);
                focus.Set(focus.X + ChaseStep.X, focus.Y + ChaseStep.Y, focus.Z + ChaseStep.Z);
                return true;
            }
            case 1:
                if (done >= frames) break;
                focus.Set(focus.X + ChaseStep.X, focus.Y + ChaseStep.Y, focus.Z + ChaseStep.Z);
                done++;
                return true;
            case 2:
            {
                if (done >= frames) break;
                short angle = (short)((ushort)RecordWords[record, ChaseRate] * (ushort)done);
                int s = Sine(angle), rest = 4096 - s;
                focus.Set(unchecked(ChaseStart.X * rest + ChaseStep.X * s) / 4096, unchecked(ChaseStart.Y * rest + ChaseStep.Y * s) / 4096,
                    unchecked(ChaseStart.Z * rest + ChaseStep.Z * s) / 4096);
                done++;
                return true;
            }
            default:
                return true;
        }
        world.Variables[0] = 0;
        return false;
    }

    // ---- actor.sequence -----------------------------------------------------------------------------------------------

    /// <summary>The actor sequence globals: the mode (+0), two counters the launcher clears (+2, +4), the actor (+6) and the data (+8, a script address).</summary>
    public short SequenceMode, SequenceCounterA, SequenceCounterB, SequenceActor;
    public int SequenceData;

    /// <summary>
    /// actor_sequence(task, actor, mode, data), 42 reached sites in 36 slots: toggles the task; starting stores the mode
    /// and the actor, clears the two counters, and for modes 1 to 4 (the four the handler runs) stores the data
    /// address. Script context: every site passes a constant actor and mode 1 to 4 with a script address
    /// (expression 0x15), for example slot 7's (19, 197, 1, …).
    /// </summary>
    public void SequenceActorTask(int task, int actor, int mode, int data)
    {
        if (ToggleTask(task) < 0) return;
        SequenceMode = (short)mode; SequenceCounterA = 0; SequenceCounterB = 0; SequenceActor = (short)actor;
        if (SequenceMode is >= 1 and <= 4) SequenceData = data;
    }

    // ---- camera.shift -------------------------------------------------------------------------------------------------

    /// <summary>The camera shift's per-frame step (overlay globals, field units); its frames and frames done are record words +0x0A and +0x0C (<see cref="RecordWords"/>).</summary>
    public readonly FieldPoint ShiftStep = new();

    /// <summary>
    /// cam_shift(task, dx, dy, dz, frames), 20 reached sites in 5 slots: a running task is stopped; otherwise the task
    /// starts in the first free record and the step becomes <c>(d &lt;&lt; 8) / frames</c> per axis (d taken as 16
    /// bits), so the focus target moves by (dx, dy, dz) script units over the frames. The step is stored even when no
    /// record is free (retail then also writes the record's fields over its globals, which is not reproduced).
    /// </summary>
    public void ShiftCamera(int task, int x, int y, int z, int frames)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if ((short)frames == 0) throw new InvalidOperationException("cam_shift with 0 frames divides by zero");
        if (record >= 0) { RecordWords[record, 5] = (short)frames; RecordWords[record, 6] = 0; }
        ShiftStep.Set(((short)x << 8) / (short)frames, ((short)y << 8) / (short)frames, ((short)z << 8) / (short)frames);
    }

    /// <summary>
    /// The cam_shift handler (three codings; slot 1's task 12 is the third): while frames done are below the frames, the step is added to the focus
    /// target and the count grows; on the frame after, the task ends with var[1] = 0.
    /// </summary>
    [FieldTaskHandler("camera.shift", 0x38fa61ad40bb2568ul, 0xb5e6ee0f369bb630ul, 0xa2eee17edbbfcc38ul)]
    internal bool CameraShiftHandler(FieldWorld world, int record)
    {
        if (RecordWords[record, 6] < RecordWords[record, 5])
        {
            var focus = world.Camera.FocusTarget;
            focus.Set(focus.X + ShiftStep.X, focus.Y + ShiftStep.Y, focus.Z + ShiftStep.Z);
            RecordWords[record, 6]++;
            return true;
        }
        world.Variables[1] = 0;
        return false;
    }
}
