// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>One battle action's record: the formula that resolves it, its power and its elements (+0x0D, a bit set: Flame 4,
/// Freeze 0x20, the plain Attack none; <see cref="BattleElements"/>).</summary>
/// <paramref name="TargetClass"/>: record +0x12's low nibble, the side and number of targets an enemy's use picks (1 one
/// fighter of the other side, 6 the user; 0x800D029C).
/// <paramref name="Inflicts"/> and <paramref name="Cures"/>: the statuses the action gives and takes away (record +0x00
/// and +0x04), each drawn against <paramref name="StatusChance"/> (+0x13) percent (0x800A9A14).
/// <paramref name="HitClass"/>: record +0x08, the hit routine's class bits (0x800AA4F0; 0x40 an instant death, which
/// Down Guard resists).
public readonly record struct BattleAction(int Id, int Formula, int Power, int Elements = 0, int TargetClass = 1, int Inflicts = 0, int Cures = 0, int StatusChance = 0,
    int HitClass = 0, int Effect = 0xFFFF)
{
    /// <summary>The action's effect group (+0x0E, its effect number / 100; −1 for none, 0xFFFF or 0xFFFE; 0x800B02C4).</summary>
    public int EffectGroup => Effect is 0xFFFF or 0xFFFE ? -1 : Effect / 100;
}

/// <summary>
/// The battle actions in the installed WILDARM2.EXE: records of <see cref="RecordSize"/> bytes at
/// <see cref="TableAddress"/>, an action's id indexing them. Byte +0x0B is the formula (an index into the executable's
/// 137 formula routines) and byte +0x0C the power, which the resolver multiplies by 10.
/// </summary>
/// <remarks>Established from the executable's code (the user's allowed last resort): the action resolver 0x800AAA28 reads
/// both bytes and calls the formula through the table at 0x800EC528. Action 0, the plain Attack, is formula 30 with
/// power 2 (<see cref="Attack"/>). The table's length is not established, so records are read on demand.</remarks>
public sealed class BattleActions
{
    public const uint TableAddress = 0x80020304;
    public const int RecordSize = 20;
    /// <summary>The plain Attack's id, and the formula it uses (damage from ATP against DFP).</summary>
    public const int Attack = 0, PhysicalFormula = 30;

    private readonly byte[] _executable;

    private BattleActions(byte[] executable) => _executable = executable;

    /// <summary>The actions of the installed WILDARM2.EXE.</summary>
    public static BattleActions Read(byte[] executable)
    {
        var actions = new BattleActions(executable);
        if (actions[Attack] is not { Formula: PhysicalFormula, Power: 2 })
            throw new System.IO.InvalidDataException("WILDARM2.EXE's battle action table does not hold the retail Attack.");
        return actions;
    }

    /// <summary>The battle's abilities (skills) by number: the skill table (<see cref="BattleSpells.SkillAddress"/>, the
    /// action in its first half-word) and their names through the pointer table at <see cref="SkillNameTable"/>. A queued
    /// action names its ability (the battle's queue entry +0x0C: (Normal Attack) 0xE8, Critical 0xE9, Advanced Guard
    /// 0xD3).</summary>
    public const uint SkillNameTable = 0x80019BC8, SkillHelpTable = 0x8001C16C;
    public const int NormalAttackSkill = 0xE8, CriticalSkill = 0xE9, AdvancedGuardSkill = 0xD3;

    /// <summary>The action ability <paramref name="skill"/> performs (Critical: action 246, formula 30 at power 4).</summary>
    public int SkillAction(int skill) => BitConverter.ToInt16(GameExecutable.At(_executable, BattleSpells.SkillAddress + (uint)(BattleSpells.SkillSize * skill), 2));

    /// <summary>The second action ability <paramref name="skill"/> performs, -1 for none (the skill's second half-word).</summary>
    public int SkillSecondAction(int skill) => BitConverter.ToInt16(GameExecutable.At(_executable, BattleSpells.SkillAddress + (uint)(BattleSpells.SkillSize * skill) + 2, 2));

    /// <summary>Ability <paramref name="skill"/>'s name.</summary>
    /// <summary>A skill's FP cost in tenths (the skill table's third half-word, <see cref="BattleSpells.SkillAddress"/>).</summary>
    public int SkillCost(int skill) => BitConverter.ToUInt16(GameExecutable.At(_executable, BattleSpells.SkillAddress + (uint)(BattleSpells.SkillSize * skill) + 4, 2));

    /// <summary>A skill's flags (the skill table's fourth half-word; bit 0x10 marks learnable Red Magic for Skil Drain).</summary>
    public int SkillFlags(int skill) => BitConverter.ToUInt16(GameExecutable.At(_executable, BattleSpells.SkillAddress + (uint)(BattleSpells.SkillSize * skill) + 6, 2));

    public string SkillName(int skill)
    {
        var bytes = GameExecutable.From(_executable, BitConverter.ToUInt32(GameExecutable.At(_executable, SkillNameTable + 4u * (uint)skill, 4)));
        int end = bytes.IndexOf((byte)0);
        return System.Text.Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
    }

    /// <summary>Ability <paramref name="skill"/>'s help line (from <see cref="SkillHelpTable"/>, 0x8001C16C).</summary>
    public string SkillHelp(int skill)
    {
        var bytes = GameExecutable.From(_executable, BitConverter.ToUInt32(GameExecutable.At(_executable, SkillHelpTable + 4u * (uint)skill, 4)));
        int end = bytes.IndexOf((byte)0);
        return System.Text.Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
    }

    /// <summary>Character <paramref name="character"/>'s four force abilities (skill numbers from 0x800245AC, −1 for none).</summary>
    public int[] ForceSkills(int character)
    {
        var skills = new[] { -1, -1, -1, -1 };
        var table = GameExecutable.At(_executable, BattleState.ForceTable, 8 * 5);
        for (int at = 0; at + 5 <= table.Length; at += 5)
        {
            if (table[at] != character) continue;
            for (int k = 0; k < 4; k++) skills[k] = table[at + 1 + k] == 0xFF ? -1 : table[at + 1 + k];
            break;
        }
        return skills;
    }

    /// <summary>Action <paramref name="id"/>.</summary>
    public BattleAction this[int id]
    {
        get
        {
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id), $"There is no battle action {id}.");
            var record = GameExecutable.At(_executable, TableAddress + (uint)(id * RecordSize), RecordSize);
            return new BattleAction(id, record[0x0B], record[0x0C], record[0x0D], record[0x12] & 0xF,
                BitConverter.ToInt32(record[0x00..]), BitConverter.ToInt32(record[0x04..]), record[0x13], record[0x08], BitConverter.ToUInt16(record[0x0E..]));
        }
    }
}
