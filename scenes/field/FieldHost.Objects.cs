// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The room's placed records that are not actors: the marker sprites (<see cref="EventRecord.MarkerSprite"/>, the
/// brazier flames) and the objects' models (<see cref="EventRecord.ModelShown"/>, the chests), each at the running
/// slot's markers in the room (<see cref="Wol.Games.Wild2.Field.RoomMarker"/>). Retail shows them without a script:
/// slot 23 neither places nor shows the flames footage shows from field 7's fade-in (longplay 278 s) or field 31's
/// chest (364 s).
/// </summary>
public partial class FieldHost
{
    private readonly List<RoomObject> _objects = new();

    /// <summary>
    /// The marker sprites of the running slot's records in the room, at their markers' points as stored (a flame's
    /// marker stands on its brazier's top: field 7's at y −96 and −112 over the hall's floor at 0). Called with the
    /// record actors (<see cref="PlaceRecordActors"/>): when a room is entered and when a slot takes over.
    /// </summary>
    /// <summary>
    /// How far above its marker a marker sprite stands, in field units. Measured on the footage, not found in the data:
    /// with the room in line with the footage (within a line, longplay 364.3 s, field 31), the flames drawn at their
    /// markers stand 7 lines lower than the footage's, and 8 units higher puts their middle lines on the footage's (32.5
    /// for its 32.5 and 33). Neither the record, the marker (on the brazier's top) nor the sprite's corners (3 below its
    /// point) account for it.
    /// </summary>
    public const int MarkerSpriteRise = 8;

    private void PlaceMarkerSprites()
    {
        if (_room.Room is not { } room || Slot == null) return;
        var sprites = new List<(int, int, int, int)>();
        foreach (var marker in room.Markers)
            if (marker.Record < Slot.Records.Length && Slot.Records[marker.Record] is { MarkerSprite: true } record
                && (record.GemSize == 0 || GemShown(marker)))
                sprites.Add((record.Model, marker.X, marker.Y - MarkerSpriteRise, marker.Z));
        _actors.PlaceMarkerSprites(sprites);
    }

    /// <summary>
    /// Once a game frame, after the event programs and the player's control: every object record's model at each of
    /// its markers as its flags choose it now (a chest opens on the frame its flag is set), handed to the room.
    /// </summary>
    private void ShowObjects()
    {
        _objects.Clear();
        if (_room.Room is { } room && Slot != null)
            foreach (var marker in room.Markers)
            {
                if (marker.Record >= Slot.Records.Length) continue;
                var record = Slot.Records[marker.Record];
                // An object of the actor table is drawn where its entry is while it is active (+0x1E): slot 23's gates
                // rise and are put away by their handler (FieldOverlay.Slot23GateHandler), the footage's gate in field
                // 13 while its +0x02 flag (12) is already set (longplay 469–472 s).
                var actor = (record.Kind & 0x80) != 0 ? World.Actors.Find(a => a.Id == marker.Record && !ReferenceEquals(a, World.Leader)) : null;
                if (actor != null)
                {
                    if (actor.Word1E == 0) continue;
                    int shown = record.StateFlag >= 0 && World.Flags[record.StateFlag] != 0 ? record.AltModel : record.Model;
                    if (shown >= 0) _objects.Add(new RoomObject(marker.Record, actor.Position.X >> 8, actor.Position.Y >> 8, actor.Position.Z >> 8, shown));
                }
                else if (record.ModelShown(flag => World.Flags[flag] != 0) is int model and >= 0)
                    _objects.Add(new RoomObject(marker.Record, marker.X, marker.Y, marker.Z, model));
            }
        _room.ShowObjects(_objects);
    }
}
