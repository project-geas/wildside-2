// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>The party: one list of members per scenario and each scenario's leader.</summary>
/// <remarks>
/// <para>Expression bank 0x22 (<see cref="Cells22"/>) is the scripts' view of the party. Established from the retail
/// cell handlers (the user's allowed last resort) and the data: cell <c>s × 6 + i</c> is member i of scenario s's
/// list (4 scenarios × 6 members, -1 for an empty place, members packed at the front; the scripts test cells 0..5
/// against -1), and cell -3 reads the current scenario's leader. Writes to cells -1..-4 are commands, compiled by
/// <see cref="EventCompiler"/> to the methods here. Character numbers: 0 Ashley, 1 Brad, 2 Lilka, 3 Tim, 4 Kanon,
/// 5 Marivel (the text codes 0x05 n name them in the same order).</para>
/// <para>The state that starts a new game must fill the member lists with -1; it is not set here.</para>
/// </remarks>
public sealed partial class FieldWorld
{
    public const int Scenarios = 4;
    public const int PartySize = 6;

    /// <summary>The story's current scenario (0..3), whose party the field shows.</summary>
    public int Scenario;

    /// <summary>Each scenario's leader, the character the player controls; <c>Cells22[-3]</c> shows the current one.</summary>
    public readonly int[] PartyLeaders = new int[Scenarios];

    /// <summary>Counts changes of the leader, or of the leader's form, after which the field reloads the party's models.</summary>
    public int PartyRevision;

    /// <summary>
    /// <c>cell22[-1] = n</c>: character n joins the current scenario's party in the first empty place. Returns -1 when n
    /// is already a member, 0 otherwise (also when the party is full and nothing changes). A number of 20 or more
    /// adds character n - 20; the retail code then also brings that character's record up to the party, which is not
    /// modelled here.
    /// </summary>
    /// <remarks>Data: 206 writes, of 0..5, 10, 21, 24 and variables; slot 2 adds 1, 0, 2, 3 (+0x1A2D..+0x1AED) right
    /// after removing 0..5.</remarks>
    public int JoinParty(int character)
    {
        if (character >= 20) character -= 20;
        int first = Scenario * PartySize;
        for (int i = 0; i < PartySize; i++)
        {
            int member = Cells22[first + i];
            if (member == character) return -1;
            if (member == -1) { Cells22[first + i] = character; return 0; }
        }
        return 0;
    }

    /// <summary>
    /// <c>cell22[-2] = n</c>: character n leaves the party of every scenario; the members behind it move up. Returns 0.
    /// </summary>
    /// <remarks>Data: 227 writes; slot 2 +0x19FD removes 0..5 one after another before it rebuilds the party.</remarks>
    public int LeaveParty(int character)
    {
        for (int scenario = 0; scenario < Scenarios; scenario++)
        {
            int first = scenario * PartySize, kept = 0;
            for (int i = 0; i < PartySize; i++)
            {
                int member = Cells22[first + i];
                if (member != character) Cells22[first + kept++] = member;
            }
            for (int i = kept; i < PartySize; i++) Cells22[first + i] = -1;
        }
        return 0;
    }

    /// <summary>
    /// <c>cell22[-3] = n</c>: character n leads the current scenario. Number 8 is Ashley (0) in the form flag 971 marks:
    /// it sets the flag and makes 0 the leader; making 0 the leader while the flag is set clears it. Returns 0.
    /// </summary>
    /// <remarks>Data: 321 writes, of 0..5, 8 and variables.</remarks>
    public int SetPartyLeader(int character)
    {
        if (character == 8 && Flags[971] == 0) { character = 0; Flags[971] = 1; PartyRevision++; }
        else if (character == 0 && Flags[971] != 0) { Flags[971] = 0; PartyRevision++; }
        Lead(character);
        return 0;
    }

    /// <summary><c>cell22[-4] = …</c>: the first member of the current scenario's party leads it; the value is not used. Returns 0.</summary>
    /// <remarks>Data: 15 writes, all of 0.</remarks>
    public int ResetPartyLeader()
    {
        Lead(Cells22[Scenario * PartySize]);
        return 0;
    }

    /// <summary>Opcode 0x27 with 9998: the story switches to <paramref name="scenario"/>, led by <paramref name="leader"/>.</summary>
    public void SwitchScenario(int scenario, int leader)
    {
        if ((uint)scenario >= Scenarios) throw new ArgumentOutOfRangeException(nameof(scenario), $"scenario {scenario} is outside 0..{Scenarios - 1}");
        Scenario = scenario;
        Lead(leader);
        PartyRevision++;
    }

    private void Lead(int character)
    {
        if (PartyLeaders[Scenario] != character) PartyRevision++;
        PartyLeaders[Scenario] = character;
        Cells22[-3] = character;
    }
}

/// <summary>
/// The six character records, the entered names and the per-scenario progress words: the state the party
/// natives (<c>natives/EventCompiler.Party.cs</c>) read and write.
/// </summary>
public sealed partial class FieldWorld
{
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
