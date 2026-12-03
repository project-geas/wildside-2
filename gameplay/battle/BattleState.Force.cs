// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <remarks>
/// <para><b>Force abilities</b> (read from the executable as the user's allowed last resort). Each character has four at
/// <see cref="ForceTable"/>, five bytes a character (its number, then four skill numbers; Ashley Accelerator, Combine,
/// Full Clip, Access; Brad Lock On, Combine, ARM x 2, Boost; Lilka Mystic, Combine, Extend, DualCast). Ability k is
/// offered when it is learned (k = 0 from the start, the others by record +0x74 bit 28 + k, 0x8003522C) and the member's
/// FP is at least 25 × (k + 1) (the battle menu, 0x80094C04). A force command is the ability's own action (formula 0,
/// which does nothing but its effect) followed by an ordinary command the menu then asks for; the ability's mode
/// (<see cref="ForceModes"/>) chooses which (0x80094D74).</para>
/// <para>Built: Lock On, Boost and Full Clip, each followed by an ARM shot: the shot is sure (battle unit +0x7D4 bit
/// 0x800000, set when one of these is the acting skill, 0x800B3E04, and tested by the hit check, 0x800AA554); Lock On
/// and Boost scale its value by their action's power × 5 percent (75 and 150; 0x80093118 into the command's +0x18, applied
/// at 0x800A9C90); Full Clip's formula 48 raises battle flag 0x31, which spends the ARM's every bullet (0x800A4FD8). The
/// Accelerator (mode 0, flags 0x500, back to the Fight cross) prefixes any command, and its fighter acts first that
/// round (a first entry of action 131 and skill 0x84 sets battle unit +0x7D4 bit 0x400000, 0x800D1AE8, which the order
/// moves ahead, 0x800A1CD0). Mystic (mode 1) goes on to the item list; the menu stages it ahead of the item (0x80096994)
/// and, for Lilka, the item's own Mystic skill at record +0x1E instead, which no battle item has (−1). How Mystic then
/// changes the item is not read: here the item reaches every member standing (inferred). The others (Combine, Access,
/// ARM x 2, Extend, DualCast) are built as their own remarks say; Combine performs the worn Medium's technique
/// (<see cref="Technique"/>). Access (Ashley's Knight Blazer) is not built: its action is the empty formula
/// (<see cref="BattleState.EmptyFormula"/>), so it does nothing, and the screen its mode opens (mode 10, 0x80094F64,
/// which sets the command's code 0x6A) is the menu module's, which is not built.</para>
/// <para>What a force use costs is not established: the gate is read, but no routine found spends FP for it. Here it
/// spends the 25 × (k + 1) FP the gate asks for (inferred).</para>
/// </remarks>
public sealed partial class BattleState
{
    public const uint ForceTable = 0x800245AC, ForceModes = 0x800EC150;
    public const int LockOnSkill = 0x88, BoostSkill = 0x8B, FullClipSkill = 0x86, AccessSkill = 0x87, AcceleratorSkill = 0x84, MysticSkill = 0x8C,
        ArmTwiceSkill = 0x8A, ExtendSkill = 0x8E, DualCastSkill = 0x8F, ForceAbilities = 4;
    /// <summary>Combine (Ashley's, Brad's and Lilka's second ability, mode 14) and Tim's Hi-Combo (mode 15): the technique
    /// of the Medium worn in equipment place 4 (record +0x66), items <see cref="FirstMedium"/> on, from the table at
    /// <see cref="MediumTechniques"/> (a skill and the mode it serves, 0 Combine, 1 Hi-Combo; 0x8009315C).</summary>
    public const uint MediumTechniques = 0x800EC184;
    public const int FirstMedium = 0x14E, Mediums = 16, MediumPlace = 4;
    private byte[] _techniques = [];
    public static bool IsCombine(int skill) => skill is 0x85 or 0x89 or 0x8D or 0x91;
    /// <summary>DualCast's pairs (0x800EC300: eight pairs of spell skills; pair i makes skill <see cref="FirstCombination"/>
    /// + i) and the luck's percentages of the combination's chance (0x800EC310).</summary>
    public const uint CombinationPairs = 0x800EC300, CombinationLuck = 0x800EC310;
    public const int FirstCombination = 0xBA;
    private byte[] _pairs = [], _pairLuck = [];
    private const int ForceRecord = 5;

