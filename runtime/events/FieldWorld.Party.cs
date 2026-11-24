// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The party, the six character records, the entered names and the per-scenario progress words: the state the party
/// natives (<c>natives/EventCompiler.Party.cs</c>) read and write.
/// </summary>
public sealed partial class FieldWorld
{
    /// <summary>The party has six places (cells 0..5 of bank 0x22).</summary>
    public const int PartyPlaces = 6;

    /// <summary>
    /// The character in party place <paramref name="place"/> (0..5), or -1 for an empty place. Bank 0x22 is the game's
    /// byte array that starts at the party list: the executable's handler for expression tag 0x22 returns the signed
    /// byte at that array's index (read from its code as the user's allowed last resort), the party-membership routine
    /// reads the same six bytes, and the scripts test cells 0..5 against -1 one after the other (slot 1 +0x3A42).
    /// </summary>
    public int PartyMember(int place) => place is >= 0 and < PartyPlaces
        ? (sbyte)Cells22[place]
        : throw new ArgumentOutOfRangeException(nameof(place), $"party place {place} is outside 0..{PartyPlaces - 1}.");

    /// <summary>True when <paramref name="character"/> is in any of the six party places.</summary>
    public bool InParty(int character)
    {
        for (int place = 0; place < PartyPlaces; place++)
            if (PartyMember(place) == character) return true;
        return false;
    }

    /// <summary>The six character records, indexed by character (the rest routine walks exactly six).</summary>
    public readonly FieldCharacter[] Characters = [new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// The entered names, <see cref="NameLength"/> bytes each in the script text encoding, zero-terminated. Index 7 is
    /// the dog's name: slot 2 asks "Enter the dog's name" and then tests name 7, and the dog's name is printed by the
    /// text placeholder <c>0A 37</c>. The number of names is not established; the bank is sized with headroom and an
    /// index outside it faults.
    /// </summary>
    public readonly byte[][] Names = CreateNames(16);

    /// <summary>The length of one name entry, terminator included: the name table's records are 17 bytes apart.</summary>
    public const int NameLength = 17;

    private static byte[][] CreateNames(int count)
    {
        var names = new byte[count][];
        for (int i = 0; i < count; i++) names[i] = new byte[NameLength];
        return names;
    }

    /// <summary>
    /// True when name <paramref name="index"/> is exactly <paramref name="text"/>: equal bytes up to the text's
    /// terminator, and the name ends there too. An empty text therefore matches only an empty name.
    /// </summary>
    public bool NameEquals(int index, ReadOnlySpan<byte> text)
    {
        if (index < 0 || index >= Names.Length) throw new IndexOutOfRangeException($"name[{index}] is outside 0..{Names.Length - 1}.");
        var name = Names[index];
        int i = 0;
        for (; i < text.Length && text[i] != 0; i++)
            if (i >= name.Length || name[i] != text[i]) return false;
        return i < name.Length ? name[i] == 0 : true;
    }

    /// <summary>
    /// The scenario being played, the index of <see cref="ScenarioProgress"/> (the game's half-word that the progress
    /// routine indexes, and that cell -3 of bank 0x22 offsets). Which scenario is which is not established.
    /// </summary>
    public int Scenario;

    /// <summary>
    /// Two half-words per scenario (four scenarios: the game keeps two arrays of four half-words). Their meaning is not
    /// established. Every retail store sits next to a change of the music pair and stores numbers of the same range,
    /// some with bit 15 set, so they are probably the scenario's own music: slot 1 stores (1, 0x8020) and later
    /// (1, 32), slot 24 (24, 0x8046), slot 72 (0x8046, 253).
    /// </summary>
    public readonly ScenarioMark[] ScenarioProgress = [new(), new(), new(), new()];

    /// <summary>Records <paramref name="first"/> and <paramref name="second"/> as half-words for the current <see cref="Scenario"/>.</summary>
    public void MarkScenario(int first, int second)
    {
        if (Scenario < 0 || Scenario >= ScenarioProgress.Length)
            throw new IndexOutOfRangeException($"scenario {Scenario} is outside 0..{ScenarioProgress.Length - 1}.");
        ScenarioProgress[Scenario].First = (ushort)first;
        ScenarioProgress[Scenario].Second = (ushort)second;
    }
}

/// <summary>The two progress half-words of one scenario (see <see cref="FieldWorld.ScenarioProgress"/>).</summary>
public sealed class ScenarioMark
{
    public ushort First;
    public ushort Second;
}

/// <summary>
/// One character record, as far as the field scripts touch it. Established from the rest routine's code (read as the
/// user's allowed last resort): it copies <see cref="MaxHp"/> into <see cref="Hp"/>, clears <see cref="Status"/>, and
/// rolls <see cref="RestLevel"/> again.
/// </summary>
public sealed class FieldCharacter
{
    /// <summary>Status word; a rest clears it.</summary>
    public int Status;
    public int Hp;
    public int MaxHp;

    /// <summary>
    /// A level 0..4 that a rest rolls again from <see cref="RestTable"/>. What it means in play is not established.
    /// </summary>
    public int RestLevel;

    /// <summary>
    /// A half-word of the record that, when it is <see cref="RestKeeper"/>, stops a rest from lowering
    /// <see cref="RestLevel"/>. What it is (an equipped item is likely) is not established.
    /// </summary>
    public int Keeper;

    /// <summary>The <see cref="Keeper"/> value that keeps <see cref="RestLevel"/> from falling.</summary>
    public const int RestKeeper = 98;

    /// <summary>The rest table has a row of <see cref="RestColumns"/> outcomes for each <see cref="RestLevel"/> 0..4.</summary>
    public const int RestRows = 5, RestColumns = 20;

    /// <summary>
    /// A rest (an inn, or the Health Official in the Withered Ruins, slot 23 +0x2AD9 and +0x390F, who heals the party
    /// with a screen flash): HP back to the maximum, status cleared, and the new rest level is
    /// <c>table[level * 20 + (random >> 4) % 20]</c>, kept at the old level when it would fall and
    /// <see cref="Keeper"/> is <see cref="RestKeeper"/>. <paramref name="random"/> is a draw of the game's generator.
    /// </summary>
    public void Rest(ReadOnlySpan<byte> table, int random)
    {
        if (table.Length < RestRows * RestColumns) throw new ArgumentException($"the rest table has {table.Length} bytes, not {RestRows * RestColumns}.", nameof(table));
        if (RestLevel < 0 || RestLevel >= RestRows) throw new InvalidOperationException($"rest level {RestLevel} is outside 0..{RestRows - 1}.");
        Hp = MaxHp;
        Status = 0;
        int rolled = table[RestLevel * RestColumns + (random >> 4) % RestColumns];
        if (!(Keeper == RestKeeper && rolled < RestLevel)) RestLevel = rolled;
    }
}
