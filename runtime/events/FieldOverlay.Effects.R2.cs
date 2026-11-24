// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// A flat dot a task handler draws at a point of the field (whole field units, before projection). The retail handler
/// projects the point with the camera's transform (one RTPS) and draws a flat semi-transparent four-cornered primitive
/// (GP0 0x2A) with corners (sx, sy), (sx + 2, sy), (sx, sy + 2) and (sx + 2, sy + 2) in <paramref name="Colour"/>,
/// after a draw-mode word of 0xE1000220 (blend rule 1, the picture plus the dot: <see cref="ScreenBlend.Add"/>,
/// dithered), linked into the ordering table at entry 2 · (sz / 8). The field scene owns the projection.
/// </summary>
public sealed record FieldDot(short X, short Y, short Z, ScreenColor Colour) : TaskDraw;

/// <summary>
/// A flat line a task handler draws between two points of the field (whole field units, before projection): the
/// retail handler projects both (one RTPT) and draws a flat semi-transparent line (GP0 0x42) in
/// <paramref name="Colour"/>, after a draw-mode word of 0xE1000220 (<see cref="ScreenBlend.Add"/>, dithered), linked
/// into the ordering table at entry 2 · ((sz0 + sz1) / 16). The field scene owns the projection.
/// </summary>
public sealed record FieldLine(short X0, short Y0, short Z0, short X1, short Y1, short Z1, ScreenColor Colour) : TaskDraw;

