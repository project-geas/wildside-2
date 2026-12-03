// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Battle;

namespace Wol.Games.Wild2.Field;

/// <summary>One stat of a <see cref="FieldCharacter"/>: 8 bytes at +0x16 + 8k (base, middle, bonus, current).</summary>
/// <remarks>The middle is the base with the equipment (<see cref="FieldCharacter.Derive"/>); the bonus is what battle
/// effects add; the current value, the one the rules read, is middle + bonus kept to 0..999.</remarks>
public struct CharacterStat
{
    public int Base, Middle, Bonus, Current;
}

/// <summary>
/// One character record: the 124-byte record of character n at G + 0x38 + 124·n in the game-state block, the one owner
/// of every byte of it the routines name. A battle gives each enemy a record of the same layout
/// (<see cref="FromUnit"/>), which its rules read and write like a character's. Offsets below are from the record's
/// start.
/// </summary>
/// <remarks>
/// Established from the executable's code (the user's allowed last resort): the rest routine copies
/// <see cref="MaxHp"/> (+0x08) into <see cref="Hp"/> (+0x04), clears <see cref="Status"/> (+0x00) and rolls
/// <see cref="RestLevel"/> (+0x56) again unless <see cref="Keeper"/> (+0x60) holds; character_word reads
/// <see cref="Words"/>, C0341 swaps <see cref="ByteA1"/> and character_mark sets bits of <see cref="Mark"/>. The battle
/// rules (the stat routines 0x80036734, 0x80035434 and 0x800364F0, the level-up 0x80036A38, the new-game routine
/// 0x80055418 and the battle's enemy set-up 0x800AB9A8) read the rest: the nine <see cref="Stats"/>, FP, the level,
/// the equipment and the EXP.
/// </remarks>
public sealed class FieldCharacter
{
    public const int Size = 124, StatCount = 9, EquipmentSlots = 5;
    /// <summary>The stats by index: STR, VIT, SOR and RES, which levels raise; ATP and DFP, which the physical damage
    /// formula reads; MGR; stat 7 (0..99); and the luck (0..4), which a rest and a level roll again. RES is the
    /// initiative a round sorts by.</summary>
    public const int Str = 0, Vit = 1, Sor = 2, Res = 3, Atp = 4, Dfp = 5, Mgr = 6, Stat7 = 7, Luck = 8;
    /// <summary><see cref="Kind"/> of an enemy, whose stats are its own (equipment adds nothing).</summary>
    public const int EnemyKind = 0xFF;
    /// <summary>The most FP a record holds: <see cref="Fp"/> counts tenths, so 100 FP.</summary>
    public const int MaxFp = 1000;

    /// <summary>+0x00: status word; a rest clears it.</summary>
    public int Status;
    /// <summary>+0x04 and +0x08: HP and its maximum.</summary>
    public int Hp;
    public int MaxHp;
    /// <summary>+0x0C: the maximum HP the levels have given (each level adds to it and to <see cref="MaxHp"/>).</summary>
    public int GrownMaxHp;

    /// <summary>
    /// +0x10 (byte): the level less one (a new game's level 1 is 0). The encounter rules read it (the party's mean of
    /// (level + 1) × 10, the executable's formation loader 0x800747B0; see <see cref="EncounterState"/>), and so does
    /// the escape chance.
    /// </summary>
    public int Level;
    /// <summary>+0x11 (byte): <see cref="EnemyKind"/> for an enemy; a character's own byte otherwise.</summary>
    public int Kind;
    /// <summary>+0x12: FP in tenths (the window shows FP / 10), at most <see cref="MaxFp"/>.</summary>
    public int Fp;
    /// <summary>+0x14: the FP each level restores to; a level adds 10.</summary>
    public int FpFloor;

    /// <summary>+0x16 + 8k: the nine stats (see <see cref="Str"/> to <see cref="Luck"/>).</summary>
    public readonly CharacterStat[] Stats = new CharacterStat[StatCount];

    /// <summary>
    /// +0x56: the luck (<see cref="Stats"/>[<see cref="Luck"/>]'s base), 0..4, which a rest rolls again from
    /// <see cref="RestTable"/>.
    /// </summary>
    public int RestLevel { get => Stats[Luck].Base; set => Stats[Luck].Base = value; }

