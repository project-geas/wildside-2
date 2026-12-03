// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The party, the one owner of the party state in the game-state block G (service-table entry 0x18): the member lists
/// of the four scenarios, each scenario's leader, the two rosters of <see cref="PartyGroup"/>, the character records,
/// the entered names and the per-scenario progress words. Expression banks 0x22 and 0x28, the party natives and
/// opcode 0x27 all read and write it here.
/// </summary>
/// <remarks>
/// <para><b>How this was established.</b> From the retail expression handlers of tags 0x22 and 0x28 (read and store,
/// executable 0x80079DFC, 0x80079F28, 0x8007A584, 0x8007A62C) and the party_has native, read as the user's allowed last
/// resort, and checked against the data: bank 0x22 reads the signed byte G+0x20+n, which is the same memory party_has
/// searches, so the cells and the native share <see cref="PartyMembers"/>. Character numbers: 0 Ashley, 1 Brad,
/// 2 Lilka, 3 Tim, 4 Kanon, 5 Marivel (the text codes 0x05 n name them in the same order).</para>
/// <para>Layout of G as modelled: +0x20 the member lists (4 scenarios × 6 signed bytes, -1 for an empty place, members
/// packed at the front; the scripts test cells 0..5 against -1); +0x800 + s the leader of scenario s; +0x806 the
/// current scenario; +0x824 and +0x844 the two rosters.</para>
/// </remarks>
public sealed partial class FieldWorld
{
    /// <summary>
    /// Where each slot that calls the rest routine keeps the routine's rest table (100 bytes: five rows of twenty).
    /// Every slot links its own copy of the table, at its own place; these offsets were read from each routine's
    /// address constants (the user's allowed last resort) and each was checked to hold the same 100 bytes. The table
    /// itself is read from the installed slot, never committed.
    /// </summary>
    public static int? RestTable(int slot) => slot switch
    {
        1 => 0xC978, 3 => 0x121FC, 4 => 0x14158, 6 => 0x150DC, 7 => 0x1450C, 8 => 0x13DA0, 9 => 0x14128,
        10 => 0x148B4, 11 => 0x14788, 12 => 0x10218, 13 => 0xB898, 15 => 0xF0EC, 16 => 0x12710, 17 => 0x14A20,
        18 => 0xB844, 20 => 0xC2D0, 23 => 0xC0C8, 25 => 0xC0BC, 27 => 0x116E4, 62 => 0xA528, 74 => 0xAB64,
        113 => 0x95F4,
        _ => null,
    };

    /// <summary>
    /// The rest routine (slot copies: the party_rest native and slot 23's heal flash): every one of the six character
    /// records rests (<see cref="FieldCharacter.Rest"/>), in record order, one draw of the random generator each, over
    /// the rest table <paramref name="slot"/> keeps (<see cref="RestTable"/>). Established from the routine's code (the
    /// user's allowed last resort).
    /// </summary>
    public void RestParty(EventSlot slot)
    {
        if (RestTable(slot.Index) is not { } at) throw new InvalidOperationException($"slot {slot.Index} rests the party but its rest table is not known");
        var table = slot.Image.Span.Slice(at, FieldCharacter.RestRows * FieldCharacter.RestColumns);
        for (int c = 0; c < RestingCharacters; c++) Characters[c].Rest(table, NextRandom(0x8000));
    }

    public const int Scenarios = 4;
    public const int PartySize = 6;

    /// <summary>
    /// G+0x20: member i of scenario s's party is <c>PartyMembers[s × 6 + i]</c>, -1 for an empty place. A new world
    /// has empty parties; the state that starts or loads a game fills them.
    /// </summary>
    public readonly sbyte[] PartyMembers = NewParties();

    private static sbyte[] NewParties()
    {
        var members = new sbyte[Scenarios * PartySize];
        Array.Fill(members, (sbyte)-1);
        return members;
    }

    /// <summary>G+0x806: the story's current scenario (0..3), whose party the field shows.</summary>
    public int Scenario;

    /// <summary>G+0x800 + s: each scenario's leader, the character the player controls.</summary>
    public readonly int[] PartyLeaders = new int[Scenarios];

    /// <summary>
    /// Counts changes of the leader, or of the leader's form, after which the field reloads the party's models (the
    /// retail store sets bit 0x10000 of the field request word whenever the current leader byte changes).
    /// </summary>
    public int PartyRevision;

