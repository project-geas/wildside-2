// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>One spell: its name, the battle action it performs, its FP cost in tenths, its skill flags and its target class.</summary>
public readonly record struct BattleSpell(int Number, string Name, int Action, int FpCost, int Flags, int TargetClass = 0)
{
    /// <summary>Whether the spell targets enemies (target class 1, 3 or 5, or skill flag 0x20).</summary>
    public bool OnEnemy => TargetClass is 1 or 3 or 5 || (Flags & 0x20) != 0;

    /// <summary>Whether the spell naturally reaches all enemies (3, 5) or all allies (4).</summary>
    public bool IsMultiTarget => TargetClass is 3 or 4 or 5;

    /// <summary>Whether the spell targets only its caster (target class 6).</summary>
    public bool IsSelf => TargetClass == 6;
}

/// <summary>
/// The spells of the installed WILDARM2.EXE. Spell n's name comes from <see cref="BattleActions.SkillNameTable"/> at
/// index <see cref="FirstSkill"/> + n (covering both Lilka's 32 Crest spells 0..31 and Tim's 32 Medium spells 32..63);
/// its skill is entry 16 + n of the 8-byte table at <see cref="SkillAddress"/>: the battle action (u16), a word of -1,
/// the FP cost in tenths (u16) and flags (u16).
/// </summary>
/// <remarks>
/// Read from the data and the executable's code (the user's allowed last resort): the new-game routine 0x80055418 copies
/// PC0.BIN section 8 to the party's spell list (G+0x864), which holds 1, 5 and 7 at a new game: Flame, Freeze and Heal,
/// skill entries 17, 21 and 23, actions 19, 23 and 25, costs 12, 12 and 5 FP, as the footage's spell window lists them
/// (Lilka's prologue, longplay 4620 s: "Flame FP 12, Freeze FP 12, Heal FP 5").
/// </remarks>
public sealed class BattleSpells
{
    public const uint NameAddress = 0x8001A671, SkillAddress = 0x80022B1C;
    public const int NameSize = 21, SkillSize = 8, FirstSkill = 16, Count = 116;

    private readonly byte[] _executable;

    private BattleSpells(byte[] executable) => _executable = executable;

    /// <summary>The spells of the installed WILDARM2.EXE.</summary>
    public static BattleSpells Read(byte[] executable)
    {
        var spells = new BattleSpells(executable);
        if (spells[1].Name != "Flame" || spells[7].Name != "Heal")
            throw new System.IO.InvalidDataException("WILDARM2.EXE does not hold the retail spell table.");
        return spells;
    }

    /// <summary>Spell <paramref name="number"/>.</summary>
    public BattleSpell this[int number]
    {
        get
        {
            if ((uint)number >= Count) throw new ArgumentOutOfRangeException(nameof(number), $"There is no spell {number}.");
            int skillIndex = FirstSkill + number;
            var nameBytes = GameExecutable.From(_executable, BitConverter.ToUInt32(
                GameExecutable.At(_executable, BattleActions.SkillNameTable + 4u * (uint)skillIndex, 4)));
            int end = nameBytes.IndexOf((byte)0);
            var skill = GameExecutable.At(_executable, SkillAddress + (uint)(SkillSize * skillIndex), SkillSize);
            int action = BitConverter.ToUInt16(skill);
            int targetClass = GameExecutable.At(_executable, BattleActions.TableAddress + (uint)(action * BattleActions.RecordSize) + 0x12, 1)[0] & 0xF;
            return new BattleSpell(number, Encoding.Latin1.GetString(end < 0 ? nameBytes : nameBytes[..end]).TrimEnd(),
                action, BitConverter.ToUInt16(skill[4..]), BitConverter.ToUInt16(skill[6..]), targetClass);
        }
    }

    /// <summary>Spell <paramref name="number"/>'s retail help line from <see cref="BattleActions.SkillHelpTable"/>.</summary>
    public string Help(int number)
    {
        if ((uint)number >= Count) return "";
        var bytes = GameExecutable.From(_executable, BitConverter.ToUInt32(
            GameExecutable.At(_executable, BattleActions.SkillHelpTable + 4u * (uint)(FirstSkill + number), 4)));
        int end = bytes.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]).TrimEnd();
    }
}