    /// <summary>
    /// The eleven half-words at +0x5E + 2·k (k 0..10) that character_word (C0162) reads: words 0 to 4 are the five
    /// equipment slots (item numbers, -1 for none; word 1 is <see cref="Keeper"/>) and the high byte of word 5 is
    /// <see cref="ByteA1"/>; the others' meanings are not established.
    /// </summary>
    public readonly short[] Words = new short[11];

    /// <summary>Writes every field of the record (a saved game, <c>FieldWorld.WriteSaved</c>).</summary>
    public void Write(System.IO.BinaryWriter writer)
    {
        foreach (int value in (ReadOnlySpan<int>)[Status, Hp, MaxHp, GrownMaxHp, Level, Kind, Fp, FpFloor, SkillPoints, StatScale, Exp]) writer.Write(value);
        writer.Write(Mark); writer.Write(Skills);
        foreach (var stat in Stats) { writer.Write(stat.Base); writer.Write(stat.Middle); writer.Write(stat.Bonus); writer.Write(stat.Current); }
        foreach (short word in Words) writer.Write(word);
    }

    /// <summary>Reads what <see cref="Write"/> wrote.</summary>
    public void Read(System.IO.BinaryReader reader)
    {
        Status = reader.ReadInt32(); Hp = reader.ReadInt32(); MaxHp = reader.ReadInt32(); GrownMaxHp = reader.ReadInt32();
        Level = reader.ReadInt32(); Kind = reader.ReadInt32(); Fp = reader.ReadInt32(); FpFloor = reader.ReadInt32();
        SkillPoints = reader.ReadInt32(); StatScale = reader.ReadInt32(); Exp = reader.ReadInt32();
        Mark = reader.ReadUInt32(); Skills = reader.ReadUInt32();
        for (int i = 0; i < Stats.Length; i++) Stats[i] = new CharacterStat { Base = reader.ReadInt32(), Middle = reader.ReadInt32(), Bonus = reader.ReadInt32(), Current = reader.ReadInt32() };
        for (int i = 0; i < Words.Length; i++) Words[i] = reader.ReadInt16();
    }

    /// <summary>A blank record holds no tools (its three places 0xFF, as a new game leaves a character without any).</summary>
    public FieldCharacter()
    {
        for (int place = 0; place < ToolPlaces; place++) SetTool(place, 0xFF);
    }

    /// <summary>Equipment slot <paramref name="slot"/> (0..4): an item number, -1 for none.</summary>
    /// <summary>Puts <paramref name="item"/> (-1 for none) in equipment slot <paramref name="slot"/> and derives the stats
    /// again (<see cref="Derive"/>); returns the item taken off (-1 for none).</summary>
    public int Equip(int slot, int item, ItemStats items)
    {
        int old = Equipment(slot);
        Words[slot] = (short)item;
        Derive(items);
        return old;
    }

    public int Equipment(int slot) => (uint)slot < EquipmentSlots ? Words[slot] : throw new ArgumentOutOfRangeException(nameof(slot));

    /// <summary>
    /// +0x60 (<see cref="Words"/>[1], the second equipment slot): when it holds item <see cref="RestKeeper"/>, a rest
    /// does not lower <see cref="RestLevel"/>.
    /// </summary>
    public int Keeper { get => Words[1]; set => Words[1] = (short)value; }

    /// <summary>+0x69 (the high byte of <see cref="Words"/>[5]): the byte C0341 swaps. Its meaning is not established.</summary>
    public byte ByteA1
    {
        get => (byte)(Words[5] >> 8);
        set => Words[5] = (short)((Words[5] & 0xFF) | value << 8);
    }

    /// <summary>The character's field tool in place <paramref name="place"/> (0..2): the bytes at +0x6A + place (a new game
    /// gives Lilka tool 6, her wand), 0xFF for none.</summary>
    public int Tool(int place) => (uint)place < ToolPlaces
        ? (byte)(Words[(ToolByte + place) / 2] >> (ToolByte + place) % 2 * 8)
        : throw new ArgumentOutOfRangeException(nameof(place));

    /// <summary>Sets tool place <paramref name="place"/> to <paramref name="tool"/> (0xFF for none).</summary>
    public void SetTool(int place, int tool)
    {
        if ((uint)place >= ToolPlaces) throw new ArgumentOutOfRangeException(nameof(place));
        int word = (ToolByte + place) / 2, shift = (ToolByte + place) % 2 * 8;
        Words[word] = (short)(Words[word] & ~(0xFF << shift) | (tool & 0xFF) << shift);
    }

