// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// An item shop (<see cref="ItemShop"/>) on the 320 by 240 screen: the shop's lines in the message window, Buy and Sell
/// with the executable's words (<see cref="FieldMenuText.ShopWords"/>), the goods with their prices or the bag with
/// the counts owned, the count chosen with Up and Down (Left and Right by ten), then the total asked. A piece of
/// equipment the party already has (carried or worn) asks first; one bought can be put on a member at once. The circle
/// goes back; from the first choice it says the farewell and closes.
/// </summary>
/// <remarks>
/// <para><b>From the executable.</b> The three shops are the same code in SYS/UTIL.OVR's segments 4, 5 and 6, each with
/// its own 4756-byte data block (the shop's lines). The item shop's main routine is 0x8017B66C and the item list's rows
/// are laid out by the code at 0x8017B8C0: ten rows to a page, thirteen apart, the first six below the window's top. A
/// row holds the item's icon eight pixels from the window's left, the name twenty and the price in a six-character
/// field a hundred (the executable prints it with "%6d"), and the frame round the chosen row stands four pixels left of
/// the name and is as wide as the name's letters take plus eight (the selection frame is drawn by 0x80084D20, style 2).
/// The Buy and Sell words stand ten and forty-four pixels from their window's left, on its first line (0x8017B7B4).</para>
/// <para>The list is written in the game's own gothic font, the one the field's words use, and not in the field's small
/// font: the executable's row code (0x8018D138) writes the name with the font's own mode (zero) and its advance (eight,
/// which the writer turns into seven pixels a character) and writes the price the same way (0x8018D17C).</para>
/// <para><b>Not established.</b> The windows' places and sizes: the shop's windows are set up at run time (the code reads
/// them from 0x8011B080) and no footage of a shop was measured, so the windows here keep the places they had.</para>
/// </remarks>
public partial class ShopScreen : Node2D
{
    public enum Stage { Closed, Choose, BuyList, BuyAsk, BuyCount, BuyConfirm, EquipAsk, EquipWho, SellList, SellCount, SellConfirm, Farewell, Notice }

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);
    private static readonly Rect2I MessageArea = new(8, 12, 304, 28), ChoiceArea = new(8, 42, 80, 24), ListArea = new(92, 42, 220, 144),
        GellaArea = new(8, 189, 80, 28), AskArea = new(92, 189, 218, 36);
    private const int LineStep = 12;
    /// <summary>The item list's rows: ten of them, thirteen apart, the first six below the window's top.</summary>
    public const int ListRows = 10, ListStep = 13, ListTop = 6;
    /// <summary>A row's places in the list's window: the icon, the name and the price's six-character field.</summary>
    public const int ListIconX = 8, ListNameX = 20, ListPriceX = 100, ListPriceWidth = 6;
    /// <summary>The Buy and Sell words' places in their window's left.</summary>
    public const int BuyX = 10, SellX = 44;
    /// <summary>The frame round the chosen word or row: four to the left, the letters' width plus eight, twelve high.</summary>
    public const int FrameLeft = 4, FrameHeight = 12;

    private WindowArt _art = null!;
    private FieldMenuText _words = null!;
    private Wol.Games.Wild2.Title.MenuText _menuText = null!;
    private ItemStats _items = null!;
    private ItemNames _names = null!;
    private FieldWorld _world = null!;
    private ItemShop _shop = null!;
    private List<int> _list = new();
    private List<int> _members = new();
    private Func<int, Texture2D?> _icons = null!;
    private int _scroll;
    private Stage _after;
    private string _message = "";

    public Stage At { get; private set; }
    public int Choice { get; private set; }
    public int ListAt { get; private set; }
    public int Count { get; private set; }
    public bool Yes { get; private set; } = true;
    public int MemberAt { get; private set; }

    /// <summary>The shop closed: the field goes on.</summary>
    public event Action? Closed;

    public IReadOnlyList<int> Listed => _list;
    public string Message => _message;

    public void Setup(WindowArt art, FieldMenuText words, Wol.Games.Wild2.Title.MenuText menuText, ItemStats items, ItemNames names,
        Func<int, Texture2D?> icons)
    {
        _art = art; _words = words; _menuText = menuText; _items = items; _names = names; _icons = icons;
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void Open(FieldWorld world, ItemShop shop)
    {
        _world = world; _shop = shop;
        At = Stage.Choose; Choice = 0;
        _message = shop.Line(ItemShop.Welcome);
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Resident SYSSND.BIN sound seam (0 move, 1 confirm, 2 cancel).</summary>
    public IFieldSound? Sound { get; set; }

    public bool Press(InputEvent input)
    {
        if (At == Stage.Closed) return false;
        if (input.IsActionPressed("ps_up")) { Move(-1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_down")) { Move(1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_left") || input.IsActionPressed("ps_l1"))
        { Move(At is Stage.BuyCount or Stage.SellCount ? 10 : -1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_right") || input.IsActionPressed("ps_r1"))
        { Move(At is Stage.BuyCount or Stage.SellCount ? -10 : 1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_cross")) { Confirm(); Sound?.PlaySound(1, 0); }
        else if (input.IsActionPressed("ps_circle")) { Back(); Sound?.PlaySound(2, 0); }
        else return false;
        return true;
    }

    private static int Wrap(int value, int step, int count) => count == 0 ? 0 : ((value + Math.Sign(step)) % count + count) % count;

    public void Move(int step)
    {
        switch (At)
        {
            case Stage.Choose: Choice = Wrap(Choice, step, 2); break;
            case Stage.BuyList or Stage.SellList: ListAt = Wrap(ListAt, step, _list.Count); ScrollToList(); break;
            case Stage.BuyCount: Count = Math.Clamp(Count - step, 1, Math.Max(1, MostBuyable())); break;
            case Stage.SellCount: Count = Math.Clamp(Count - step, 1, Math.Max(1, _world.ItemCounts[_list[ListAt]])); break;
            case Stage.BuyAsk or Stage.BuyConfirm or Stage.EquipAsk or Stage.SellConfirm: Yes = !Yes; break;
            case Stage.EquipWho: MemberAt = Wrap(MemberAt, step, _members.Count); break;
        }
        QueueRedraw();
    }

    private int Item => _list[ListAt];

    /// <summary>Keeps the chosen row in the list's window: the retail's list scrolls a row at a time.</summary>
    private void ScrollToList()
    {
        if (ListAt < _scroll) _scroll = ListAt;
        else if (ListAt >= _scroll + ListRows) _scroll = ListAt - ListRows + 1;
        if (_scroll > Math.Max(0, _list.Count - ListRows)) _scroll = Math.Max(0, _list.Count - ListRows);
        if (_scroll < 0) _scroll = 0;
    }

    private int MostBuyable() => ItemShop.MostAffordable(_items, Item, _world.Gella, _world.ItemCounts[Item]);

    private bool IsEquipment(int item) => Enumerable.Range(0, FieldMenuText.Slots).Any(slot => Enumerable.Range(0, 8).Any(c => _items.Wearable(item, c, slot)));

    private bool Worn(int item) => _world.Characters.Any(record => Enumerable.Range(0, FieldMenuText.Slots).Any(slot => record.Equipment(slot) == item));

    public void Confirm()
    {
        switch (At)
        {
            case Stage.Choose when Choice == 0:
                _list = _shop.Goods.ToList(); ListAt = 0; _scroll = 0;
                At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse);
                break;
            case Stage.Choose:
                _list = _world.CarriedItems().Where(item => !string.IsNullOrEmpty(_names[item])).ToList();
                ListAt = 0; _scroll = 0;
                At = Stage.SellList; _message = _shop.Line(ItemShop.SellWhat);
                break;
            case Stage.BuyList when _list.Count > 0:
                if (IsEquipment(Item) && (_world.ItemCounts[Item] > 0 || Worn(Item)))
                {
                    At = Stage.BuyAsk; Yes = true;
                    _message = _shop.Line(_world.ItemCounts[Item] > 0 ? ItemShop.AlreadyHave : ItemShop.AlreadyEquipped);
                }
                else StartCount();
                break;
            case Stage.BuyAsk:
                if (Yes) StartCount(); else { At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse); }
                break;
            case Stage.BuyCount:
                At = Stage.BuyConfirm; Yes = true;
                _message = _shop.Line(ItemShop.Total, ItemShop.Cost(_items, Item, Count));
                break;
            case Stage.BuyConfirm:
                if (!Yes) { At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse); break; }
                _world.Gella -= ItemShop.Cost(_items, Item, Count);
                for (int i = 0; i < Count; i++) _world.AddItem(Item);
                if (IsEquipment(Item)) { At = Stage.EquipAsk; Yes = true; _message = _shop.Line(ItemShop.EquipNow); }
                else { At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse); }
                break;
            case Stage.EquipAsk:
                if (!Yes) { At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse); break; }
                _members = Members().Where(member => Enumerable.Range(0, FieldMenuText.Slots).Any(slot => _items.Wearable(Item, member, slot))).ToList();
                if (_members.Count == 0) { At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse); break; }
                MemberAt = 0; At = Stage.EquipWho; _message = _shop.Line(ItemShop.EquipWho);
                break;
            case Stage.EquipWho:
            {
                int member = _members[MemberAt];
                int slot = Enumerable.Range(0, FieldMenuText.Slots).First(s => _items.Wearable(Item, member, s));
                if (_world.RemoveItem(Item) == 0)
                {
                    int old = _world.Characters[member].Equip(slot, Item, _items);
                    if (old >= 0) _world.AddItem(old);
                }
                At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse);
                break;
            }
            case Stage.SellList when _list.Count > 0:
                if (ItemShop.SalePrice(_items, Item, 1) <= 0) break;
                Count = 1; At = Stage.SellCount; _message = _shop.Line(ItemShop.SellHowMany);
                break;
            case Stage.SellCount:
                At = Stage.SellConfirm; Yes = true;
                _message = _shop.Line(ItemShop.SellTotal, ItemShop.SalePrice(_items, Item, Count));
                break;
            case Stage.SellConfirm:
                if (Yes)
                {
                    _world.Gella = Math.Min(ItemShop.MaximumGella, _world.Gella + ItemShop.SalePrice(_items, Item, Count));
                    for (int i = 0; i < Count; i++) _world.RemoveItem(Item);
                    if (_world.ItemCounts[Item] == 0) { _list.RemoveAt(ListAt); ListAt = Math.Max(0, Math.Min(ListAt, _list.Count - 1)); ScrollToList(); }
                }
                At = Stage.SellList; _message = _shop.Line(ItemShop.SellWhat);
                break;
            case Stage.Notice:
                At = _after; _message = _shop.Line(_after == Stage.SellList ? ItemShop.SellWhat : ItemShop.Browse);
                break;
            case Stage.Farewell:
                At = Stage.Closed; Visible = false; Closed?.Invoke();
                break;
        }
        QueueRedraw();
    }

    private void StartCount()
    {
        if (_world.ItemCounts[Item] >= ItemShop.MaximumCount) { Notice(ItemShop.CannotCarry, Stage.BuyList); return; }
        if (_world.Gella < _items.Price(Item)) { Notice(ItemShop.NotEnough, Stage.BuyList); return; }
        Count = 1; At = Stage.BuyCount; _message = _shop.Line(ItemShop.HowMany);
    }

    private void Notice(int line, Stage after) { _after = after; At = Stage.Notice; _message = _shop.Line(line); }

    private List<int> Members()
    {
        var members = new List<int>();
        for (int i = 0; i < FieldWorld.PartySize; i++)
            if (_world.PartyMembers[_world.Scenario * FieldWorld.PartySize + i] is var member and >= 0) members.Add(member);
        if (members.Count == 0) members.Add(_world.PartyLeaders[_world.Scenario]);
        return members;
    }

    public void Back()
    {
        switch (At)
        {
            case Stage.Choose: At = Stage.Farewell; _message = _shop.Line(ItemShop.Farewell); break;
            case Stage.BuyList or Stage.SellList: At = Stage.Choose; _message = _shop.Line(ItemShop.Welcome); break;
            case Stage.BuyAsk or Stage.BuyCount or Stage.BuyConfirm or Stage.EquipAsk or Stage.EquipWho: At = Stage.BuyList; _message = _shop.Line(ItemShop.Browse); break;
            case Stage.SellCount or Stage.SellConfirm: At = Stage.SellList; _message = _shop.Line(ItemShop.SellWhat); break;
            case Stage.Notice or Stage.Farewell: Confirm(); return;
        }
        QueueRedraw();
    }

    private string ItemName(int item) => new string((_names[item] ?? "").Where(c => c >= ' ').ToArray());

    public override void _Draw()
    {
        if (At == Stage.Closed || _art == null) return;
        _art.DrawWindow(this, MessageArea);
        string topLine = At is Stage.BuyList or Stage.SellList && ListAt >= 0 && ListAt < _list.Count && _names.Description(Item) is { Length: > 0 } itemDesc
            ? itemDesc : _message;
        _art.Write(this, topLine, MessageArea.Position.X + 8, MessageArea.Position.Y + 9, White);
        _art.DrawWindow(this, ChoiceArea);
        string[] choices = [_words.ShopWords[FieldMenuText.Buy], _words.ShopWords[FieldMenuText.Sell]];
        int[] places = [BuyX, SellX];
        for (int i = 0; i < 2; i++)
        {
            int x = ChoiceArea.Position.X + places[i], top = ChoiceArea.Position.Y + 6;
            if (At == Stage.Choose && i == Choice)
                DrawRect(new Rect2(x - FrameLeft, top - 1, _art.Measure(choices[i]) + 8, FrameHeight), Box);
            _art.Write(this, choices[i], x, top, White);
        }
        _art.DrawWindow(this, GellaArea);
        string gella = _world.Gella.ToString(CultureInfo.InvariantCulture);
        _art.Write(this, _words.ShopWords[FieldMenuText.ShopGella], GellaArea.Position.X + 8, GellaArea.Position.Y + 3, White);
        _art.Write(this, gella, GellaArea.End.X - 8 - _art.Measure(gella), GellaArea.Position.Y + 14, White);
        bool buying = At is Stage.BuyList or Stage.BuyAsk or Stage.BuyCount or Stage.BuyConfirm or Stage.EquipAsk or Stage.EquipWho
            || At == Stage.Notice && _after == Stage.BuyList;
        bool selling = At is Stage.SellList or Stage.SellCount or Stage.SellConfirm || At == Stage.Notice && _after == Stage.SellList;
        if (buying || selling)
        {
            _art.DrawWindow(this, ListArea);
            for (int line = 0; line < ListRows && _scroll + line < _list.Count; line++)
            {
                int item = _list[_scroll + line], top = ListArea.Position.Y + ListTop + ListStep * line;
                string name = ItemName(item);
                // The frame round the chosen row: four to the left of the name, as wide as the name's letters plus eight.
                if (_scroll + line == ListAt)
                    DrawRect(new Rect2(ListArea.Position.X + ListNameX - FrameLeft, top - 1, _art.Measure(name) + 8, FrameHeight), Box);
                var icon = _icons(item);
                if (icon != null) DrawTexture(icon, new Vector2(ListArea.Position.X + ListIconX, top));
                string right = (buying ? _items.Price(item) : _world.ItemCounts[item]).ToString(CultureInfo.InvariantCulture);
                var colour = buying
                    ? (_items.Price(item) <= _world.Gella ? White : Grey)
                    : (ItemShop.SalePrice(_items, item, 1) > 0 ? White : Grey);
                _art.Write(this, name, ListArea.Position.X + ListNameX, top, colour);
                // The price stands in a six-character field a hundred from the window's left: the retail prints it with
                // "%6d" (the string at 0x8001865A), so the number is right-aligned in the field's six characters.
                _art.Write(this, right, ListArea.Position.X + ListPriceX + _art.Measure(right.PadLeft(ListPriceWidth)) - _art.Measure(right), top, colour);
            }
        }
        if (At is Stage.BuyList or Stage.SellList && ListAt >= 0 && ListAt < _list.Count)
        {
            _art.DrawWindow(this, AskArea);
            _art.Write(this, _words.ShopWords[FieldMenuText.NumberOwned], AskArea.Position.X + 8, AskArea.Position.Y + 9, White);
            string owned = _world.ItemCounts[Item].ToString(CultureInfo.InvariantCulture);
            _art.Write(this, owned, AskArea.End.X - 8 - _art.Measure(owned), AskArea.Position.Y + 9, White);
        }
        if (At is Stage.BuyCount or Stage.SellCount)
        {
            _art.DrawWindow(this, AskArea);
            _art.Write(this, _words.ShopWords[FieldMenuText.NumberOfItems], AskArea.Position.X + 8, AskArea.Position.Y + 6, White);
            string count = Count.ToString(CultureInfo.InvariantCulture);
            _art.Write(this, count, AskArea.End.X - 8 - _art.Measure(count), AskArea.Position.Y + 6, White);
            _art.Write(this, _words.ShopWords[FieldMenuText.NumberOwned], AskArea.Position.X + 8, AskArea.Position.Y + 6 + LineStep, White);
            string owned = _world.ItemCounts[Item].ToString(CultureInfo.InvariantCulture);
            _art.Write(this, owned, AskArea.End.X - 8 - _art.Measure(owned), AskArea.Position.Y + 6 + LineStep, White);
        }
        if (At is Stage.BuyAsk or Stage.BuyConfirm or Stage.EquipAsk or Stage.SellConfirm)
        {
            _art.DrawWindow(this, AskArea);
            for (int i = 0; i < 2; i++)
            {
                int top = AskArea.Position.Y + 6 + LineStep * i;
                if (Yes == (i == 0)) DrawRect(new Rect2(AskArea.Position.X + 4, top - 1, 60, LineStep), Box);
                _art.Write(this, i == 0 ? _menuText.Yes : _menuText.No, AskArea.Position.X + 8, top, White);
            }
        }
        if (At == Stage.EquipWho)
        {
            _art.DrawWindow(this, AskArea);
            int first = Math.Max(0, Math.Min(MemberAt - 1, _members.Count - 2));
            for (int row = 0; row < 2 && first + row < _members.Count; row++)
            {
                int i = first + row;
                int top = AskArea.Position.Y + 6 + LineStep * row;
                if (i == MemberAt) DrawRect(new Rect2(AskArea.Position.X + 4, top - 1, AskArea.Size.X - 8, LineStep), Box);
                _art.Write(this, FieldWorld.NameText(_world.CharacterNames[_members[i]]), AskArea.Position.X + 8, top, White);
            }
        }
    }
}
