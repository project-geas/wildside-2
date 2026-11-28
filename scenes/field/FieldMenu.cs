// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The field menu, on the 320 by 240 screen: the eight commands of the executable (<see cref="FieldMenuText"/>), of which
/// Items works; Items lists the carried items with their counts, and an item usable in the field
/// (<see cref="ItemStats.FieldUsable"/>) is used on a member of the running scenario's party chosen from its names and
/// HP (<see cref="FieldWorld.UseItem"/>). Up and Down move, the cross chooses, the circle goes back and closes.
/// </summary>
/// <remarks>
/// <b>Not established.</b> The button that opens the menu (here Triangle), the windows' places and sizes, the item
/// list's order (here by item number) and what the other seven commands show: the executable's menu code (SYS/MENU.OVR
/// with the screens in WILDARM2.EXE from 0x8007E000) was not read beyond the item use, and no footage of the menu was
/// measured.
/// </remarks>
public partial class FieldMenu : Node2D
{
    public enum Stage { Closed, Commands, Items, Members }

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);
    private static readonly Rect2I CommandArea = new(8, 8, 72, 8 + 12 * FieldMenuText.Commands),
        ListArea = new(84, 8, 228, 160), MemberArea = new(84, 172, 228, 60);
    private const int LineStep = 12, ListLines = 12;

    private WindowArt _art = null!;
    private FieldMenuText _text = null!;
    private FieldWorld _world = null!;
    private ItemStats _items = null!;
    private ItemNames _names = null!;
    private List<int> _carried = new();
    private List<int> _members = new();

    public Stage At { get; private set; }
    public int Command { get; private set; }
    public int ItemAt { get; private set; }
    public int MemberAt { get; private set; }

    /// <summary>The menu closed: the field goes on.</summary>
    public event Action? Closed;

    public void Setup(WindowArt art, FieldMenuText text, ItemStats items, ItemNames names)
    {
        _art = art; _text = text; _items = items; _names = names;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>The items listed (item numbers) and the members offered (character numbers), for the checks.</summary>
    public IReadOnlyList<int> Carried => _carried;
    public IReadOnlyList<int> Members => _members;

    public void Open(FieldWorld world)
    {
        _world = world;
        At = Stage.Commands; Command = FieldMenuText.ItemsCommand;
        Visible = true;
        QueueRedraw();
    }

    private void Close()
    {
        At = Stage.Closed;
        Visible = false;
        Closed?.Invoke();
    }

    /// <summary>Handles a button while the menu is open; true when it was the menu's.</summary>
    public bool Press(InputEvent input)
    {
        if (At == Stage.Closed) return false;
        if (input.IsActionPressed("ps_up")) Move(-1);
        else if (input.IsActionPressed("ps_down")) Move(1);
        else if (input.IsActionPressed("ps_cross")) Confirm();
        else if (input.IsActionPressed("ps_circle") || input.IsActionPressed("ps_triangle")) Back();
        else return false;
        return true;
    }

    public void Move(int step)
    {
        switch (At)
        {
            case Stage.Commands: Command = (Command + step + FieldMenuText.Commands) % FieldMenuText.Commands; break;
            case Stage.Items when _carried.Count > 0: ItemAt = (ItemAt + step + _carried.Count) % _carried.Count; break;
            case Stage.Members when _members.Count > 0: MemberAt = (MemberAt + step + _members.Count) % _members.Count; break;
        }
        QueueRedraw();
    }

    public void Confirm()
    {
        switch (At)
        {
            case Stage.Commands when Command == FieldMenuText.ItemsCommand:
                ListItems();
                At = Stage.Items; ItemAt = 0;
                break;
            case Stage.Items when ItemAt < _carried.Count && _items.FieldUsable(_carried[ItemAt]):
                _members.Clear();
                for (int i = 0; i < FieldWorld.PartySize; i++)
                    if (_world.PartyMembers[_world.Scenario * FieldWorld.PartySize + i] is var member and >= 0) _members.Add(member);
                if (_members.Count == 0) _members.Add(_world.PartyLeaders[_world.Scenario]);
                At = Stage.Members; MemberAt = 0;
                break;
            case Stage.Members when MemberAt < _members.Count:
                int item = _carried[ItemAt];
                if (_world.UseItem(item, _members[MemberAt], _items) && _world.ItemCounts[item] == 0)
                {
                    ListItems();
                    ItemAt = Math.Min(ItemAt, Math.Max(0, _carried.Count - 1));
                    At = Stage.Items;
                }
                break;
        }
        QueueRedraw();
    }

    public void Back()
    {
        At = At switch { Stage.Members => Stage.Items, Stage.Items => Stage.Commands, _ => Stage.Closed };
        if (At == Stage.Closed) { Close(); return; }
        QueueRedraw();
    }

    private void ListItems()
    {
        _carried = Enumerable.Range(0, ItemNames.Count).Where(item => _world.ItemCounts[item] > 0 && !string.IsNullOrEmpty(_names[item])).ToList();
    }

    public override void _Draw()
    {
        if (At == Stage.Closed || _art == null) return;
        _art.DrawWindow(this, CommandArea);
        for (int i = 0; i < FieldMenuText.Commands; i++)
        {
            int top = CommandArea.Position.Y + 6 + LineStep * i;
            if (i == Command) DrawRect(new Rect2(CommandArea.Position.X + 4, top - 1, CommandArea.Size.X - 8, LineStep), Box);
            _art.Write(this, _text.CommandNames[i], CommandArea.Position.X + 8, top, i == FieldMenuText.ItemsCommand ? White : Grey);
        }
        if (At is Stage.Items or Stage.Members)
        {
            _art.DrawWindow(this, ListArea);
            int first = Math.Max(0, Math.Min(ItemAt - ListLines / 2, _carried.Count - ListLines));
            for (int line = 0; line < ListLines && first + line < _carried.Count; line++)
            {
                int item = _carried[first + line], top = ListArea.Position.Y + 6 + LineStep * line;
                if (first + line == ItemAt) DrawRect(new Rect2(ListArea.Position.X + 4, top - 1, ListArea.Size.X - 8, LineStep), Box);
                var colour = _items.FieldUsable(item) ? White : Grey;
                _art.Write(this, _names[item] ?? "", ListArea.Position.X + 8, top, colour);
                string count = _world.ItemCounts[item].ToString(System.Globalization.CultureInfo.InvariantCulture);
                _art.Write(this, count, ListArea.End.X - 8 - _art.Measure(count), top, colour);
            }
        }
        if (At == Stage.Members)
        {
            _art.DrawWindow(this, MemberArea);
            for (int i = 0; i < _members.Count && i < 4; i++)
            {
                var record = _world.Characters[_members[i]];
                int top = MemberArea.Position.Y + 6 + LineStep * i;
                if (i == MemberAt) DrawRect(new Rect2(MemberArea.Position.X + 4, top - 1, MemberArea.Size.X - 8, LineStep), Box);
                _art.Write(this, FieldWorld.NameText(_world.CharacterNames[_members[i]]), MemberArea.Position.X + 8, top, White);
                string hp = $"{record.Hp}/{record.MaxHp}";
                _art.Write(this, hp, MemberArea.End.X - 8 - _art.Measure(hp), top, White);
            }
        }
    }
}
