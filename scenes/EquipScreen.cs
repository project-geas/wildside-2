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
/// (at 10 and 55, each in a box, 0x800881E8), the member list in two columns of three (the member's portrait and
/// his name, 0x800882C8), the slot list with the slot's name over the item on the member (0x800884D4), the item's detail (the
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
/// <para><b>The item's detail.</b> The detail writer (0x80082F2C) writes the nine stats twelve pixels apart from the
/// panel's +48: the stat's name at the +8 in the green (the colour 5), the member's own gear total at the +84 in the
/// white (the colour 0) and, where the item under the cursor counts for something else, the item's own number at the
/// +120, in the gold (the colour 1) when the item lifts the stat and in the grey (the colour 4) when it takes from
/// it.</para>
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
        HeaderArea = new(160, 52, 160, 24), ItemArea = new(160, 76, 160, 142), HelpArea = new(0, 218, 320, 22);
    /// <summary>The lists' lines are 12 apart, as the field menu's are.</summary>
    public const int LineStep = 12;
    /// <summary>Where the detail column's arrow stands: the executable's arrow column (the tail of the detail
    /// writer, 0x80083148) puts it at the x 110 of the names' column, ten pixels before the item's own number,
    /// one pixel below the row's top.</summary>
    public const int ArrowX = 118;
    /// <summary>The frame the arrows run through (the executable's arrow drawer takes the counter at 0x800F61CC).</summary>
    public static int ArrowFrame => (int)(Godot.Engine.GetProcessFrames() % SystemPictures.ArrowFrames);
    /// <summary>Where the second bar's two commands stand (the draw routine at 0x800881E8: the first at 10, the
    /// second at 12 + the first command's width, which is 55).</summary>
    public const int CommandX = 10, OptimizeX = 55;
    /// <summary>The member list's cells: two columns of three, the columns 100 apart and the rows 52 (the draw
    /// routine at 0x800882C8).</summary>
    public const int MemberColumnStep = 100, MemberRowStep = 52;
    /// <summary>What stands in a member's cell: the portrait at the cell's +2, +4 and the name at its +32, +4 (the
    /// draw routine at 0x800882C8 draws the portrait with the party's portrait writer 0x80081F34 and the name with
    /// the name writer 0x8008201C, which writes it in the gothic font).</summary>
    public const int MemberPortraitX = 2, MemberPortraitY = 4, MemberNameX = 32, MemberNameY = 4;
    /// <summary>The frame round the member under the cursor: 100 by 50, its left two pixels before the cell (the
    /// selection frame 0x80084D20, which the executable draws in the member list with its style 4).</summary>
    public const int MemberFrameWidth = 100, MemberFrameHeight = 50;
    /// <summary>The slot list's rows are 26 apart, the slot's name over the item on the member (0x800884D4).</summary>
    public const int SlotRowStep = 26;
    /// <summary>The item list's rows are 13 apart (0x80088974).</summary>
    public const int ItemLineStep = 13;
    /// <summary>The two stats the executable writes in their own way (the detail writer 0x80082F2C): the parry as a
    /// percentage and the luck as a grade.</summary>
    public const int ParryStat = 7, LuckStat = 8;

    /// <summary>The field's text colours, as the disc's palettes hold them: the executable's colour table (the live
    /// one at 0x800FB1E8, its first copy in the file at 0x800EB1E8) sends the colour 0 to the palette 14, the colour 1
    /// to the 13, the colour 4 to the 10 and the colour 5 to the 9 of SYS/SY0.BIN, and each of them holds its ink at
    /// the colour 8.</summary>
    private static readonly Color White = WindowArt.Ink0, Green = WindowArt.Ink5, Gold = WindowArt.Ink1,
        Grey = WindowArt.Ink4, Box = WindowArt.Box;

    private WindowArt _art = null!;
    private FieldMenuText _text = null!;
    private ItemStats _items = null!;
    private ItemNames _names = null!;
    /// <summary>The item's picture (the executable's 0x80083B20), asked of the content that owns it.</summary>
    private Func<int, Texture2D?>? _icons;
    /// <summary>The characters' portraits, the member list's faces (the system pictures' picture 3), asked of the
    /// content that owns them.</summary>
    private Func<int, Texture2D?>? _faces;
    /// <summary>The arrows of the detail column (the system pictures' picture 1), asked of the content that owns
    /// them: the frame and whether the arrow points up.</summary>
    private Func<int, bool, Texture2D?>? _arrows;
    /// <summary>The command icons (the system pictures' picture 1), asked of the content that owns them: the number
    /// of the command. The title bar carries the icon of the command that opened the screen.</summary>
    private Func<int, Texture2D?>? _commandIcons;
    private FieldWorld _world = null!;
    private readonly List<int> _members = new();
    private readonly List<int> _places = new();
    private readonly List<int> _wearable = new();
    private bool _cannotRemove;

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
    public void Setup(WindowArt art, FieldMenuText text, ItemStats items, ItemNames names, Func<int, Texture2D?> icons,
        Func<int, Texture2D?> faces, Func<int, bool, Texture2D?> arrows, Func<int, Texture2D?>? commandIcons = null)
    {
        _art = art; _text = text; _items = items; _names = names; _icons = icons; _faces = faces; _arrows = arrows;
        _commandIcons = commandIcons;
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
        Sound?.PlaySound(0, 0);
        QueueRedraw();
    }

    /// <summary>Moves the cursor between the ranks or toggles the horizontal command bar (left and right).</summary>
    public void MoveRank(int step)
    {
        if (At == Stage.Choice) { EquipChoice ^= 1; Sound?.PlaySound(0, 0); QueueRedraw(); return; }
        if (At != Stage.Member) return;
        Rank = Wrap(Rank, step, 2);
        Clamp();
        Sound?.PlaySound(0, 0);
        QueueRedraw();
    }

    /// <summary>Switches the active party member while viewing equipment slots (L1 and R1).</summary>
    public void SwitchMember(int step)
    {
        if (At != Stage.Slot || _members.Count <= 1) return;
        MemberAt = Wrap(MemberAt, step, _members.Count);
        int place = _places[MemberAt];
        Rank = place / FieldWorld.RankSize;
        Column = place % FieldWorld.RankSize;
        Sound?.PlaySound(0, 0);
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
        Sound?.PlaySound(1, 0);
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
                Sound?.PlaySound(1, 0);
                break;
            case Stage.Member when MemberAt >= 0:
                Optimize();
                break;
            case Stage.Slot:
                ListWearable();
                At = Stage.Item; WearAt = 0;
                Sound?.PlaySound(1, 0);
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
        Sound?.PlaySound(2, 0);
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
    /// The member's total for a stat with their current equipment (0x80035434, <see cref="FieldCharacter.DerivedStat"/>).
    /// </summary>
    private int GearStat(int character, int stat) => _world.Characters[character].DerivedStat(stat, _items);

    /// <summary>
    /// The member's total for a stat with the item under the cursor on (the executable's 0x80035434, which replaces
    /// the slot under the cursor's own item with the item under the cursor). The item panel's second column shows this
    /// total and the arrow says whether it is more or less than the member's own.
    /// </summary>
    public int TotalWithCursor(int stat) => MemberAt < 0 ? 0
        : TotalWith(_members[MemberAt], stat, WearAt < _wearable.Count ? _wearable[WearAt] : -1);

    private int TotalWith(int character, int stat, int wearing) =>
        _world.Characters[character].DerivedStat(stat, _items, SlotAt, wearing);

    /// <summary>
    /// The stat's value as the executable writes it (the detail writer 0x80082F2C): the parry as a percentage
    /// ("%2d%%"), the luck as its grade (the executable's table at 0x800186FC) and the rest as a number in three
    /// characters ("%3d").
    /// </summary>
    private string StatValue(int stat, int value)
    {
        if (stat == ParryStat) return value.ToString(CultureInfo.InvariantCulture).PadLeft(2) + "%";
        if (stat == LuckStat && _text.LockGrades.Length > 0)
        {
            int grade = Math.Clamp(value, 0, _text.LockGrades.Length - 1);
            return _text.LockGrades[grade];
        }
        return value.ToString(CultureInfo.InvariantCulture).PadLeft(3);
    }

    /// <summary>
    /// The item's picture (the executable's 0x80083B20): the 12 by 12 cell of SY0's picture 2 that the item number picks
    /// out, in the item's own palette. Null for the "None" row and for an item number the sheet does not hold.
    /// </summary>
    private Texture2D? Icon(int item) => item < 0 || _icons is null ? null : _icons(item);

    public override void _Draw()
    {
        if (_art is null || _world is null) return;
        _art.DrawWindow(this, TitleArea);
        // The title bar's picture: the Equip command's own icon, as the executable draws it at the window's +6, +4
        // (the routine 0x80083690, which the item screen calls with the Items command's icon and the Auto screen
        // with the Auto command's).
        if (_commandIcons is { } commands && commands(FieldMenuText.EquipCommand) is { } command)
            DrawTexture(command, new Vector2(TitleArea.Position.X + 6, TitleArea.Position.Y));
        _art.Write(this, _text.CommandNames[FieldMenuText.EquipCommand], TitleArea.Position.X + 24, TitleArea.Position.Y + 6, White);
        // The second bar: the two commands, "Equip" and "Optimize" (the table at 0x80018B80), each in a box; the
        // boxes show while the choice is up (the draw routine at 0x800881E8).
        _art.DrawWindow(this, BarArea);
        Command(0, _text.CommandNames[FieldMenuText.EquipCommand], CommandX);
        Command(1, _text.Optimize, OptimizeX);
        // The executable shows the member list and the slot list together, and the item panel alone (0x80087AF4).
        if (At == Stage.Item) DrawItems();
        else { DrawMembers(); DrawSlots(); }
        _art.DrawWindow(this, HelpArea);
        int helpItem = At == Stage.Item && WearAt >= 0 && WearAt < _wearable.Count ? _wearable[WearAt]
            : At == Stage.Slot && MemberAt >= 0 && MemberAt < _members.Count ? _world.Characters[_members[MemberAt]].Equipment(SlotAt) : -1;
        if (helpItem >= 0)
        {
            string desc = _names.Description(helpItem);
            if (desc.Length > 0) _art.Write(this, desc, HelpArea.Position.X + 8, HelpArea.Position.Y + 6, White);
        }
    }

    /// <summary>The second bar's command: its word, in the white the executable writes it in, and the box round the
    /// chosen one, which the executable draws whatever step the screen is on (0x800881E8).</summary>
    private void Command(int index, string label, int x)
    {
        if (EquipChoice == index)
            DrawRect(new Rect2(BarArea.Position.X + x - 4, BarArea.Position.Y + 6, _art.Measure(label) + 8, LineStep), Box);
        _art.Write(this, label, BarArea.Position.X + x, BarArea.Position.Y + 6, White);
    }

    /// <summary>The member list (the first window): two columns of three, each member's portrait and his name (the
    /// draw routine at 0x800882C8). The health is not in this list: the executable draws the portrait and the name
    /// and nothing else, and the member's health is shown in the item's detail instead (0x80082F2C).</summary>
    private void DrawMembers()
    {
        _art.DrawWindow(this, MemberArea);
        for (int i = 0; i < _members.Count; i++)
        {
            int x = MemberArea.Position.X + 8 + MemberColumnStep * (i / FieldWorld.RankSize);
            int y = MemberArea.Position.Y + 6 + MemberRowStep * (i % FieldWorld.RankSize);
            if (At == Stage.Member && i == MemberAt)
                DrawRect(new Rect2(x - 2, y, MemberFrameWidth, MemberFrameHeight), Box);
            int member = _members[i];
            if (_faces is not null && _faces(member) is { } face)
                DrawTexture(face, new Vector2(x + MemberPortraitX, y + MemberPortraitY));
            _art.Write(this, FieldWorld.NameText(_world.CharacterNames[member]), x + MemberNameX, y + MemberNameY, White);
        }
    }

    /// <summary>
    /// The slot list (the third window): the slot's name over the item on the member (0x800884D4). The executable
    /// writes the slot's name in the dimmer colour (the colour 5) and the item's picture at the cell's +8, +13 and
    /// its name at the +20, +13 in the white one, and writes nothing of the item when the slot is empty.
    /// </summary>
    private void DrawSlots()
    {
        _art.DrawWindow(this, SlotArea);
        if (MemberAt < 0) return;
        var member = _world.Characters[_members[MemberAt]];
        for (int slot = 0; slot < FieldMenuText.Slots; slot++)
        {
            int y = SlotArea.Position.Y + 6 + SlotRowStep * slot;
            // The frame round the slot under the cursor stands on the item's row: the window's width less twelve by
            // twelve, six pixels before the row (0x800885F0).
            if (At == Stage.Slot && slot == SlotAt)
                DrawRect(new Rect2(SlotArea.Position.X + 6, y + 13, SlotArea.Size.X - 12, LineStep), Box);
            _art.Write(this, _text.SlotNames[slot], SlotArea.Position.X + 8, y, Green);
            int item = member.Equipment(slot);
            if (item < 0) continue;
            if (Icon(item) is { } icon) DrawTexture(icon, new Vector2(SlotArea.Position.X + 8, y + 13));
            _art.Write(this, ItemName(item), SlotArea.Position.X + 20, y + 13, White);
        }
    }

    /// <summary>The item panel: the detail column (the second window), the header (the sixth) and the list of the
    /// items (the fifth), the three the executable shows while the items are chosen.</summary>
    private void DrawItems()
    {
        if (MemberAt < 0) return;
        int member = _members[MemberAt];
        var record = _world.Characters[member];
        // The detail (the executable's 0x80082F2C and the panel's own code at 0x800886C8): the member's portrait at
        // the panel's +10, +10 and his name at its +40, +10; then the nine stats, twelve pixels apart from the +48:
        // the stat's name at the +8 and the member's gear total for it at the +92. The panel does not show the
        // member's health: the executable draws the portrait and the name, and the health is not in it.
        _art.DrawWindow(this, DetailArea);
        if (_faces is not null && _faces(member) is { } face)
            DrawTexture(face, new Vector2(DetailArea.Position.X + 10, DetailArea.Position.Y + 10));
        _art.Write(this, FieldWorld.NameText(_world.CharacterNames[member]), DetailArea.Position.X + 40, DetailArea.Position.Y + 10, White);
        // The item under the cursor and its effect on each of the nine stats (the executable's detail writer
        // 0x80082F2C): the member's own gear total stands at the +92 and the total with the item on at the +128, in
        // the gold when the item lifts the stat and in the grey when it takes from it; the column stays empty when
        // the two are the same, and the luck has no second column at all.
        int wearing = WearAt < _wearable.Count ? _wearable[WearAt] : -1;
        for (int stat = 0; stat < _text.StatNames.Length; stat++)
        {
            int y = DetailArea.Position.Y + 48 + LineStep * stat;
            _art.Write(this, _text.StatNames[stat], DetailArea.Position.X + 8, y, Green);
            int own = GearStat(member, stat);
            _art.Write(this, StatValue(stat, own), DetailArea.Position.X + 92, y, White);
            // The luck has no second column (the executable writes its grade alone, at the +92), and the arrow it
            // draws for it stands in a place of its own: the executable's arrow column puts it at the +142 less a
            // table of the grades' places, which the game keeps in its own memory (0x800BDE8) and which is in no
            // file of the discs, so the place of that arrow is not known here.
            if (stat == LuckStat) continue;
            int effect = TotalWith(member, stat, wearing);
            if (effect == own) continue;
            _art.Write(this, StatValue(stat, effect), DetailArea.Position.X + 128, y, effect > own ? Gold : Grey);
            // The arrow between the two values (the executable's arrow column, the tail of the detail writer at
            // 0x80083148): it points up when the item lifts the stat and down when it takes from it, and it runs
            // through the eight frames of the sprite.
            if (_arrows is { } arrow && arrow(ArrowFrame, effect > own) is { } picture)
                DrawTexture(picture, new Vector2(DetailArea.Position.X + ArrowX, y + 1));
        }
        // The header: the item on the member in the slot under the cursor (0x80088B40).
        _art.DrawWindow(this, HeaderArea);
        _art.Write(this, ItemName(record.Equipment(SlotAt)), HeaderArea.Position.X + 60, HeaderArea.Position.Y + 6, White);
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
