// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes;

/// <summary>
/// The Equip screen: the executable's own command screen (the battle's record at 0x80123BB8, the handler 0x80088BF4,
/// which opens the real screen 0x800873FC), the very screen the field menu's Equip command opens (the field menu's
/// record is the same one: the field menu opens the record at index (command word + 1) and Equip's word is 1, 0x8008DB88).
/// It puts on a member, in a slot, an item of the bag the member can wear there; the weapon cannot be taken off.
/// </summary>
/// <remarks>
/// <para><b>From the executable.</b> The screen's record holds the handler at +4 and the number of windows at +0x27, and
/// its windows are the list at 0x8001183C: a bar over the whole screen (0, 4, 320, 24), a second bar (0, 28, 320, 24),
/// a frame over the left (0, 52, 212, 166) with the member list inside it (0, 52, 160, 166), the slot list on the right
/// (212, 52, 108, 166) and, over that, a header (160, 52, 160, 24) and the item list (160, 76, 160, 142). The open
/// routine (0x800873FC) looks the current member up (the place lookup 0x80081B28) and takes the two counts it gathers
/// (0x80081D28) as the screen's first step.</para>
/// <para><b>The screen's states.</b> The tick (0x80087574) dispatches the byte at the record's +0x0A through the table
/// at 0x80011F20 (nine entries, the states 100 to 108): 100 (0x800875F4) opens on the member list and clears the
/// choice, 101 (0x8008764C) leaves the screen, 102 (0x80087778) is the member list (the cursor, the record's +0x1A,
/// walks the members; the cross goes to the slot list, 103, and the circle leaves the member list) and 103
/// (0x80087940) is the slot list (the cursor, the record's +0x1C, walks six slots, the names at 0x8001869C).</para>
/// <para><b>Not established.</b> Which of the seven windows holds which of the three lists, the cursor's exact rules
/// (the state machine at 0x80087574 works on the window group's cursors and on the three bytes at 0x80123AF0), and the
/// order the items are listed in: the lists are drawn here as the field menu's lists are (the members in the party's
/// order, the items by item number). The retail's slot list has six names, the sixth being "Tools" (the character's
/// field tools, which the game keeps apart from the five equipment slots); what that entry opens is not established, so
/// the five equipment slots are listed here.</para>
/// </remarks>
public partial class EquipScreen : Node2D
{
    /// <summary>The screen's three steps: the member, the slot, the item.</summary>
    public enum Stage { Member, Slot, Item }

