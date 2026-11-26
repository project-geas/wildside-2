// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Field;

/// <summary>One level's growth of a character (<see cref="CharacterGrowth.Step"/>).</summary>
/// <param name="Exp">The total EXP the level needs.</param>
/// <param name="Hp">What the level adds to the maximum HP (before the abilities' percentage).</param>
/// <param name="Str">What it adds to stat 0 (STR) after the first level; <paramref name="Vit"/>, <paramref name="Sor"/>
/// and <paramref name="Res"/> likewise to stats 1, 2 and 3.</param>
public readonly record struct GrowthStep(int Exp, int Hp, int Str, int Vit, int Sor, int Res);

/// <summary>
/// The characters' level tables in the installed WILDARM2.EXE: for each of <see cref="Characters"/> characters a pointer
/// (the words at <see cref="TableAddress"/>) to <see cref="Levels"/> entries of 6 bytes, and the four stats a character
/// starts with (4 bytes each at <see cref="StartAddress"/>).
/// </summary>
/// <remarks>
/// Established from the executable's code (the user's allowed last resort): the level-up routine 0x80036A38 (which also
/// changes the luck, stat 8, from the table at <see cref="LuckAddress"/>) and the EXP
/// routine 0x80036F14. Entry n holds the total EXP level n needs (bytes 0–2, big-endian), the HP it adds (byte 3) and,
/// for n ≥ 1, the stats it adds (the low and high nibbles of bytes 4 and 5: STR, VIT, then SOR, RES); level 0 adds the
/// start stats instead. Checked against the footage: Ashley's entry 0 gives 80 HP (her first battle, 534 s) and entry 1
/// needs 15 EXP and adds 20 HP (her second level after 4 + 4 + 10 EXP, with 100 HP).
/// </remarks>
public sealed class CharacterGrowth
{
    public const uint TableAddress = 0x8001ED7C, StartAddress = 0x800EB4A8, LuckAddress = 0x800EB444;
    public const int Characters = 8, Levels = 100, EntrySize = 6;

    /// <summary>The luck changes a level after the first draws from: five rows (the luck 0–4) of 20 signed bytes.</summary>
    public const int LuckRows = 5, LuckColumns = 20;

    private readonly byte[] _entries;
    private readonly byte[] _start;
    private readonly byte[] _luck;

    private CharacterGrowth(byte[] entries, byte[] start, byte[] luck) { _entries = entries; _start = start; _luck = luck; }

    /// <summary>Reads the tables from the installed WILDARM2.EXE.</summary>
    public static CharacterGrowth Read(ReadOnlySpan<byte> executable)
    {
        var entries = new byte[Characters * Levels * EntrySize];
        for (int character = 0; character < Characters; character++)
        {
            uint table = GameExecutable.Word(executable, TableAddress + 4 * (uint)character);
            GameExecutable.At(executable, table, Levels * EntrySize).CopyTo(entries.AsSpan(character * Levels * EntrySize));
        }
        return new CharacterGrowth(entries, GameExecutable.At(executable, StartAddress, Characters * 4).ToArray(),
            GameExecutable.At(executable, LuckAddress, LuckRows * LuckColumns).ToArray());
    }

    /// <summary>The table a character number reads (0x80081CCC): 0–7 their own, 12 Brad's, any other the first.</summary>
    public static int TableOf(int character) => character == 12 ? 1 : character is >= 0 and < Characters ? character : 0;

    /// <summary>Character <paramref name="character"/>'s entry for <paramref name="level"/> (capped at 99).</summary>
    public GrowthStep Step(int character, int level)
    {
        var entry = _entries.AsSpan((TableOf(character) * Levels + Math.Clamp(level, 0, Levels - 1)) * EntrySize, EntrySize);
        return new GrowthStep(entry[0] << 16 | entry[1] << 8 | entry[2], entry[3], entry[4] & 15, entry[4] >> 4, entry[5] & 15, entry[5] >> 4);
    }

    /// <summary>The STR, VIT, SOR and RES character <paramref name="character"/>'s first level adds.</summary>
    public (int Str, int Vit, int Sor, int Res) Start(int character)
    {
        var start = _start.AsSpan(TableOf(character) * 4, 4);
        return (start[0], start[1], start[2], start[3]);
    }

    /// <summary>The change to luck <paramref name="luck"/> (0–4) a level after the first makes, for a draw
    /// <paramref name="random"/> of the game's generator: <c>table[luck × 20 + random mod 20]</c>, signed.</summary>
    public int LuckChange(int luck, int random) => (sbyte)_luck[Math.Clamp(luck, 0, LuckRows - 1) * LuckColumns + random % LuckColumns];
}
