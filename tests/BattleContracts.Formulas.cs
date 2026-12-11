// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// The two formulas the retail's action machinery holds that the spells the party knows did not use: the one that
/// gives the target its missing HP back (0x800A541C) and the empty one (0x800A5D14). Synthetic draws, no footage bytes.
/// </summary>
public partial class BattleContracts
{
    private void FormulaChecks(RetailContent content)
    {
        var data = content.NewGame; var growth = content.Growth; var items = content.ItemStats; var spells = content.Spells;
        int seed = 987654321;
        int Random() { seed = seed * 1103515245 + 12345; return (seed >> 16) & 0x7FFF; }
        var koboldUnit = BattleUnit.Decode(content.Battle, 18);

        // The retail's data: Hi-Revive and Full Heal use the missing HP formula, the Critical Heal (the pair of Heal and
        // Hi-Heal) uses it too and reaches every member, and Access's action is the empty formula.
        var revive = spells[24]; var fullHeal = spells[55]; var heal = spells[7]; var hiHeal = spells[23];
        int critical = BattleState.FirstCombination + 7;
        Expect(revive.Name == "Hi-Revive" && fullHeal.Name == "Full Heal" && heal.Name == "Heal" && hiHeal.Name == "Hi-Heal"
            && content.BattleActions[revive.Action] is { Formula: BattleState.MissingHpFormula }
            && content.BattleActions[fullHeal.Action] is { Formula: BattleState.MissingHpFormula }
            && content.BattleActions[content.BattleActions.SkillAction(critical)] is { Formula: BattleState.MissingHpFormula, TargetClass: 4 }
            && content.BattleActions[content.BattleActions.SkillAction(0x87)] is { Formula: BattleState.EmptyFormula },
            "Hi-Revive, Full Heal and the Critical Heal use the missing HP formula; Access's action is the empty one");

        // The missing HP formula gives the target all it lacks: a member at 30 of 60 is made whole (the variance the
        // value goes through may leave it one short).
        {
            var record = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            var caster = new Combatant { Side = BattleSide.Party, Record = record, Name = "Lilka", Unit = 2, Character = 2, Spells = [revive] };
            int missing = record.MaxHp - 30;
            record.Hp = 30;
            var magic = new BattleState([caster], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            var events = new List<BattleEvent>();
            magic.Cast(caster, revive, caster, Random, events);
            Expect(events.Count == 1 && events[0].Kind == BattleEventKind.Spell && events[0].Damage >= missing - 1 && events[0].Damage <= missing
                && record.Hp >= record.MaxHp - 1 && record.Hp <= record.MaxHp,
                $"Hi-Revive restores the missing HP of 30 ({events[0].Damage} restored, {record.Hp} of {record.MaxHp})");
            // A member at full HP is left as it is.
            record.Hp = record.MaxHp;
            events.Clear();
            magic.Cast(caster, revive, caster, Random, events);
            Expect(events[0].Damage == 0 && record.Hp == record.MaxHp, "Hi-Revive on a whole member restores nothing");
        }

        // The empty formula does nothing at all: the target is left as it is.
        {
            var record = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            var caster = new Combatant { Side = BattleSide.Party, Record = record, Name = "Lilka", Unit = 2, Character = 2 };
            var access = new BattleSpell(99, "Access", content.BattleActions.SkillAction(0x87), 0, 0);
            record.Hp = 30;
            var magic = new BattleState([caster], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            var events = new List<BattleEvent>();
            magic.Cast(caster, access, caster, Random, events);
            Expect(events.Count == 1 && events[0].Damage == 0 && record.Hp == 30, "the empty formula leaves the target as it is");
        }

        // The stat formulas change the target's own stats and write no value (0x800A3BE8 and the formulas after it).
        {
            var record = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            var caster = new Combatant { Side = BattleSide.Party, Record = record, Name = "Lilka", Unit = 2, Character = 2 };
            record.Fp = FieldCharacter.MaxFp;
            var magic = new BattleState([caster], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            var events = new List<BattleEvent>();

            // The quarter the retail's stat formulas use is a twenty-seventh, not a twenty-fifth (0x800A3D04: the base
            // times 27 in ten, plus nine, in ten), so a base of 100 gives 27 and not 25.
            record.Stats[FieldCharacter.Dfp].Base = 100; record.Stats[FieldCharacter.Dfp].Middle = 100;
            record.Stats[FieldCharacter.Atp].Base = 100; record.Stats[FieldCharacter.Atp].Middle = 100;
            record.Stats[FieldCharacter.Stat7].Base = 10; record.Stats[FieldCharacter.Stat7].Middle = 10;
            record.Refresh();

            // MageWeapon: the target's ATP bonus rises by half its ATP base, rounded up (0x800A3BE8).
            int hp = record.Hp;
            magic.Cast(caster, spells[9], caster, Random, events);
            Expect(record.Stats[FieldCharacter.Atp].Bonus == 50 && record.Hp == hp
                && events.Any(e => e.Kind == BattleEventKind.Spell && e.Damage == 50),
                $"MageWeapon raises the ATP bonus by half its base ({record.Stats[FieldCharacter.Atp].Bonus} of 50)");

            // Shield: the target's DFP bonus rises by a quarter of its DFP base (0x800A3D04).
            magic.Cast(caster, spells[10], caster, Random, events);
            Expect(record.Stats[FieldCharacter.Dfp].Bonus == 27,
                $"Shield raises the DFP bonus by a twenty-seventh of its base ({record.Stats[FieldCharacter.Dfp].Bonus} of 27)");

            // Armor Down: the same quarter, taken away (0x800A3E1C).
            magic.Cast(caster, spells[26], caster, Random, events);
            Expect(record.Stats[FieldCharacter.Dfp].Bonus == 0,
                $"Armor Down takes the DFP bonus back ({record.Stats[FieldCharacter.Dfp].Bonus} of 0)");

            // Air Screen: the stat 7's bonus rises by half its base, but never by less than one (0x800A4288).
            magic.Cast(caster, spells[15], caster, Random, events);
            Expect(record.Stats[FieldCharacter.Stat7].Bonus == 5,
                $"Air Screen raises the stat 7's bonus by half its base ({record.Stats[FieldCharacter.Stat7].Bonus} of 5)");

            // Quick: the RES and the stat 7 rise by half their bases (0x800A4164).
            record.Stats[FieldCharacter.Res].Base = 20; record.Stats[FieldCharacter.Res].Middle = 20; record.Refresh();
            magic.Cast(caster, spells[12], caster, Random, events);
            Expect(record.Stats[FieldCharacter.Res].Bonus == 10 && record.Stats[FieldCharacter.Stat7].Bonus == 10,
                $"Quick raises the RES and the stat 7 by half their bases ({record.Stats[FieldCharacter.Res].Bonus} and {record.Stats[FieldCharacter.Stat7].Bonus} of 10)");

            // Revive: the target's vitality in tenths, as HP (0x800A7384).
            record.Hp = 1;
            int vitality = record.Stats[FieldCharacter.Vit].Current;
            events.Clear();
            magic.Cast(caster, spells[8], caster, Random, events);
            int healed = record.Hp - 1;
            Expect(healed > 0 && healed <= vitality * 3 && healed >= vitality * 3 - vitality * 3 / 10 - 2,
                $"Revive restores the target's vitality in tenths ({healed} of {vitality * 3})");

            // Life Drain: the damage of the target's own remaining HP (0x800A5668).
            var foe = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            var enemy = new Combatant { Side = BattleSide.Enemies, Record = foe, Name = "Kobold", Unit = 18 };
            foe.Hp = 40;
            var drain = new BattleState([caster], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            var drainEvents = new List<BattleEvent>();
            drain.Cast(caster, spells[52], enemy, Random, drainEvents);
            Expect(foe.Hp == 0 && drainEvents.Any(e => e.Kind == BattleEventKind.Spell && e.Damage >= 40),
                $"Life Drain takes the target's remaining HP ({foe.Hp} left of 40)");

            // Formula 64 (Field, spell 30, 0x800A5914): sets 1..3 random elemental bits on target's +0x2B mask by caster Luck.
            events.Clear();
            caster.Record.Stats[FieldCharacter.Luck].Middle = 4; caster.Record.Stats[FieldCharacter.Luck].Bonus = 0; caster.Record.Refresh();
            magic.Cast(caster, spells[30], enemy, Random, events);
            Expect(magic.UnbuiltFormulas.Count == 0 && System.Numerics.BitOperations.PopCount(enemy.FieldElements) == 3,
                $"Field (formula 64) at luck 4 sets 3 element bits with 0 unbuilt formulas (bits 0x{enemy.FieldElements:X2}, unbuilt {magic.UnbuiltFormulas.Count})");
            GD.Print($"BATTLE_FORMULAS: MageWeapon gives half the ATP base, Shield a twenty-seventh of the DFP base, Air Screen half the stat 7, Quick half the RES and the stat 7; Revive restores the vitality in tenths, Life Drain takes the remaining HP and Field sets element bits; unbuilt formulas: {magic.UnbuiltFormulas.Count}");
        }

        // Access (Knight Blazer, skill 0x87): transforms Ashley and boosts combat stats, reverted on EndBattle.
        {
            var ashleyRec = FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
            ashleyRec.Fp = FieldCharacter.MaxFp;
            ashleyRec.Mark |= 1u << 31;
            int atpBefore = ashleyRec.Stats[FieldCharacter.Atp].Current;
            var ashley = new Combatant { Side = BattleSide.Party, Record = ashleyRec, Name = "Ashley", Unit = 0, Character = 0 };
            var accessBattle = new BattleState([ashley], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            Expect(BattleState.ForceBuilt(BattleState.AccessSkill) && accessBattle.CanForce(ashley, 3), "Ashley can use Access at 100 FP");
            accessBattle.Command(ashley, new BattleCommand(BattleCommandKind.Attack, Force: BattleState.AccessSkill));
            accessBattle.PlayRound(Random);
            Expect(ashley.Transformed && ashleyRec.Stats[FieldCharacter.Atp].Current > atpBefore,
                $"Access transforms Ashley into Knight Blazer (transformed {ashley.Transformed}, ATP {atpBefore} -> {ashleyRec.Stats[FieldCharacter.Atp].Current})");
            accessBattle.EndBattle();
            Expect(ashleyRec.Stats[FieldCharacter.Atp].Current == atpBefore, "EndBattle reverts Access stat shifts");
        }

        // The Critical Heal: Heal with Hi-Heal make it (the pair 7 of 0x800EC300), and it reaches every member.
        {
            var one = FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
            var two = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            two.Stats[FieldCharacter.Luck].Middle = 4; two.Stats[FieldCharacter.Luck].Bonus = 0; two.Refresh();  // luck 4: the pair always comes
            var caster = new Combatant { Side = BattleSide.Party, Record = two, Name = "Lilka", Unit = 2, Character = 2, Spells = [heal, hiHeal] };
            var other = new Combatant { Side = BattleSide.Party, Record = one, Name = "Ashley", Unit = 0, Character = 0, Spells = [] };
            one.Hp = one.MaxHp / 2; two.Hp = two.MaxHp / 2; two.Fp = FieldCharacter.MaxFp;
            var battle = new BattleState([caster, other], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            battle.Command(caster, new BattleCommand(BattleCommandKind.Cast, other, Spell: heal, Spell2: hiHeal, Force: BattleState.DualCastSkill));
            battle.Command(other, new BattleCommand(BattleCommandKind.Defend));
            var round = battle.PlayRound(Random);
            var heals = round.Where(e => e.Kind == BattleEventKind.Spell && e.Actor == caster).ToList();
            GD.Print($"BATTLE_FORMULAS: Hi-Revive and bolt use formula {BattleState.MissingHpFormula} (the missing HP), Access's action formula {BattleState.EmptyFormula} (nothing); the Critical Heal reached {heals.Count} members ({string.Join(", ", heals.Select(e => $"{e.Target?.Name} {e.Damage}"))})");
            Expect(heals.Count == 2 && heals.Select(e => e.Target).Distinct().Count() == 2
                && heals.All(e => e.Item == critical - BattleSpells.FirstSkill) && heals.All(e => e.Damage > 0),
                $"the Critical Heal reaches every member ({string.Join(", ", heals.Select(e => $"{e.Target?.Name} {e.Damage}"))})");
        }

        // Enemy stat-shift formulas (6, 22, 23, 24, 99): verify each adjusts the expected stats.
        {
            var rec = FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
            var target = new Combatant { Side = BattleSide.Party, Record = rec, Name = "Ashley", Unit = 0, Character = 0 };
            int dfp0 = rec.Stats[FieldCharacter.Dfp].Current, mgr0 = rec.Stats[FieldCharacter.Mgr].Current;
            Expect(BattleState.ShiftStats(6, target) > 0 && rec.Stats[FieldCharacter.Dfp].Current > dfp0, "formula 6 raises DFP");
            Expect(BattleState.ShiftStats(23, target) > 0 && rec.Stats[FieldCharacter.Mgr].Current > mgr0, "formula 23 raises DFP and MGR");
            Expect(BattleState.ShiftStats(24, target) < 0, "formula 24 lowers DFP and MGR");
            Expect(BattleState.ShiftStats(99, target) > 0, "formula 99 (Booster) raises ATP/DFP/MGR/RES");
            BattleState.ShiftStats(22, target);
            Expect(rec.Stats[FieldCharacter.Stat7].Current == 0, "formula 22 zeroes stat 7");
        }

        // All 24 Force skills across all 6 characters (including Tim's FP Shift/Combine/Divide/Hi-Combo, Kanon's Gat Lv.1-4, Marivel's Qubeley/Asgard/Lucifer/Asgard 2).
        {
            for (int sk = 0x84; sk <= 0x9B; sk++)
                Expect(BattleState.ForceBuilt(sk), $"Force skill 0x{sk:X2} is built");
            var timRec = FieldCharacter.Begin(3, data.Levels[3], data.EquipmentOf(3), data.ToolsOf(3), growth, items, Random);
            var kanonRec = FieldCharacter.Begin(4, data.Levels[4], data.EquipmentOf(4), data.ToolsOf(4), growth, items, Random);
            var marivelRec = FieldCharacter.Begin(5, data.Levels[5], data.EquipmentOf(5), data.ToolsOf(5), growth, items, Random);
            timRec.Fp = FieldCharacter.MaxFp; timRec.Mark |= 0xE0000000u;
            kanonRec.Fp = FieldCharacter.MaxFp; kanonRec.Mark |= 0xE0000000u;
            marivelRec.Fp = FieldCharacter.MaxFp; marivelRec.Mark |= 0xE0000000u;
            var tim = new Combatant { Side = BattleSide.Party, Record = timRec, Name = "Tim", Unit = 3, Character = 3 };
            var kanon = new Combatant { Side = BattleSide.Party, Record = kanonRec, Name = "Kanon", Unit = 4, Character = 4 };
            var marivel = new Combatant { Side = BattleSide.Party, Record = marivelRec, Name = "Marivel", Unit = 5, Character = 5 };
            var forceBattle = new BattleState([tim, kanon, marivel], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            forceBattle.Enemies[0].Record.MaxHp = forceBattle.Enemies[0].Record.Hp = 2000;
            forceBattle.Command(tim, new BattleCommand(BattleCommandKind.Attack, Force: BattleState.DivideSkill));
            forceBattle.Command(kanon, new BattleCommand(BattleCommandKind.Attack, forceBattle.Enemies[0], Force: BattleState.GatLv1Skill));
            forceBattle.Command(marivel, new BattleCommand(BattleCommandKind.Attack, Force: BattleState.QubeleySkill));
            var ev = forceBattle.PlayRound(Random);
            Expect(ev.Any(e => e.Actor == tim && e.Ability == BattleState.DivideSkill), "Tim performs Divide");
            Expect(ev.Any(e => e.Actor == kanon && e.Ability == BattleState.GatLv1Skill), "Kanon performs Gat Lv.1");
            Expect(ev.Any(e => e.Actor == marivel && e.Ability == BattleState.QubeleySkill), "Marivel performs Qubeley");

            // Retail FP Shift (0x90, formula 62, 0x800A580C): adds +250 via SetFp (curing Poison at 100 FP) without wiping Tim's remaining FP.
            timRec.Fp = 600; kanonRec.Fp = 800; kanonRec.Status = (int)BattleStatus.Poison;
            forceBattle.Command(tim, new BattleCommand(BattleCommandKind.Attack, kanon, Force: BattleState.FpShiftSkill));
            forceBattle.Command(kanon, new BattleCommand(BattleCommandKind.Defend));
            forceBattle.Command(marivel, new BattleCommand(BattleCommandKind.Defend));
            forceBattle.PlayRound(Random);
            Expect(timRec.Fp >= 350 && kanonRec.Fp == FieldCharacter.MaxFp && (BattleState.StatusOf(kanon) & BattleStatus.Poison) == 0,
                $"FP Shift gives +250 via SetFp (kanon fp={kanonRec.Fp}, status=0x{kanonRec.Status:X}) and keeps Tim's remaining FP (tim fp={timRec.Fp}, 0x800A580C)");

            // Retail Divide (0x92, action 227, HitClass 0x1F): misses Boss Kalivos (unit 331, record +0x08 bit 0 -> Kind 0x18, 0x800ABC00 + 0x800AA530).
            var bossUnit = BattleUnit.Decode(content.Battle, 331);
            Expect((bossUnit.Kind & 0x10) != 0, $"Boss {bossUnit.Name} has Kind bit 0x10 from record +0x08 bit 0 (Kind 0x{bossUnit.Kind:X2}, 0x800ABC00)");
            timRec.Fp = FieldCharacter.MaxFp;
            var bossBattle = new BattleState([tim], [bossUnit], content.BattleActions, content.Executable, canFlee: false,
                (int[])data.ItemCounts.Clone(), items);
            int bossHpBefore = bossBattle.Enemies[0].Record.Hp;
            bossBattle.Command(tim, new BattleCommand(BattleCommandKind.Attack, Force: BattleState.DivideSkill));
            var bossEv = bossBattle.PlayRound(Random);
            Expect(bossBattle.Enemies[0].Record.Hp == bossHpBefore && bossEv.Any(e => e.Kind == BattleEventKind.Missed && e.Target == bossBattle.Enemies[0]),
                $"Divide (HitClass 0x1F) misses Boss {bossUnit.Name} (Kind 0x{bossUnit.Kind:X2}, 0x800AA530)");

            // Party equipment elemental affinities: Fire Ring (item 77) halves Fire (element 0x04).
            timRec.Equip(1, 77, items);
            var ringElems = BattleElements.FromEquipment(timRec, items);
            Expect(ringElems.Halved == 0x04 && ringElems.Apply(-100, 0x04) == -50,
                $"Fire Ring halves Fire damage (halved=0x{ringElems.Halved:X2}, -100 -> {ringElems.Apply(-100, 0x04)})");

            // Reflect bounces magic back to caster; Dispel clears Reflect and positive stat shifts; Disease blocks Heal; Sleep wakes on hit; Forgetful blocks EXP.
            var lilkaRec = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            lilkaRec.Fp = FieldCharacter.MaxFp;
            var lilka = new Combatant { Side = BattleSide.Party, Record = lilkaRec, Name = "Lilka", Unit = 2, Character = 2 };
            var checkBattle = new BattleState([lilka], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            var foe = checkBattle.Enemies[0];
            foe.Record.MaxHp = foe.Record.Hp = 500;
            var evs = new List<BattleEvent>();
            checkBattle.Cast(lilka, content.Spells[13], foe, Random, evs); // Reflect
            Expect(foe.Reflecting, "Reflect sets Reflecting on target");
            int lilkaHpBefore = lilkaRec.Hp;
            checkBattle.Cast(lilka, content.Spells[1], foe, Random, evs); // Flame bounces back onto Lilka
            Expect(!foe.Reflecting && lilkaRec.Hp < lilkaHpBefore, "Flame bounces off Reflecting enemy onto caster");
            checkBattle.Cast(lilka, content.Spells[13], foe, Random, evs);
            BattleState.ShiftStats(BattleState.MageWeaponFormula, foe);
            checkBattle.Cast(lilka, content.Spells[6], foe, Random, evs); // Dispel
            Expect(!foe.Reflecting && foe.Record.Stats[FieldCharacter.Atp].Bonus == 0, "Dispel clears Reflect and positive stat buffs");
            lilkaRec.Status = (int)BattleStatus.Disease;
            int diseasedHp = lilkaRec.Hp;
            checkBattle.Cast(lilka, heal, lilka, Random, evs);
            Expect(lilkaRec.Hp == diseasedHp, "Disease blocks Heal spell recovery");
            lilkaRec.Status = 0;
            foe.Record.Status = (int)BattleStatus.Asleep;
            checkBattle.Attack(lilka, foe, Random, evs);
            Expect((BattleState.StatusOf(foe) & BattleStatus.Asleep) == 0, "Physical hit wakes Sleeping target");
            lilkaRec.Status = (int)BattleStatus.Forgetful;
            int expBefore = lilkaRec.Exp;
            foe.Record.Hp = 0;
            checkBattle.Attack(lilka, foe, Random, evs); // settle victory
            checkBattle.Command(lilka, new BattleCommand(BattleCommandKind.Defend));
            checkBattle.PlayRound(Random);
            checkBattle.Win(growth, items, Random);
            Expect(lilkaRec.Exp == expBefore, "Forgetful party member receives 0 EXP on Victory");

            // Enemy drops (Kobold has drop items at +0x40..+0x48), Revive/Hi-Revive on KO'd ally, Force Unit (0x55) FP doubling (0x800AB5D8),
            // Reflex (0x5F) permanent Reflect (0x800AB1B4), and Item 0x57 25% power doubling (0x800AB0D8).
            Expect(koboldUnit.Drops.Count > 0 && checkBattle.RollDrops(() => 0).Count > 0, "Kobold decodes drop table and RollDrops awards item");
            var revRec = FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
            var casRec = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            casRec.Fp = 500;
            casRec.Equip(1, 0x55, items); // Force Unit
            revRec.Hp = 0; revRec.Status = (int)BattleStatus.Down;
            var fallen = new Combatant { Side = BattleSide.Party, Record = revRec, Name = "Ashley", Unit = 0, Character = 0 };
            var healer = new Combatant { Side = BattleSide.Party, Record = casRec, Name = "Lilka", Unit = 2, Character = 2, Spells = [content.Spells[8]] };
            var revBattle = new BattleState([healer, fallen], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            revBattle.Command(healer, new BattleCommand(BattleCommandKind.Cast, fallen, Spell: content.Spells[8])); // Revive
            revBattle.PlayRound(Random);
            Expect(fallen.Alive && (BattleState.StatusOf(fallen) & BattleStatus.Down) == 0, "Revive spell revives KO'd party member");
            casRec.Fp = 100;
            revBattle.Attack(healer, revBattle.Enemies[0], () => 0, evs);
            Expect(casRec.Fp == 100 + BattleState.AttackFp * 2, $"Force Unit (0x55) doubles FP gained on Attack ({casRec.Fp} == {100 + BattleState.AttackFp * 2}, 0x800AB5D8)");
            casRec.Equip(1, 0x5F, items); // Reflex (permanent Reflect)
            casRec.Hp = casRec.MaxHp; revRec.Hp = revRec.MaxHp;
            revBattle.Cast(fallen, content.Spells[0], healer, () => 0, evs);
            int hpAfterFirstBounce = revRec.Hp;
            revBattle.Cast(fallen, content.Spells[0], healer, () => 0, evs);
            Expect(hpAfterFirstBounce < revRec.MaxHp && revRec.Hp < hpAfterFirstBounce && casRec.Hp == casRec.MaxHp,
                "Reflex (0x5F) permanently reflects Flame onto caster (0x800AB1B4)");
            casRec.Equip(1, -1, items);
            revBattle.Enemies[1].Record.MaxHp = revBattle.Enemies[1].Record.Hp = 500;
            revBattle.Attack(healer, revBattle.Enemies[1], () => 0, evs);
            int plainHit = 500 - revBattle.Enemies[1].Record.Hp;
            casRec.Equip(1, 0x57, items); // Power boost gear (25% double power, (rand & 3) == 0)
            revBattle.Enemies[1].Record.Hp = 500;
            revBattle.Attack(healer, revBattle.Enemies[1], () => 0, evs);
            int boostedHit = 500 - revBattle.Enemies[1].Record.Hp;
            Expect(boostedHit > plainHit, $"Item 0x57 doubles power when (rand & 3) == 0 ({boostedHit} > {plainHit}, 0x800AB0D8)");
            casRec.Equip(1, -1, items);

            // Retail DodgeFp (120 tenths, 0x800B6A44): dodging a missed enemy attack awards DodgeFp to the target.
            casRec.Fp = 100; casRec.Status = 0;
            int prevStat7 = casRec.Stats[FieldCharacter.Stat7].Bonus;
            casRec.Stats[FieldCharacter.Stat7].Bonus += 100; casRec.Refresh();
            revBattle.Attack(revBattle.Enemies[0], healer, () => 0, evs);
            Expect(casRec.Fp == 100 + BattleState.DodgeFp, $"Dodging a missed attack awards DodgeFp ({casRec.Fp} == {100 + BattleState.DodgeFp}, 0x800B6A44)");
            casRec.Stats[FieldCharacter.Stat7].Bonus = prevStat7; casRec.Refresh();

            // Retail FP Up (0x800AA020–0x800AA0AC): triggers +250*level once when crossing MaxHp/10, not on subsequent hits while already near death.
            uint prevSkills = casRec.Skills;
            casRec.Skills |= 1u << (2 * BattleState.FpUpSkill);
            casRec.MaxHp = 100; casRec.Hp = 15; casRec.Fp = 0;
            revBattle.Enemies[0].Record.Stats[FieldCharacter.Atp].Base = 10; revBattle.Enemies[0].Record.Refresh();
            casRec.Stats[FieldCharacter.Dfp].Base = 10; casRec.Stats[FieldCharacter.Dfp].Bonus = 0; casRec.Refresh();
            revBattle.Attack(revBattle.Enemies[0], healer, () => 0, evs);
            int fpAfterCross = casRec.Fp;
            Expect(casRec.Hp <= 10 && fpAfterCross >= 250, $"FP Up triggers +250 when crossing MaxHp/10 (hp={casRec.Hp}, fp={fpAfterCross}, 0x800AA04C)");
            casRec.Hp = 5; casRec.Fp = 0;
            revBattle.Attack(revBattle.Enemies[0], healer, () => 0, evs);
            Expect(casRec.Fp < 250, $"FP Up does not re-trigger when already near death (fp={casRec.Fp}, 0x800AA04C)");
            casRec.Skills = prevSkills; casRec.Hp = casRec.MaxHp;

            // Retail Item FP routed through SetFp (0x800AAD70–0x800AAD98): Mini Carrot (0x1D) reaching 100 FP lifts ailments (0x7FE).
            var fpItemCounts = (int[])data.ItemCounts.Clone();
            fpItemCounts[0x1D] = 1; // Mini Carrot (+250 tenths FP)
            casRec.Fp = 800; casRec.Status = (int)BattleStatus.Poison;
            var fpItemBattle = new BattleState([healer], [koboldUnit], content.BattleActions, content.Executable, canFlee: true, fpItemCounts, items);
            fpItemBattle.Command(healer, new BattleCommand(BattleCommandKind.Item, healer, 0x1D));
            fpItemBattle.PlayRound(Random);
            Expect(casRec.Fp == FieldCharacter.MaxFp && (BattleState.StatusOf(healer) & BattleStatus.Poison) == 0,
                $"Mini Carrot reaching 100 FP routes through SetFp and lifts Poison (fp={casRec.Fp}, status=0x{casRec.Status:X}, 0x800AAD94)");

            // Rise&Shine (spell 14) grants Sleep immunity (0x20000); Thanatos X (spell 53) grants DeathShield (0x8000); Defend grants action FP.
            int fpBeforeDefend = revRec.Fp;
            revBattle.Cast(healer, content.Spells[14], fallen, Random, evs);
            revBattle.Inflict(fallen, BattleStatus.Asleep, () => 0, evs);
            Expect((BattleState.StatusOf(fallen) & BattleStatus.Asleep) == 0 && (revRec.Status & 0x20000) != 0, "Rise&Shine (spell 14) grants Sleep immunity");
            revBattle.Cast(healer, content.Spells[53], fallen, Random, evs);
            Expect((revRec.Status & 0x8000) != 0, "Thanatos X (spell 53) grants DeathShield (0x8000)");
            revBattle.Command(healer, new BattleCommand(BattleCommandKind.Defend));
            revBattle.Command(fallen, new BattleCommand(BattleCommandKind.Defend));
            revBattle.PlayRound(Random);
            Expect(revRec.Fp > fpBeforeDefend, "Defend command grants action FP");

            // Auto Battle (AutoPowers) revives KO'd ally automatically.
            revRec.Hp = 0; revRec.Status = (int)BattleStatus.Down;
            casRec.Fp = FieldCharacter.MaxFp;
            casRec.AutoStyle = FieldCharacter.AutoPowers;
            var autoRevBattle = new BattleState([healer, fallen], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items) { Auto = true };
            autoRevBattle.PlayRound(Random);
            Expect(fallen.Alive, "Auto Battle (AutoPowers) casts Revive on KO'd ally");

            // Retail AutoPowers one-shot attack check (0x800D17A4–0x800D17D8): conserves spell FP when plain Attack defeats enemy.
            casRec.Fp = FieldCharacter.MaxFp;
            var weakCaster = new Combatant { Side = BattleSide.Party, Record = casRec, Name = "Lilka", Unit = 2, Character = 2, Spells = [content.Spells[0]] };
            var oneShotBattle = new BattleState([weakCaster], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items) { Auto = true };
            oneShotBattle.Enemies[0].Record.Hp = 1;
            casRec.Stats[FieldCharacter.Atp].Base = 50; casRec.Refresh();
            var autoEvs = oneShotBattle.PlayRound(Random);
            Expect(autoEvs.Any(e => e.Kind == BattleEventKind.Attack && e.Actor == weakCaster) && casRec.Fp == FieldCharacter.MaxFp,
                "AutoPowers uses plain Attack instead of spending spell FP when Hp < Atp*2 - Dfp (0x800D17A4)");

            // Lucky Card (19) doubles EXP/Gella, Bullet Load (30) reloads ARMs, Mega Berry (2) heals whole party.
            var counts = (int[])data.ItemCounts.Clone();
            counts[BattleState.LuckyCardItem] = 1;
            counts[BattleState.BulletLoadItem] = 1;
            counts[BattleState.MegaBerryItem] = 1;
            var arm = new BattleArm { Record = 112, Name = "Bayonet", Power = 10, Action = 0, Bullets = 0, MaxBullets = 6 };
            var r1 = FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
            var r2 = FieldCharacter.Begin(1, data.Levels[1], data.EquipmentOf(1), data.ToolsOf(1), growth, items, Random);
            r1.Hp = 1; r2.Hp = 1;
            var p1 = new Combatant { Side = BattleSide.Party, Record = r1, Name = "Ashley", Unit = 0, Character = 0, Arms = [arm] };
            var p2 = new Combatant { Side = BattleSide.Party, Record = r2, Name = "Brad", Unit = 1, Character = 1 };
            var itemBattle = new BattleState([p1, p2], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true, counts, items);
            Expect(itemBattle.Usable(BattleState.LuckyCardItem) && itemBattle.Usable(BattleState.BulletLoadItem), "Lucky Card and Bullet Load are usable in battle");
            itemBattle.Command(p1, new BattleCommand(BattleCommandKind.Item, p1, BattleState.BulletLoadItem));
            itemBattle.Command(p2, new BattleCommand(BattleCommandKind.Item, p2, BattleState.MegaBerryItem));
            itemBattle.PlayRound(Random);
            Expect(arm.Bullets == 6, $"Bullet Load reloads ARM to MaxBullets ({arm.Bullets})");
            Expect(r1.Hp > 1 && r2.Hp > 1, $"Mega Berry heals entire living party in battle (r1={r1.Hp}/{r1.MaxHp}, r2={r2.Hp}/{r2.MaxHp})");
            itemBattle.Command(p1, new BattleCommand(BattleCommandKind.Item, p1, BattleState.LuckyCardItem));
            itemBattle.Command(p2, new BattleCommand(BattleCommandKind.Defend));
            itemBattle.PlayRound(Random);
            int remaining = itemBattle.Enemies.Count(e => !e.Fled);
            itemBattle.Enemies[0].Record.Hp = 0; itemBattle.Enemies[1].Record.Hp = 0;
            Expect(itemBattle.LuckyCardUsed && itemBattle.Rewards.Exp == koboldUnit.Exp * remaining * 2 && itemBattle.Rewards.Gella == koboldUnit.Gella * remaining * 2,
                $"Lucky Card doubles battle EXP ({itemBattle.Rewards.Exp}) and Gella ({itemBattle.Rewards.Gella})");

            // Offensive thrown items (48 Stone, skill 177 -> formula 59 fixed 100) and elemental gems (58 Fire Rage, skill 17 -> formula 36 Fire).
            Expect(items.BattleSkill(48) == 177 && items.BattleSkill(58) == 17,
                $"ItemStats.BattleSkill reads retail +0x16 (Stone={items.BattleSkill(48)}, Fire Rage={items.BattleSkill(58)}, 0x800B8AC0)");
            var atkCounts = (int[])data.ItemCounts.Clone();
            atkCounts[48] = 1; // Stone
            atkCounts[58] = 1; // Fire Rage (Fire 0x04)
            var atkBattle = new BattleState([p1, p2], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true, atkCounts, items);
            atkBattle.Enemies[0].Record.MaxHp = atkBattle.Enemies[0].Record.Hp = 1000;
            atkBattle.Enemies[1].Record.MaxHp = atkBattle.Enemies[1].Record.Hp = 1000;
            Expect(atkBattle.Usable(48) && atkBattle.Usable(58), "Stone (48) and Fire Rage (58) are usable in battle");
            atkBattle.Command(p1, new BattleCommand(BattleCommandKind.Item, atkBattle.Enemies[0], 48));
            atkBattle.Command(p2, new BattleCommand(BattleCommandKind.Item, atkBattle.Enemies[1], 58));
            atkBattle.PlayRound(Random);
            int stoneDmg = 1000 - atkBattle.Enemies[0].Record.Hp;
            int fireGemDmg = 1000 - atkBattle.Enemies[1].Record.Hp;
            Expect(stoneDmg is >= 100 and <= 111 && fireGemDmg > 0,
                $"Stone deals formula 59 fixed 100..111 ({stoneDmg}) and Fire Rage deals formula 36 Fire magic damage ({fireGemDmg})");

            // All 64 BattleSpells have clean retail names (including Tim's Medium spells 32..63) and accurate targeting.
            Expect(content.Spells[32].Name == "Rock Bolt" && content.Spells[51].Name == "TurnUndead"
                && content.Spells[52].Name == "Arcana 13" && content.Spells[60].Name == "Wolf Fang"
                && content.Spells[61].Name == "Last Fang" && content.Spells[63].Name == "Defencer",
                $"BattleSpells 32..63 names decoded cleanly ({content.Spells[32].Name}, {content.Spells[51].Name}, {content.Spells[61].Name})");
            Expect(content.Spells[60].OnEnemy && content.Spells[61].OnEnemy && content.Spells[33].IsMultiTarget
                && content.Spells[50].IsMultiTarget && content.Spells[63].IsSelf,
                "BattleSpell targeting reflects TargetClass for physical, AoE, and self spells");

            // Might Body (29, formula 77) raises all 4 stats (Atp, Dfp, Sor, Mgr); TurnUndead (51, formula 73),
            // Wolf Fang (60, formula 30), Last Fang (61, formula 30), Goldhammer (58, formula 37 double Gella),
            // Graviton (33, AoE enemy), First Aid (50, AoE ally), and Life Drain (formula 78) resolve cleanly.
            var spRec1 = FieldCharacter.Begin(2, data.Levels[2], data.EquipmentOf(2), data.ToolsOf(2), growth, items, Random);
            var spRec2 = FieldCharacter.Begin(0, data.Levels[0], data.EquipmentOf(0), data.ToolsOf(0), growth, items, Random);
            spRec1.Fp = FieldCharacter.MaxFp; spRec2.Fp = FieldCharacter.MaxFp;
            spRec1.Hp = 10; spRec2.Hp = 10;
            var sp1 = new Combatant { Side = BattleSide.Party, Record = spRec1, Name = "Lilka", Unit = 2, Character = 2, Spells = [content.Spells[33]] };
            var sp2 = new Combatant { Side = BattleSide.Party, Record = spRec2, Name = "Ashley", Unit = 0, Character = 0, Spells = [content.Spells[50]] };
            var spBattle = new BattleState([sp1, sp2], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            spBattle.Enemies[0].Record.MaxHp = spBattle.Enemies[0].Record.Hp = 1000;
            spBattle.Enemies[1].Record.MaxHp = spBattle.Enemies[1].Record.Hp = 1000;
            spRec1.Stats[FieldCharacter.Atp].Middle = 30; spRec1.Stats[FieldCharacter.Dfp].Middle = 30;
            spRec1.Stats[FieldCharacter.Sor].Middle = 30; spRec1.Stats[FieldCharacter.Mgr].Middle = 30;
            spRec1.Refresh();
            int mbAtp = spRec1.Stats[FieldCharacter.Atp].Current, mbDfp = spRec1.Stats[FieldCharacter.Dfp].Current,
                mbSor = spRec1.Stats[FieldCharacter.Sor].Current, mbMgr = spRec1.Stats[FieldCharacter.Mgr].Current;
            spBattle.Cast(sp1, content.Spells[29], sp1, Random, evs); // Might Body
            Expect(spRec1.Stats[FieldCharacter.Atp].Current == mbAtp + 3 && spRec1.Stats[FieldCharacter.Dfp].Current == mbDfp + 3
                && spRec1.Stats[FieldCharacter.Sor].Current == mbSor + 3 && spRec1.Stats[FieldCharacter.Mgr].Current == mbMgr + 3,
                "Might Body (formula 77) raises ATP, DFP, SOR, and MGR by Middle / 10");
            spBattle.Command(sp1, new BattleCommand(BattleCommandKind.Cast, spBattle.Enemies[0], Spell: content.Spells[33])); // Graviton (AoE)
            spBattle.Command(sp2, new BattleCommand(BattleCommandKind.Cast, sp2, Spell: content.Spells[50])); // First Aid (AoE ally)
            spBattle.PlayRound(Random);
            Expect(spBattle.Enemies[0].Record.Hp < 1000 && spBattle.Enemies[1].Record.Hp < 1000,
                $"Graviton (TargetClass 3) damages all enemies ({spBattle.Enemies[0].Record.Hp}, {spBattle.Enemies[1].Record.Hp})");
            Expect(spRec1.Hp > 10 && spRec2.Hp > 10, $"First Aid (TargetClass 4) heals all living allies ({spRec1.Hp}, {spRec2.Hp})");
            spRec1.Fp = FieldCharacter.MaxFp; spRec2.Fp = FieldCharacter.MaxFp;
            spBattle.Cast(sp2, content.Spells[60], spBattle.Enemies[0], Random, evs); // Wolf Fang (formula 30)
            spBattle.Cast(sp2, content.Spells[61], spBattle.Enemies[0], Random, evs); // Last Fang (formula 30)
            spBattle.Cast(sp1, content.Spells[58], spBattle.Enemies[0], Random, evs); // Goldhammer (formula 37)
            Expect(spBattle.GoldhammerUsed, "Goldhammer (formula 37) sets GoldhammerUsed double-Gella flag");
            evs.Clear();
            spBattle.Cast(sp1, content.Spells[51], spBattle.Enemies[0], Random, evs); // TurnUndead (formula 73, HitClass 0x04)
            Expect(spBattle.Enemies[0].Alive && evs.Any(e => e.Kind == BattleEventKind.Missed),
                "TurnUndead (formula 73, HitClass 0x04) misses non-undead Kobold (Kind 0x01, 0x800AA72C)");
            BattleUnit? undeadUnit = null;
            for (int u = 12; u < 350 && undeadUnit == null; u++)
            {
                try { var cand = BattleUnit.Decode(content.Battle, u); if (cand.Kind == 0x04) undeadUnit = cand; }
                catch (Exception) { }
            }
            Expect(undeadUnit != null, "BATL.BIN holds a pure undead enemy (Kind 0x04)");
            var undeadBattle = new BattleState([sp1], [undeadUnit!], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            spRec1.Fp = FieldCharacter.MaxFp;
            undeadBattle.Cast(sp1, content.Spells[51], undeadBattle.Enemies[0], Random, evs);
            Expect(!undeadBattle.Enemies[0].Alive, $"TurnUndead (formula 73) defeats undead enemy ({undeadUnit!.Name}, Kind 0x{undeadUnit.Kind:X2})");
            spRec1.Hp = 10; spRec1.Fp = FieldCharacter.MaxFp;
            var lifeDrainSpell = content.Spells[74]; // Life Drain (formula 78)
            spBattle.Cast(sp1, lifeDrainSpell, spBattle.Enemies[1], Random, evs);
            Expect(spRec1.Hp > 10, $"Life Drain (formula 78) heals caster ({spRec1.Hp})");

            // Kanon Bionics (formula 34: Left Edge 66), Marivel Red Magic (Erg Phasor 100, Anti-Magic 95,
            // GellaCrazy 103, Canceller 105, Air Guard 108), and Knight Blazer powers (Banisher 111, Last Burst 115).
            spBattle.Enemies[1].Record.Hp = 1000;
            spRec1.Fp = FieldCharacter.MaxFp; spRec2.Fp = FieldCharacter.MaxFp;
            spBattle.Cast(sp2, content.Spells[66], spBattle.Enemies[1], Random, evs); // Left Edge (formula 34)
            // Erg Phasor (formula 42, 0x800A4DBC): 100% HP gets mult 3, 51..99% HP gets mult 1.
            spRec1.Hp = spRec1.MaxHp; spBattle.Enemies[1].Record.Hp = 1000;
            spBattle.Cast(sp1, content.Spells[100], spBattle.Enemies[1], () => 0, evs);
            int ergFull = 1000 - spBattle.Enemies[1].Record.Hp;
            spRec1.Hp = spRec1.MaxHp * 3 / 4; spBattle.Enemies[1].Record.Hp = 1000; spRec1.Fp = FieldCharacter.MaxFp;
            spBattle.Cast(sp1, content.Spells[100], spBattle.Enemies[1], () => 0, evs);
            int ergMid = 1000 - spBattle.Enemies[1].Record.Hp;
            Expect(ergFull > ergMid, $"Erg Phasor (formula 42) deals higher damage at 100% HP (mult 3) than 75% HP (mult 1) ({ergFull} > {ergMid}, 0x800A4DBC)");
            // GellaCrazy (formula 55, 0x800A5448 + 0x800AAB28): deals -(PartyGella % 10000) and spends the remainder.
            spBattle.PartyGella = 10345; spBattle.Enemies[1].Record.Hp = 1000; spRec1.Fp = FieldCharacter.MaxFp;
            spBattle.Cast(sp1, content.Spells[103], spBattle.Enemies[1], () => 0, evs);
            Expect(1000 - spBattle.Enemies[1].Record.Hp == 345 && spBattle.PartyGella == 10000,
                $"GellaCrazy (formula 55) deals PartyGella % 10000 ({1000 - spBattle.Enemies[1].Record.Hp}) and spends remainder (Gella={spBattle.PartyGella}, 0x800A5448)");
            // Enemy formula 55 (GellaCrazy, skill 119, 0x800A5488) & formula 58 (Gella Eater, skill 431, 0x800A5690).
            spRec1.MaxHp = 500; spRec1.Hp = 500; spRec2.MaxHp = 500; spRec2.Hp = 500;
            spBattle.Enemies[0].Record.Hp = 500; spBattle.Enemies[1].Record.Hp = 500;
            spBattle.Perform(spBattle.Enemies[0], 119, 0, () => 0, evs); // enemy GellaCrazy: 2 Kobolds * 16 Gella = 32
            Expect(500 - spRec1.Hp == 32 && 500 - spRec2.Hp == 32,
                $"Enemy GellaCrazy (formula 55) deals living enemies' Gella sum % 10000 ({500 - spRec1.Hp}, {500 - spRec2.Hp}, 0x800A5488)");
            spBattle.PartyGella = 500;
            spBattle.Perform(spBattle.Enemies[0], 431, 0, () => 0, evs); // Gella Eater (power 10 -> 10% = 50)
            Expect(spBattle.PartyGella == 450, $"Gella Eater (formula 58) steals 10% of PartyGella ({spBattle.PartyGella} == 450, 0x800A5690)");
            spBattle.PartyGella = 5;
            spBattle.Perform(spBattle.Enemies[0], 431, 0, () => 0, evs); // < 10 Gella -> steals all 5
            Expect(spBattle.PartyGella == 0, $"Gella Eater (formula 58) steals all remaining Gella when < 10 ({spBattle.PartyGella} == 0, 0x800A572C)");
            // Live Elemental Gear (0x800A2EA8): equipping Fire Ring (0x4D) mid-battle halves incoming Flame damage.
            spRec2.Equip(1, -1, items); spRec2.MaxHp = 500; spRec2.Hp = 500; spRec1.Fp = FieldCharacter.MaxFp;
            spBattle.Cast(sp1, content.Spells[1], sp2, () => 0, evs); // Flame (fire 0x04)
            int flamePlain = 500 - spRec2.Hp;
            spRec2.Equip(1, 0x4D, items); spRec2.Hp = 500; spRec1.Fp = FieldCharacter.MaxFp;
            spBattle.Cast(sp1, content.Spells[1], sp2, () => 0, evs);
            int flameRing = 500 - spRec2.Hp;
            Expect(flamePlain > 0 && flameRing == flamePlain / 2,
                $"Fire Ring (0x4D) equipped mid-battle halves Flame damage ({flameRing} == {flamePlain / 2}, 0x800A2EA8)");
            spRec2.Equip(1, -1, items);
            spBattle.Cast(sp1, content.Spells[105], spBattle.Enemies[1], Random, evs); // Canceller (formula 127)
            Expect(spBattle.Enemies[1].Record.Hp < 1000, "Kanon Bionics, Erg Phasor, GellaCrazy, and Canceller damage target");
            spBattle.Cast(sp1, content.Spells[108], sp1, Random, evs); // Air Guard (formula 25)
            spBattle.Cast(sp1, content.Spells[95], sp1, Random, evs); // Anti-Magic (formula 68)
            Expect(spRec1.Stats[FieldCharacter.Atp].Current == mbAtp && spRec1.Stats[FieldCharacter.Sor].Current == mbSor,
                "Anti-Magic (formula 68) clears all stat shifts");
            spRec1.Fp = FieldCharacter.MaxFp; spRec1.Hp = spRec1.MaxHp;
            spBattle.Cast(sp1, content.Spells[111], spBattle.Enemies[1], Random, evs); // Banisher (formula 101)
            spBattle.Cast(sp1, content.Spells[115], spBattle.Enemies[1], Random, evs); // Last Burst (formula 102)
            Expect(spRec1.Fp == 0 && spRec1.Hp == 1, $"Last Burst (formula 102) drains caster to 0 FP and 1 HP ({spRec1.Fp}, {spRec1.Hp})");

            // Retail Guardian/technique formulas: 38 (Lucky Shot), 130 (Power Charge), 131 (Aiming), 135 (Force Charge).
            spRec1.Hp = spRec1.MaxHp; spRec1.Fp = 100;
            int chargeBefore = sp1.Charge;
            spBattle.Enemies[0].Record.Hp = 500;
            spBattle.Perform(sp1, 166, 0, () => 0, evs); // Power Charge (formula 130)
            Expect(sp1.Charge == chargeBefore + 1, $"Power Charge (formula 130) increments Charge ({sp1.Charge} == {chargeBefore + 1}, 0x800A8554)");
            spBattle.Perform(sp1, 175, 0, () => 0, evs); // Force Charge (formula 135, power 25 -> +250 tenths)
            Expect(spRec1.Fp == 350, $"Force Charge (formula 135) adds +250 tenths FP via SetFp ({spRec1.Fp} == 350, 0x800A8810)");
            spRec2.Stats[FieldCharacter.Atp].Base = 50; spRec2.Refresh();
            spBattle.Enemies[0].Record.Hp = 500;
            spBattle.Perform(sp2, 168, 0, () => 0, evs); // Aiming (formula 131)
            Expect(spBattle.Enemies[0].Record.Hp < 500, $"Aiming (formula 131) deals physical damage scaled by 100-Stat7 ({500 - spBattle.Enemies[0].Record.Hp}, 0x800A8570)");
            spBattle.Perform(sp1, 209, 0, () => 0, evs); // Lucky Shot (formula 38)
            spBattle.Enemies[0].Record.Hp = 0;
            Expect(spBattle.LuckyShotUsed && spBattle.RollDrops(() => 99).Count > 0 && !spBattle.LuckyShotUsed,
                "Lucky Shot (formula 38) guarantees item drop even when random() % 100 == 99 (0x800A4BC8 + 0x800A3500)");

            // Retail formulas 27 (Bullet Charge), 50 (Branch Zap), 56 (Impulse), 74 (recoil physical).
            spBattle.Enemies[0].Record.Hp = 500; spBattle.Enemies[1].Record.Hp = 500;
            spBattle.Perform(sp2, 174, 0, () => 0, evs); // Branch Zap (formula 50)
            Expect(spBattle.Enemies[0].Record.Hp < 500 || spBattle.Enemies[1].Record.Hp < 500, "Branch Zap (formula 50) deals split physical damage (0x800A517C)");
            spRec1.Fp = 200; spRec2.Fp = 200;
            spBattle.Enemies[0].Record.Hp = 500; spBattle.Enemies[1].Record.Hp = 500;
            spBattle.Perform(sp1, 156, 0, () => 0, evs); // Impulse (formula 56)
            Expect(spBattle.Enemies[0].Record.Hp < 500 || spBattle.Enemies[1].Record.Hp < 500, "Impulse (formula 56) deals party-FP-scaled damage (0x800A559C)");
            spRec2.MaxHp = 500; spRec2.Hp = 500; spBattle.Enemies[0].Record.Hp = 500;
            spBattle.Perform(sp2, 169, 0, () => 0, evs); // formula 74 recoil
            Expect(spRec2.Hp < 500, $"Formula 74 applies ATP*power/10-DFP damage to attacker ({500 - spRec2.Hp}, 0x800A6044)");
            var armSp = new BattleArm { Record = 112, Name = "Bayonet", Power = 10, Action = 0, Bullets = 0, MaxBullets = 6 };
            var armedFighter = new Combatant { Side = BattleSide.Party, Record = spRec2, Name = "Ashley", Unit = 0, Character = 0, Arms = [armSp] };
            var armBattle = new BattleState([armedFighter], [koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            armBattle.Perform(armedFighter, 266, 0, () => 0, evs); // Bullet Charge (formula 27)
            Expect(armSp.Bullets == 6, $"Bullet Charge (formula 27) reloads ARM to max ({armSp.Bullets} == 6, 0x800A462C)");

            // Retail formulas 41 (Sacrifice a2), 51 (Incur My Wrath), 76 (Negative Flare), 121 (High-Speed Edge).
            var f51Battle = new BattleState([sp1, sp2], [koboldUnit, koboldUnit], content.BattleActions, content.Executable, canFlee: true,
                (int[])data.ItemCounts.Clone(), items);
            spRec1.MaxHp = 500; spRec1.Hp = 500; spRec1.Status = 0;
            spRec2.MaxHp = 500; spRec2.Hp = 500; spRec2.Status = 0x8000; // DeathShield -> magic fallback
            f51Battle.Enemies[0].Record.MaxHp = 500; f51Battle.Enemies[0].Record.Hp = 500;
            f51Battle.Enemies[0].Record.Stats[FieldCharacter.Sor].Middle = 20; f51Battle.Enemies[0].Record.Stats[FieldCharacter.Res].Middle = 20; f51Battle.Enemies[0].Record.Refresh();
            f51Battle.Perform(f51Battle.Enemies[0], 313, 0, () => 0, evs); // Incur My Wrath (formula 51, AoE): kills sp1, magic-damages sp2 (DeathShield)
            Expect(!sp1.Alive && sp2.Alive && spRec2.Hp < 500,
                $"Incur My Wrath (formula 51) kills unprotected target and falls back to magic damage on DeathShield (sp1.Alive={sp1.Alive}, sp2.Hp={spRec2.Hp}, 0x800A5274)");
            spRec1.Hp = 500; spRec1.Status = 0; spRec2.Hp = 500; spRec2.Status = 0;
            int nfAtp1 = spRec1.Stats[FieldCharacter.Atp].Current, nfAtp2 = spRec2.Stats[FieldCharacter.Atp].Current;
            f51Battle.Cast(sp1, content.Spells[29], sp1, Random, evs); // Might Body stat shifts
            f51Battle.Cast(sp1, content.Spells[29], sp2, Random, evs);
            f51Battle.Perform(f51Battle.Enemies[0], 315, 0, () => 0, evs); // Negative Flare (formula 76)
            Expect((spRec1.Stats[FieldCharacter.Atp].Current == nfAtp1 && spRec1.Hp < 500) || (spRec2.Stats[FieldCharacter.Atp].Current == nfAtp2 && spRec2.Hp < 500),
                "Negative Flare (formula 76) clears target stat bonuses and deals magic damage (0x800A60BC)");
            spRec1.Hp = 500; spRec2.Hp = 500;
            f51Battle.Perform(f51Battle.Enemies[0], 510, 0, () => 0, evs); // High-Speed Edge (formula 121)
            Expect(spRec1.Hp < 500 || spRec2.Hp < 500, "High-Speed Edge (formula 121) deals speed-ratio magic damage (0x800A7DE0)");
            spRec1.Hp = 500; spRec2.Hp = 100; f51Battle.Enemies[0].Record.Hp = 500; f51Battle.Enemies[1].Record.Hp = 500;
            f51Battle.Perform(sp1, 112, 0, () => 0, evs); // Sacrifice (formula 40 sacrifices sp2 + formula 41 follow-up on enemies)
            Expect(f51Battle.Enemies[0].Record.Hp < 500 || f51Battle.Enemies[1].Record.Hp < 500, "Sacrifice (formulas 40 + 41) executes follow-up magic strike (0x800A4CF4)");
            Expect(f51Battle.UnbuiltFormulas.Count == 0 && spBattle.UnbuiltFormulas.Count == 0, $"All tested formulas are built ({f51Battle.UnbuiltFormulas.Count + spBattle.UnbuiltFormulas.Count} unbuilt)");
        }
    }
}
