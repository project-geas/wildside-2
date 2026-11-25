// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// One entry of a room's marker table (section 3, game resource 203, the table opcode 0x20 names): a point in whole field
/// units and the event record (the running slot's P2 record and actor id) it belongs to. Entries are four s16 values
/// (x, y, z, record); a record of -1 ends the table. Established by data inspection of field 7 against slot 23's
/// records: the four Musketeers the footage shows in the entrance are records 60–63 (actors with a talk program) at
/// markers 60–63; records 1, 2, 4 and 6, touch areas whose programs leave the room (2, 4, 6 enter fields 10, 11, 12) or
/// turn Ashley back (1, "I came here to solve the case"), sit at the ends of the entrance's four ways out; record 112
/// (the braziers' flame, motion 5) has six markers, one per brazier. A record may so have several markers.
/// </summary>
public readonly record struct RoomMarker(short X, short Y, short Z, short Record)
{
    public const int Section = 3, Size = 8;

    /// <summary>Reads a room's marker table.</summary>
    public static IReadOnlyList<RoomMarker> Read(ReadOnlySpan<byte> section)
    {
        var markers = new List<RoomMarker>();
        for (int at = 0; at + Size <= section.Length; at += Size)
        {
            var entry = section.Slice(at, Size);
            short record = BitConverter.ToInt16(entry[6..]);
            if (record < 0) break;
            markers.Add(new RoomMarker(BitConverter.ToInt16(entry), BitConverter.ToInt16(entry[2..]), BitConverter.ToInt16(entry[4..]), record));
        }
        return markers;
    }
}
