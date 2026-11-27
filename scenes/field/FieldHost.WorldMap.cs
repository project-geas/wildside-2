// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The world map's places and its Search System (field 0, slot 0). Slot 0's records from 5 on are places
/// (<see cref="EventRecord.IsPlace"/>): record r stands at its markers in field 0 with its model and record shape, and
/// its entry r leads into the place (T'Bok's entry 6 enters slot 2, field 72; the forest's entry 22 says "My pursuers
/// are near!!" until flag 6 is set). Signposts (records 77 and 78: "T'Bok Village / Due northwest from here" and
/// "North cape: T'Bok Village / East: Great Plains") and hidden treasures (entries 79 on, "… acquired") are found
/// by searching.
/// </summary>
/// <remarks>
/// Inferred from the footage of Brad's prologue (longplay ~51:00–53:10); the executable's map module was not read for
/// this: Square (the field tool's button) sends up a pillar of light and a signpost beside Brad shows its words; away
/// from places it gives nothing; beside a hidden place it reveals it (T'Bok's houses appear), and walking into a found
/// place enters it. Here a search reveals the nearest hidden place within <see cref="SearchReach"/> (setting its found
/// flag, <see cref="EventRecord.Value"/>), or otherwise starts the entry of the nearest other searchable record within
/// reach; the reach and the order are this model's. A found place's box (its record shape, as talks meet) starts its
/// entry when the leader walks into it; that box, not the executable's, is the trigger. The light pillar is not drawn.
/// </remarks>
public partial class FieldHost
{
    /// <summary>How near a search finds a place, sign or treasure, in field units (inferred).</summary>
    public const int SearchReach = 128;

    /// <summary>The places whose box the leader stands in (an entered place fires again only after the leader leaves it).</summary>
    private readonly HashSet<int> _insidePlaces = new();

    /// <summary>Whether the world map runs (field 0).</summary>
    public bool OnWorldMap => _room.Room?.Index == WorldField;

    /// <summary>The record the last search found, or null.</summary>
    public int? LastSearch { get; private set; }

    /// <summary>Square on the world map: see the remarks.</summary>
    private void Search()
    {
        if (Slot == null) return;
        var leader = World.Leader.Position;
        (int Record, int Actor, long Distance)? hidden = null, other = null;
        for (int i = 0; i < World.Actors.Count; i++)
        {
            var actor = World.Actors[i];
            if (ReferenceEquals(actor, World.Leader) || actor.Id >= Slot.Records.Length) continue;
            var record = Slot.Records[actor.Id];
            if ((record.Kind & 0x80) == 0 || record.Index == 0) continue;
            long dx = (actor.Position.X - leader.X) >> 8, dz = (actor.Position.Z - leader.Z) >> 8, distance = dx * dx + dz * dz;
            if (distance > (long)SearchReach * SearchReach) continue;
            bool flag(int f) => World.Flags[f] != 0;
            if (record.IsPlace)
            {
                if (!record.Found(flag) && (hidden is null || distance < hidden.Value.Distance)) hidden = (record.Index, i, distance);
            }
            else if (other is null || distance < other.Value.Distance) other = (record.Index, i, distance);
        }
        if (hidden is { } place)
        {
            World.Flags[Slot.Records[place.Record].Value] = 1;
            LastSearch = place.Record;
            GD.Print($"WORLD_SEARCH: place {place.Record} found at frame {Frames}");
        }
        else if (other is { } found)
        {
            LastSearch = found.Record;
            GD.Print($"WORLD_SEARCH: record {found.Record} at frame {Frames}");
            World.RequestEvent(Slot.Records[found.Record].Entry, FieldWorld.TalkFlag, found.Actor, Slot.Records[found.Record]);
        }
        else GD.Print($"WORLD_SEARCH: nothing near at frame {Frames} ({Slot.Records.Length} records; actors {string.Join(" ", World.Actors.FindAll(a => Math.Abs((a.Position.X - leader.X) >> 8) < 300 && Math.Abs((a.Position.Z - leader.Z) >> 8) < 300).ConvertAll(a => $"{a.Id}@({a.Position.X >> 8},{a.Position.Z >> 8})"))})");
    }

    /// <summary>The places the leader stands in as control starts count as entered already.</summary>
    private void MarkPlacesInside() => PlaceFrame(fire: false);

    /// <summary>A found place's box the leader walks into starts its entry (see the remarks).</summary>
    private void PlaceFrame(bool fire = true)
    {
        if (Slot == null) return;
        var leader = World.Leader.Position;
        for (int i = 0; i < World.Actors.Count; i++)
        {
            var actor = World.Actors[i];
            if (ReferenceEquals(actor, World.Leader) || actor.Id >= Slot.Records.Length) continue;
            var record = Slot.Records[actor.Id];
            if (!record.IsPlace || actor.BoxSizeX == 0 || actor.BoxSizeZ == 0) continue;
            bool inside = record.Found(f => World.Flags[f] != 0)
                && Math.Abs(((leader.X - actor.Position.X) >> 8) - actor.BoxOffsetX) * 2 < actor.BoxSizeX
                && Math.Abs(((leader.Z - actor.Position.Z) >> 8) - actor.BoxOffsetZ) * 2 < actor.BoxSizeZ;
            if (inside && _insidePlaces.Add(record.Index) && fire)
            {
                GD.Print($"WORLD_PLACE: entered place {record.Index} (slot {record.Place}) at frame {Frames}");
                World.RequestEvent(record.Entry, -1, i, record);
            }
            else if (!inside) _insidePlaces.Remove(record.Index);
        }
    }
}