/// <summary>
/// The spark fountain of slots 3, 4 and 41 (task 13): sparks that leap from four points of the slot's data and rings
/// that spread from the same points. Established from the launcher, the handler and its three subroutines (the user's
/// allowed last resort), written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>One of the 36 sparks (24 bytes each; slot 4: 0x80159710).</summary>
    public sealed class Spark
    {
        /// <summary>+0x00: in use.</summary>
        public bool Live;
        /// <summary>+0x04, +0x08: x and z in 1/128 field units.</summary>
        public int X, Z;
        /// <summary>+0x0C: the arc's angle (4096ths of a turn); the spark dies once it passes 2048.</summary>
        public short Angle;
        /// <summary>+0x0E: the angle's step per frame; +0x0F: the arc's height.</summary>
        public byte Step, Height;
        /// <summary>+0x10, +0x12: the step of x and z per frame, in 1/128 units.</summary>
        public short StepX, StepZ;
        /// <summary>+0x14: the colour level; +0x15: what it loses per frame (a byte, so 255 gains 1).</summary>
        public byte Level, Fade;
    }

    /// <summary>One of the four ring sources (20 bytes each; slot 4: 0x80159498): a timer (+0x00) and three rings of 6 bytes from +0x02.</summary>
    public sealed class SparkRingSource
    {
        public sbyte Timer;
        public readonly SparkRing[] Rings = [new(), new(), new()];
    }

    /// <summary>A ring: in use (+0), its radius (+2, 1/256 units of the circle) and its grey level (+4).</summary>
    public sealed class SparkRing
    {
        public bool Live;
        public short Radius;
        public byte Level;
    }

    public const int SparkCount = 36, SparkSources = 4;
    public readonly Spark[] Sparks = CreateSparks();
    public readonly SparkRingSource[] SparkRingSources = [new(), new(), new(), new()];

    /// <summary>The launcher's circle (slot 4: 0x80159458): eight (cos, 0, sin) of i · 512 for the rings' eight corners.</summary>
    public readonly (short X, short Y, short Z)[] SparkCircle = new (short, short, short)[8];

    /// <summary>
    /// Eight halfwords the launcher sets to 0..7 (slot 4: 0x80159440) and the halfword after them (0x80159450) it
    /// clears; the task's handler does not read them, and no reader is established.
    /// </summary>
    public readonly short[] SparkOrder = new short[8];
    public short SparkOrderWord;

    /// <summary>
    /// Where each slot's handler reads its four source points (x, z halfword pairs) in the slot's own data: the link
    /// addresses of the table in the three slots that carry the handler.
    /// </summary>
    private static readonly Dictionary<int, uint> SparkSourceTables = new() { [3] = 0x8015719C, [4] = 0x801590C8, [41] = 0x8014FB7C };

    private static Spark[] CreateSparks()
    {
        var sparks = new Spark[SparkCount];
        for (int i = 0; i < sparks.Length; i++) sparks[i] = new Spark();
        return sparks;
    }

    /// <summary>
    /// The spark fountain launcher (0x1d91348391dc27aa, slots 3 and 4, task 13; the slot 4 story routine calls it too):
    /// starts the task in the first free record with no check that it already runs, and only then frees the 36 sparks.
    /// Whatever happened it then frees every ring source's timer and rings, fills <see cref="SparkCircle"/> with
    /// (cos(512 i), 0, sin(512 i)) and <see cref="SparkOrder"/> with 0..7, and clears <see cref="SparkOrderWord"/>.
    /// </summary>
    public void StartSparks(int task)
    {
        if (StartTask(task) >= 0)
            foreach (var spark in Sparks) spark.Live = false;
        foreach (var source in SparkRingSources)
        {
            source.Timer = 0;
            foreach (var ring in source.Rings) ring.Live = false;
        }
        for (int i = 0; i < SparkCircle.Length; i++) SparkCircle[i] = ((short)Cosine(i * 512), 0, (short)Sine(i * 512));
        for (int i = 0; i < SparkOrder.Length; i++) SparkOrder[i] = (short)i;
        SparkOrderWord = 0;
    }

    /// <summary>The spark fountain handler (0x1c6d0963657955eb; slots 3, 4 and 41, task 13): see <see cref="RunSparks"/>. It never ends its task.</summary>
    [FieldTaskHandler("display.spark_fountain", 0x1c6d0963657955ebul)]
    internal bool SparkFountainHandler(FieldWorld world, int record)
    {
        RunSparks(world, RunningSlot ?? throw new InvalidOperationException("the spark fountain runs outside RunTasks"));
        return true;
    }

    /// <summary>
    /// One frame of the fountain, with the four source points read from <paramref name="slot"/>'s data (x, z halfword
    /// pairs, whole units). In order:
    /// <list type="number">
    /// <item>Spawn: walking the sparks in order, each free one, while fewer than three were spawned this frame, starts
    /// at source i &amp; 3 (shifted left by 7) with angle 0, a step of 100 + r % 80, a height of 5 + r % 5, a direction
    /// a = r % 4096 and steps ((r % 16 + 24) · cos a / 4096 &lt;&lt; 7) / step in x and the same with sin a in z (each r
    /// a new draw, in that order; divisions toward zero), a level of 80 and a fade of 1024 / its angle: a division by
    /// zero, whose quotient on the hardware is -1, so the fade byte is 255.</item>
    /// <item>Each spark in use whose angle is above 2048 is freed; any other moves by its steps, its angle grows by its
    /// step, and it is drawn as a <see cref="FieldDot"/> at (x &gt;&gt; 7, (-height · sin(angle) &gt;&gt; 12) - 32,
    /// z &gt;&gt; 7) in (level - 32, level - 32, level); then the level loses the fade.</item>
    /// <item>Each ring source whose timer is above 0 counts down; otherwise the first free ring of the three starts with
    /// radius 512 and level 48 and the timer becomes 10 (none free: the timer stays).</item>
    /// <item>Each ring in use whose radius is above 4096 is freed; any other grows by 128 and its level falls by 1, and
    /// it is drawn as eight <see cref="FieldLine"/>s in (level, level, level) joining corner i to corner i + 1 (mod 8)
    /// of the circle: corner i is the source plus (cos · r / 4096, -32, sin · r / 4096) of <see cref="SparkCircle"/>
    /// entry i, with r the radius's high byte (signed).</item>
    /// </list>
    /// The game's random generator is not reproduced: r is <see cref="FieldWorld.NextRandom"/>(32768). Coordinates are
    /// kept as halfwords, as the handler stores them.
    /// </summary>
    internal void RunSparks(FieldWorld world, EventSlot slot)
    {
        if (!SparkSourceTables.TryGetValue(slot.Index, out uint table))
            throw new InvalidOperationException($"slot {slot.Index} has no spark fountain source table");
        int offset = (int)(table - EventSlot.Base);
        if (offset + 4 * SparkSources > slot.ValidLength)
            throw new InvalidOperationException($"the spark fountain's sources lie outside slot {slot.Index}'s valid image");
        var sources = new (short X, short Z)[SparkSources];
        for (int i = 0; i < SparkSources; i++)
            sources[i] = (BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 4 * i)..]),
                BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 4 * i + 2)..]));

        int spawned = 0;
        for (int i = 0; i < SparkCount && spawned < 3; i++)
        {
            var spark = Sparks[i];
            if (spark.Live) continue;
            spark.Live = true;
            spark.X = sources[i & 3].X << 7; spark.Z = sources[i & 3].Z << 7; spark.Angle = 0;
            spawned++;
            spark.Step = (byte)(world.NextRandom(32768) % 80 + 100);
            spark.Height = (byte)(world.NextRandom(32768) % 5 + 5);
            int direction = world.NextRandom(32768) % 4096;
            int reach = world.NextRandom(32768) % 16 + 24;
            spark.StepX = (short)((reach * Cosine(direction) / 4096 << 7) / spark.Step);
            reach = world.NextRandom(32768) % 16 + 24;
            spark.StepZ = (short)((reach * Sine(direction) / 4096 << 7) / spark.Step);
            spark.Level = 80;
            spark.Fade = 0xFF;
        }

        foreach (var spark in Sparks)
        {
            if (!spark.Live) continue;
            if (spark.Angle > 2048) { spark.Live = false; continue; }
            spark.X += spark.StepX; spark.Z += spark.StepZ;
            spark.Angle = (short)(spark.Angle + spark.Step);
            short y = (short)((-spark.Height * Sine(spark.Angle) >> 12) - 32);
            byte level = spark.Level;
            Draws.Add(new FieldDot((short)(spark.X >> 7), y, (short)(spark.Z >> 7), new ScreenColor((byte)(level - 32), (byte)(level - 32), level)));
            spark.Level = (byte)(spark.Level - spark.Fade);
        }

        foreach (var source in SparkRingSources)
        {
            if (source.Timer > 0) { source.Timer--; continue; }
            var free = Array.Find(source.Rings, ring => !ring.Live);
            if (free is null) continue;
            free.Live = true; free.Radius = 512; free.Level = 48;
            source.Timer = 10;
        }

        for (int g = 0; g < SparkSources; g++)
        {
            foreach (var ring in SparkRingSources[g].Rings)
            {
                if (!ring.Live) continue;
                if (ring.Radius > 4096) { ring.Live = false; continue; }
                ring.Radius += 128;
                ring.Level--;
                int r = (sbyte)(ring.Radius >> 8);
                var colour = new ScreenColor(ring.Level, ring.Level, ring.Level);
                for (int i = 0; i < 8; i++)
                {
                    var a = SparkCircle[i]; var b = SparkCircle[(i + 1) & 7];
                    Draws.Add(new FieldLine((short)(sources[g].X + (a.X * r >> 12)), -32, (short)(sources[g].Z + (a.Z * r >> 12)),
                        (short)(sources[g].X + (b.X * r >> 12)), -32, (short)(sources[g].Z + (b.Z * r >> 12)), colour));
                }
            }
        }
    }
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// Slot 4's fountain story routine (0xa84be545ebcebdc9, 18 sites): by the current scenario's second progress
    /// halfword (signed). 204: when flag 736 is set, <see cref="FieldActor.Word1E"/> of actor 63 clears. 210: the spark
    /// fountain starts (<see cref="FieldOverlay.StartSparks"/>, task 13); then, when flag 545 is set and flag 242 is not,
    /// or else when flag 309 is set, <see cref="FieldActor.Word1E"/> of the three actors <paramref name="actors"/> (the
    /// slot's own data) clears. Any other mark does nothing. The routine's value is what its last call left and is not
    /// meaningful.
    /// </summary>
    public void Slot4Fountain(short[] actors)
    {
        switch ((short)ScenarioProgress[Scenario].Second)
        {
            case 204:
                if (Flags[736] != 0) Actor(63).Word1E = 0;
                break;
            case 210:
                Overlay.StartSparks(13);
                if ((Flags[545] != 0 && Flags[242] == 0) || Flags[309] != 0)
                    foreach (short actor in actors) Actor(actor).Word1E = 0;
                break;
        }
    }
}