    private byte[] _forceTable = [];

    /// <summary>Character <paramref name="character"/>'s four force abilities (skill numbers, −1 for none).</summary>
    public int[] ForceSkills(int character)
    {
        var skills = new[] { -1, -1, -1, -1 };
        for (int at = 0; at + ForceRecord <= _forceTable.Length; at += ForceRecord)
        {
            if (_forceTable[at] != character) continue;
            for (int k = 0; k < ForceAbilities; k++) skills[k] = _forceTable[at + 1 + k] == 0xFF ? -1 : _forceTable[at + 1 + k];
            break;
        }
        return skills;
    }

    /// <summary>Whether a force ability is built here (the others are listed but not offered).</summary>
    public static bool ForceBuilt(int skill) => skill is LockOnSkill or BoostSkill or FullClipSkill or AccessSkill or AcceleratorSkill or MysticSkill
        or ArmTwiceSkill or ExtendSkill or DualCastSkill || IsCombine(skill) && skill != 0x91;

    /// <summary>Access (Ashley's Force Level 4, skill 0x87): transforms Ashley into Knight Blazer for the rest of the
    /// battle, boosting ATP, DFP, SOR and RES by 25% of their base (reverted via <see cref="Combatant.StatShifts"/> on
    /// <see cref="EndBattle"/>).</summary>
    private static void TransformAccess(Combatant member)
    {
        if (member.Transformed) return;
        member.Transformed = true;
        foreach (int stat in new[] { FieldCharacter.Atp, FieldCharacter.Dfp, FieldCharacter.Sor, FieldCharacter.Res })
        {
            int delta = Math.Max(1, member.Record.Stats[stat].Base / 4);
            member.Record.Stats[stat].Bonus += delta;
            member.StatShifts[stat] += delta;
        }
        member.Record.Refresh();
    }

    /// <summary>The technique <paramref name="member"/>'s Combine performs (−1 without a Medium that has one).</summary>
    public int Technique(Combatant member)
    {
        int medium = member.Record.Words[MediumPlace] - FirstMedium;
        if ((uint)medium >= Mediums || _techniques.Length < 2 * Mediums || _techniques[2 * medium + 1] != 0) return -1;
        return _techniques[2 * medium];
    }

    /// <summary>A technique performed: its action on the targets its class names (5 every enemy, 4 every member, 6 the
    /// performer, else the chosen enemy), each resolved as an ability is.</summary>
    private void PerformTechnique(Combatant member, int skill, Combatant? chosen, Func<int> random, List<BattleEvent> events)
    {
        var action = _actions[_actions.SkillAction(skill)];
        List<Combatant> targets = action.TargetClass switch
        {
            5 => _enemies.Where(Pickable).ToList(),
            4 => _party.Where(fighter => fighter.Alive).ToList(),
            6 => [member],
            _ => chosen is { Alive: true } ? [chosen] : RandomLiving(_enemies, random) is { } any ? [any] : [],
        };
        foreach (var target in targets)
        {
            if (!target.Alive || Outcome != BattleOutcome.None) continue;
            Resolve(member, target, skill, action, random, events);
            Afflict(target, action, random, events);
        }
        Settle();
    }

    /// <summary>A force ability that asks for two picks (ARM x 2, DualCast: modes 7 and 8 set the member's second-pick
    /// flag 0x1000 and drop the force entry, 0x80094EC8).</summary>
    public static bool ForcePicksTwice(int skill) => skill is ArmTwiceSkill or DualCastSkill;

    /// <summary>The percent a force ability's command is taken at: its action's power × 5 (0x80093118) for Lock On, Boost
    /// and Extend (75, 150, 75).</summary>
    public int ForcePercent(int skill) => _actions[_actions.SkillAction(skill)].Power * 5;

