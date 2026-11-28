// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// The ARMs of the installed WILDARM2.EXE: sixteen records, Ashley's 0–7 (ShotWeapon … RisingNova) and Brad's 8–15
/// (Bazooka … EZ Missile). Each is skill entry <c>record</c> of the skill table (<see cref="BattleSpells.SkillAddress"/>:
/// the battle action, all formula 44 with power 9), a name of the sixteen packed from <see cref="NameAddress"/>, and four
/// bytes at <see cref="TableAddress"/>: the power (u16), the HIT and the base bullets. The power rises
/// with the ARM's first upgrade level by the ten u16 steps of the record's row at <see cref="PowerStepAddress"/>.
/// </summary>
/// <remarks>
/// Read from the executable's code (the user's allowed last resort): the bullets' maximum (0x8009AC00) is the base
/// plus the roster entry's fourth upgrade level, at most 9; the power (0x8009AAE0) is the base plus the step of the
/// first level; formula 44 (0x800A4EB4) is the target's DFP less the attacker's level × 15 and the power × the action's
/// power × 10 / 10; a shot takes one bullet (0x800AB4D8); a new game (0x80055418) gives each roster PC0.BIN's list
/// (sections 6 and 7: Ashley and Brad hold ARM 0 each) with full bullets.
/// </remarks>
public sealed class BattleArms
{
    public const uint TableAddress = 0x800246A0, PowerStepAddress = 0x800246E4, NameAddress = 0x8001A5CC;
    public const int Count = 16, PerCharacter = 8, Levels = 10, Formula = 44;

    private readonly byte[] _table, _steps, _skills;
    private readonly string[] _names;

    private BattleArms(byte[] table, byte[] steps, byte[] skills, string[] names) { _table = table; _steps = steps; _skills = skills; _names = names; }

    public static BattleArms Read(byte[] executable)
    {
        var names = new string[Count];
        uint at = NameAddress;
        for (int i = 0; i < Count; i++)
        {
            var bytes = GameExecutable.From(executable, at);
            int end = bytes.IndexOf((byte)0);
            names[i] = Encoding.ASCII.GetString(bytes[..end]);
            at += (uint)end + 1;
        }
        if (names[0] != "ShotWeapon" || names[PerCharacter] != "Bazooka") throw new System.IO.InvalidDataException("WILDARM2.EXE does not hold the retail ARMs.");
        return new BattleArms(GameExecutable.At(executable, TableAddress, 4 * Count).ToArray(),
            GameExecutable.At(executable, PowerStepAddress, 2 * Levels * Count).ToArray(),
            GameExecutable.At(executable, BattleSpells.SkillAddress, BattleSpells.SkillSize * Count).ToArray(), names);
    }

    public string Name(int record) => _names[Check(record)];

    /// <summary>The battle action ARM <paramref name="record"/> performs (skill entry <paramref name="record"/>'s first word).</summary>
    public int Action(int record) => BitConverter.ToUInt16(_skills, BattleSpells.SkillSize * Check(record));

    /// <summary>The base bullets of ARM <paramref name="record"/>.</summary>
    public int Bullets(int record) => _table[4 * Check(record) + 3];

    /// <summary>The power of ARM <paramref name="record"/> at first upgrade level <paramref name="level"/> (capped at 9).</summary>
    public int Power(int record, int level) =>
        BitConverter.ToUInt16(_table, 4 * Check(record)) + BitConverter.ToUInt16(_steps, 2 * (Levels * record + Math.Clamp(level, 0, Levels - 1)));

    /// <summary>The HIT of ARM <paramref name="record"/> at second upgrade level <paramref name="level"/> (0x8009AB80):
    /// the table's third byte plus twice the level, capped at 9.</summary>
    public int Accuracy(int record, int level) => _table[4 * Check(record) + 2] + 2 * Math.Clamp(level, 0, 9);

    private static int Check(int record) => (uint)record < Count ? record : throw new ArgumentOutOfRangeException(nameof(record), $"There is no ARM {record}.");
}
