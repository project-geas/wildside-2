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

        // The retail's data: Hi-Revive and bolt use the missing HP formula, the Critical Heal (the pair of Heal and
        // Hi-Heal) uses it too and reaches every member, and Access's action is the empty formula.
        var revive = spells[24]; var bolt = spells[55]; var heal = spells[7]; var hiHeal = spells[23];
        int critical = BattleState.FirstCombination + 7;
        Expect(revive.Name == "Hi-Revive" && bolt.Name == "bolt" && heal.Name == "Heal" && hiHeal.Name == "Hi-Heal"
            && content.BattleActions[revive.Action] is { Formula: BattleState.MissingHpFormula }
            && content.BattleActions[bolt.Action] is { Formula: BattleState.MissingHpFormula }
            && content.BattleActions[content.BattleActions.SkillAction(critical)] is { Formula: BattleState.MissingHpFormula, TargetClass: 4 }
            && content.BattleActions[content.BattleActions.SkillAction(0x87)] is { Formula: BattleState.EmptyFormula },
            "Hi-Revive, bolt and the Critical Heal use the missing HP formula; Access's action is the empty one");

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
    }
}