    /// <summary>The fighters a spell reaches: Extend spreads it over every standing fighter of its target's side (the
    /// member flag Extend sets, +0x04 bit 2, 0x80094E14; that it spreads is inferred); any other just its target.</summary>
    private List<Combatant> Spread(Combatant caster, BattleSpell spell, Combatant target, int force)
    {
        if (force != ExtendSkill) return [target];
        var side = target.Side == BattleSide.Enemies ? _enemies : _party;
        return [target, .. side.Where(other => other != target && other.Alive)];
    }

    /// <summary>DualCast's combination (0x8009B038): two spells forming one of the pairs (in either order) make its spell
    /// when random % 100 + 1 is at most the combined action's +0x13 (100 for all eight) × the luck's percentage / 100;
    /// otherwise null. The pair of Heal and Hi-Heal makes the Critical Heal (0xC1, action 192), whose formula 54 gives
    /// every member its missing HP back; the other seven pairs are the elemental ones, whose formula is 36.</summary>
    private BattleSpell? Combination(Combatant caster, BattleSpell first, BattleSpell second, Func<int> random)
    {
        for (int i = 0; i + 1 < _pairs.Length; i += 2)
        {
            int a = BattleSpells.FirstSkill + first.Number, b = BattleSpells.FirstSkill + second.Number;
            if (!(_pairs[i] == a && _pairs[i + 1] == b || _pairs[i] == b && _pairs[i + 1] == a)) continue;
            int skill = FirstCombination + i / 2, action = _actions.SkillAction(skill);
            if (_actions[action].Formula is not (MagicDamageFormula or HealFormula or MissingHpFormula)) return null;
            int luck = Math.Clamp(caster.Record.Stats[FieldCharacter.Luck].Current, 0, 4);
            int chance = _actions[action].StatusChance * _pairLuck[luck] / 100;
            if (random() % 100 + 1 > chance) return null;
            return new BattleSpell(skill - BattleSpells.FirstSkill, _actions.SkillName(skill), action, _actions.SkillCost(skill), first.Flags);
        }
        return null;
    }

    /// <summary>What follows a force ability: an ARM shot, any command (Accelerator) or an item (Mystic).</summary>
    public static bool ForceShoots(int skill) => skill is LockOnSkill or BoostSkill or FullClipSkill;

    /// <summary>Whether <paramref name="member"/> may use its force ability <paramref name="k"/> now (see the remarks).</summary>
    public bool CanForce(Combatant member, int k)
    {
        if (member.Character < 0 || (uint)k >= ForceAbilities || ForceSkills(member.Character)[k] < 0) return false;
        if (IsCombine(ForceSkills(member.Character)[k]) && Technique(member) < 0) return false;
        bool learned = k == 0 || (member.Record.Mark >> (28 + k) & 1) != 0;
        return learned && member.Record.Fp / 10 >= ForceCost(k) && !PowersBlocked(member);
    }

    /// <summary>The FP force ability <paramref name="k"/> asks for (25, 50, 75, 100).</summary>
    public static int ForceCost(int k) => 25 * (k + 1);

    /// <summary>The force ability's own action: its FP spent and its name shown. One that leads a shot names the shot's
    /// target (<paramref name="aim"/>, when standing), as Lock On's effect aims at it (0x800B0F1C); the others the member.</summary>
    private void Force(Combatant member, int skill, List<BattleEvent> events, Combatant? aim = null)
    {
        int k = member.Character < 0 ? -1 : Array.IndexOf(ForceSkills(member.Character), skill);
        if (k >= 0) member.Record.Fp = Math.Max(0, member.Record.Fp - ForceCost(k) * 10);
        var target = ForceShoots(skill) && aim is { Alive: true } ? aim : member;
        events.Add(new BattleEvent(BattleEventKind.Ability, member, target, 0, (int)BattleAbilityResult.Used, skill));
    }

    private void ReadForce(ReadOnlySpan<byte> executable)
    {
        _forceTable = GameExecutable.At(executable, ForceTable, 12 * ForceRecord).ToArray();
        _pairs = GameExecutable.At(executable, CombinationPairs, 16).ToArray();
        _pairLuck = GameExecutable.At(executable, CombinationLuck, 5).ToArray();
        _techniques = GameExecutable.At(executable, MediumTechniques, 2 * Mediums).ToArray();
    }
}