    /// <summary>The rosters at G+0x824 (<c>[0]</c>, characters 0..7) and G+0x844 (<c>[1]</c>, records 8 and up).</summary>
    public readonly PartyGroup[] PartyGroups = [new(0), new(PartyGroup.Size)];

    /// <summary>
    /// Expression bank 0x22, <c>cell22[n]</c>: 97 and 98 are the <see cref="PartyGroup.Shortfall"/> of roster 0 and 1;
    /// -3 is the current scenario's leader; any other cell is the signed byte G+0x20+n, of which the member lists
    /// 0..23 are modelled. Data: the scripts read 0..5, -3, 97 and 98.
    /// </summary>
    public int PartyCell(int index) => index switch
    {
        97 => PartyGroups[0].Shortfall,
        98 => PartyGroups[1].Shortfall,
        -3 => PartyLeaders[Scenario],
        >= 0 and < Scenarios * PartySize => PartyMembers[index],
        _ => throw new IndexOutOfRangeException($"cell22[{index}] is outside the modelled party state."),
    };

    /// <summary>
    /// Expression bank 0x28, <c>cell28[n]</c>: 1 when roster 1 holds member n, or for n = 0 when roster 0 holds
    /// character 0; otherwise 0. The retail read searches roster 0 for the index itself when it is 0.
    /// </summary>
    public int GroupCell(int index) => (index == 0 ? PartyGroups[0].Contains(0) : PartyGroups[1].Contains(index)) ? 1 : 0;

    /// <summary>
    /// <c>cell28[n] = m</c> for n ≠ 0: member m joins roster 1 (<see cref="PartyGroup.Add"/>). Returns 1 when it was
    /// added, 0 when the roster is full. Data: 7 writes, all to cell 1, of 1..7, each once.
    /// </summary>
    public int JoinGroup(int member) => PartyGroups[1].Add(member) ? 1 : 0;

    /// <summary>
    /// <c>cell22[99] = g</c>: every member of roster g (0 or 1) gets its charge back (<see cref="PartyGroup.Refill"/>);
    /// any other value does nothing. Returns 0. Data: 35 writes, 18 of 0 and 17 of 1.
    /// </summary>
    public int RefillGroup(int group)
    {
        if (group is 0 or 1) PartyGroups[group].Refill();
        return 0;
    }

    /// <summary>party_has(member): 1 when one of G+0x20..+0x25, scenario 0's list, holds <paramref name="member"/>,
    /// compared with the full argument; otherwise 0.</summary>
    public int PartyHas(int member)
    {
        for (int i = 0; i < PartySize; i++)
            if (PartyMembers[i] == member) return 1;
        return 0;
    }

