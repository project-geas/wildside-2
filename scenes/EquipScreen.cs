// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes;

/// <summary>
/// The Equip screen: the executable's own command screen (the battle's record at 0x80123BB8, the handler 0x80088BF4,
/// which opens the real screen 0x800873FC), the very screen the field menu's Equip command opens (the field menu's
/// record is the same one: the field menu opens the record at index (command word + 1) and Equip's word is 1, 0x8008DB88).
/// It puts on a member, in a slot, an item of the bag the member can wear there; only the gear and the guard can be
/// taken off again.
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
/// <para><b>The Optimize command.</b> The executable's scene effect (0x800872B0, the cases at 0x80011F08) puts on the
/// weapon with the best attack (the stat 4) and the body and the head the item with the best defence (the stat 5),
/// among the items the member can wear there; the gear and the guard are left alone. It sounds when it has put
/// something on (0x80087B50) and refuses with a sound when it has not (0x80087904).</para>
/// <para><b>The item list.</b> The executable's per-slot table (0x80011F68) sends the gear and the guard to
/// 0x80087A98, which adds the "None" row to the list (the flag bit 1 at gp+0x524; the word at 0x80018BA1, drawn in
/// the name column), and the weapon, the body and the head to 0x80087A48, which does not: what they wear cannot be
/// taken off. When the member has nothing to wear in one of those three slots, the handler leaves the flag bit 0 set,
/// and the panel shows the "Cannot remove" word (0x80018BA8) in the panel's first row instead of a list; the
/// selection is then refused with a sound (0x80087C78). A worn item goes on with a sound (0x80087CFC).</para>
/// <para><b>The item icons.</b> The executable draws the item's picture in the column at the left of the names
/// (0x80083B20: the 12 by 12 cell of SY0's picture 2 that the item number picks out, at the row's own place). The names
/// stand in the column after it (28), the icons being 12 wide.</para>
/// <para><b>The order of the items.</b> The executable's list builder (0x80035980) walks the party's bag (0x8011ABE8),
/// an item that is not carried yet taking the first empty slot (0x80036204), so the list stands in the order the
/// items were taken and not in the order of their numbers. The executable sorts the list by the key 0x80035334 returns
/// only in the Optimize command (0x80035AB8).</para>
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
    private SystemPictures _pictures = null!;
    private FieldWorld _world = null!;
    private readonly List<int> _members = new();
    private readonly List<int> _places = new();
    private readonly List<int> _wearable = new();
    private bool _cannotRemove;
    /// <summary>The item pictures, cut from SY0's picture 2 and kept, one texture per item.</summary>
    private readonly Dictionary<int, Texture2D> _icons = new();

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
    /// <summary>The items the member can wear in the slot (the last one is None, for the gear and the guard).</summary>
    public IReadOnlyList<int> Wearable => _wearable;
    /// <summary>The panel shows the "Cannot remove" word instead of a list: the slot holds something that cannot be
    /// taken off and the member has nothing to wear there (the executable's flag bit 0, 0x80087A48).</summary>
    public bool CannotRemove => _cannotRemove;
    /// <summary>The screen closed itself (the circle at its first step): the host shows its own screen again.</summary>
    public event Action? Closed;
    /// <summary>The field's sound player, for the screen's own sounds (the executable's refusals and changes).</summary>
    public FieldSound? Sound { get; set; }

    /// <summary>Prepares the screen to draw.</summary>
    public void Setup(WindowArt art, FieldMenuText text, ItemStats items, ItemNames names, SystemPictures pictures)
    {
        _art = art; _text = text; _items = items; _names = names; _pictures = pictures;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Opens the screen on the party's members, the cursor on <paramref name="member"/> (the party's leader
    /// when it is -1).</summary>
    public void Open(FieldWorld world, int member = -1)
    {
        _world = world; At = Stage.Member; EquipChoice = 0; SlotAt = 0; WearAt = 0;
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
        switch (At)
        {
            case Stage.Member when MemberAt >= 0 && EquipChoice == 0:
                At = Stage.Slot; SlotAt = 0;
                break;
            case Stage.Member when MemberAt >= 0:
                Optimize();
                break;
            case Stage.Slot:
                ListWearable();
                At = Stage.Item; WearAt = 0;
                break;
            case Stage.Item when _cannotRemove:
                // The executable refuses the choice when the slot has nothing to wear (the flag bit 0, 0x80087C78).
                Sound?.PlaySound(3, 0);
                break;
            case Stage.Item when WearAt < _wearable.Count:
                if (Wear(_members[MemberAt], SlotAt, _wearable[WearAt]))
                {
                    At = Stage.Slot;
                    Sound?.PlaySound(1, 0);
                }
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
        switch (At)
        {
            case Stage.Member: At = Stage.Choice; break;
            case Stage.Slot: At = Stage.Member; break;
            case Stage.Item: At = Stage.Slot; break;
            case Stage.Choice: Closed?.Invoke(); return;
        }
        QueueRedraw();
    }

    /// <summary>
    /// The retail's Optimize command (the scene effect 0x800872B0, the cases at 0x80011F08): the weapon gets the
    /// item with the best attack (the stat 4) and the body and the head the item with the best defence (the stat 5),
    /// among the items the member can wear there; the gear and the guard are left alone. It sounds when it has put
    /// something on (0x80087B50) and refuses with a sound when it has not (0x80087904).
    /// </summary>
    private void Optimize()
    {
        if (MemberAt < 0) return;
        int character = _members[MemberAt];
        bool changed = false;
        foreach (int slot in new[] { 0, 2, 3 })
        {
            int stat = slot == 0 ? FieldCharacter.Atp : FieldCharacter.Dfp;
            var record = _world.Characters[character];
            // The items the member can wear in the slot (the executable's list builder, 0x80035980).
            var items = _world.CarriedItems().Where(item => _items.Wearable(item, character, slot)).ToList();
            if (items.Count == 0) continue;
            // The best one comes last (the executable sorts the list by the stat, 0x80035AB8).
            int best = items.OrderBy(item => _items.Effect(item, stat)).Last();
            // Only when it beats the one on the member (0x80087384).
            if (_items.Effect(record.Equipment(slot), stat) >= _items.Effect(best, stat)) continue;
            if (Wear(character, slot, best)) changed = true;
        }
        Sound?.PlaySound(changed ? 1 : 3, 0);
    }

    private static int Wrap(int value, int step, int count) => count == 0 ? 0 : (value + step + count) % count;

    /// <summary>
    /// The list of the items the member can wear in the slot (the executable's list builder, 0x80035980). The gear and
    /// the guard get the "None" row (the executable's per-slot table, 0x80011F68); the weapon, the body and the head
    /// do not, and when they have nothing to wear the panel shows the "Cannot remove" word instead of a list.
    /// </summary>
    private void ListWearable()
    {
        int character = _members[MemberAt];
        _wearable.Clear();
        _wearable.AddRange(_world.CarriedItems().Where(item => _items.Wearable(item, character, SlotAt)));
        _cannotRemove = false;
        if (CanRemove(SlotAt)) _wearable.Add(-1);
        else if (_wearable.Count == 0) _cannotRemove = true;
    }

    /// <summary>
    /// Whether what the member wears in <paramref name="slot"/> can be taken off: the gear and the guard can (the
    /// executable's per-slot table at 0x80011F68 sends them to 0x80087A98, which adds the "None" row), the weapon,
    /// the body and the head cannot (0x80087A48).
    /// </summary>
    private static bool CanRemove(int slot) => slot is 1 or 4;

    /// <summary>
    /// Puts <paramref name="item"/> (-1 for None) on <paramref name="character"/> in <paramref name="slot"/>: the item
    /// leaves the bag and the one taken off returns to it (the executable's write-back, 0x800369BC, which returns the
    /// old one to the bag first). Says whether the item went on.
    /// </summary>
    private bool Wear(int character, int slot, int item)
    {
        var record = _world.Characters[character];
        if (item >= 0 && _world.ItemCounts[item] == 0) return false;
        int old = record.Equipment(slot);
        if (old >= 0) _world.AddItem(old);
        if (item >= 0) _world.RemoveItem(item);
        record.Equip(slot, item, _items);
        return true;
    }

    private string ItemName(int item) => item < 0 ? _text.None : new string((_names[item] ?? "").Where(c => c >= ' ').ToArray());

    /// <summary>
    /// The item's picture (the executable's 0x80083B20): the 12 by 12 cell of SY0's picture 2 that the item number picks
    /// out, in the item's own palette. Null for the "None" row and for an item number the sheet does not hold.
    /// </summary>
    private Texture2D? Icon(int item)
    {
        if (item < 0) return null;
        if (_icons.TryGetValue(item, out var texture)) return texture;
        byte icon = _names.Icon(item);
        if (icon == ItemNames.Unused) return null;
        return _icons[item] = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(_pictures.ItemIcon(item, icon)));
    }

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
        // The list of the items, ten rows at a time (0x80088974): the pictures in the panel's first column (16) and the
        // names in the column after them (28, the executable draws them at 0x80088A10); the "Cannot remove" word
        // stands in the first column when the slot has nothing to wear (0x80088898).
        _art.DrawWindow(this, ItemArea);
        if (_cannotRemove)
        {
            _art.Write(this, _text.CannotRemove, ItemArea.Position.X + 16, ItemArea.Position.Y + 6, White);
            return;
        }
        int fits = (ItemArea.Size.Y - 8) / ItemLineStep, first = Math.Max(0, Math.Min(WearAt - fits / 2, _wearable.Count - fits));
        for (int line = 0; line < fits && first + line < _wearable.Count; line++)
        {
            int y = ItemArea.Position.Y + 6 + ItemLineStep * line;
            if (first + line == WearAt) DrawRect(new Rect2(ItemArea.Position.X + 4, y - 1, ItemArea.Size.X - 8, LineStep), Box);
            int item = _wearable[first + line];
            if (Icon(item) is { } icon) DrawTexture(icon, new Vector2(ItemArea.Position.X + 16, y));
            _art.Write(this, ItemName(item), ItemArea.Position.X + 28, y, White);
        }
    }

}
