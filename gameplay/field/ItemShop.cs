// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Text;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// An item shop, as a slot's script opens it: system screen 4 (opcode 0x16) with var[1] the script address of the
/// shop's lines and var[3] that of its goods. Established from the data and the executable (UTIL.OVR's shop, read as
/// the user's allowed last resort): slot 1's shopkeeper says its greeting, then calls entry 52 with the goods (slot
/// +0x3ED0) and the lines (+0x3CE4), which sets var[0] = 4, var[1] = the lines, var[3] = the goods and opens the screen.
/// </summary>
/// <remarks>
/// <para><b>Lines</b>: sixteen absolute pointers into the slot: the title ("Item Shop"), then "make a selection",
/// "look around" (the goods), "how many", "That's n Gella in all, OK?", "Already have it. Want another?", "Already
/// equipped with it. OK?", "not enough Gella", "can't carry another", "equip it now?", "Equip who with it?", the
/// farewell, "What do you wanna sell?", "How many … sell?", "That comes to n Gella in all, OK?" and the farewell again.</para>
/// <para><b>Goods</b>: item numbers (u16) up to 0xFFFF.</para>
/// <para><b>Prices</b> (0x80168428 …, 0x801691FC): an item costs its price (<see cref="ItemStats.Price"/>) each and the
/// Gella must cover the whole; selling pays three quarters of the price each (rounded down), the Gella kept at most
/// <see cref="MaximumGella"/>. A bag holds at most 99 of an item.</para>
/// </remarks>
public sealed class ItemShop
{
    public const int Lines = 16, MaximumGella = 9_999_999, MaximumCount = 99;
    public const int Title = 0, Welcome = 1, Browse = 2, HowMany = 3, Total = 4, AlreadyHave = 5, AlreadyEquipped = 6,
        NotEnough = 7, CannotCarry = 8, EquipNow = 9, EquipWho = 10, Farewell = 11, SellWhat = 12, SellHowMany = 13, SellTotal = 14, SellFarewell = 15;

    public string[] Text { get; }
    public IReadOnlyList<int> Goods { get; }

    private ItemShop(string[] text, IReadOnlyList<int> goods) { Text = text; Goods = goods; }

    /// <summary>Reads the shop from <paramref name="slot"/>'s image (loaded at <paramref name="slotBase"/>) by the
    /// script addresses of its lines and goods.</summary>
    public static ItemShop Read(ReadOnlySpan<byte> slot, uint slotBase, int linesOffset, int goodsOffset)
    {
        var text = new string[Lines];
        for (int i = 0; i < Lines; i++)
        {
            uint pointer = BitConverter.ToUInt32(slot[(linesOffset + 4 * i)..]);
            int at = (int)(pointer - slotBase);
            if (at < 0 || at >= slot.Length) throw new System.IO.InvalidDataException($"Shop line {i} points outside the slot.");
            int end = slot[at..].IndexOf((byte)0);
            text[i] = Encoding.Latin1.GetString(slot.Slice(at, end < 0 ? 0 : end));
        }
        var goods = new List<int>();
        for (int at = goodsOffset; at + 2 <= slot.Length; at += 2)
        {
            ushort item = BitConverter.ToUInt16(slot[at..]);
            if (item == 0xFFFF) break;
            goods.Add(item);
        }
        return new ItemShop(text, goods);
    }

    /// <summary>What <paramref name="count"/> of <paramref name="item"/> cost.</summary>
    public static int Cost(ItemStats items, int item, int count) => items.Price(item) * count;

    /// <summary>What <paramref name="count"/> of <paramref name="item"/> sell for.</summary>
    public static int SalePrice(ItemStats items, int item, int count) => items.Price(item) * 3 / 4 * count;

    /// <summary>The most of <paramref name="item"/> the party can buy with <paramref name="gella"/> and carrying
    /// <paramref name="carried"/>.</summary>
    public static int MostAffordable(ItemStats items, int item, int gella, int carried)
    {
        int price = items.Price(item);
        int room = MaximumCount - carried;
        return Math.Max(0, price <= 0 ? room : Math.Min(room, gella / price));
    }

    /// <summary>A line with its number code (0x02) filled and the window's leading code removed.</summary>
    public string Line(int line, int number = 0)
    {
        var text = new StringBuilder();
        foreach (char c in Text[line])
        {
            if (c == '\x02') text.Append(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            else if (c >= ' ' && !(text.Length == 0 && c == '@')) text.Append(c);
        }
        return text.ToString();
    }
}
