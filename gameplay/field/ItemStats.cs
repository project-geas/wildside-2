// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The items' stat effects in the installed WILDARM2.EXE: <see cref="ItemNames.Count"/> records of
/// <see cref="RecordSize"/> bytes at <see cref="TableAddress"/>. Stat k's effect is a signed 10-bit field, bits
/// 10·(k mod 3) of the word at +4 + 4·(k / 3): a value of 0 or more adds itself, one of −399..−1 sets the stat to
/// −value percent of its base, and one below −399 adds value + 400.
/// </summary>
/// <remarks>Established from the executable's code (the user's allowed last resort): the stat lookup 0x80035334 and its
/// caller 0x800353BC. Checked against the footage: Ashley's starting weapon adds 8 to stat 4 (ATP) and her armour 2 to
/// stat 5 (DFP), which with her start stats give the footage's damage both ways.</remarks>
public sealed class ItemStats
{
    public const uint TableAddress = 0x80014FC4;
    public const int RecordSize = 36, Stats = 9;

    private readonly byte[] _records;

    private ItemStats(byte[] records) => _records = records;

    /// <summary>Reads the table from the installed WILDARM2.EXE.</summary>
    public static ItemStats Read(ReadOnlySpan<byte> executable) =>
        new(GameExecutable.At(executable, TableAddress, ItemNames.Count * RecordSize).ToArray());

    /// <summary>Item <paramref name="item"/>'s HP effect (+0x12, s16): that much HP, or for -1..-100 that percent of the
    /// maximum; 0 none.</summary>
    public int HpEffect(int item) => BitConverter.ToInt16(Record(item)[0x12..]);
    /// <summary>Item <paramref name="item"/>'s FP effect (+0x14, s16): that many tenths, or for -1..-100 that many whole FP.</summary>
    public int FpEffect(int item) => BitConverter.ToInt16(Record(item)[0x14..]);
    /// <summary>Record +0x16 (s16): the battle skill executed when <paramref name="item"/> is used in battle (WILDARM2.EXE 0x800B8AC0).</summary>
    public int BattleSkill(int item) => BitConverter.ToInt16(Record(item)[0x16..]);

    /// <summary>Record +0x18: the statuses the item takes away (Antidote the poisons 0x6, Medicine disease 0x8, …; the
    /// cure items' descriptions name them in this order).</summary>
    public int Cures(int item) => BitConverter.ToInt32(Record(item)[0x18..]);
    /// <summary>Record +0x1C: the element bits this worn item halves (Earth 0x01, Water 0x02, Fire 0x04, Wind 0x08,
    /// Thunder 0x10, Ice 0x20, Light 0x40, Dark 0x80; e.g. Fire Ring 77 = 0x04).</summary>
    public byte ElementHalf(int item) => item >= 0 && item < ItemNames.Count ? Record(item)[0x1C] : (byte)0;

    /// <summary>Whether <paramref name="item"/> is a battle attack item: thrown weapons (48..55) or elemental gems (56..63).</summary>
    public static bool IsAttackItem(int item) => item is >= 48 and <= 63;

    /// <summary>Element bit of an elemental attack gem (56 Earth Groan .. 63 Pitch Dark), or 0 for non-elemental thrown items.</summary>
    public static int AttackItemElement(int item) => item switch
    {
        56 => 0x01, 57 => 0x02, 58 => 0x04, 59 => 0x08, 60 => 0x20, 61 => 0x10, 62 => 0x40, 63 => 0x80, _ => 0,
    };
    /// <summary>Item <paramref name="item"/>'s price in Gella (+0x10, u16; the Heal Berry's 20).</summary>
    public int Price(int item) => BitConverter.ToUInt16(Record(item)[0x10..]);

    /// <summary>
    /// Whether item <paramref name="item"/> can be used from the field menu: bits 25–26 of its first word are not 0 (the
    /// executable's field item use, 0x80037770, refuses the item otherwise; read as the user's allowed last resort).
    /// </summary>
    public bool FieldUsable(int item) => (BitConverter.ToUInt32(Record(item)) >> 25 & 3) != 0;

    /// <summary>
    /// Whether item <paramref name="item"/> is used on the spot the leader stands at rather than on a member of the
    /// party: bit 0x80 of its record's byte +0x1D (the executable's field item use, 0x8008AF7C, read as the user's
    /// allowed last resort). The keys have it: the Bridge Key (371), the Secret Key (361) and the other keys of the
    /// game's 18.
    /// </summary>
    public bool SpotUsable(int item) => (Record(item)[0x1D] & 0x80) != 0;

    /// <summary>
    /// Whether character <paramref name="character"/> can put item <paramref name="item"/> on in equipment slot
    /// <paramref name="slot"/>: bit <c>character</c> of the record's first byte and bit <c>slot</c> of its third.
    /// Established by data inspection: every new-game equipment item holds its wearer's bit (Ashley 1, Brad 2, Lilka 4)
    /// and its slot's (weapons 1, body 4, head 8); the other items hold 0 in both.
    /// </summary>
    public bool Wearable(int item, int character, int slot) =>
        item >= 0 && (Record(item)[0] >> character & 1) != 0 && (Record(item)[2] >> slot & 1) != 0;

    private ReadOnlySpan<byte> Record(int item) => (uint)item < ItemNames.Count
        ? _records.AsSpan(item * RecordSize, RecordSize) : throw new ArgumentOutOfRangeException(nameof(item), $"There is no item {item}.");

    /// <summary>Item <paramref name="item"/>'s raw effect on stat <paramref name="stat"/> (0 for no item, -1).</summary>
    public int Effect(int item, int stat)
    {
        if (item < 0) return 0;
        if (item >= ItemNames.Count) throw new ArgumentOutOfRangeException(nameof(item), $"There is no item {item}.");
        if ((uint)stat >= Stats) throw new ArgumentOutOfRangeException(nameof(stat), $"There is no stat {stat}.");
        uint word = BitConverter.ToUInt32(_records, item * RecordSize + 4 + 4 * (stat / 3));
        int value = (int)(word >> 10 * (stat % 3)) & 0x3FF;
        return value >= 0x200 ? value - 0x400 : value;
    }

    /// <summary>What item <paramref name="item"/> adds to stat <paramref name="stat"/> of base <paramref name="baseValue"/>.</summary>
    public int Bonus(int item, int stat, int baseValue)
    {
        int effect = Effect(item, stat);
        if (effect >= 0) return effect;
        if (effect < -399) return effect + 400;
        return baseValue * -effect / 100 - baseValue;
    }
}
