// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>One spell: its name, the battle action it performs, its FP cost in tenths and its skill flags.</summary>
public readonly record struct BattleSpell(int Number, string Name, int Action, int FpCost, int Flags)
{
    /// <summary>Whether the spell is cast on an enemy (skill flag 0x20: Flame and Freeze hold 0x29, Heal 0x09).</summary>
    public bool OnEnemy => (Flags & 0x20) != 0;
}

/// <summary>
/// The spells of the installed WILDARM2.EXE. Spell n's name is the 21-byte entry n of the table at
/// <see cref="NameAddress"/> (zero-terminated, padded with spaces); its skill is entry 16 + n of the 8-byte table at
/// <see cref="SkillAddress"/>: the battle action (u16), a word of -1, the FP cost in tenths (u16) and flags (u16).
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
    public const int NameSize = 21, SkillSize = 8, FirstSkill = 16, Count = 64;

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
            var name = GameExecutable.At(_executable, NameAddress + (uint)(NameSize * number), NameSize);
            int end = name.IndexOf((byte)0);
            var skill = GameExecutable.At(_executable, SkillAddress + (uint)(SkillSize * (FirstSkill + number)), SkillSize);
            return new BattleSpell(number, Encoding.Latin1.GetString(end < 0 ? name : name[..end]).TrimEnd(),
                BitConverter.ToUInt16(skill), BitConverter.ToUInt16(skill[4..]), BitConverter.ToUInt16(skill[6..]));
        }
    }
}
