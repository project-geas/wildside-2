// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>A point of a task draw in map units (field units / 256), which the field scene projects with its camera.</summary>
public readonly record struct TaskPoint(short X, short Y, short Z);

/// <summary>
/// A dotted closed loop a task handler draws this frame. The scene projects every point with the field camera (as the
/// retail RotTransPers does: screen x, y and the depth SZ), then for each segment <c>i</c> from point i to point
/// <c>(i + 1) mod n</c> draws <see cref="DotsPerSegment"/> dots: dot <c>s</c> (0..7) lies at <c>(t × P[i + 1] + u × P[i]) / 4096</c>
/// in screen pixels and depth, with <c>u = 512 s</c> and <c>t = 4096 - u</c> (so the first dot is on point i + 1 and the
/// loop's points themselves only as the next segment's first dot). Each dot is a 2 × 2 flat rectangle whose top left
/// is one pixel up and left of that place, in the segment's colour, semi-transparent with <see cref="Blend"/> and
/// dithered, linked into ordering-table entry depth / 4 (rounded towards zero).
/// </summary>
public sealed record TaskDottedLoop(TaskPoint[] Points, ScreenColor[] SegmentColours, ScreenBlend Blend) : TaskDraw
{
    public const int DotsPerSegment = 8;
}

/// <summary>
/// A gouraud-shaded quadrilateral a task handler draws this frame at four field points (vertex order 0, 1, 2, 3 as the
/// GPU takes them: 0-1 one edge, 2-3 the opposite one), each with its colour, semi-transparent with
/// <see cref="Blend"/> and dithered. The scene projects the points with the field camera; the retail routine links it
/// into ordering-table entry <c>SZ(vertex 3) / 4 + DepthBias</c> (the shift rounds down).
/// </summary>
public sealed record TaskFieldQuad(TaskPoint V0, TaskPoint V1, TaskPoint V2, TaskPoint V3, ScreenColor C0, ScreenColor C1, ScreenColor C2,
    ScreenColor C3, ScreenBlend Blend, int DepthBias) : TaskDraw;

