// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Events;

/// <summary>The items the party carries and the characters' tools (kept in the character records,
/// <see cref="FieldCharacter.Tool"/>).</summary>
/// <remarks>
/// Established from the retail cell handlers (the user's allowed last resort) and the text the scripts show next to
/// the writes. Expression bank 0x26 is the scripts' view of the items: <c>cell26[n]</c> reads <see cref="Carries"/>.
/// Expression bank 0x2A is the tools: <c>cell2A[n]</c> reads <see cref="HasTool"/>; the scripts only ever write
/// <c>cell2A[-1]</c>.
/// <para>The items' order. The executable keeps the party's items in a bag of slots (0x8011ABE8), an item that is not
/// carried yet taking the first empty slot (0x80036204), and the lists it shows walk that bag (the equip list,
/// 0x80035980; the items list, 0x80035758). The list of the items therefore stands in the order the items were taken,
/// not in the order of their numbers.</para>
/// </remarks>
public sealed partial class FieldWorld
{
    /// <summary>Item numbers are 9 bits.</summary>
    public const int ItemNumbers = 512;
    /// <summary>The bag holds at most this many different items.</summary>
    public const int ItemKinds = 384;
    /// <summary>The most of one item the bag holds.</summary>
    public const int MaximumItemCount = 99;

    /// <summary>The items' names (text code <c>06 n</c>), from the installation; null until the field is given them.</summary>
    public Wol.Games.Wild2.Field.ItemNames? ItemNames { get; set; }

    /// <summary>How many of each item the party carries.</summary>
    public readonly int[] ItemCounts = new int[ItemNumbers];

    /// <summary>
    /// The bag's slots, in the order the executable keeps them: the item number in each slot. The executable's bag
    /// (0x8011ABE8) holds the items the party carries, and an item that is not carried yet takes the first empty slot
    /// (0x80036204), so the lists of the items stand in the order the items were taken.
    /// </summary>
    private readonly List<int> _bag = new();

    /// <summary>
    /// <c>cell26[-1] = n</c>: one more of item n. Returns 0, or -1 when the bag cannot take it (99 already, or 384
    /// different items). The scripts test the result: <c>cell26[-1] = var[0]</c> then <c>if R == -1</c> (slot 0 +0x0AFA).
    /// </summary>
    /// <remarks>Data: 138 writes; slot 0 shows "… acquired." after it. The retail limit test also adds a per-item
    /// amount from a routine not identified; here the limit is the plain count.</remarks>
    public int AddItem(int item)
    {
        Check(item);
        if (ItemCounts[item] == 0 && ItemCounts.Count(count => count > 0) >= ItemKinds) return -1;
        if (ItemCounts[item] >= MaximumItemCount) return -1;
        if (ItemCounts[item] == 0) TakeSlot(item);
        ItemCounts[item]++;
        return 0;
    }

    /// <summary>
    /// Puts <paramref name="item"/> in a slot of the bag: the first empty one (the executable's 0x80036204), or a new
    /// one at the end when the bag has no empty slot.
    /// </summary>
    private void TakeSlot(int item)
    {
        for (int at = 0; at < _bag.Count; at++)
            if (ItemCounts[_bag[at]] == 0) { _bag[at] = item; return; }
        if (_bag.Count < ItemKinds) _bag.Add(item);
    }

    /// <summary>
    /// Fills the bag with the items the party carries, in the order of their numbers (the executable's new game packs
    /// the bag the same way, 0x80055640).
    /// </summary>
    public void PackBag()
    {
        _bag.Clear();
        for (int item = 0; item < ItemNumbers; item++) if (ItemCounts[item] > 0) _bag.Add(item);
    }

    /// <summary>Trades the bag slots of two carried items (the Items menu's Reorder command).</summary>
    public void SwapBagItems(int firstItem, int secondItem)
    {
        if (firstItem == secondItem) return;
        int a = _bag.FindIndex(item => item == firstItem && ItemCounts[item] > 0);
        int b = _bag.FindIndex(item => item == secondItem && ItemCounts[item] > 0);
        if (a >= 0 && b >= 0) (_bag[a], _bag[b]) = (_bag[b], _bag[a]);
    }

    /// <summary>
    /// The items the party carries, in the bag's order (the executable's bag, 0x8011ABE8): the item numbers, the ones
    /// that are not carried any more left out.
    /// </summary>
    public List<int> CarriedItems()
    {
        var carried = new List<int>(_bag.Count);
        foreach (int item in _bag) if (ItemCounts[item] > 0) carried.Add(item);
        return carried;
    }

    /// <summary>
    /// <c>cell26[-2] = n</c>: one less of item n. Returns 0, or -1 when none is carried.
    /// </summary>
    /// <remarks>Data: 66 writes, key items handed over ("I have come bearing a Royal Letter", slot 14 +0x85E9).</remarks>
    public int RemoveItem(int item)
    {
        Check(item);
        if (ItemCounts[item] == 0) return -1;
        ItemCounts[item]--;
        return 0;
    }

