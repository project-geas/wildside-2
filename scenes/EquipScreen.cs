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
/// its windows are the list at 0x80011840: the title (0, 4, 320, 24), the second bar (0, 28, 320, 24), the member list
/// (0, 52, 212, 166), the item detail (0, 52, 160, 166), the slot list (212, 52, 108, 166), the item list
/// (160, 76, 160, 142) and the item panel's header (160, 52, 160, 24). The draw routine (0x800880F0) prepares them in
/// the order 0, 4, 1, 3, 2, 5, 6 and fills them: the title, the two commands "Equip" and "Optimize" in the second bar
/// (at 10 and 55, each in a box, 0x800881E8), the member list in two columns of three (the name and the health,
/// 0x800882C8), the slot list with the slot's name over the item on the member (0x800884D4), the item's detail (the
/// member's name, the health and the item's effect on each of the nine stats, 0x80082F2C), the items in the list (ten
/// rows at a time, 0x80088974) and the item on the member in the header (0x80088B40). The open routine (0x800873FC)
/// looks the current member up (the place lookup 0x80081B28) and takes the two counts it gathers (0x80081D28) as the
/// screen's first step.</para>
/// <para><b>The screen's states.</b> The tick (0x80087574) dispatches the byte at the record's +0x0A through the table
/// at 0x80011F20 (nine entries, the states 100 to 108): 100 (0x800875F4) opens on the member list and clears the
/// choice, 101 (0x8008764C) is the command choice, 102 (0x80087778) is the member list (the cursor, the record's +0x1A,
/// walks the members; the cross goes to the slot list, 103, or runs the chosen command; the circle goes back to the
/// command choice), 103 (0x80087940) is the slot list (the cursor, the record's +0x1C, walks the five slots, the names at
/// 0x8001869C), 105 (0x80087BD8) is the item list (the cursor, the record's +0x1E, walks the items; the cross puts the
/// item on the member, 0x800369BC), 106 (0x80087EC8) goes back to the slot list and 108 (0x80087F2C) closes the screen.</para>
/// <para><b>The slots.</b> The slot names at 0x8001869C are Weapon, Gear, Body, Head, Guard and Tools, but the cursor's
/// bounds (the shared list engine, 0x80081488, the count less the first place) keep it among the first five, so the
/// Tools entry cannot be reached; the executable's code for a sixth slot (0x80087ABC) never runs, and no item carries
/// the Tools slot's bit (the item records' third byte, 0x80014FC4), so its list would be empty in any case.</para>
/// <para><b>Not established.</b> The Optimize command's effect (the scene effect 0x800872B0, the item scan 0x80035980),
/// the order of the items in the list (the executable sorts them by the key 0x80035334 returns) and where the "None" and
/// "Cannot remove" words stand in the item panel (the flags 0x800F6218 and the words at 0x80018BA1 and 0x80018BA8).</para>
/// </remarks>
public partial class EquipScreen : Node2D
{
    /// <summary>The screen's four steps: the member, the slot, the item and the command choice (the executable's
    /// states 102, 103, 105 and 101).</summary>
    public enum Stage { Member, Slot, Item, Choice }

    /// <summary>The record's windows (the list at 0x80011840): the title, the second bar, the member list, the item
    /// detail, the slot list, the item list and the item panel's header.</summary>
    public static readonly Rect2I TitleArea = new(0, 4, 320, 24), BarArea = new(0, 28, 320, 24),
        MemberArea = new(0, 52, 212, 166), DetailArea = new(0, 52, 160, 166), SlotArea = new(212, 52, 108, 166),
        HeaderArea = new(160, 52, 160, 24), ItemArea = new(160, 76, 160, 142);
    /// <summary>The lists' lines are 12 apart, as the field menu's are.</summary>
    public const int LineStep = 12;
    /// <summary>Where the second bar's two commands stand (the draw routine at 0x800881E8: the first at 10, the
    /// second at 12 + the first command's width, which is 55).</summary>
    public const int CommandX = 10, OptimizeX = 55;
    /// <summary>The member list's cells: two columns of three, the columns 100 apart and the rows 52 (the draw
    /// routine at 0x800882C8).</summary>
    public const int MemberColumnStep = 100, MemberRowStep = 52;
    /// <summary>The slot list's rows are 26 apart, the slot's name over the item on the member (0x800884D4).</summary>
    public const int SlotRowStep = 26;
    /// <summary>The item list's rows are 13 apart (0x80088974).</summary>
    public const int ItemLineStep = 13;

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
    /// <summary>The command under the cursor (0 Equip, 1 Optimize): the record's +0x18.</summary>
    public int EquipChoice { get; private set; }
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
        _world = world; Notice = null; At = Stage.Member; EquipChoice = 0; SlotAt = 0; WearAt = 0;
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
            case Stage.Choice: EquipChoice ^= 1; break;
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

