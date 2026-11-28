// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Text;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The personal skills of the installed WILDARM2.EXE: 26 skills (Cut FP Use … Petrify) with their names through the
/// pointer table at <see cref="NameTable"/>, their descriptions through <see cref="DescriptionTable"/>, and two bytes
/// each at <see cref="CostTable"/>: the PS points a level costs and a value of the skill's effect (not read here).
/// </summary>
/// <remarks>
/// Read from the executable and UTIL.OVR's skill shop (module 7, loaded at 0x80179800; the user's allowed last resort):
/// the shop lists every skill 0–25 that is offered (0x80036114 with 0x80073D98: all of them while the byte at
/// <see cref="LimitFlag"/> is 0, which nothing in the executable sets; otherwise those whose bit of the word at
/// <see cref="Withheld"/> is clear) with the character's level (<see cref="FieldCharacter.SkillLevel"/>). A skill
/// rises to level 3 when its bit of the word at <see cref="ThirdLevel"/> is set, else to 2 (0x80073D74). Buying a
/// level takes its cost from the PS points (<see cref="FieldCharacter.SkillPoints"/>).
/// Battle applies the skills (<c>BattleState</c>) whose mechanics are built.
/// </remarks>
public sealed class PersonalSkills
{
    public const uint NameTable = 0x8001962C, DescriptionTable = 0x800197C4, CostTable = 0x80019B88,
        ThirdLevel = 0x800F5E38, Withheld = 0x800F5E3C, LimitFlag = 0x800F5F34;
    public const int Count = 26;

    public string[] Names { get; }
    public string[] Descriptions { get; }
    private readonly byte[] _costs;
    private readonly uint _thirdLevel, _withheld;
    private readonly bool _limited;

    private PersonalSkills(string[] names, string[] descriptions, byte[] costs, uint thirdLevel, uint withheld, bool limited)
    {
        Names = names; Descriptions = descriptions; _costs = costs; _thirdLevel = thirdLevel; _withheld = withheld; _limited = limited;
    }

    private static string[] Table(ReadOnlySpan<byte> executable, uint table)
    {
        var text = new string[Count];
        for (int i = 0; i < Count; i++)
        {
            var bytes = GameExecutable.From(executable, BitConverter.ToUInt32(GameExecutable.At(executable, table + 4u * (uint)i, 4)));
            int end = bytes.IndexOf((byte)0);
            text[i] = Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
        }
        return text;
    }

    public static PersonalSkills Read(ReadOnlySpan<byte> executable)
    {
        var names = Table(executable, NameTable);
        if (names[0] != "Cut FP Use") throw new System.IO.InvalidDataException("WILDARM2.EXE does not hold the retail personal skills.");
        return new PersonalSkills(names, Table(executable, DescriptionTable), GameExecutable.At(executable, CostTable, 2 * Count).ToArray(),
            BitConverter.ToUInt32(GameExecutable.At(executable, ThirdLevel, 4)), BitConverter.ToUInt32(GameExecutable.At(executable, Withheld, 4)),
            GameExecutable.At(executable, LimitFlag, 1)[0] != 0);
    }

    private static int Check(int skill) => (uint)skill < Count ? skill : throw new ArgumentOutOfRangeException(nameof(skill), $"There is no personal skill {skill}.");

    /// <summary>Whether the shop offers <paramref name="skill"/>.</summary>
    public bool Offered(int skill) => !_limited || (_withheld >> Check(skill) & 1) == 0;

    /// <summary>The PS points a level of <paramref name="skill"/> costs.</summary>
    public int Cost(int skill) => _costs[2 * Check(skill)];

    /// <summary>The value of <paramref name="skill"/>'s effect (the second byte of its pair; Up HP's 10 is the percent
    /// a level adds to the HP of each level gained, 0x80074274).</summary>
    public int Value(int skill) => _costs[2 * Check(skill) + 1];

    /// <summary>The highest level <paramref name="skill"/> reaches.</summary>
    public int Maximum(int skill) => (_thirdLevel >> Check(skill) & 1) != 0 ? 3 : 2;
}
