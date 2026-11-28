// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The installed <see cref="File"/>: what a new game starts with. It opens with <see cref="Sections"/> u32 offsets to
/// its sections; the ones read here are each character's number of levels (section 0, a byte each), the item counts
/// (section 1, a byte per item number), the Gella (section 2, a u32), each character's five equipment slots (section 3,
/// s16 item numbers, -1 for none), each character's three field tools (section 4) and the four scenarios' party lists
/// (section 5, six signed bytes each) and the party's spell list (section 8).
/// </summary>
/// <remarks>Established from the executable's code (the user's allowed last resort): the new-game routine 0x80055418
/// loads this resource and copies each section into the game state. Ashley, Brad and Lilka start at level 1 with
/// their weapon and armour (items 112/128/144, 192/208/224, 152/168/184) and 300 Gella.</remarks>
public sealed class NewGameData
{
    public const string File = "SYS/PC0.BIN";
    public const int Sections = 17, Characters = 8, EquipmentSlots = 5, Scenarios = 4, PartySize = 6;

    /// <summary>How many levels each character starts with (they are gained in turn from level 0).</summary>
    public int[] Levels { get; } = new int[Characters];
    /// <summary>How many of each item the party carries.</summary>
    public int[] ItemCounts { get; } = new int[ItemNames.Count];
    public int Gella { get; private set; }
    /// <summary>Character c's equipment slot s is <c>Equipment[c × 5 + s]</c>.</summary>
    public short[] Equipment { get; } = new short[Characters * EquipmentSlots];
    /// <summary>Character c's three field tools are <c>Tools[c × 3 ..]</c> (section 4; 0xFF for none; Lilka starts with
    /// tool 6, her wand).</summary>
    public byte[] Tools { get; } = new byte[Characters * 3];
    /// <summary>Member i of scenario s's party is <c>PartyMembers[s × 6 + i]</c>, -1 for an empty place.</summary>
    public sbyte[] PartyMembers { get; } = new sbyte[Scenarios * PartySize];

    /// <summary>Ashley's and Brad's ARM rosters (sections 6 and 7, eight bytes each: ARM numbers within the
    /// character's eight, 0xFF for none; a new game holds ARM 0 each).</summary>
    public byte[][] Arms { get; } = [new byte[8], new byte[8]];

    /// <summary>The party's spell list (section 8, 32 bytes, copied to G+0x864; 0xFF for none): spell numbers in the
    /// order the spell window lists them (<c>Wol.Games.Wild2.Battle.BattleSpells</c>). A new game holds 1, 5 and 7, Lilka's Flame,
    /// Freeze and Heal.</summary>
    public byte[] Spells { get; } = new byte[SpellSlots];
    public const int SpellSlots = 32;

    /// <summary>Decodes the file.</summary>
    public static NewGameData Decode(ReadOnlySpan<byte> file)
    {
        if (file.Length < Sections * 4) throw new InvalidDataException($"{File} is too short for its header.");
        var data = new NewGameData();
        var levels = Section(file, 0, Characters);
        for (int c = 0; c < Characters; c++) data.Levels[c] = levels[c];
        var items = Section(file, 1, ItemNames.Count);
        for (int i = 0; i < ItemNames.Count; i++) data.ItemCounts[i] = items[i];
        data.Gella = (int)BinaryPrimitives.ReadUInt32LittleEndian(Section(file, 2, 4));
        var equipment = Section(file, 3, Characters * EquipmentSlots * 2);
        for (int i = 0; i < data.Equipment.Length; i++) data.Equipment[i] = BinaryPrimitives.ReadInt16LittleEndian(equipment[(2 * i)..]);
        Section(file, 4, Characters * 3).CopyTo(data.Tools);
        var parties = Section(file, 5, Scenarios * PartySize);
        for (int i = 0; i < data.PartyMembers.Length; i++) data.PartyMembers[i] = (sbyte)parties[i];
        Section(file, 8, SpellSlots).CopyTo(data.Spells);
        Section(file, 6, 8).CopyTo(data.Arms[0]);
        Section(file, 7, 8).CopyTo(data.Arms[1]);
        return data;
    }

    private static ReadOnlySpan<byte> Section(ReadOnlySpan<byte> file, int index, int length)
    {
        int offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[(index * 4)..]);
        if (offset < Sections * 4 || offset + length > file.Length) throw new InvalidDataException($"{File}'s section {index} lies outside it.");
        return file.Slice(offset, length);
    }

    /// <summary>Character <paramref name="character"/>'s tools.</summary>
    public ReadOnlySpan<byte> ToolsOf(int character) => Tools.AsSpan(character * 3, 3);

    /// <summary>Character <paramref name="character"/>'s equipment.</summary>
    public ReadOnlySpan<short> EquipmentOf(int character) => Equipment.AsSpan(character * EquipmentSlots, EquipmentSlots);
}
