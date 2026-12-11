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
/// missing part as down), 13 always, 14 Hunting Time's mark, 15 battle flag 0x20 (any party member with AutoStyle != 0,
/// WILDARM2.EXE 0x8009132C–0x80091348). Others are not established
/// and count as false.</para>
/// <para><b>Targets.</b> The ability's action (its record +0x12, low nibble) chooses the side: 1 one fighter of the
/// other side by the slot's mode (0x800ED498: 0 a random living one, 1 the living one with the fewest HP; others as 0),
/// 6 the user itself. Living: HP left and neither status 0x800 nor 0x800000.</para>
/// <para><b>Formulas</b> built here: 30 (physical, <see cref="Attack"/>), 36 (magic: MGR less SOR × power / 10), the
/// stat formulas (the target's own bonuses, <see cref="ShiftStats"/>), 28 (ATP × power / 10 to the target and to
/// the user), 54 (the target's missing HP, so the target is made whole), 57 (the target's remaining HP as damage), 71
/// (formula 30, then every enemy takes Hunting Time's mark), 78 (a drain: SOR × power / 10 less the target's MGR, at
/// most its HP and the user's missing HP; reversed on the undead), 92 (the user flees), 94 (another of the user's kind
/// joins), 95 (nothing), 96 (the user's charge +20, and an enemy's next value doubled). An ability with another formula
/// is played as a plain attack and reported (<see cref="UnbuiltFormulas"/>).</para>
/// </remarks>
public sealed partial class BattleState
{
    private Combatant? _previousActor, _currentActor;
    private int _round;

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
            15 => _party.Any(p => p.Record.AutoStyle != FieldCharacter.AutoManual),
            16 => _party.All(p => (p.Record.Status & 0xFFE) == 0),
            17 => _party.Any(p => (p.Record.Status & 0x02EFF000) != 0 || p.StatShifts.Any(s => s > 0)),
            18 => _party.All(p => p.Defending),
            19 => _party.Count != 1,
            20 => (_round & 3) == 0,
            21 => (_round & 3) == 1,
            22 => (_round & 3) == 2,
            23 => (_round & 3) == 3,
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
        if (mode == 5)
            return living.LastOrDefault(fighter => fighter != user) ?? living[^1];
        return living[random() % living.Count];
    }

    /// <summary>0x800D0634: an ability's action (and its second, if any), each on the target its class and the mode give.</summary>
    public void Perform(Combatant user, int ability, int mode, Func<int> random, List<BattleEvent> events)
    {
        if (!user.Alive || Outcome != BattleOutcome.None) return;
        foreach (int actionId in new[] { _actions.SkillAction(ability), _actions.SkillSecondAction(ability) })
        {
            if (actionId < 0 || Outcome != BattleOutcome.None) continue;
            var action = _actions[actionId];
            var opposing = user.Side == BattleSide.Enemies ? _party : _enemies;
            var allied = user.Side == BattleSide.Enemies ? _enemies : _party;
            List<Combatant> targets = action.TargetClass switch
            {
                3 or 5 => opposing.Where(Pickable).ToList(),
                4 => allied.Where(fighter => fighter.Alive).ToList(),
                2 => allied.Where(fighter => fighter.Alive).OrderBy(fighter => fighter.Record.Hp).Take(1).ToList(),
                0 or 6 => [user],
                _ => Pick(user, mode, random) is { } single ? [single] : [],
            };
            foreach (var target in targets)
            {
                if (Outcome != BattleOutcome.None) break;
                if (!target.Alive) continue;
                var aim = ReflectTarget(user, target, _actions.SkillFlags(ability));
                Resolve(user, aim, ability, action, random, events);
                if (action.Formula is not (PhysicalFormulaNumber or 71)) Afflict(aim, action, random, events);
                Settle();
            }
        }
    }

    private void Resolve(Combatant user, Combatant target, int ability, BattleAction action, Func<int> random, List<BattleEvent> events)
    {
        var u = user.Record; var t = target.Record;
        if (KindBlocked(user, target, action))
        {
            events.Add(new BattleEvent(BattleEventKind.Missed, user, target));
            return;
        }
        // An instant death (hit class 0x40, WILDARM2.EXE 0x800AA688–0x800AA7F0) on a party member is blocked by
        // Thanatos X (0x8000), Full Libra/Secret Sign/item 102 (0x4A/0x6F/0x66), or Down Guard (personal skill 12).
        if ((action.HitClass & InstantDeathClass) != 0 && target.Side == BattleSide.Party
            && ((target.Record.Status & DeathShield) != 0
                || target.Record.Words[GearPlace] is AllGuardA or AllGuardB or 102
                || (target.Record.SkillLevel(DownGuardSkill) is var guard and > 0
                    && (random() >> 4) % 100 >= 100 - 100 * guard / 4)))
        {
            events.Add(new BattleEvent(BattleEventKind.Missed, user, target));
            return;
        }
        // A stat formula changes the target's own stats and writes no value (0x800A3BE8 and the formulas after it).
        if (ShiftStats(action.Formula, target) is { } changed)
        {
            events.Add(new BattleEvent(BattleEventKind.Ability, user, target, Math.Abs(changed), (int)(changed > 0 ? BattleAbilityResult.Raised : BattleAbilityResult.Lowered), ability));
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
                int power = SkilledPower(action.Power * 10, user, target, magic: true, random: random);
                int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * power / 10;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case HealFormula:
            {
                // As a spell's heal (Cast): SOR × power / 10, varied, up to the max HP (0 when Diseased).
                int power = SkilledPower(action.Power * 10, user, target, magic: true, damaging: false, random: random);
                int restored = (StatusOf(target) & BattleStatus.Disease) != 0 ? 0
                    : Math.Clamp(Vary(u.Stats[FieldCharacter.Sor].Current * power / 10, random, target, action, damaging: false), 0, t.MaxHp - t.Hp);
                t.Hp += restored;
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, restored, (int)BattleAbilityResult.Raised, ability));
                return;
            }
            case MissingHpFormula:
            {
                // 0x800A541C: the target's missing HP, varied and kept to it (0 when Diseased).
                int restored = (StatusOf(target) & BattleStatus.Disease) != 0 ? 0
                    : Math.Clamp(Vary(t.MaxHp - t.Hp, random, target, action, damaging: false), 0, t.MaxHp - t.Hp);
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
            case 78:
            {
                // 0x800A6380: on an undead target (unit kind bit 4) the drain runs the other way.
                var (from, to) = ((target.Source?.Kind ?? 0) & 4) != 0 ? (user, target) : (target, user);
                int amount = Math.Max(0, u.Stats[FieldCharacter.Sor].Current * action.Power * 10 / 10 - t.Stats[FieldCharacter.Mgr].Current);
                amount = Math.Min(amount, from.Record.Hp);
                amount = Math.Min(amount, to.Record.MaxHp - to.Record.Hp);
                int fromHpBefore = from.Record.Hp;
                from.Record.Hp -= amount; to.Record.Hp += amount;
                StruckFp(from, amount, fromHpBefore);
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
            case 34:
            {
                // 0x800A494C (Wire Fist, etc.): target DFP less attacker STR * power / 10.
                int power = SkilledPower(action.Power * 10, user, target, magic: false, random: random);
                int value = t.Stats[FieldCharacter.Dfp].Current - u.Stats[FieldCharacter.Str].Current * power / 10;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 40:
                // 0x800A4C8C (Sacrifice): target's remaining HP as damage and sets multiplier (unit 3: 4, unit 4: 1, else 2) for formula 41.
                _sacrificeMult = target.Unit == 3 ? 4 : target.Unit == 4 ? 1 : 2;
                Strike(user, target, ability, -t.Hp, events);
                return;
            case 41:
            {
                // 0x800A4CF4–0x800A4D60 (Sacrifice follow-up): target.Mgr - caster.Sor * _sacrificeMult * power / 10.
                int power = SkilledPower(action.Power * 10, user, target, magic: true, random: random);
                int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * _sacrificeMult * power / 10;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 60:
                // 0x800A57C8 (Demonangle): target's remaining HP as damage.
                Strike(user, target, ability, -t.Hp, events);
                return;
            case 42:
            {
                // 0x800A4D64 (Erg Phasor): multiplier by attacker HP% (<10%: 5, <51%: 2, <100%: 1, 100%: 3).
                int pct = u.MaxHp > 0 ? u.Hp * 100 / u.MaxHp : 100;
                int mult = pct < 10 ? 5 : pct < 51 ? 2 : pct < 100 ? 1 : 3;
                int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * action.Power * mult;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 44 or 47:
            {
                // 0x800A4EB4 / 0x800A5094 (enemy ARM shot / AM Cluster): target DFP less (level*15 + ATP*power/10).
                int value = t.Stats[FieldCharacter.Dfp].Current - (u.Level * 15 + u.Stats[FieldCharacter.Atp].Current * action.Power);
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 53:
                // 0x800A53E8 (Mantis Fu): halves target's current HP.
                Strike(user, target, ability, -(t.Hp / 2), events);
                return;
            case 68:
                // 0x800A5D24 (Day Crest): clears every fighter's battle stat bonuses.
                foreach (var fighter in _party.Concat(_enemies))
                {
                    for (int k = 0; k < FieldCharacter.StatCount; k++)
                    {
                        fighter.Record.Stats[k].Bonus -= fighter.StatShifts[k];
                        fighter.StatShifts[k] = 0;
                    }
                    fighter.Record.Refresh();
                }
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, 0, (int)BattleAbilityResult.Used, ability));
                return;
            case 89:
                // 0x800A68AC (Pin Down): cancels the target's queued command for the round.
                target.Command = null;
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, 0, (int)BattleAbilityResult.Used, ability));
                return;
            case 103:
                // 0x800A789C (Gobs and Gobs): attacker HP minus target HP.
                Strike(user, target, ability, u.Hp - t.Hp, events);
                return;
            case 109:
                // 0x800A7990 (Unclean Ones Obey): sets Hunting Time's mark (unit +0x7D8 bit 0x10).
                target.Hunting = true;
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, 0, (int)BattleAbilityResult.Used, ability));
                return;
            case 119:
            {
                // 0x800A7CC4 (Rhodon Breath): magic damage scaled by attacker's current HP / max HP.
                int scaled = u.MaxHp > 0 ? (u.Stats[FieldCharacter.Sor].Current * action.Power) * u.Hp / u.MaxHp : 0;
                int value = t.Stats[FieldCharacter.Mgr].Current - scaled;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 127:
            {
                // 0x800A81E4 (Canceller): magic damage + Pin Down (0x800A68AC).
                int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * action.Power;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                target.Command = null;
                return;
            }
            case 129:
            {
                // 0x800A8378 (Summon Undead): brings another enemy of the user's kind into the battle.
                if (user.Source is not { } unit || _enemies.Count >= MaximumEnemies) { events.Add(new BattleEvent(BattleEventKind.Ability, user, user, 0, (int)BattleAbilityResult.Used, ability)); return; }
                var joined = AddEnemy(unit);
                events.Add(new BattleEvent(BattleEventKind.Ability, user, joined, 0, (int)BattleAbilityResult.Joined, ability));
                return;
            }
            case 132:
            {
                // 0x800A8604 (Kappagu): physical ATP * power / 10 less target DFP.
                int value = t.Stats[FieldCharacter.Dfp].Current - u.Stats[FieldCharacter.Atp].Current * action.Power;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 55:
            {
                // 0x800A5488–0x800A557C (enemy GellaCrazy): deals -(sum of living enemies' Gella % 10000).
                int sum = _enemies.Where(e => e.Alive).Sum(e => e.Gella);
                Strike(user, target, ability, Vary(-(sum % 10000), random, target, action), events);
                return;
            }
            case 58:
            {
                // 0x800A5690–0x800A5760 (Gella Eater): steals PartyGella * power / 100 (or all remaining Gella if < 1).
                int stolen = 0;
                if (PartyGella > 0)
                {
                    stolen = PartyGella * action.Power / 100;
                    if (stolen == 0) stolen = PartyGella;
                    PartyGella -= stolen;
                }
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, stolen, (int)BattleAbilityResult.Used, ability));
                return;
            }
            case 38:
            {
                // 0x800A4BC8 + 0x800A3500 (Lucky Shot): sets battle flag 0x08 (100% drop rate) and deals magic damage.
                LuckyShotUsed = true;
                int power = SkilledPower(action.Power * 10, user, target, magic: true, random: random);
                int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * power / 10;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 130:
                // 0x800A8554 (Power Charge): increments attacker's Charge counter by 1 (max 255).
                user.Charge = Math.Min(255, user.Charge + 1);
                events.Add(new BattleEvent(BattleEventKind.Ability, user, user, 0, (int)BattleAbilityResult.Used, ability));
                return;
            case 131:
            {
                // 0x800A8570–0x800A8600 (Aiming): -((ATP * power / 10 - DFP) * (100 - target.Stat7) / 100).
                int power = SkilledPower(action.Power * 10, user, target, magic: false, random: random);
                int raw = u.Stats[FieldCharacter.Atp].Current * power / 10 - t.Stats[FieldCharacter.Dfp].Current;
                int value = -(raw * (100 - t.Stats[FieldCharacter.Stat7].Current) / 100);
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 135:
                // 0x800A8810–0x800A8848 (Force Charge): adds power * 10 tenths FP to target via SetFp.
                SetFp(target, target.Record.Fp + action.Power * 10);
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, action.Power, (int)BattleAbilityResult.Raised, ability));
                return;
            case 27:
                // 0x800A462C (Bullet Charge): reloads the target's ARMs to full capacity.
                foreach (var arm in target.Arms) arm.Bullets = Math.Max(arm.Bullets, arm.MaxBullets);
                events.Add(new BattleEvent(BattleEventKind.Ability, user, target, 0, (int)BattleAbilityResult.Used, ability));
                return;
            case 50:
            {
                // 0x800A517C–0x800A524C (Branch Zap): (target.Dfp - attacker.Atp * power / 10) / enemyCount.
                int power = SkilledPower(action.Power * 10, user, target, magic: false, random: random);
                int count = Math.Max(1, _enemies.Count);
                int value = (t.Stats[FieldCharacter.Dfp].Current - u.Stats[FieldCharacter.Atp].Current * power / 10) / count;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 56:
            {
                // 0x800A559C–0x800A5658 (Impulse): target.Dfp - sum(party.Fp) * power / 10.
                int power = SkilledPower(action.Power * 10, user, target, magic: false, random: random);
                int fpSum = _party.Sum(p => p.Record.Fp);
                int value = t.Stats[FieldCharacter.Dfp].Current - fpSum * power / 10;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 74:
            {
                // 0x800A6044–0x800A609C: target.Dfp - attacker.Atp * power / 10 applied to the attacker.
                int power = SkilledPower(action.Power * 10, user, target, magic: false, random: random);
                int value = t.Stats[FieldCharacter.Dfp].Current - u.Stats[FieldCharacter.Atp].Current * power / 10;
                Strike(user, user, ability, Vary(value, random, user, action), events);
                return;
            }
            case 51:
            {
                // 0x800A5274–0x800A53A0 (Incur My Wrath): instant defeat if rand % 100 < StatusChance and no DeathShield (0x8000);
                // otherwise magic damage target.Mgr - attacker.Sor * power / 10.
                if (random() % 100 < action.StatusChance && (t.Status & DeathShield) == 0)
                    Strike(user, target, ability, -t.Hp, events);
                else
                {
                    int power = SkilledPower(action.Power * 10, user, target, magic: true, random: random);
                    int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * power / 10;
                    Strike(user, target, ability, Vary(value, random, target, action), events);
                }
                return;
            }
            case 76:
            {
                // 0x800A60BC–0x800A61CC (Negative Flare): clears target's battle stat bonuses for SOR, RES, ATP, DFP, MGR, Stat7,
                // then deals magic damage target.Mgr - attacker.Sor * power / 10.
                foreach (int k in (ReadOnlySpan<int>)[FieldCharacter.Sor, FieldCharacter.Res, FieldCharacter.Atp, FieldCharacter.Dfp, FieldCharacter.Mgr, FieldCharacter.Stat7])
                    if (target.StatShifts[k] != 0) { t.Stats[k].Bonus -= target.StatShifts[k]; target.StatShifts[k] = 0; }
                t.Refresh();
                int power = SkilledPower(action.Power * 10, user, target, magic: true, random: random);
                int value = t.Stats[FieldCharacter.Mgr].Current - u.Stats[FieldCharacter.Sor].Current * power / 10;
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 121:
            {
                // 0x800A7DE0–0x800A7E58 (High-Speed Edge): -(attacker.Sor * attacker.Res * power / 10 / target.Res).
                int power = SkilledPower(action.Power * 10, user, target, magic: true, random: random);
                int targetRes = Math.Max(1, t.Stats[FieldCharacter.Res].Current);
                int value = -(u.Stats[FieldCharacter.Sor].Current * u.Stats[FieldCharacter.Res].Current * power / 10 / targetRes);
                Strike(user, target, ability, Vary(value, random, target, action), events);
                return;
            }
            case 91 or 136 or 95 or 0 or EmptyFormula:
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
    private int _sacrificeMult = 2;

    private int Vary(int value, Func<int> random, Combatant target, BattleAction action, bool damaging = true)
    {
        value = value * (100 + (random() >> 4) % 11) / 100;
        value -= (random() >> 4) % 2;
        if (damaging && value > 0) value = 0;
        return EffectiveElements(target).Apply(value, action.Elements);
    }

    /// <summary>A value applied to a fighter: negative takes HP (with the struck fighter's FP), positive restores it.</summary>
    private void Strike(Combatant user, Combatant target, int ability, int value, List<BattleEvent> events)
    {
        var t = target.Record;
        if (value >= 0) { t.Hp = Math.Min(t.MaxHp, t.Hp + value); events.Add(new BattleEvent(BattleEventKind.Ability, user, target, value, (int)(value > 0 ? BattleAbilityResult.Raised : BattleAbilityResult.Used), ability)); return; }
        int damage = -value;
        int hpBefore = t.Hp;
        t.Hp = Math.Clamp(hpBefore - damage, 0, t.MaxHp);
        StruckFp(target, damage, hpBefore);
        events.Add(new BattleEvent(BattleEventKind.Attack, user, target, damage, Ability: ability));
        if (!target.Alive) { Fall(target, events); return; }
        if (damage > 0 && (StatusOf(target) & BattleStatus.Asleep) != 0) Cure(target, BattleStatus.Asleep, events);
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

    /// <summary>The battle is over (won, lost, fled): the stat changes and battle-only statuses/buffs it made to the
    /// party are undone, keeping only field-persistent ailments (bits 0..6).</summary>
    public void EndBattle()
    {
        foreach (var member in _party)
        {
            for (int k = 0; k < FieldCharacter.StatCount; k++)
            {
                member.Record.Stats[k].Bonus -= member.StatShifts[k];
                member.StatShifts[k] = 0;
            }
            member.Record.Status &= 0x7F;
            member.Record.Refresh();
            member.Charge = 0; member.Doubled = false; member.Reflecting = false;
        }
    }
}
