// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The room's gems (<see cref="FieldGem"/>): drawn as marker sprites (their size is their motion) until taken, and
/// picked up as the leader walks into one.
/// </summary>
public partial class FieldHost
{
    /// <summary>
    /// How far below a gem's box centre the leader's feet may be: the executable compares with byte +0x1C of the
    /// leader's record (the block G+0x810 points to), whose writer was not found. Not established; a gem on the floor
    /// (slot 23's field 15: shape offset −8) is reached from the floor with any value of 8 or more.
    /// </summary>
    public const int GemLeaderReach = 32;

    private byte[]? _gemHeal;

    /// <summary>Whether a room marker places a gem not yet taken.</summary>
    private bool GemShown(RoomMarker marker) =>
        Slot != null && marker.Record < Slot.Records.Length && Slot.Records[marker.Record].GemSize != 0 && !World.GemTaken(marker.GemFlag);

    /// <summary>Once a game frame: the first gem whose box holds the leader is picked up.</summary>
    private void GemFrame()
    {
        if (_room.Room is not { } room || Slot == null) return;
        var at = World.Leader.Position;
        int lx = at.X >> 8, ly = at.Y >> 8, lz = at.Z >> 8;
        foreach (var marker in room.Markers)
        {
            if (!GemShown(marker)) continue;
            int size = Slot.Records[marker.Record].GemSize;
            var shape = room.Shape(marker.Record);
            var (width, height, depth) = FieldGem.Box(size, shape);
            int cx = marker.X + shape.OffsetX + shape.BoxOffsetX, cy = marker.Y + shape.OffsetY + shape.BoxOffsetY, cz = marker.Z + shape.OffsetZ + shape.BoxOffsetZ;
            if (Math.Abs(lx - cx) > width / 2 || Math.Abs(lz - cz) > depth / 2 || ly - cy > GemLeaderReach || ly - cy < -height) continue;
            PickUpGem(marker.GemFlag, size, (cx, cy, cz));
            return;
        }
    }

    private void PickUpGem(int gem, int size, (int X, int Y, int Z) centre)
    {
        bool eventRuns = _event >= 0 && Runtime.Status(_event) is not (FlowStatus.Complete or FlowStatus.Cancelled)
            || !InitIdle;
        if (World.Flags[FieldGem.LessonGivenFlag] == 0 && !eventRuns)
        {
            bool skip = true;
            foreach (int flag in FieldGem.LessonSkipFlags) skip &= World.Flags[flag] != 0;
            if (skip) World.Flags[FieldGem.LessonGivenFlag] = 1;
            else
            {
                // The executable's restart program 0 (table 0x800245F4: 01 FE FF 00) calls the slot's init script, whose
                // first test in slots 23, 24 and 25 is flag 967: the lesson ("Pick up the Gems…"), then flag 1016.
                World.StartWithFlag(FieldGem.LessonFlag);
                Runtime.Start(_initProgram); Runtime.Drain();
            }
        }
        PlaySound(FieldGem.PickupSound, LeaderEffectOptions);
        // The sparkles (0x800735E4 from the pickup): a large gem's ten spiral up, the others' three rise; each starts
        // three frames after the one before.
        bool large = size == 3;
        for (int i = 0; i < (large ? 10 : 3); i++) Sparkle(centre.X, centre.Y, centre.Z, (large ? SparkleSpiral : SparkleRise) - 3 * i);
        World.TakeGem(gem);
        _gemHeal ??= FieldGem.ReadHealPercents(GetNode<RetailContent>("/root/RetailContent").Executable);
        World.HealParty(_gemHeal[size - 1]);
        PlaceMarkerSprites();
    }

    /// <summary>
    /// The field's sparkles (the executable's 0x800735E4 and 0x80073774, read as the user's allowed last resort): 64
    /// particles, each a base point, a life that counts up a game frame while non-zero, a radius and an angle, drawn as
    /// motion <see cref="SparkleMotion"/> of the room's bank 0 (resource 400, sequence 4). A life from
    /// <see cref="SparkleSpiral"/> spirals up a unit a frame round the point, its angle 0x100 and its radius 0x80 more each
    /// frame (the offset is sine and cosine times the radius over 2^20), for 32 frames; a life from
    /// <see cref="SparkleRise"/> rises 3 units a frame with a jitter of ±2 for 16 frames; a life between counts without
    /// showing. A particle started below 201 is placed at a random point up to 5 units around the point (0 to 4 below).
    /// </summary>
    private void Sparkle(int x, int y, int z, int life)
    {
        for (int i = 0; i < _sparkles.Length; i++)
        {
            if (_sparkles[i].Life != 0) continue;
            if (life <= 200) { x = x - 5 + World.NextRandom(10); y += World.NextRandom(5); z = z - 5 + World.NextRandom(10); }
            _sparkles[i] = new GemSparkle { X = x, Y = y, Z = z, Life = life };
            return;
        }
    }

    /// <summary>Once a game frame: the sparkles move, show and age (see <see cref="Sparkle"/>).</summary>
    private void SparkleFrame()
    {
        _sparklePoints.Clear();
        for (int i = 0; i < _sparkles.Length; i++)
        {
            ref var spark = ref _sparkles[i];
            if (spark.Life == 0) continue;
            if (spark.Life >= SparkleSpiral)
            {
                int t = spark.Life - SparkleSpiral;
                _sparklePoints.Add((spark.X + (Wol.Games.Wild2.Events.FieldOverlay.Sine(spark.Angle) * spark.Radius >> 20), spark.Y - t, spark.Z + (Wol.Games.Wild2.Events.FieldOverlay.Cosine(spark.Angle) * spark.Radius >> 20)));
                spark.Angle += 0x100; spark.Radius += 0x80;
                if (spark.Life >= SparkleSpiral + 32) { spark.Life = 0; continue; }
            }
            else if (spark.Life >= SparkleRise && spark.Life < SparkleRise + 100)
            {
                int t = spark.Life - SparkleRise;
                _sparklePoints.Add((spark.X - 2 + World.NextRandom(5), spark.Y - 3 * t, spark.Z - 2 + World.NextRandom(5)));
                if (spark.Life >= SparkleRise + 16) { spark.Life = 0; continue; }
            }
            spark.Life++;
        }
        _actors.ShowEffectSprites(SparkleMotion, _sparklePoints);
    }

    private struct GemSparkle { public int X, Y, Z, Life, Radius, Angle; }

    private const int SparkleSpiral = 300, SparkleRise = 100, SparkleMotion = 4;
    private readonly GemSparkle[] _sparkles = new GemSparkle[64];
    private readonly System.Collections.Generic.List<(int X, int Y, int Z)> _sparklePoints = new();
}
