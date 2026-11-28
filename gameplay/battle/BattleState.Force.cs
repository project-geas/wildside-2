// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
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
/// others (Accelerator, Mystic, Combine, Access, ARM x 2, Extend, DualCast) are not built.</para>
/// <para>What a force use costs is not established: the gate is read, but no routine found spends FP for it. Here it
/// spends the 25 × (k + 1) FP the gate asks for (inferred).</para>
/// </remarks>
public sealed partial class BattleState
{
    public const uint ForceTable = 0x800245AC, ForceModes = 0x800EC150;
    public const int LockOnSkill = 0x88, BoostSkill = 0x8B, FullClipSkill = 0x86, ForceAbilities = 4;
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
    public static bool ForceBuilt(int skill) => skill is LockOnSkill or BoostSkill or FullClipSkill;

    /// <summary>Whether <paramref name="member"/> may use its force ability <paramref name="k"/> now (see the remarks).</summary>
    public bool CanForce(Combatant member, int k)
    {
        if (member.Character < 0 || (uint)k >= ForceAbilities || ForceSkills(member.Character)[k] < 0) return false;
        bool learned = k == 0 || (member.Record.Mark >> (28 + k) & 1) != 0;
        return learned && member.Record.Fp / 10 >= ForceCost(k) && !PowersBlocked(member);
    }

    /// <summary>The FP force ability <paramref name="k"/> asks for (25, 50, 75, 100).</summary>
    public static int ForceCost(int k) => 25 * (k + 1);

    /// <summary>The force ability's own action: its FP spent and its name shown.</summary>
    private void Force(Combatant member, int skill, List<BattleEvent> events)
    {
        int k = member.Character < 0 ? -1 : Array.IndexOf(ForceSkills(member.Character), skill);
        if (k >= 0) member.Record.Fp = Math.Max(0, member.Record.Fp - ForceCost(k) * 10);
        events.Add(new BattleEvent(BattleEventKind.Ability, member, member, 0, (int)BattleAbilityResult.Used, skill));
    }

    private void ReadForce(ReadOnlySpan<byte> executable) => _forceTable = GameExecutable.At(executable, ForceTable, 12 * ForceRecord).ToArray();
}