    /// <summary>The record's windows (the list at 0x8001183C).</summary>
    public static readonly Rect2I TitleArea = new(0, 4, 320, 24), BarArea = new(0, 28, 320, 24),
        FrameArea = new(0, 52, 212, 166), MemberArea = new(0, 52, 160, 166), SlotArea = new(212, 52, 108, 166),
        HeaderArea = new(160, 52, 160, 24), ItemArea = new(160, 76, 160, 142);
    /// <summary>The lists' lines are 12 apart, as the field menu's are.</summary>
    public const int LineStep = 12;

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);

    private WindowArt _art = null!;
    private FieldMenuText _text = null!;
    private ItemStats _items = null!;
    private ItemNames _names = null!;
    private FieldWorld _world = null!;
    private readonly List<int> _members = new();
    private readonly List<int> _places = new();
    private readonly List<int> _wearable = new();

    /// <summary>The step the screen is on.</summary>
    public Stage At { get; private set; }
    /// <summary>The rank under the cursor: 0 the forward rank, 1 the back rank (the retail's row, the byte at
    /// 0x80123AF2; the left and right directions choose it).</summary>
    public int Rank { get; private set; }
    /// <summary>The place within the rank under the cursor (0–2; the retail's column, the record's +0x1A; the up and
    /// down directions move it).</summary>
    public int Column { get; private set; }
    /// <summary>The place under the cursor (0–5): the retail's 3 × rank + column.</summary>
    public int Place => Rank * FieldWorld.RankSize + Column;
    /// <summary>The member under the cursor (its place among the party), -1 when the place holds nobody.</summary>
    public int MemberAt { get; private set; }
    /// <summary>The slot under the cursor.</summary>
    public int SlotAt { get; private set; }
    /// <summary>The item under the cursor.</summary>
    public int WearAt { get; private set; }
    /// <summary>The items the member can wear in the slot (the last one is None).</summary>
    public IReadOnlyList<int> Wearable => _wearable;
    /// <summary>The line the screen shows below the lists ("Cannot remove"), null when there is none.</summary>
    public string? Notice { get; private set; }
    /// <summary>The screen closed itself (the circle at its first step): the host shows its own screen again.</summary>
    public event Action? Closed;

    /// <summary>Prepares the screen to draw.</summary>
    public void Setup(WindowArt art, FieldMenuText text, ItemStats items, ItemNames names)
    {
        _art = art; _text = text; _items = items; _names = names;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Opens the screen on the party's members, the cursor on <paramref name="member"/> (the party's leader
    /// when it is -1).</summary>
    public void Open(FieldWorld world, int member = -1)
    {
        _world = world; Notice = null; At = Stage.Member; SlotAt = 0; WearAt = 0;
        _members.Clear(); _places.Clear();
        int first = world.Scenario * FieldWorld.PartySize;
        for (int place = 0; place < FieldWorld.PartySize; place++)
            if (world.PartyMembers[first + place] is var who and >= 0)
            {
                _members.Add(who); _places.Add(place);
            }
        if (_members.Count == 0) { _members.Add(world.PartyLeaders[world.Scenario]); _places.Add(0); }
        Rank = 0; Column = 0;
        int at = member >= 0 ? _members.IndexOf(member) : 0;
        if (at >= 0) { Rank = _places[at] / FieldWorld.RankSize; Column = _places[at] % FieldWorld.RankSize; }
        Clamp();
        QueueRedraw();
    }

    /// <summary>The member the screen is on.</summary>
    public int Member => MemberAt < 0 || MemberAt >= _members.Count ? -1 : _members[MemberAt];

    /// <summary>Moves the cursor: within the rank on the members, on the slots or on the items.</summary>
    public void Move(int step)
    {
        Notice = null;
        switch (At)
        {
            case Stage.Member: Column = Wrap(Column, step, FieldWorld.RankSize); Clamp(); break;
            case Stage.Slot: SlotAt = Wrap(SlotAt, step, FieldMenuText.Slots); break;
            case Stage.Item: WearAt = Wrap(WearAt, step, _wearable.Count); break;
        }
        QueueRedraw();
    }

    /// <summary>Moves the cursor between the ranks (the left and right directions).</summary>
    public void MoveRank(int step)
    {
        Notice = null;
        if (At != Stage.Member) return;
        Rank = Wrap(Rank, step, 2);
        Clamp();
        QueueRedraw();
    }

    /// <summary>The cursor stays inside the party: the back rank only when it holds a member, and the column inside
    /// the rank's members (the retail's clamps at 0x800877A0 and 0x800877D4).</summary>
    private void Clamp()
    {
        if (_world is null) return;
        if (Rank == 1 && _world.RankMembers(1) == 0) Rank = 0;
        int members = _world.RankMembers(Rank);
        if (Column > members - 1) Column = members - 1;
        if (Column < 0) Column = 0;
        MemberAt = _places.IndexOf(Place);
    }

    /// <summary>The cross: the member, then the slot, then the item; the item goes on the member.</summary>
    public void Confirm()
    {
        Notice = null;
        switch (At)
        {
            case Stage.Member when MemberAt >= 0:
                At = Stage.Slot; SlotAt = 0;
                break;
            case Stage.Slot:
                ListWearable();
                At = Stage.Item; WearAt = 0;
                break;
            case Stage.Item when WearAt < _wearable.Count:
                Wear(_members[MemberAt], SlotAt, _wearable[WearAt]);
                break;
        }
        QueueRedraw();
    }

    /// <summary>The circle: one step back (the item to the slot, the slot to the member), and out of the screen from
    /// the member.</summary>
    public void Back()
    {
        Notice = null;
        if (At == Stage.Member) { Closed?.Invoke(); return; }
        At = At == Stage.Item ? Stage.Slot : Stage.Member;
        QueueRedraw();
    }

    private static int Wrap(int value, int step, int count) => count == 0 ? 0 : (value + step + count) % count;

    private void ListWearable()
    {
        int character = _members[MemberAt];
        _wearable.Clear();
        _wearable.AddRange(Enumerable.Range(0, ItemNames.Count).Where(item => _world.ItemCounts[item] > 0 && _items.Wearable(item, character, SlotAt)));
        _wearable.Add(-1);
    }

    /// <summary>
    /// Puts <paramref name="item"/> (-1 for None) on <paramref name="character"/> in <paramref name="slot"/>: the item
    /// leaves the bag and the one taken off returns to it; the weapon cannot be taken off ("Cannot remove").
    /// </summary>
    private void Wear(int character, int slot, int item)
    {
        var record = _world.Characters[character];
        if (item < 0 && slot == 0) { Notice = _text.CannotRemove; return; }
        if (item >= 0 && _world.RemoveItem(item) != 0) return;
        int old = record.Equip(slot, item, _items);
        if (old >= 0) _world.AddItem(old);
        At = Stage.Slot;
    }

    private string ItemName(int item) => item < 0 ? _text.None : new string((_names[item] ?? "").Where(c => c >= ' ').ToArray());

    public override void _Draw()
    {
        if (_art is null || _world is null) return;
        _art.DrawWindow(this, TitleArea);
        _art.Write(this, _text.CommandNames[FieldMenuText.EquipCommand], TitleArea.Position.X + 8, TitleArea.Position.Y + 6, White);
        _art.DrawWindow(this, BarArea);
        DrawList(MemberArea, _members.Select(member =>
        {
            var record = _world.Characters[member];
            return (FieldWorld.NameText(_world.CharacterNames[member]), $"{record.Hp}/{record.MaxHp}");
        }).ToList(), At == Stage.Member ? MemberAt : -1);
        if (At == Stage.Slot)
        {
            var record = _world.Characters[_members[MemberAt]];
            DrawList(SlotArea, Enumerable.Range(0, FieldMenuText.Slots).Select(slot => (_text.SlotNames[slot], ItemName(record.Equipment(slot)))).ToList(), SlotAt);
        }
        else if (At == Stage.Item)
        {
            _art.DrawWindow(this, HeaderArea);
            _art.Write(this, _text.SlotNames[SlotAt], HeaderArea.Position.X + 8, HeaderArea.Position.Y + 6, White);
            DrawList(ItemArea, _wearable.Select(item => (ItemName(item), item < 0 ? "" : _world.ItemCounts[item].ToString(CultureInfo.InvariantCulture))).ToList(), WearAt);
        }
        if (Notice != null)
        {
            var area = new Rect2I(84, 200, 228, 24);
            _art.DrawWindow(this, area);
            _art.Write(this, Notice, area.Position.X + 8, area.Position.Y + 6, White);
        }
    }

    private void DrawList(Rect2I area, IReadOnlyList<(string Left, string Right)> lines, int cursor)
    {
        _art.DrawWindow(this, area);
        int fits = (area.Size.Y - 8) / LineStep;
        int first = Math.Max(0, Math.Min(cursor - fits / 2, lines.Count - fits));
        for (int line = 0; line < fits && first + line < lines.Count; line++)
        {
            var (left, right) = lines[first + line];
            int top = area.Position.Y + 6 + LineStep * line;
            if (first + line == cursor) DrawRect(new Rect2(area.Position.X + 4, top - 1, area.Size.X - 8, LineStep), Box);
            _art.Write(this, left, area.Position.X + 8, top, White);
            _art.Write(this, right, area.End.X - 8 - _art.Measure(right), top, Grey);
        }
    }
}
