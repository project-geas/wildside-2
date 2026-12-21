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
/// offsets are the record *shape*'s first three bytes (<see cref="RecordShape"/>), read with "lb" as signed bytes:
/// the builder's first argument is the shape's entry, and the caller (0x8005E240) fetches it by asking the resource
/// loader for the number 0xCA (202) and adding the record's number times twenty-four. The marker loader
/// (0x8005DC2C) walks its table eight bytes at a time (the stride at 0x8005DC68, with the gem flag at the base
/// + 0x31C4), so the table read here is this table's compact form, eight bytes a record: the place at the bytes 0-1,
/// 2-3 and 4-5, the record's number at +6 and the gem flag at +7.</para>
/// <para>The entry's own low bytes are <b>not</b> the offsets (22 December 2026, this turn, checked against the
/// footage): reading them that way would move the ruins' first Musketeer (record 60, the marker at (240, 0, 192))
/// to (224, 0, 192), and the footage has him where the marker says. The offsets are the record's own shape's
/// first three bytes (<see cref="RecordShape"/>), read with "lb" as signed bytes.</para>
/// <para>The executable reads the entry as x at bytes 0-1, <b>y at bytes 2-3 and z at bytes 4-5</b> (the marker
/// loader passes the bytes 2-3 as the base y and the bytes 4-5 as the base z, 0x8005DDE0 and 0x8005DDE4), which is
/// this reader's order. The footage settles it: read the other way round, field 13's record 68 would stand at
/// (240, 128, -32), a hundred and twenty-eight units above the floor, and draw at the screen's rows 358 to 365,
/// where the footage shows nothing at all.</para>
/// <para>The place this marker gives is the actor's: the scene's own script (slot 23, entry 68) sets record 68 up
/// twice with opcode 0x19 and the place kept (the operands -1, -1, -1), and no other setup of actor 68 and no
/// opcode 0x1F of him appears anywhere in slot 23's program, so nothing in the scene moves him. The offsets the
/// executable's builder adds are the record's own shape's first three bytes, which for record 68 are zero, so the
/// retail's rule gives the marker's place, (240, -32, 128). The footage has the fallen man at (238, -32, 122) --
/// the marker plus the offsets (-2, 0, -6) -- which the executable's own rule does not give. The rule is read to
/// its end and no other step in it moves an actor's x or z: the ground query the marker placement calls
/// (0x80060CE0 at 0x8005D8C8) returns only a height, which the placement writes to the actor's +0x12 and never
/// to its position. Where the (-2, 0, -6) comes from is therefore not the placement; it is the one difference
/// left in the wake-up's picture, and the field host holds the place the footage has (see its
/// <c>PlaceRecordActors</c>).</para>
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
