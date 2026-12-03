// SPDX-License-Identifier: AGPL-3.0-only
using System.IO;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The part of the world a saved game keeps: what outlasts a room (the flags and variables, the money, the items, the
/// character records, the parties, the names, the spell list, the scenarios' progress, the random state, the taken gems) and the play
/// time. What a room builds again when it loads (the actor table, the camera, the overlay's tasks, the tool block) is
/// not kept.
/// </summary>
/// <remarks>The layout is this game's own, not the retail MEMORY CARD file's: a saved game is the player's, written by
/// this game and read back by it.</remarks>
public sealed partial class FieldWorld
{
    /// <summary>The play time in 60 Hz field frames (the Save screen shows it as hours and minutes).</summary>
    public long PlayFrames;

    /// <summary>Writes the kept state (see the summary).</summary>
    public void WriteSaved(BinaryWriter writer)
    {
        Variables.Write(writer);
        Flags.Write(writer);
        writer.Write(Gella);
        writer.Write(RandomState);
        writer.Write(PlayFrames);
        writer.Write(ItemCounts.Length);
        foreach (int count in ItemCounts) writer.Write(count);
        writer.Write(Characters.Length);
        foreach (var character in Characters) character.Write(writer);
        writer.Write(Scenario);
        writer.Write(PartyRevision);
        foreach (int leader in PartyLeaders) writer.Write(leader);
        foreach (sbyte member in PartyMembers) writer.Write(member);
        foreach (var group in PartyGroups)
        {
            foreach (var entry in group.Entries) { writer.Write(entry.Member); writer.Write(entry.Bonus); writer.Write(entry.Charge); writer.Write(entry.Power); writer.Write(entry.Upgrades); writer.Write(entry.Accuracy); }
            foreach (int charge in group.BaseCharges) writer.Write(charge);
        }
        writer.Write(Spells);
        foreach (var name in Names) writer.Write(name);
        foreach (var name in CharacterNames) writer.Write(name);
        foreach (var mark in ScenarioProgress) { writer.Write(mark.First); writer.Write(mark.Second); }
        foreach (uint gems in GemsTaken) writer.Write(gems);
        foreach (uint cards in Cards) writer.Write(cards);
        writer.Write(Settings);
        writer.Write(Controller);
        // The bag's slots, at the end of the file: the order the items were taken in (the executable's bag,
        // 0x8011ABE8). A saved game written before this keeps no order, and the bag stands in the order of the item
        // numbers.
        writer.Write(_bag.Count);
        foreach (int item in _bag) writer.Write(item);
        writer.Write(RedMagicMask);
    }

    /// <summary>Reads what <see cref="WriteSaved"/> wrote into this world.</summary>
    public void ReadSaved(BinaryReader reader)
    {
        Variables.Read(reader);
        Flags.Read(reader);
        Gella = reader.ReadInt32();
        RandomState = reader.ReadUInt32();
        PlayFrames = reader.ReadInt64();
        if (reader.ReadInt32() != ItemCounts.Length) throw new InvalidDataException("The saved item list has another size.");
        for (int i = 0; i < ItemCounts.Length; i++) ItemCounts[i] = reader.ReadInt32();
        PackBag();
        if (reader.ReadInt32() != Characters.Length) throw new InvalidDataException("The saved character records have another count.");
        foreach (var character in Characters) character.Read(reader);
        Scenario = reader.ReadInt32();
        PartyRevision = reader.ReadInt32();
        for (int i = 0; i < PartyLeaders.Length; i++) PartyLeaders[i] = reader.ReadInt32();
        for (int i = 0; i < PartyMembers.Length; i++) PartyMembers[i] = reader.ReadSByte();
        foreach (var group in PartyGroups)
        {
            foreach (var entry in group.Entries) { entry.Member = reader.ReadInt32(); entry.Bonus = reader.ReadInt32(); entry.Charge = reader.ReadInt32(); entry.Power = reader.ReadInt32(); entry.Upgrades = reader.ReadInt32(); entry.Accuracy = reader.ReadInt32(); }
            for (int i = 0; i < group.BaseCharges.Length; i++) group.BaseCharges[i] = reader.ReadInt32();
        }
        ReadExactly(reader, Spells);
        foreach (var name in Names) ReadExactly(reader, name);
        foreach (var name in CharacterNames) ReadExactly(reader, name);
        foreach (var mark in ScenarioProgress) { mark.First = reader.ReadUInt16(); mark.Second = reader.ReadUInt16(); }
        for (int i = 0; i < GemsTaken.Length; i++) GemsTaken[i] = reader.ReadUInt32();
        for (int i = 0; i < Cards.Length; i++) Cards[i] = reader.ReadUInt32();
        if (reader.Read(Settings, 0, Settings.Length) != Settings.Length) throw new InvalidDataException("The saved game ends early.");
        if (reader.Read(Controller, 0, Controller.Length) != Controller.Length) throw new InvalidDataException("The saved game ends early.");
        // The bag's slots, when the file holds them.
        if (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            int slots = reader.ReadInt32();
            if (slots < 0 || slots > ItemKinds) throw new InvalidDataException("The saved bag has another size.");
            _bag.Clear();
            for (int i = 0; i < slots; i++)
            {
                int item = reader.ReadInt32();
                if ((uint)item >= ItemNumbers) throw new InvalidDataException("The saved bag holds another item.");
                _bag.Add(item);
            }
        }
        if (reader.BaseStream.Position + 4 <= reader.BaseStream.Length)
            RedMagicMask = reader.ReadUInt32();
    }

    private static void ReadExactly(BinaryReader reader, byte[] into)
    {
        if (reader.Read(into, 0, into.Length) != into.Length) throw new InvalidDataException("The saved game ends early.");
    }
}
