// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Battle;

/// <summary>What an enemy's ability did that is not a strike: its name over a fighter, a stat change, a flight, a
/// fighter joining.</summary>
public enum BattleAbilityResult { Used, Raised, Lowered, Fled, Joined, Drained }

/// <summary>
/// The enemies' turns (0x800D09B4 and its routines, read from the executable as the user's allowed last resort and
/// written here independently).
/// </summary>
/// <remarks>
/// <para><b>The choice.</b> An enemy with a charge attacks (ability 0xD4, the plain attack at power 2, through formula 30's
/// charge). Otherwise its rules (<see cref="BattleUnit.Rules"/>) are tried in order: the first whose condition holds has
/// its eight ability slots drawn in turn (random % 100 under the slot's chance, one draw a slot, an empty ability
/// skipped); the first slot drawn performs its ability with the slot's target mode. When no rule performs anything the
/// first ability is used with mode 0.</para>
/// <para><b>Conditions</b> (0x800ED410): 0 and 6 never, 1 hurt, 2 under half HP, 3 under a quarter, 4 an ally under
/// half, 5 no fighter has acted before it this battle, 7 the fighter that acted just before is an ally, 8 it is the last
/// of its side standing, 9 it is not, 10 / 11 / 12 its first / second / both linked parts are down (the game counts a
/// missing part as down), 13 always, 14 Hunting Time's mark, 15 battle flag 0x20 (not modelled: false). Others are not established
/// and count as false.</para>
/// <para><b>Targets.</b> The ability's action (its record +0x12, low nibble) chooses the side: 1 one fighter of the
/// other side by the slot's mode (0x800ED498: 0 a random living one, 1 the living one with the fewest HP; others as 0),
/// 6 the user itself. Living: HP left and neither status 0x800 nor 0x800000.</para>
/// <para><b>Formulas</b> built here: 30 (physical, <see cref="Attack"/>), 36 (magic: MGR less SOR × power / 10), 5 and
/// 8 (the target's DFP bonus up or down by (DFP base × 25 / 10 + 9) / 10), 28 (ATP × power / 10 to the target and to
/// the user), 54 (the target's missing HP, so the target is made whole), 71 (formula 30, then every enemy takes Hunting
/// Time's mark), 78 (a drain: SOR × power / 10 less the target's MGR, at most its HP and the user's missing HP; reversed
/// on the undead), 92 (the user flees), 94 (another of the user's kind joins), 95 (nothing), 96 (the user's charge +20,
/// and an enemy's next value doubled). An ability with another formula is played as a plain attack and reported
/// (<see cref="UnbuiltFormulas"/>).</para>
/// </remarks>
public sealed partial class BattleState
{
    private Combatant? _previousActor, _currentActor;

    /// <summary>The chance of each slot class, in percent (0x800ED4B0).</summary>
    private static readonly int[] SlotChances = [0, 5, 10, 25, 50, 70, 90, 100];

    /// <summary>The ability a charged enemy performs (0x800D0AC8).</summary>
    public const int ChargedAbility = 0xD4;

    /// <summary>Formulas met in enemies' abilities that are not built yet (played as a plain attack).</summary>
    public readonly SortedSet<int> UnbuiltFormulas = new();

    private void EnemyTurn(Combatant enemy, Func<int> random, List<BattleEvent> events)
    {
        if (enemy.Source is not { } unit || unit.Abilities.Count == 0)
        {
            if (RandomLiving(_party, random) is { } target) Attack(enemy, target, random, events);
            return;
        }
        if (enemy.Charge != 0) { Perform(enemy, ChargedAbility, 0, random, events); return; }
        for (int rule = 0; rule < BattleUnit.AbilitySlots; rule++)
        {
            if (!Condition(enemy, unit.Rules[rule * BattleUnit.RuleSize])) continue;
            for (int slot = 0; slot < BattleUnit.AbilitySlots; slot++)
            {
                byte entry = unit.Rules[rule * BattleUnit.RuleSize + 1 + slot];
                int chance = SlotChances[entry >> 5];
                if (random() % 100 >= chance || unit.Abilities[slot] < 0) continue;
                Perform(enemy, unit.Abilities[slot], entry & 0x1F, random, events);
                return;
            }
        }
        if (unit.Abilities[0] >= 0) Perform(enemy, unit.Abilities[0], 0, random, events);
    }

    private bool Condition(Combatant enemy, int condition)
    {
        var record = enemy.Record;
        var side = enemy.Side == BattleSide.Enemies ? _enemies : _party;
        return condition switch
        {
            1 => record.Hp != record.MaxHp,
            2 => record.Hp < record.MaxHp / 2,
            3 => record.Hp < record.MaxHp / 4,
            4 => side.Any(ally => ally.Alive && ally.Record.Hp < ally.Record.MaxHp / 2),
            5 => _previousActor == null,
            7 => _previousActor is { } before && before.Side == enemy.Side,
            8 => side.Count(ally => ally.Alive) == 1,
            9 => side.Count(ally => ally.Alive) != 1,
            10 => PartDown(enemy, 0),
            11 => PartDown(enemy, 1),
            12 => PartDown(enemy, 0) && PartDown(enemy, 1),
            13 => true,
            14 => enemy.Hunting,
            _ => false,
        };
    }