    /// <summary>
    /// <c>cell22[-1] = n</c>: character n joins the current scenario's party in the first empty place. Returns -1 when n
    /// is already a member, 0 otherwise (also when the party is full and nothing changes). A number of 20 or more
    /// adds character n - 20; the retail code then also brings that character's record up to Ashley's level, which is
    /// not modelled here.
    /// </summary>
    /// <remarks>Data: 206 writes, of 0..5, 10, 21, 24 and variables; slot 2 adds 1, 0, 2, 3 (+0x1A2D..+0x1AED) right
    /// after removing 0..5.</remarks>
    public int JoinParty(int character)
    {
        if (character >= 20) character -= 20;
        int first = Scenario * PartySize;
        for (int i = 0; i < PartySize; i++)
        {
            int member = PartyMembers[first + i];
            if (member == character) return -1;
            if (member == -1) { PartyMembers[first + i] = (sbyte)character; return 0; }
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
                sbyte member = PartyMembers[first + i];
                if (member != character) PartyMembers[first + kept++] = member;
            }
            for (int i = kept; i < PartySize; i++) PartyMembers[first + i] = -1;
        }
        return 0;
    }

    /// <summary>
    /// <c>cell22[-3] = n</c>: character n leads the current scenario. Number 8 is Ashley (0) in the form flag 971 marks:
    /// it sets the flag and makes 0 the leader; making 0 the leader while the flag is set clears it. Returns 0.
    /// </summary>
    /// <remarks>Data: 321 writes, of 0..5, 8 and variables.</remarks>
    /// <summary>The party's two ranks of <see cref="RankSize"/> places: places 0–2 the forward rank, which fights, and
    /// 3–5 the back rank (the menu's Form, 0x8008A4FC).</summary>
    public const int RankSize = 3;

    /// <summary>Whether place <paramref name="place"/> of the current party holds a member who can fight: present,
    /// with HP and without status bit 0x800 (0x8008921C).</summary>
    public bool CanFight(int place)
    {
        int member = PartyMembers[Scenario * PartySize + place];
        return member >= 0 && Characters[member].Hp > 0 && (Characters[member].Status & 0x800) == 0;
    }

    /// <summary>Whether rank <paramref name="rank"/> has a member who can fight (0x80089340 for the back rank).</summary>
    public bool RankCanFight(int rank) => Enumerable.Range(rank * RankSize, RankSize).Any(CanFight);

    /// <summary>
    /// The number of members in the party's rank <paramref name="rank"/> (0x80081D28 counts the places of the rank that
    /// hold a member; the two counts are kept at 0x80123AF0 and 0x80123AF1). The Form screen's cursor stays inside
    /// them.
    /// </summary>
    public int RankMembers(int rank)
    {
        int first = Scenario * PartySize + rank * RankSize;
        int members = 0;
        for (int place = 0; place < RankSize; place++) if (PartyMembers[first + place] >= 0) members++;
        return members;
    }

    /// <summary>Form's Change Places: the members of places <paramref name="a"/> and <paramref name="b"/> trade places
    /// (an empty place may be one). The retail refuses the trade when it would leave the forward rank without a
    /// fighter (the gate at 0x80089A9C) and the screen then sounds the refusal (0x80089B00).</summary>
    public bool SwapPlaces(int a, int b)
    {
        if (a / RankSize != b / RankSize)
        {
            // A trade between the ranks: the forward rank must keep a fighter. Either another of its members can
            // still fight (the retail's scan of the rank, 0x800892C4) or the member that comes into it can (the
            // member's own check, 0x8008921C). A trade inside one rank is always allowed (0x80089A9C).
            int leaving = a / RankSize == 0 ? a : b, arriving = a / RankSize == 0 ? b : a;
            bool another = Enumerable.Range(0, RankSize).Any(p => p != leaving % RankSize && CanFight(p));
            if (!another && !CanFight(arriving)) return false;
        }
        int at = Scenario * PartySize;
        (PartyMembers[at + a], PartyMembers[at + b]) = (PartyMembers[at + b], PartyMembers[at + a]);
        PartyRevision++;
        return true;
    }

    /// <summary>Form's Change Party: the forward and back ranks trade places, when the back rank has a fighter.</summary>
    public bool SwapRanks()
    {
        if (!RankCanFight(1)) return false;
        int at = Scenario * PartySize;
        for (int place = 0; place < RankSize; place++)
            (PartyMembers[at + place], PartyMembers[at + RankSize + place]) = (PartyMembers[at + RankSize + place], PartyMembers[at + place]);
        PartyRevision++;
        return true;
    }

    public int SetPartyLeader(int character)
    {
        if (character == 8 && Flags[971] == 0) { character = 0; Flags[971] = 1; PartyRevision++; }
        else if (character == 0 && Flags[971] != 0) { Flags[971] = 0; PartyRevision++; }
        Lead(character);
        return 0;
    }

    /// <summary><c>cell22[-4] = …</c>: the first member of the current scenario's party leads it; the value is not used. Returns 0.</summary>
    /// <remarks>Data: 15 writes, all of 0. The retail store does the same for every cell it has no other rule for;
    /// the scripts write no such cell, and the compiler rejects one.</remarks>
    public int ResetPartyLeader()
    {
        Lead(PartyMembers[Scenario * PartySize]);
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
    }

    /// <summary>The eight character records at G+0x38, indexed by character (<see cref="FieldCharacter"/>); a new game
    /// fills them (<see cref="BeginNewGame"/>).</summary>
    public readonly FieldCharacter[] Characters = [new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>The records the rest routine walks: the first six.</summary>
    public const int RestingCharacters = 6;

    /// <summary>
    /// A new game (the executable's 0x80055418, as far as the world models it): each character's record from the
    /// new-game data, the growth tables and the items (<see cref="FieldCharacter.Begin"/>), the party lists, the Gella
    /// and the items carried.
    /// </summary>
    public void BeginNewGame(NewGameData data, CharacterGrowth growth, ItemStats items, Wol.Games.Wild2.Battle.BattleArms arms)
    {
        // The ARM rosters (0x80055418): each entry's ARM from the data, its upgrades cleared and its bullets full.
        for (int g = 0; g < PartyGroups.Length; g++)
        {
            var group = PartyGroups[g];
            for (int m = 0; m < PartyGroup.Size; m++) group.BaseCharges[m] = arms.Bullets(group.RecordBase + m);
            for (int i = 0; i < PartyGroup.Size; i++)
            {
                var entry = group.Entries[i];
                entry.Member = data.Arms[g][i] == 0xFF ? -1 : data.Arms[g][i];
                entry.Bonus = 0; entry.Power = 0; entry.Upgrades = 0; entry.Accuracy = 0;
                entry.Charge = entry.Member >= 0 ? group.Maximum(entry) : 0;
            }
        }
        for (int c = 0; c < Characters.Length; c++)
            Characters[c] = FieldCharacter.Begin(c, data.Levels[c], data.EquipmentOf(c), data.ToolsOf(c), growth, items, () => NextRandom(0x8000));
        data.PartyMembers.CopyTo(PartyMembers, 0);
        for (int i = 0; i < ItemCounts.Length && i < data.ItemCounts.Length; i++) ItemCounts[i] = data.ItemCounts[i];
        // The executable's new game packs the bag with the items it starts with, in the order of their numbers
        // (0x80055640).
        PackBag();
        Gella = Math.Min(data.Gella, MaximumGella);
        data.Spells.CopyTo(Spells, 0);
        RedMagicMask = 0;
        PartyRevision++;
    }

    /// <summary>The party's spell list (G+0x864, <see cref="NewGameData.Spells"/>): spell numbers, 0xFF for none. Lilka
    /// (character 2) casts them; whose list it is beyond her is not established.</summary>
    public readonly byte[] Spells = new byte[NewGameData.SpellSlots];
    public const int SpellCaster = 2;

    /// <summary>Marivel's learned Red Magic bitmask (bit <c>spell - 74</c> for spell numbers 74..105).</summary>
    public uint RedMagicMask;

    /// <summary>Records a Red Magic spell learned via Skil Drain (spell numbers 74..105).</summary>
    public void LearnRedMagic(int spellNumber)
    {
        int bit = spellNumber - 74;
        if ((uint)bit < 32) RedMagicMask |= 1u << bit;
    }

    /// <summary>
    /// Casts a field-usable healing, revive or cure spell (7 Heal, 8 Revive, 23 Hi-Heal, 24 Hi-Revive, 31 Restore,
    /// 50 First Aid, 55 Full Heal) from <paramref name="casterIndex"/> onto <paramref name="targetIndex"/> (or all
    /// living party members for First Aid). Returns true when the cast takes effect.
    /// </summary>
    public bool CastFieldSpell(Wol.Games.Wild2.Battle.BattleSpells spells, Wol.Games.Wild2.Battle.BattleActions actions,
        int casterIndex, int spellNumber, int targetIndex)
    {
        if ((uint)casterIndex >= Characters.Length || (uint)targetIndex >= Characters.Length) return false;
        var caster = Characters[casterIndex];
        if (caster.Hp <= 0) return false;
        var spell = spells[spellNumber];
        var action = actions[spell.Action];
        bool partyWide = action.TargetClass == 4;
        var targets = new System.Collections.Generic.List<FieldCharacter>();
        if (partyWide)
        {
            for (int i = 0; i < PartySize; i++)
                if (PartyMembers[Scenario * PartySize + i] is var m and >= 0 && Characters[m].Hp > 0)
                    targets.Add(Characters[m]);
        }
        else targets.Add(Characters[targetIndex]);
        bool anyEffect = false;
        int sor = caster.Stats[FieldCharacter.Sor].Current;
        foreach (var t in targets)
        {
            if (spellNumber == 31) // Restore: cures 0xFFE
            {
                int cleared = t.Status & 0xFFE;
                if (cleared != 0) { t.Status &= ~0xFFE; anyEffect = true; }
                continue;
            }
            if (spellNumber is 8 or 24) // Revive / Hi-Revive
            {
                if (t.Hp > 0) continue;
                t.Status &= ~(int)Wol.Games.Wild2.Battle.BattleStatus.Down;
                int restored = spellNumber == 24 ? t.MaxHp : Math.Clamp(t.Stats[FieldCharacter.Vit].Current * action.Power, 1, t.MaxHp);
                t.Hp = restored;
                anyEffect = true;
                continue;
            }
            if (spellNumber is 7 or 23 or 50 or 55) // Heal / Hi-Heal / First Aid / Full Heal
            {
                if (t.Hp <= 0 || t.Hp >= t.MaxHp || (t.Status & (int)Wol.Games.Wild2.Battle.BattleStatus.Disease) != 0) continue;
                int heal = spellNumber == 55 ? t.MaxHp - t.Hp : Math.Clamp(sor * action.Power, 1, t.MaxHp - t.Hp);
                t.Hp += heal;
                anyEffect = true;
            }
        }
        return anyEffect;
    }

    /// <summary>
    /// The names of the people met in the story (text code <c>0A n</c>, name entry bank 4), <see cref="NameLength"/>
    /// bytes each in the script text encoding, zero-terminated. Index 5 is the boy hostage, 7 the dog: slot 2 names the
    /// puppy as person 7 and later tests name 7, and the dog's name is printed by <c>0A 37</c>. The retail defaults
    /// (<see cref="Wol.Games.Wild2.Field.DefaultNames"/>) fill 13; the bank is sized with headroom and an index outside
    /// it faults.
    /// </summary>
    public readonly byte[][] Names = CreateNames(16);

    /// <summary>
    /// The characters' names (text code <c>05 n</c>, name entry bank 0) by character number: 0 Ashley, 1 Brad, 2 Lilka,
    /// 3 Tim, 4 Kanon, 5 Marivel, 6 Anastasia, 7 Lucied, the eight the retail default table holds.
    /// </summary>
    public readonly byte[][] CharacterNames = CreateNames(Wol.Games.Wild2.Field.DefaultNames.Characters);

    /// <summary>The length of one name entry, terminator included: the name table's records are 17 bytes apart.</summary>
    public const int NameLength = 17;

    /// <summary>A new game's names: every character's and person's name set to its retail default.</summary>
    public void ResetNames(Wol.Games.Wild2.Field.DefaultNames defaults)
    {
        for (int i = 0; i < CharacterNames.Length; i++) SetName(CharacterNames[i], defaults.CharacterNames[i]);
        for (int i = 0; i < Names.Length; i++) SetName(Names[i], i < defaults.PersonNames.Count ? defaults.PersonNames[i] : []);
    }

    /// <summary>Stores <paramref name="text"/> (at most <see cref="NameLength"/> − 1 bytes, longer is cut) zero-terminated in <paramref name="name"/>.</summary>
    public static void SetName(byte[] name, ReadOnlySpan<byte> text)
    {
        Array.Clear(name);
        int end = text.IndexOf((byte)0);
        text[..Math.Min(end < 0 ? text.Length : end, NameLength - 1)].CopyTo(name);
    }

    /// <summary>A stored name's text, as far as its terminator.</summary>
    public static string NameText(byte[] name)
    {
        int length = Array.IndexOf(name, (byte)0);
        return System.Text.Encoding.ASCII.GetString(name, 0, length < 0 ? name.Length : length);
    }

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
    /// Two half-words per scenario (four scenarios: the game keeps two arrays of four half-words, <see cref="ScenarioMark.First"/>
    /// at G+0x10 + 2s and <see cref="ScenarioMark.Second"/> at G+0x18 + 2s, as scenario.mark stores them). Their meaning is
    /// not established. Every retail store sits next to a change of the music pair and stores numbers of the same range,
    /// some with bit 15 set: slot 1 stores (1, 0x8020) and later (1, 32), slot 24 (24, 0x8046), slot 72 (0x8046, 253).
    /// Room routines read the current scenario's second half-word (signed) and compare it with numbers such as 186, 197
    /// and 200 (slot 3's room_actors_3), 197, 200 and 204 (slot 4) or 494 (the slot 36 effect check) to choose what to
    /// set up.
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

/// <summary>One entry of a <see cref="PartyGroup"/>: four bytes in the game-state block.</summary>
public sealed class PartyGroupEntry
{
    /// <summary>Byte 0: the member number, -1 (retail 0xFF) for an empty entry.</summary>
    public int Member = -1;
    /// <summary>The high nibble of byte 2, which raises the member's <see cref="PartyGroup.Maximum"/> by up to 9.</summary>
    public int Bonus;
    /// <summary>Byte 3: the member's charge, which a refill raises to its maximum.</summary>
    public int Charge;
    /// <summary>The high nibble of byte 1: for an ARM, its first upgrade level, which raises its power
    /// (<see cref="Wol.Games.Wild2.Battle.BattleArms.Power"/>).</summary>
    public int Power;
    /// <summary>The low nibble of byte 1: for an ARM, the upgrades made, at most nine in all.</summary>
    public int Upgrades;
    /// <summary>The low nibble of byte 2: for an ARM, its second upgrade level, which raises its HIT
    /// (<see cref="Wol.Games.Wild2.Battle.BattleArms.Accuracy"/>).</summary>
    public int Accuracy;

    /// <summary>The upgrade attributes (0x8009A938): 0 the count, 1 ATP (<see cref="Power"/>), 2 HIT
    /// (<see cref="Accuracy"/>), 3 BLT (<see cref="Bonus"/>).</summary>
    public const int Count = 0, Attack = 1, Hit = 2, BulletLevel = 3;

    public int Level(int attribute) => attribute switch
    {
        Count => Upgrades, Attack => Power, Hit => Accuracy, BulletLevel => Bonus,
        _ => throw new ArgumentOutOfRangeException(nameof(attribute)),
    };

    /// <summary>One upgrade of <paramref name="attribute"/> (1–3; 0x8009A9F0): nothing once nine are made, else the
    /// count and the attribute each rise by one.</summary>
    public bool Upgrade(int attribute)
    {
        if (Upgrades >= 9) return false;
        Upgrades++;
        switch (attribute)
        {
            case Attack: Power++; break;
            case Hit: Accuracy++; break;
            case BulletLevel: Bonus++; break;
            default: throw new ArgumentOutOfRangeException(nameof(attribute));
        }
        return true;
    }
}

/// <summary>
/// One of the two rosters of the game-state block (G+0x824 and G+0x844): eight entries of a member and a charge
/// that refills to a maximum: an ARM and its bullets (roster 0 Ashley's ARMs, roster 1 Brad's;
/// <see cref="Wol.Games.Wild2.Battle.BattleArms"/>).
/// </summary>
/// <remarks>
/// Established from the retail store and read of bank 0x22 cells 97..99 and bank 0x28 and the routines they call
/// (the user's allowed last resort): the record of a member is <see cref="RecordBase"/> + member; its maximum is byte
/// 3 of that record in an executable table (0x800246A0, four bytes per record) plus the entry's
/// <see cref="PartyGroupEntry.Bonus"/>, capped at 9. A new game fills <see cref="BaseCharges"/> from that table
/// (<see cref="FieldWorld.BeginNewGame"/>); a saved game keeps them.
/// </remarks>
public sealed class PartyGroup(int recordBase)
{
    public const int Size = 8;

    /// <summary>The record number of member 0: 0 for roster 0, 8 for roster 1.</summary>
    public int RecordBase { get; } = recordBase;

    public readonly PartyGroupEntry[] Entries = [new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>The executable table's base maximum of each member (index = member number).</summary>
    public readonly int[] BaseCharges = new int[Size];

    /// <summary>The maximum charge of an entry: its base plus its bonus capped at 9.</summary>
    public int Maximum(PartyGroupEntry entry)
    {
        if ((uint)entry.Member >= Size) throw new IndexOutOfRangeException($"record {RecordBase + entry.Member} has no base charge.");
        return BaseCharges[entry.Member] + Math.Min(entry.Bonus, 9);
    }

    /// <summary>Cells 97 and 98 of bank 0x22: the sum over the members of their maximum minus their charge.</summary>
    public int Shortfall
    {
        get
        {
            int sum = 0;
            foreach (var entry in Entries)
                if (entry.Member != -1) sum += Maximum(entry) - entry.Charge;
            return sum;
        }
    }

    /// <summary>Each member's charge rises by its maximum, up to the maximum (never below 0): a full refill.</summary>
    public void Refill()
    {
        foreach (var entry in Entries)
        {
            if (entry.Member == -1) continue;
            int maximum = Maximum(entry), raised = entry.Charge + maximum;
            entry.Charge = maximum > 0 ? Math.Min(raised, maximum) : Math.Max(raised, 0);
        }
    }

    /// <summary>True when an entry before the first empty one holds <paramref name="member"/>.</summary>
    public bool Contains(int member)
    {
        foreach (var entry in Entries)
        {
            if (entry.Member == -1) return false;
            if (entry.Member == member) return true;
        }
        return false;
    }

    /// <summary>
    /// <paramref name="member"/> takes the first empty entry, with a full charge (the entry keeps its old bonus).
    /// False when every entry is taken. Like the retail store it does not look for the member first.
    /// </summary>
    public bool Add(int member)
    {
        foreach (var entry in Entries)
        {
            if (entry.Member != -1) continue;
            entry.Member = member;
            entry.Charge = Maximum(entry);
            return true;
        }
        return false;
    }
}