    /// <summary>
    /// The field menu's item use (the executable's 0x80037770 and its caller in the Items screen, 0x8008ABEC, read as the
    /// user's allowed last resort): an item carried and usable in the field (<see cref="Wol.Games.Wild2.Field.ItemStats.FieldUsable"/>)
    /// takes effect on character <paramref name="character"/>'s record (<see cref="Wol.Games.Wild2.Field.FieldCharacter.UseItem"/>,
    /// the effect the battle shares) and one is taken from the bag. Returns false when the item cannot be used.
    /// </summary>
    public bool UseItem(int item, int character, Wol.Games.Wild2.Field.ItemStats items)
    {
        Check(item);
        if (ItemCounts[item] == 0 || !items.FieldUsable(item) || (uint)character >= (uint)Characters.Length) return false;
        if (item == Wol.Games.Wild2.Battle.BattleState.MegaBerryItem)
        {
            bool any = false;
            for (int i = 0; i < PartySize; i++)
            {
                int member = PartyMembers[Scenario * PartySize + i];
                if (member >= 0 && member < Characters.Length && Characters[member].Hp > 0 && Characters[member].UseItem(items, item) != 0)
                    any = true;
            }
            if (!any) return false;
        }
        else if (item == Wol.Games.Wild2.Battle.BattleState.BulletLoadItem)
        {
            if ((uint)character >= (uint)PartyGroups.Length) return false;
            var group = PartyGroups[character];
            bool refilled = false;
            foreach (var entry in group.Entries)
                if (entry.Member >= 0 && entry.Charge < group.Maximum(entry))
                {
                    entry.Charge = group.Maximum(entry);
                    refilled = true;
                }
            if (!refilled) return false;
        }
        else
        {
            var target = Characters[character];
            int cures = items.Cures(item);
            if (target.Hp == 0 && (cures & (int)Wol.Games.Wild2.Battle.BattleStatus.Down) == 0) return false;
            bool statBoost = false;
            for (int k = 0; k <= FieldCharacter.Luck; k++)
                if (items.Effect(item, k) != 0) { statBoost = true; break; }
            int beforeHp = target.Hp, beforeFp = target.Fp, beforeStatus = target.Status, beforeRest = target.RestLevel;
            target.UseItem(items, item);
            if (!statBoost && target.Hp == beforeHp && target.Fp == beforeFp && target.Status == beforeStatus && target.RestLevel == beforeRest)
                return false;
        }
        ItemCounts[item]--;
        return true;
    }

    /// <summary><c>cell26[n]</c>: 1 while item n is carried, else 0. Data: the scripts read 41, 45, 355, 356 and 372..374.</summary>
    public int Carries(int item)
    {
        Check(item);
        return ItemCounts[item] > 0 ? 1 : 0;
    }

    private static void Check(int item)
    {
        if ((uint)item >= ItemNumbers) throw new IndexOutOfRangeException($"item {item} is outside 0..{ItemNumbers - 1}");
    }

    public const int ToolCharacters = 8;
    public const int ToolsPerCharacter = FieldCharacter.ToolPlaces;
    /// <summary>An empty tool place.</summary>
    public const int NoTool = 0xFF;

    /// <summary><c>cell2A[n]</c>: 1 when one of character n / 3's three tool places (its record's, <see cref="FieldCharacter.Tool"/>)
    /// holds tool n, else 0.</summary>
    public int HasTool(int tool)
    {
        if (tool < 0 || tool >= ToolCharacters * ToolsPerCharacter) throw new IndexOutOfRangeException($"tool {tool} is outside 0..{ToolCharacters * ToolsPerCharacter - 1}");
        var character = Characters[tool / ToolsPerCharacter];
        for (int place = 0; place < ToolsPerCharacter; place++)
            if (character.Tool(place) == tool) return 1;
        return 0;
    }

    /// <summary>
    /// <c>cell2A[-1] = n</c>: the party gets tool n, in the first empty place of character n / 3. Returns 0, or -1 when
    /// that character's three places are full. The retail store ignores the cell index.
    /// </summary>
    /// <remarks>Data: 40 writes; "Tool … acquired." follows (slot 13 +0x008E2 and seven more).</remarks>
    public int AddTool(int tool)
    {
        if (tool < 0 || tool >= ToolCharacters * ToolsPerCharacter) throw new IndexOutOfRangeException($"tool {tool} is outside 0..{ToolCharacters * ToolsPerCharacter - 1}");
        var character = Characters[tool / ToolsPerCharacter];
        for (int place = 0; place < ToolsPerCharacter; place++)
            if (character.Tool(place) == NoTool) { character.SetTool(place, tool); return 0; }
        return -1;
    }
}