    /// <summary>A linked part gone or without HP (0x800CFA5C; a unit without the part counts it as down).</summary>
    private static bool PartDown(Combatant body, int part) => body.Parts[part] is not { } linked || linked.Record.Hp < 1;

    /// <summary>An enemy and its linked parts (<see cref="BattleUnit.Parts"/>) brought into the battle (0x800AB9B0).</summary>
    private Combatant AddEnemy(BattleUnit unit)
    {
        Combatant Make(BattleUnit record, Combatant? body) => new()
        {
            Side = BattleSide.Enemies, Record = FieldCharacter.FromUnit(record), Name = record.Name, Unit = unit.Index,
            Exp = record.Exp, Gella = record.Gella, Letter = (char)('A' + _enemies.Count), Elements = record.Elements,
            CounterRate = record.CounterRate, Source = record, Body = body,
        };
        var enemy = Make(unit, null);
        _enemies.Add(enemy);
        for (int k = 0; k < unit.Parts.Count; k++)
        {
            var part = Make(unit.Parts[k], enemy);
            enemy.Parts[k] = part;
            _enemies.Add(part);
        }
        return enemy;
    }

    /// <summary>Living for the picks: HP left and neither status 0x800 nor 0x800000 (0x800CFDB4).</summary>
    private static bool Pickable(Combatant fighter) => fighter.Alive && (fighter.Record.Status & 0x800800) == 0;

    private Combatant? Pick(Combatant user, int mode, Func<int> random)
    {
        var other = user.Side == BattleSide.Enemies ? _party : _enemies;
        var living = other.Where(Pickable).ToList();
        if (living.Count == 0) return null;
        if (mode == 1)
        {
            Combatant? weakest = null;
            foreach (var fighter in living) if (weakest == null || fighter.Record.Hp <= weakest.Record.Hp) weakest = fighter;
            return weakest;
        }
        return living[random() % living.Count];
    }

    /// <summary>0x800D0634: an ability's action (and its second, if any), each on the target its class and the mode give.</summary>
    private void Perform(Combatant user, int ability, int mode, Func<int> random, List<BattleEvent> events)
    {
        foreach (int actionId in new[] { _actions.SkillAction(ability), _actions.SkillSecondAction(ability) })
        {
            if (actionId < 0 || !user.Alive || Outcome != BattleOutcome.None) continue;
            var action = _actions[actionId];
            var target = action.TargetClass == 6 ? user : Pick(user, mode, random);
            if (target == null) continue;
            Resolve(user, target, ability, action, random, events);
            if (action.Formula is not (PhysicalFormulaNumber or 71)) Afflict(target, action, random, events);
            Settle();
        }
    }

