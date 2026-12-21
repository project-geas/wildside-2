// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// One entry of a room's marker table (section 3, game resource 203, the table opcode 0x20 names): a point in whole field
/// units, the event record (the running slot's P2 record and actor id) it belongs to and, for a gem, the gem's flag.
/// Entries are three s16 values (x, y, z), the record byte and the gem flag byte; a gem flag byte of 0xFF ends the
/// table. Established by data inspection of field 7 against slot 23's records: the four Musketeers the footage shows in
/// the entrance are records 60–63 (actors with a talk program) at markers 60–63; records 1, 2, 4 and 6, touch areas
/// whose programs leave the room (2, 4, 6 enter fields 10, 11, 12) or turn Ashley back (1, "I came here to solve the
/// case"), sit at the ends of the entrance's four ways out; record 112 (the braziers' flame, motion 5) has six markers,
/// one per brazier. A record may so have several markers. The two bytes and the end are the executable's (its record
/// placement, 0x8005DC2C, read as the user's allowed last resort): it reads the record from +6, passes +7 to the actor
/// it places as the gem flag and stops at +7 = 0xFF.
/// <para>The placement itself is the executable's too (22 December 2026): the field actor builder (0x8005DF60, called
/// from 0x8005E240 with the record) takes the marker's x, y and z as the actor's place and adds the record's own
/// place offsets to them, in 24.8 fixed point: the actor stands at (the marker's place + the record's offsets). The
/// marker loader (0x8005DC2C) walks this table eight bytes at a time, which is the layout read here.</para>
/// </summary>
/// <param name="GemFlag">+7: a gem's bit among the taken gems (FieldWorld.GemsTaken); 0 in the other markers.</param>
public readonly record struct RoomMarker(short X, short Y, short Z, short Record, byte GemFlag = 0)
{
    public const int Section = 3, Size = 8;

    /// <summary>Reads a room's marker table.</summary>
    public static IReadOnlyList<RoomMarker> Read(ReadOnlySpan<byte> section)
    {
        var markers = new List<RoomMarker>();
        for (int at = 0; at + Size <= section.Length; at += Size)
        {
            var entry = section.Slice(at, Size);
            if (entry[7] == 0xFF) break;
            markers.Add(new RoomMarker(BitConverter.ToInt16(entry), BitConverter.ToInt16(entry[2..]), BitConverter.ToInt16(entry[4..]), entry[6], entry[7]));
        }
        return markers;
    }
}
