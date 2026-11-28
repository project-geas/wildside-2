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
            PickUpGem(marker.GemFlag, size);
            return;
        }
    }

    private void PickUpGem(int gem, int size)
    {
        bool eventRuns = _event >= 0 && Runtime.Status(_event) is not (FlowStatus.Complete or FlowStatus.Cancelled)
            || Runtime.Status(_initProgram) is not (FlowStatus.Complete or FlowStatus.Cancelled);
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
        World.TakeGem(gem);
        _gemHeal ??= FieldGem.ReadHealPercents(GetNode<RetailContent>("/root/RetailContent").Executable);
        World.HealParty(_gemHeal[size - 1]);
        PlaceMarkerSprites();
    }
}