    private void Resolve(Combatant user, Combatant target, int ability, BattleAction action, Func<int> random, List<BattleEvent> events)
    {
        var u = user.Record; var t = target.Record;
        // An instant death (hit class 0x40) on a party member misses as often as Down Guard (personal skill 12) takes off
        // its chance: a quarter a level (0x800AA7B8).
        if ((action.HitClass & InstantDeathClass) != 0 && target.Side == BattleSide.Party
            && random() % 100 >= 100 - 100 * target.Record.SkillLevel(DownGuardSkill) / 4)
        {
            events.Add(new BattleEvent(BattleEventKind.Missed, user, target));
            return;
        }
        switch (action.Formula)
        {
            case PhysicalFormulaNumber:
                Attack(user, target, random, events, performed: action, ability: ability);
                return;
            case 71:
                Attack(user, target, random, events, performed: action, ability: ability);
                foreach (var enemy in _enemies) enemy.Hunting = true;
                return;
            case MagicDamageFormula:
            {
                int power = SkilledPower(action.Power * 10, user, target, magic: true);
                int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * power / 10;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case HealFormula:
            {
                // As a spell's heal (Cast): SOR × power / 10, varied, up to the max HP.
                int power = SkilledPower(action.Power * 10, user, target, magic: true, damaging: false);
                int restored = Math.Clamp(Vary(u.Stats[FieldCharacter.Sor].Current * power / 10, random, target, action), 0, t.MaxHp - t.Hp);
                t.Hp += restored;
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, restored, (int)BattleAbilityResult.Raised, ability));
                return;
            }
            case MissingHpFormula:
            {
                // 0x800A541C: the target's missing HP, varied and kept to it.
                int restored = Math.Clamp(Vary(t.MaxHp - t.Hp, random, target, action), 0, t.MaxHp - t.Hp);
                t.Hp += restored;
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, restored, (int)BattleAbilityResult.Raised, ability));
                return;
            }
            case 28:
            {
                int damage = Math.Max(0, u.Stats[FieldCharacter.Atp].Current * action.Power * 10 / 10);
                Strike(user, target, ability, -damage, events);
                if (user.Alive) Strike(user, user, -1, -damage, events);
                return;
            }
            case 5 or 8:
            {
                var dfp = t.Stats[FieldCharacter.Dfp];
                int step = (dfp.Base * 25 / 10 + 9) / 10 * (action.Formula == 5 ? 1 : -1);
                Shift(target, FieldCharacter.Dfp, step);
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, Math.Abs(step), (int)(step > 0 ? BattleAbilityResult.Raised : BattleAbilityResult.Lowered), ability));
                return;
            }
            case 78:
            {
                // 0x800A6380: on an undead target (unit kind bit 4) the drain runs the other way.
                var (from, to) = ((target.Source?.Kind ?? 0) & 4) != 0 ? (user, target) : (target, user);
                int amount = Math.Max(0, u.Stats[FieldCharacter.Sor].Current * action.Power * 10 / 10 - t.Stats[FieldCharacter.Mgr].Current);
                amount = Math.Min(amount, from.Record.Hp);
                amount = Math.Min(amount, to.Record.MaxHp - to.Record.Hp);
                from.Record.Hp -= amount; to.Record.Hp += amount;
                StruckFp(from, amount);
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, amount, (int)BattleAbilityResult.Drained, ability));
                if (!from.Alive) Fall(from, events);
                return;
            }
            case 92:
                user.Fled = true;
                events.Add(new BattleEvent(BattleEventKind.Ability, user, user, 0, (int)BattleAbilityResult.Fled, ability));
                return;
            case 94:
            {
                if (user.Source is not { } unit || _enemies.Count >= MaximumEnemies) { events.Add(new BattleEvent(BattleEventKind.Ability, user, user, 0, (int)BattleAbilityResult.Used, ability)); return; }
                var joined = AddEnemy(unit);
                events.Add(new BattleEvent(BattleEventKind.Ability, user, joined, 0, (int)BattleAbilityResult.Joined, ability));
                return;
            }
            case 96:
                target.Charge = Math.Min(255, target.Charge + 20);
                if (target.Side == BattleSide.Enemies) target.Doubled = true;
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, 0, (int)BattleAbilityResult.Used, ability));
                return;
            case 57:
                // The target's remaining HP (0x800A5668).
                Strike(user, target, ability, -t.Hp, events);
                return;
            case 95 or 0 or EmptyFormula:
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, 0, (int)BattleAbilityResult.Used, ability));
                return;
            default:
                UnbuiltFormulas.Add(action.Formula);
                Attack(user, target, random, events, ability: ability);
                return;
        }
    }

    /// <summary>The most enemies a battle holds (the battle's sixteen unit slots less the party's; 0x800A0610).</summary>
    public const int MaximumEnemies = 13;
    public const int InstantDeathClass = 0x40, DownGuardSkill = 12;
    private const int PhysicalFormulaNumber = 30;

    private static int Vary(int value, Func<int> random, Combatant target, BattleAction action)
    {
        value = value * (100 + (random() >> 4) % 11) / 100;
        value -= (random() >> 4) % 2;
        return target.Elements.Apply(value, action.Elements);
    }

    /// <summary>A value applied to a fighter: negative takes HP (with the struck fighter's FP), positive restores it.</summary>
    private void Strike(Combatant user, Combatant target, int ability, int value, List<BattleEvent> events)
    {
        var t = target.Record;
        if (value >= 0) { t.Hp = Math.Min(t.MaxHp, t.Hp + value); events.Add(new BattleEvent(BattleEventKind.Ability, user, target, value, (int)BattleAbilityResult.Used, ability)); return; }
        int damage = -value;
        t.Hp = Math.Clamp(t.Hp - damage, 0, t.MaxHp);
        StruckFp(target, damage);
        events.Add(new BattleEvent(BattleEventKind.Attack, user, target, damage, Ability: ability));
        if (!target.Alive) Fall(target, events);
    }

    /// <summary>A fighter falls; a body's standing parts fall with it, without rewards (0x800A0504, 0x800A8FB8).</summary>
    private static void Fall(Combatant fighter, List<BattleEvent> events)
    {
        if (fighter.Side == BattleSide.Party) fighter.Record.Status = 0;
        events.Add(new BattleEvent(BattleEventKind.Defeated, fighter));
        foreach (var part in fighter.Parts)
        {
            if (part is not { Alive: true }) continue;
            part.Record.Hp = 0;
            part.Swept = true;
            events.Add(new BattleEvent(BattleEventKind.Defeated, part));
        }
    }

    /// <summary>A stat's bonus moved for the battle (undone at its end).</summary>
    private static void Shift(Combatant fighter, int stat, int step)
    {
        var record = fighter.Record;
        record.Stats[stat].Bonus += step;
        fighter.StatShifts[stat] += step;
        record.Refresh();
    }

    /// <summary>The battle is over (won, lost, fled): the stat changes it made to the party are undone, as the game's
    /// battle records are copies.</summary>
    public void EndBattle()
    {
        foreach (var member in _party)
        {
            for (int k = 0; k < FieldCharacter.StatCount; k++)
            {
                member.Record.Stats[k].Bonus -= member.StatShifts[k];
                member.StatShifts[k] = 0;
            }
            member.Record.Refresh();
            member.Charge = 0; member.Doubled = false;
        }
    }
}