/// <summary>
/// Partition R3: the actor ring effect's handler over partition 4's <see cref="Ring"/> block. Established by reading the
/// handler and the executable's matrix services it calls (the user's allowed last resort) and written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The overlay word the ring's curtain grows (+128 a frame up to 4096); its radius is the word / 128 map units.
    /// 4096 is the slot data's value in each of the 35 ring slots checked, and nothing else in those slots lowers it (an
    /// actor routine of slot 19 copies it into a model's scale), so the curtain stands at its full radius of 32.
    /// </summary>
    public int RingCurtainGrowth = 4096;

    /// <summary>
    /// The actor ring handler (fingerprint 0x42b5bc002ce1d3e4, 39 table entries in 39 slots; launched by
    /// <see cref="StartRing"/>). Each frame, around the ring actor (the actor lookup's entry):
    /// <list type="number">
    /// <item>Two tilted rings, k = 0 and 1: the high half of <see cref="ActorRing.Phase"/>[k] (a yaw) loses 128; its low
    /// half becomes sin(spin) / 6 × radius / 16 and <see cref="ActorRing.Height"/>[k] cos(spin) / 6 × radius / 16 (each
    /// division rounding towards zero; they are tilts about x and z); the spin then gains 32. Those three angles make a
    /// rotation (<see cref="Rotation"/>), whose columns are scaled by ScaleX, ScaleY, ScaleZ / 4096. Twelve points
    /// <c>v = (cos(341 i) × 24 &gt;&gt; 12, 0 or -1, -(sin(341 i) × 24 &gt;&gt; 12))</c> are rotated (the GTE's MVMVA with a
    /// 12-bit shift; the middle component is the high half of the stored x word: -1 when x is negative) and placed at
    /// the actor's position in map units (rounded towards zero), 24 higher. The ring draws as a
    /// <see cref="TaskDottedLoop"/> with segment i coloured (max(0, 128 - 16 i), max(0, 96 - 16 i), 0), blend
    /// <see cref="ScreenBlend.AddQuarter"/>.</item>
    /// <item>A curtain: <see cref="ActorRing.Word2C"/> loses 110 and <see cref="RingCurtainGrowth"/> grows (the radius
    /// uses the value before). Point i (angle 341 i) is the actor's position plus (cos × r / 16, 0, -sin × r / 16) with
    /// r = growth / 128, in map units; its height is <see cref="ActorRing.Word2E"/> + 6 sin(old +0x2C + 2100 i) / 4096.
    /// Each of the twelve sides is a <see cref="TaskFieldQuad"/> from the top of point i to the top of the next and their
    /// feet; the tops are black, the feet coloured from the new +0x2C angle h: foot i (cos h / 256 + 64, sin h / 256 + 32,
    /// 0), foot i + 1 (sin h / 256 + 64, cos h / 256 + 32, 0), blend <see cref="ScreenBlend.Add"/>, depth bias -16.</item>
    /// </list>
    /// Every stored point packs y into the high half of a word whose low half is x, ORed with x as a full word, so a
    /// point with a negative x has y = -1; the draws keep that. The task runs until it is stopped.
    /// </summary>
    [FieldTaskHandler("actor.ring", 0x42b5bc002ce1d3e4ul)]
    internal bool RingHandler(FieldWorld world, int record)
    {
        var ring = Ring;
        var body = world.Actor(ring.Actor);
        int ax = body.Position.X / 256, ay = body.Position.Y / 256, az = body.Position.Z / 256;
        for (int k = 0; k < 2; k++)
        {
            int phase = ring.Phase[k];
            short yaw = (short)((phase >> 16) - 128);
            short tiltX = (short)(unchecked(Sine(ring.Spin[k]) / 6 * ring.Radius) / 16);
            ring.Height[k] = (short)(unchecked(Cosine(ring.Spin[k]) / 6 * ring.Radius) / 16);
            ring.Phase[k] = yaw << 16 | (ushort)tiltX;
            ring.Spin[k] = (short)(ring.Spin[k] + 32);
            var m = Rotation(tiltX, yaw, ring.Height[k]);
            int[] scale = [ring.ScaleX, ring.ScaleY, ring.ScaleZ];
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    m[row * 3 + column] = (short)(unchecked(m[row * 3 + column] * scale[column]) >> 12);
            var points = new TaskPoint[12];
            var colours = new ScreenColor[12];
            for (int i = 0; i < 12; i++)
            {
                int vx = Cosine(341 * i) * 24 >> 12;
                int vy = vx < 0 ? -1 : 0;
                int vz = -(Sine(341 * i) * 24 >> 12);
                long mac1 = ((long)m[0] * vx + (long)m[1] * vy + (long)m[2] * vz) >> 12;
                long mac2 = ((long)m[3] * vx + (long)m[4] * vy + (long)m[5] * vz) >> 12;
                long mac3 = ((long)m[6] * vx + (long)m[7] * vy + (long)m[8] * vz) >> 12;
                int x = ax + (int)mac1;
                points[i] = new TaskPoint((short)x, x < 0 ? (short)-1 : (short)(ay + (int)mac2 - 24), (short)((ushort)mac3 + az));
                colours[i] = new ScreenColor((byte)System.Math.Max(0, 128 - 16 * i), (byte)System.Math.Max(0, 96 - 16 * i), 0);
            }
            Draws.Add(new TaskDottedLoop(points, colours, ScreenBlend.AddQuarter));
        }

        int wave = ring.Word2C;
        ring.Word2C = (short)(wave - 110);
        int radius = RingCurtainGrowth << 5 >> 12;
        RingCurtainGrowth = System.Math.Clamp(RingCurtainGrowth + 128, 0, 4096);
        var feet = new TaskPoint[12];
        var tops = new TaskPoint[12];
        for (int i = 0; i < 12; i++)
        {
            int x = (body.Position.X + (Cosine(341 * i) * radius >> 4)) / 256;
            int z = (body.Position.Z - (Sine(341 * i) * radius >> 4)) / 256;
            int height = ring.Word2E + 6 * Sine(wave + 2100 * i) / 4096;
            short y = x < 0 ? (short)-1 : (short)ay;
            feet[i] = new TaskPoint((short)x, y, (short)z);
            tops[i] = new TaskPoint((short)x, x < 0 ? (short)-1 : (short)(y - height), (short)z);
        }
        int h = ring.Word2C;
        var footA = new ScreenColor((byte)(Cosine(h) / 256 + 64), (byte)(Sine(h) / 256 + 32), 0);
        var footB = new ScreenColor((byte)(Sine(h) / 256 + 64), (byte)(Cosine(h) / 256 + 32), 0);
        var black = new ScreenColor(0, 0, 0);
        for (int i = 0; i < 12; i++)
        {
            int j = i == 11 ? 0 : i + 1;
            Draws.Add(new TaskFieldQuad(tops[i], tops[j], feet[i], feet[j], black, black, footA, footB, ScreenBlend.Add, -16));
        }
        return true;
    }

    /// <summary>
    /// The executable's rotation-matrix service (service-table entry 0x28) for angles (x, y, z) in 4096ths of a turn: a
    /// row-major 3 × 3 matrix in 4096ths, each product shifted right by 12 as the service does. With s and c the sine
    /// and cosine of each angle: row 0 (cz cy, -sz cy, sy); row 1 (sz cx - (cz (-sy)) sx, cz cx + (sz (-sy)) sx,
    /// -(cy sx)); row 2 (sz sx + (cz (-sy)) cx, cz sx - (sz (-sy)) cx, cy cx). The service reads its own sine table;
    /// <see cref="Sine"/> stands in for it.
    /// </summary>
    public static short[] Rotation(int x, int y, int z)
    {
        int sx = Sine(x), cx = Cosine(x), sy = Sine(y), cy = Cosine(y), sz = Sine(z), cz = Cosine(z);
        int a = cz * -sy >> 12, b = sz * -sy >> 12;
        return
        [
            (short)(cz * cy >> 12), (short)(-(sz * cy) >> 12), (short)sy,
            (short)((sz * cx >> 12) - (a * sx >> 12)), (short)((cz * cx >> 12) + (b * sx >> 12)), (short)(-(cy * sx) >> 12),
            (short)((sz * sx >> 12) + (a * cx >> 12)), (short)((cz * sx >> 12) - (b * cx >> 12)), (short)(cy * cx >> 12),
        ];
    }
}