    /// <summary>+0x68 (byte, the low byte of <see cref="Words"/>[5]): how Auto Battle plays the character
    /// (0x800A17F8): 0 not at all (the player chooses), 1 attacks (0x800D0F58), 2 its original powers first (0x800D1744).
    /// The field menu's Auto sets it.</summary>
    public int AutoStyle { get => Words[5] & 0xFF; set => Words[5] = (short)((Words[5] & 0xFF00) | (value & 0xFF)); }
    /// <summary>The auto battle styles (the executable's own names at 0x80024494 and their descriptions at
    /// 0x80024518): 0 Manual, the character acts as directed by the player, 1 Normal, he does only normal attacks,
    /// and 2 his own, he acts like himself.</summary>
    public const int AutoManual = 0, AutoAttack = 1, AutoPowers = 2;

    /// <summary>The three tool places start at <see cref="Words"/> byte 12 (record +0x6A).</summary>
    public const int ToolPlaces = 3, ToolByte = 12;

    /// <summary>The tool the character uses: <see cref="Tool"/> at <see cref="ByteA1"/> (the field code reads
    /// <c>record[+0x6A + ByteA1]</c> when the tool button is pressed).</summary>
    public int CurrentTool => Tool(Math.Clamp((int)ByteA1, 0, 2));

    /// <summary>+0x6D (byte): the PS points: one comes with each level gained (0x80036A38) and the Personal Skill
    /// Shop spends them (<see cref="PersonalSkills"/>).</summary>
    public int SkillPoints;
    /// <summary>+0x70 (32 bits): the levels of personal skills 0–15, two bits each (skill s at bit 2s); skills
    /// 16–31's are <see cref="Mark"/>'s (0x80073DC4).</summary>
    public uint Skills;
    /// <summary>+0x6E (byte): the tenths the equipped stats are taken at (10, all of them, on a new game; 0 reads as 10).</summary>
    public int StatScale = 10;
    /// <summary>+0x74 (32 bits): the levels of personal skills 16–27, two bits each (see <see cref="Skills"/>), and in
    /// bits 28–31 the force abilities learned: force ability k is offered when bit 28 + k is set (0x8003522C);
    /// character_mark (C0116) teaches abilities 1–3 (the first is the character's from the start).</summary>
    public uint Mark;
    /// <summary>+0x78: the EXP gained in all.</summary>
    public int Exp;

    /// <summary>Personal skill <paramref name="skill"/>'s level, 0–3 (0x80073DC4).</summary>
    public int SkillLevel(int skill) =>
        (uint)skill < 32 ? (int)((skill < 16 ? Skills : Mark) >> (2 * (skill % 16)) & 3) : throw new ArgumentOutOfRangeException(nameof(skill));

    /// <summary>Personal skill <paramref name="skill"/> rises one level, to at most <paramref name="maximum"/> (0x80073DEC).</summary>
    public void RaiseSkill(int skill, int maximum)
    {
        int level = Math.Min(SkillLevel(skill) + 1, maximum), shift = 2 * (skill % 16);
        if (skill < 16) Skills = Skills & ~(3u << shift) | (uint)level << shift;
        else Mark = Mark & ~(3u << shift) | (uint)level << shift;
    }

    /// <summary>The <see cref="Keeper"/> value that keeps <see cref="RestLevel"/> from falling.</summary>
    public const int RestKeeper = 98;

    /// <summary>The rest table has a row of <see cref="RestColumns"/> outcomes for each <see cref="RestLevel"/> 0..4.</summary>
    public const int RestRows = 5, RestColumns = 20;

    /// <summary>
    /// A gem's heal (the executable's 0x80065CBC, <see cref="FieldGem"/>): unless status bit 8 is set, <see cref="Hp"/>
    /// gains <paramref name="percent"/> percent of <see cref="MaxHp"/> (at least one point), up to <see cref="MaxHp"/>.
    /// </summary>
    public void HealPercent(int percent)
    {
        if ((Status & 8) != 0) return;
        Hp = Math.Min(MaxHp, Hp + Math.Max(1, MaxHp * percent / 100));
    }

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

