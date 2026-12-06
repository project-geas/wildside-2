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
/// <param name="StateFlag">+0x00 (s16): the flag that holds an object's state, -1 for none (<see cref="ModelShown"/>).</param>
/// <param name="HideFlag">+0x02 (s16): a second flag, -1 for none (<see cref="ModelShown"/>).</param>
/// <param name="AltModel">+0x06 (s16): the model an object shows once its <see cref="StateFlag"/> is set, -1 for none.</param>
/// <param name="Value">+0x0C (s16): the record's value, -1 for none: a chest's item (<see cref="FieldWorld.StartEvent"/>).</param>
/// <param name="Gem">+0x12 (u8): the low byte of the word the executable's record actors keep at +0x50; see
/// <see cref="GemSize"/>.</param>
/// <remarks>
/// <para>+0x00, +0x02, +0x06 and +0x0C were read from slot 23's records against the room models and the footage. The
/// eight chests (records 86–93, objects) hold +0x00 = 952..959, +0x04 = 0 and +0x06 = 1: the ruins' room model 0 is a
/// closed chest and model 1 the same chest without its lid, as the footage shows field 31's chest before and after it is
/// opened (longplay 364 s, 367 s); +0x0C is the item, 0x1D in field 31's chest ("Mini Carrot acquired.", 365.5 s).
/// The switch and the door of records 103 and 104 share flag 11 at +0x00 and +0x02; the switch's models 3 and 4 differ
/// only in their colour table. Every chest opens through slot 23's shared routine (+0x1159, and its copies in other
/// slots), which says "It's empty!" when <c>flag[-2] | flag[-1]</c> is set and otherwise sets <c>flag[-1]</c> and gives
/// <c>var[10]</c>: flags -1 and -2 are the running record's +0x00 and +0x02 flags, var[10] its +0x0C value
/// (<see cref="FieldWorld.FlagIndex"/>).</para>
/// </remarks>
public readonly record struct EventRecord(int Index, short Model, ushort Flags, int Entry, ushort Area, byte Kind,
    short StateFlag = -1, short HideFlag = -1, short AltModel = -1, short Value = -1, int Place = -1, byte Gem = 0)
{
    /// <summary>
    /// A gem's size, 1 to 3, or 0 for a record that is no gem: the low two bits of <see cref="Gem"/>, as the
    /// executable's gem pickup (0x80065DB8) tests them. The gems are touch-area records of no kind with the size again as
    /// their motion (slot 24's records 38–43 hold sizes 1, 2, 3, 1, 1, 1 and motions 1, 2, 3, 1, 1, 1).
    /// </summary>
    public int GemSize => Gem & 3;

    /// <summary>
    /// For a world map place (slot 0), the event slot it leads to (the entry word's high byte), else -1. Its
    /// <see cref="Value"/> is the flag that lets a search reveal it (T'Bok's 525, which the signpost sets when read),
    /// its <see cref="StateFlag"/> the flag that marks it found (T'Bok's 1025).
    /// </summary>
    public bool IsPlace => Place >= 0;

    /// <summary>The kind bit of a world map place hidden until found (see <see cref="ModelShown"/>).</summary>
    public const byte HiddenPlace = 0x10;

    /// <summary>
    /// The room model (STGMAP section 17, <c>RoomModels</c>) an object record shows at its markers, or -1 for none:
    /// <see cref="AltModel"/> once <see cref="StateFlag"/> is set, otherwise <see cref="Model"/>; nothing while
    /// <see cref="HideFlag"/> is set. Only object records (kind bit 7) show models. That the +0x02 flag hides the object
    /// is read from records 103 and 104 (a switch and the door it opens) and not checked against footage.
    /// </summary>
    public int ModelShown(Func<int, bool> flag)
    {
        if ((Kind & 0x80) == 0 || HideFlag >= 0 && flag(HideFlag)) return -1;
        // A world map place with kind bit 0x10 shows its model only once its +0x00 flag is set: T'Bok (1025) and the
        // other hidden places (record 5: 1024) set it in their search branch, and the footage's houses appear only once
        // Brad's search reveals them (longplay ~52:55). Inferred from the data and the footage.
        if (IsPlace && (Kind & HiddenPlace) != 0) return StateFlag < 0 || flag(StateFlag) ? Model : -1;
        return StateFlag >= 0 && flag(StateFlag) ? AltModel : Model;
    }

    /// <summary>
    /// True for a record the room shows as a sprite at each of its markers: no actor or object bit, a motion
    /// (<see cref="Model"/>, a motion number as for actors) and no flags. Slot 23's brazier flames are such records
    /// (77, 94, 95, 112, 121, 127: motion 5, the room bank 0's eight-frame flame); field 7 places record 112 at six
    /// braziers and 121 and 127 at two more. Records 78–85 (motion 1000, a kidnapper of field 7's bank 1, at eight
    /// markers in the entrance) hold flag 999 at +0x00 and are not shown in the footage, so a record with a flag is
    /// left to the scripts; what the flag means there is not established.
    /// </summary>
    public bool MarkerSprite => (Kind & 0xC0) == 0 && Model >= 0 && StateFlag < 0 && HideFlag < 0;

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
    /// The P2 table: the slot's records, one per entry, from P2 up to the next structure the slot's pointers
    /// name (P0, the entry table, in most slots; P5 in the six chapter slots 6-11 and in slot 63, whose
    /// records lie past their entry table). A record whose entry word does not name its own place lies
    /// past the table's end and is not returned.
    /// </summary>
    public EventRecord[] Records => _records ??= ReadRecords();

    private EventRecord[] ReadRecords()
    {
        int table = Pointers[2];
        if (table < 0) return Array.Empty<EventRecord>();
        // The table ends where the slot's next structure begins: the nearest of the pointers above P2 (P0,
        // the entry table, in most slots; P5 in the six chapter slots 6-11 and in slot 63, whose records
        // lie past their entry table).
        int end = ValidLength;
        foreach (int pointer in Pointers)
            if (pointer > table && pointer < end) end = pointer;
        var bytes = Image.Span;
        int count = Math.Min((end - table) / EventRecord.Size, Entries.Length);
        var records = new System.Collections.Generic.List<EventRecord>(count);
        for (int index = 0; index < count; index++)
        {
            var record = bytes.Slice(table + index * EventRecord.Size, EventRecord.Size);
            int entry = BinaryPrimitives.ReadUInt16LittleEndian(record[0x0A..]);
            // A world map place (slot 0's records 5 on) holds its entry in the low byte and the event slot it leads to
            // in the high byte: T'Bok's record 6 holds 0x0206 (entry 6 enters slot 2), the forest's record 22 0x1816
            // (entry 22 enters slot 24).
            int place = -1;
            if (entry != index && (entry & 0xFF) == index && entry >> 8 != 0) { place = entry >> 8; entry = index; }
            if (entry != index) break;
            records.Add(new EventRecord(index, BinaryPrimitives.ReadInt16LittleEndian(record[0x04..]),
                BinaryPrimitives.ReadUInt16LittleEndian(record[0x08..]), entry,
                BinaryPrimitives.ReadUInt16LittleEndian(record[0x0E..]), record[0x13], BinaryPrimitives.ReadInt16LittleEndian(record),
                BinaryPrimitives.ReadInt16LittleEndian(record[0x02..]), BinaryPrimitives.ReadInt16LittleEndian(record[0x06..]),
                BinaryPrimitives.ReadInt16LittleEndian(record[0x0C..]), place, record[0x12]));
        }
        return records.ToArray();
    }
}
