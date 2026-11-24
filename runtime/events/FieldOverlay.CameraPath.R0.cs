// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The keyed camera path of slots 2, 3, 66 and 70 (launcher 0xf52c107c18a7e056, handler 0x5095d2188fa25769).
/// Established by reading both routines (the user's allowed last resort) and written independently; offsets are slot
/// 2's block at 0x80154208 (six 256-byte key arrays, then +0x600 progress, +0x604 speed, +0x606 end, +0x608 count).
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>The most keys an array holds (256 bytes of time and value words).</summary>
    public const int CameraPathCapacity = 32;

    /// <summary>The key times (each array holds the same times), in 4096ths of the path.</summary>
    public readonly int[] CameraPathTimes = new int[CameraPathCapacity];
    /// <summary>The key values: focus x, y, z (field units), yaw, pitch and distance.</summary>
    public readonly int[,] CameraPathValues = new int[6, CameraPathCapacity];
    /// <summary>The progress (word +0x600), the speed (+0x604) and end (+0x606) per frame, and the key count (+0x608).</summary>
    public int CameraPathProgress;
    public short CameraPathSpeed, CameraPathEnd, CameraPathCount;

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
}