    /// <summary>
    /// A new game's record of character <paramref name="character"/> (0x80055418): everything cleared, the luck 2 and
    /// the stat scale 10, then <paramref name="levels"/> levels gained in turn from level 0 (<see cref="LevelUp"/>),
    /// the level set to <paramref name="levels"/> − 1, the EXP to that level's, full HP, its tools, and the equipment put on
    /// (<see cref="Derive"/>). <paramref name="random"/> draws the game's generator for the levels after the first.
    /// </summary>
    public static FieldCharacter Begin(int character, int levels, ReadOnlySpan<short> equipment, ReadOnlySpan<byte> tools, CharacterGrowth growth, ItemStats items, Func<int> random)
    {
        var record = new FieldCharacter();
        record.RestLevel = 2;
        record.Level = levels - 1;
        for (int step = 0; step < levels; step++) record.LevelUp(growth, character, step, random);
        record.Exp = growth.Step(character, record.Level).Exp;
        record.Hp = record.MaxHp;
        for (int slot = 0; slot < EquipmentSlots; slot++) record.Words[slot] = slot < equipment.Length ? equipment[slot] : (short)-1;
        for (int place = 0; place < ToolPlaces; place++) record.SetTool(place, place < tools.Length ? tools[place] : 0xFF);
        record.Derive(items);
        return record;
    }

    /// <summary>
    /// An enemy's record for a battle (0x800AB9A8): the unit record's status, HP and level, FP 990 (99), and its nine
    /// stats as base, middle and current, with no bonus.
    /// </summary>
    public static FieldCharacter FromUnit(BattleUnit unit)
    {
        var record = new FieldCharacter { Status = unit.Status, Hp = unit.Hp, MaxHp = unit.MaxHp, Level = unit.Level, Kind = EnemyKind, Fp = 990 };
        Array.Fill(record.Words, (short)-1);
        for (int k = 0; k < StatCount; k++) record.Stats[k] = new CharacterStat { Base = unit.Stats[k], Middle = unit.Stats[k], Current = unit.Stats[k] };
        record.Refresh();
        return record;
    }

    /// <summary>
    /// Gains level <paramref name="step"/> (0x80036A38, without the abilities' bonuses): the HP its entry gives is added
    /// to <see cref="MaxHp"/> and <see cref="GrownMaxHp"/>; <see cref="FpFloor"/> rises by 10 and FP returns to it;
    /// STR, VIT, SOR and RES take the start stats (level 0) or the entry's (kept to 999); ATP's base becomes STR, DFP's
    /// VIT / 2, MGR's SOR / 2 and stat 7's RES / 10; after level 0 the luck changes by a draw of the game's generator
    /// (<see cref="CharacterGrowth.LuckChange"/>, kept to 0..4); then every middle is its base and the current values
    /// follow (<see cref="Refresh"/>).
    /// </summary>
    /// <remarks>Up HP (personal skill 1, 0x80074274): the entry's HP is raised by its level × <paramref name="upHpValue"/>
    /// percent.</remarks>
    public void LevelUp(CharacterGrowth growth, int character, int step, Func<int> random, int upHpValue = 0)
    {
        SkillPoints++;
        var entry = growth.Step(character, step);
        int hp = entry.Hp + entry.Hp * (SkillLevel(1) * upHpValue) / 100;
        MaxHp += hp;
        GrownMaxHp += hp;
        FpFloor += 10;
        Fp = FpFloor;
        var (str, vit, sor, res) = step == 0 ? growth.Start(character) : (entry.Str, entry.Vit, entry.Sor, entry.Res);
        Stats[Str].Base = Math.Min(Stats[Str].Base + str, 999);
        Stats[Vit].Base = Math.Min(Stats[Vit].Base + vit, 999);
        Stats[Sor].Base = Math.Min(Stats[Sor].Base + sor, 999);
        Stats[Res].Base = Math.Min(Stats[Res].Base + res, 999);
        Stats[Atp].Base = Stats[Str].Base;
        Stats[Dfp].Base = Stats[Vit].Base / 2;
        Stats[Mgr].Base = Stats[Sor].Base / 2;
        Stats[Stat7].Base = Stats[Res].Base / 10;
        if (step != 0) RestLevel = Math.Clamp(RestLevel + growth.LuckChange(RestLevel, random()), 0, 4);
        for (int k = 0; k < StatCount; k++) Stats[k].Middle = Stats[k].Base;
        Refresh();
    }