    /// <summary>
    /// The cross at the command choice: the member list comes back, whichever command is chosen (0x800876E4); the
    /// command itself runs when the cross comes on the member (0x800878C0).
    /// </summary>
    public void ConfirmChoice()
    {
        if (At != Stage.Choice) return;
        At = Stage.Member;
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
            case Stage.Member when MemberAt >= 0 && EquipChoice == 0:
                At = Stage.Slot; SlotAt = 0;
                break;
            case Stage.Member when MemberAt >= 0:
                // The retail runs the scene effect that puts on the best gear (0x800872B0, the effect cases at
                // 0x80011F08); the effect's script is not read, so the command does nothing here.
                Optimize();
                break;
            case Stage.Slot:
                ListWearable();
                At = Stage.Item; WearAt = 0;
                break;
            case Stage.Item when WearAt < _wearable.Count:
                Wear(_members[MemberAt], SlotAt, _wearable[WearAt]);
                break;
            case Stage.Choice:
                ConfirmChoice();
                break;
        }
        QueueRedraw();
    }

    /// <summary>The circle: one step back (the item to the slot, the slot to the member, the member to the command
    /// choice), and out of the screen from the choice.</summary>
    public void Back()
    {
        Notice = null;
        switch (At)
        {
            case Stage.Member: At = Stage.Choice; break;
            case Stage.Slot: At = Stage.Member; break;
            case Stage.Item: At = Stage.Slot; break;
            case Stage.Choice: Closed?.Invoke(); return;
        }
        QueueRedraw();
    }

    /// <summary>The retail's Optimize command: the scene effect that puts on the best gear (0x800872B0, the effect
    /// cases at 0x80011F08). The effect's script is not read, so nothing happens here.</summary>
    private void Optimize()
    {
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
        // The second bar: the two commands, "Equip" and "Optimize" (the table at 0x80018B80), each in a box; the
        // boxes show while the choice is up (the draw routine at 0x800881E8).
        _art.DrawWindow(this, BarArea);
        Command(0, _text.CommandNames[FieldMenuText.EquipCommand], CommandX);
        Command(1, _text.Optimize, OptimizeX);
        // The executable shows the member list and the slot list together, and the item panel alone (0x80087AF4).
        if (At == Stage.Item) DrawItems();
        else { DrawMembers(); DrawSlots(); }
        if (Notice != null)
        {
            var area = new Rect2I(84, 200, 228, 24);
            _art.DrawWindow(this, area);
            _art.Write(this, Notice, area.Position.X + 8, area.Position.Y + 6, White);
        }
    }

    /// <summary>The second bar's command: its word and the box around it, which the executable draws while the
    /// choice is up (0x800881E8).</summary>
    private void Command(int index, string label, int x)
    {
        if (At == Stage.Choice)
            DrawRect(new Rect2(BarArea.Position.X + x - 4, BarArea.Position.Y + 6, _art.Measure(label) + 8, LineStep), Box);
        _art.Write(this, label, BarArea.Position.X + x, BarArea.Position.Y + 6, EquipChoice == index ? White : Grey);
    }

    /// <summary>The member list (the first window): two columns of three, the member's name and health (the draw
    /// routine at 0x800882C8).</summary>
    private void DrawMembers()
    {
        _art.DrawWindow(this, MemberArea);
        for (int i = 0; i < _members.Count; i++)
        {
            int x = MemberArea.Position.X + 8 + MemberColumnStep * (i / FieldWorld.RankSize);
            int y = MemberArea.Position.Y + 6 + MemberRowStep * (i % FieldWorld.RankSize);
            if (At == Stage.Member && i == MemberAt)
                DrawRect(new Rect2(x - 2, y - 1, MemberColumnStep - 8, LineStep), Box);
            var record = _world.Characters[_members[i]];
            _art.Write(this, FieldWorld.NameText(_world.CharacterNames[_members[i]]), x + 2, y, White);
            _art.Write(this, $"{record.Hp}/{record.MaxHp}", x + 32, y, Grey);
        }
    }

    /// <summary>The slot list (the third window): the slot's name over the item on the member (0x800884D4).</summary>
    private void DrawSlots()
    {
        _art.DrawWindow(this, SlotArea);
        if (MemberAt < 0) return;
        var member = _world.Characters[_members[MemberAt]];
        for (int slot = 0; slot < FieldMenuText.Slots; slot++)
        {
            int y = SlotArea.Position.Y + 6 + SlotRowStep * slot;
            if (At == Stage.Slot && slot == SlotAt)
                DrawRect(new Rect2(SlotArea.Position.X + 4, y - 1, SlotArea.Size.X - 8, SlotRowStep), Box);
            _art.Write(this, _text.SlotNames[slot], SlotArea.Position.X + 8, y, White);
            _art.Write(this, ItemName(member.Equipment(slot)), SlotArea.Position.X + 20, y + 13, Grey);
        }
    }

    /// <summary>The item panel: the detail column (the second window), the header (the sixth) and the list of the
    /// items (the fifth), the three the executable shows while the items are chosen.</summary>
    private void DrawItems()
    {
        if (MemberAt < 0) return;
        var member = _world.Characters[_members[MemberAt]];
        // The detail: the member's name and health, and the item's effect on each of the nine stats (0x80082F2C).
        _art.DrawWindow(this, DetailArea);
        _art.Write(this, FieldWorld.NameText(_world.CharacterNames[_members[MemberAt]]), DetailArea.Position.X + 10, DetailArea.Position.Y + 10, White);
        _art.Write(this, $"{member.Hp}/{member.MaxHp}", DetailArea.Position.X + 40, DetailArea.Position.Y + 10, Grey);
        if (WearAt < _wearable.Count && _wearable[WearAt] >= 0)
            for (int stat = 0; stat < _text.StatNames.Length; stat++)
            {
                int effect = _items.Effect(_wearable[WearAt], stat);
                if (effect == 0) continue;
                int y = DetailArea.Position.Y + 48 + LineStep * stat;
                _art.Write(this, _text.StatNames[stat], DetailArea.Position.X + 8, y, White);
                _art.Write(this, effect > 0 ? $"+{effect}" : effect.ToString(CultureInfo.InvariantCulture), DetailArea.Position.X + 60, y, Grey);
            }
        // The header: the item on the member in the slot under the cursor (0x80088B40).
        _art.DrawWindow(this, HeaderArea);
        _art.Write(this, ItemName(member.Equipment(SlotAt)), HeaderArea.Position.X + 60, HeaderArea.Position.Y + 6, White);
        // The list of the items, ten rows at a time (0x80088974).
        _art.DrawWindow(this, ItemArea);
        int fits = (ItemArea.Size.Y - 8) / ItemLineStep, first = Math.Max(0, Math.Min(WearAt - fits / 2, _wearable.Count - fits));
        for (int line = 0; line < fits && first + line < _wearable.Count; line++)
        {
            int y = ItemArea.Position.Y + 6 + ItemLineStep * line;
            if (first + line == WearAt) DrawRect(new Rect2(ItemArea.Position.X + 4, y - 1, ItemArea.Size.X - 8, LineStep), Box);
            _art.Write(this, ItemName(_wearable[first + line]), ItemArea.Position.X + 16, y, White);
        }
    }

}
