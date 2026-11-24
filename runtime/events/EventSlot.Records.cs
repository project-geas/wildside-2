// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>How the player starts a record's program (<see cref="EventRecord.Trigger"/>).</summary>
public enum EventTrigger : byte
{
    /// <summary>Record 0, the field's own program: it starts when the field is entered, after the init script.</summary>
    Field,
    /// <summary>
    /// An actor or object the player talks to or examines (Cross while facing it): kind byte bit 6 (an actor, 1,134
    /// records, 674 with a model) or bit 7 (an object, 2,951 records).
    /// </summary>
    Talk,
    /// <summary>An area the player starts by walking into it: bit 0 of the word at +0x0E (2,430 records).</summary>
    Touch,
    /// <summary>None of the above: the program only runs when a script or a native starts it.</summary>
    None,
}

/// <summary>
/// One 0x14-byte record of the slot's P2 table, the record of script entry <see cref="Entry"/> and of the field actor
/// whose script id is <see cref="Index"/>. Only the words below are read; the rest of the record is not established.
/// </summary>
/// <param name="Index">The record's place in the table, which is the actor id scripts name it by.</param>
/// <param name="Model">+0x04 (s16): the actor's model or object kind, -1 for none. In slot 70 the Commander (actor 2)
/// is 0x466 and the nine Musketeers (3..11) are 0x44B, the same as the Musketeers of slot 23.</param>
/// <param name="Flags">+0x08 (u16): not established (0x1000, 0x2000, 0x4000 on actors; 0x42..0x4F on objects).</param>
/// <param name="Entry">+0x0A (u16): the entry of the P0 table the record's program is.</param>
/// <param name="Area">+0x0E (u16): bit 0 marks a <see cref="EventTrigger.Touch"/> area.</param>
/// <param name="Kind">+0x13 (u8): bit 6 an actor, bit 7 an object.</param>
public readonly record struct EventRecord(int Index, short Model, ushort Flags, int Entry, ushort Area, byte Kind)
{
    public const int Size = 0x14;

    /// <summary>
    /// How the player starts this record's program. Established by data inspection over the 8,587 records of the slots
    /// whose P2 table precedes P0 (record i names entry i in all but 98, which lie past the end of their table):
    /// <list type="bullet">
    /// <item>Record 0 has no model, actor or object bit in all 113 slots, and its entry is the field's script: slot 70's
    /// entry 0 is the whole truck briefing (it shows message +0x1931 after the fade-in with no player input in the
    /// footage), slot 23's opens with the Withered Ruins' music and fade-in.</item>
    /// <item>Of the 2,289 area records without a model, 2,006 reach a field change (opcode 0x0D or 0x1E): the
    /// exits.</item>
    /// <item>Of the 674 actors with a model, 470 have a program and 373 of those show a message: slot 23's Musketeer
    /// records 60–71 (model 0x44B) hold the lines +0x283C, +0x28E7 and the choice +0x2984 that the footage shows the
    /// player starting by talking to them. Objects (2,951) hold 740 messages (signs, chests).</item>
    /// </list>
    /// Where an actor or area stands is not in the record: scripts place actors (opcode 0x19) and the room holds the
    /// areas, so the room and actor nodes report talks and touches to the field host.
    /// </summary>
    public EventTrigger Trigger => Index == 0 ? EventTrigger.Field
        : (Kind & 0xC0) != 0 ? EventTrigger.Talk
        : (Area & 1) != 0 ? EventTrigger.Touch
        : EventTrigger.None;
}

public sealed partial class EventSlot
{
    private EventRecord[]? _records;

    /// <summary>
    /// The P2 table, one record per entry from +0x5C up to P0 (none in the slots whose P2 lies past P0: 6–11, 63 and
    /// 119). A record whose entry word does not name its own place lies past the table's end and is not returned.
    /// </summary>
    public EventRecord[] Records => _records ??= ReadRecords();

    private EventRecord[] ReadRecords()
    {
        int table = Pointers[2];
        if (table < 0 || table >= Pointers[0]) return Array.Empty<EventRecord>();
        var bytes = Image.Span;
        int count = Math.Min((Pointers[0] - table) / EventRecord.Size, Entries.Length);
        var records = new System.Collections.Generic.List<EventRecord>(count);
        for (int index = 0; index < count; index++)
        {
            var record = bytes.Slice(table + index * EventRecord.Size, EventRecord.Size);
            int entry = BinaryPrimitives.ReadUInt16LittleEndian(record[0x0A..]);
            if (entry != index) break;
            records.Add(new EventRecord(index, BinaryPrimitives.ReadInt16LittleEndian(record[0x04..]),
                BinaryPrimitives.ReadUInt16LittleEndian(record[0x08..]), entry,
                BinaryPrimitives.ReadUInt16LittleEndian(record[0x0E..]), record[0x13]));
        }
        return records.ToArray();
    }
}