    /// <summary>
    /// Puts the equipment on (0x80036734 with 0x80035434): an enemy's middles are its bases; a character's are, for
    /// each stat, the equipped items' bonuses (<see cref="ItemStats.Bonus"/> of the stat's base) plus ATP: STR's base,
    /// DFP: VIT's base / 2, MGR: SOR's base / 2, stat 7: RES's base / 10, any other its own base; kept to 0..99 for
    /// stat 7, 0..4 for the luck and 0..999 for the rest, and taken at <see cref="StatScale"/> tenths. Then the current
    /// values follow (<see cref="Refresh"/>).
    /// </summary>
    /// <summary>
    /// One derived stat (0x80035434): the five equipped items' bonuses (optionally replacing <paramref name="replaceSlot"/>
    /// with <paramref name="withItem"/>) plus the stat's base (STR for ATP, VIT/2 for DFP, SOR/2 for MGR, RES/10 for
    /// PRY, or the stat's own base), clamped and scaled by <see cref="StatScale"/> tenths.
    /// </summary>
    public int DerivedStat(int stat, ItemStats items, int replaceSlot = -1, int withItem = -1)
    {
        if (Kind == EnemyKind) return Stats[stat].Base;
        int scale = StatScale == 0 ? 10 : StatScale;
        int total = 0;
        for (int slot = 0; slot < EquipmentSlots; slot++)
        {
            int item = slot == replaceSlot ? withItem : Words[slot];
            total += items.Bonus(item, stat, Stats[stat].Base);
        }
        total += stat switch
        {
            Atp => Stats[Str].Base,
            Dfp => Stats[Vit].Base / 2,
            Mgr => Stats[Sor].Base / 2,
            Stat7 => Stats[Res].Base / 10,
            _ => Stats[stat].Base,
        };
        total = stat switch { Stat7 => Math.Clamp(total, 0, 99), Luck => Math.Clamp(total, 0, 4), _ => Math.Clamp(total, 0, 999) };
        return total * scale / 10;
    }

    public void Derive(ItemStats items)
    {
        for (int k = 0; k < StatCount; k++) Stats[k].Middle = DerivedStat(k, items);
        Refresh();
    }

    /// <summary>
    /// Uses item <paramref name="item"/> on this record (0x80037470, without its status cures and item 4's special
    /// heal): unless status bits 0x809 are set, HP rises by the item's HP effect (or that percent of the maximum for
    /// -1..-100), kept to the maximum; unless bits 0x801 are set, FP rises by its FP effect (whole FP for -1..-100; 10
    /// tenths instead under status bit 0x40), kept to 100 FP; the bases of stats 0..7 change by the item's stat effects
    /// (≥ 0 adds, -1..-200 takes that percent, below adds value + 400) and the luck by stat 8's, kept to 0..4; then the
    /// equipment is put on again (<see cref="Derive"/>). Returns the HP restored.
    /// </summary>
    public int UseItem(ItemStats items, int item)
    {
        int before = Hp;
        // The statuses the item cures go first (a cure item heals nothing else).
        Status &= ~items.Cures(item);
        int heal = items.HpEffect(item);
        if (heal != 0 && (Status & 0x809) == 0)
        {
            if (heal > 0) Hp += heal;
            else if (heal >= -100) Hp += MaxHp * -heal / 100;
            Hp = Math.Min(Hp, MaxHp);
        }
        int fp = items.FpEffect(item);
        if (fp != 0 && (Status & 0x801) == 0)
        {
            if ((Status & 0x40) != 0) Fp += 10;
            else if (fp > 0) Fp += fp;
            else if (fp >= -100) Fp += -fp * 10;
            Fp = Math.Min(Fp, MaxFp);
        }
        for (int k = 0; k < Luck; k++)
        {
            int effect = items.Effect(item, k);
            Stats[k].Base = effect >= 0 ? Stats[k].Base + effect : effect >= -200 ? Stats[k].Base * -effect / 100 : Stats[k].Base + effect + 400;
        }
        RestLevel = Math.Clamp(RestLevel + items.Effect(item, Luck), 0, 4);
        Derive(items);
        return Hp - before;
    }

    /// <summary>Every stat's current value from its middle and bonus, kept to 0..999 (0x800364F0).</summary>
    public void Refresh()
    {
        for (int k = 0; k < StatCount; k++) Stats[k].Current = Math.Clamp(Stats[k].Middle + Stats[k].Bonus, 0, 999);
    }
}
