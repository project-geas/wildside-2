// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The ARM Upgrade Shop (<see cref="ArmShop"/>) on the 320 by 240 screen: the party's ARM users (Ashley's roster 0,
/// Brad's roster 1), the chosen one's ARMs with their upgrades, ATP, HIT and BLT in the executable's words
/// (<see cref="FieldMenuText.ArmWords"/>), then the attribute to raise with its cost, asked with Yes and No. The
/// circle goes back; from the users it says the farewell and closes.
/// </summary>
/// <remarks>The windows' places and sizes follow the executable's ARM shop layout list at 0x80011CAC: title
/// (0,4,320,24), members' list (0,52,156,141), ARMs' panel (156,28,164,165), attributes' panel (0,119,156,74),
/// Gella bar (0,193,320,28) and Yes/No window (0,151,52,42).</remarks>
public partial class ArmShopScreen : Node2D
{
    public enum Stage { Closed, Member, Arm, Attribute, Confirm, Notice, Farewell }

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);
    private static readonly Rect2I MessageArea = new(0, 4, 320, 24), MemberArea = new(0, 28, 136, 91), ArmArea = new(136, 28, 184, 165),
        AttributeArea = new(0, 119, 136, 74), GellaArea = new(0, 193, 320, 28), AskArea = new(0, 151, 52, 42);
    private const int LineStep = 12;

    private WindowArt _art = null!;
    private FieldMenuText _words = null!;
    private Wol.Games.Wild2.Title.MenuText _menuText = null!;
    private BattleArms _arms = null!;
    private FieldWorld _world = null!;
    private ArmShop _shop = null!;
    private readonly List<int> _members = new();
    private readonly List<PartyGroupEntry> _entries = new();
    private Stage _after;
    private string _message = "";

    public Stage At { get; private set; }
    public int MemberAt { get; private set; }
    public int ArmAt { get; private set; }
    /// <summary>The attribute under the cursor: 1 ATP, 2 HIT, 3 BLT.</summary>
    public int Attribute { get; private set; } = PartyGroupEntry.Attack;
    public bool Yes { get; private set; } = true;
    public string Message => _message;

    /// <summary>The shop closed: the field goes on.</summary>
    public event Action? Closed;

    public void Setup(WindowArt art, FieldMenuText words, Wol.Games.Wild2.Title.MenuText menuText, BattleArms arms)
    {
        _art = art; _words = words; _menuText = menuText; _arms = arms;
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void Open(FieldWorld world, ArmShop shop)
    {
        _world = world; _shop = shop;
        _members.Clear();
        for (int i = 0; i < FieldWorld.PartySize; i++)
            if (world.PartyMembers[world.Scenario * FieldWorld.PartySize + i] is var member and >= 0 && member < world.PartyGroups.Length && !_members.Contains(member))
                _members.Add(member);
        MemberAt = 0; ArmAt = 0; Attribute = PartyGroupEntry.Attack;
        Visible = true;
        if (_members.Count == 0) Notice(ArmShop.NoUsers, Stage.Farewell);
        else { At = Stage.Member; _message = shop.Line(ArmShop.Whose); }
        QueueRedraw();
    }

    /// <summary>Resident SYSSND.BIN sound seam (0 move, 1 confirm, 2 cancel).</summary>
    public IFieldSound? Sound { get; set; }

    public bool Press(InputEvent input)
    {
        if (At == Stage.Closed) return false;
        if (input.IsActionPressed("ps_up")) { Move(-1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_down")) { Move(1); Sound?.PlaySound(0, 0); }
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
            case Stage.Member: MemberAt = Wrap(MemberAt, step, _members.Count); break;
            case Stage.Arm: ArmAt = Wrap(ArmAt, step, _entries.Count); break;
            case Stage.Attribute: Attribute = Wrap(Attribute - 1, step, ArmShop.Attributes) + 1; break;
            case Stage.Confirm: Yes = !Yes; break;
        }
        QueueRedraw();
    }

    private PartyGroup Group => _world.PartyGroups[_members[MemberAt]];
    private PartyGroupEntry Entry => _entries[ArmAt];
    private int Record(PartyGroupEntry entry) => Group.RecordBase + entry.Member;
    private int Cost(int attribute) => _shop.Cost(Record(Entry), attribute, Entry.Level(attribute));

    public void Confirm()
    {
        switch (At)
        {
            case Stage.Member:
                _entries.Clear();
                foreach (var entry in Group.Entries) { if (entry.Member < 0) break; _entries.Add(entry); }
                if (_entries.Count == 0) { Notice(ArmShop.NoArm, Stage.Member); break; }
                ArmAt = 0; At = Stage.Arm;
                break;
            case Stage.Arm:
                if (Entry.Upgrades >= ArmShop.MaximumUpgrades) { Notice(ArmShop.Maxed, Stage.Arm); break; }
                Attribute = PartyGroupEntry.Attack; At = Stage.Attribute; _message = _shop.Line(ArmShop.What);
                break;
            case Stage.Attribute:
                if (Cost(Attribute) < 0) { Notice(ArmShop.Maxed, Stage.Attribute); break; }
                Yes = true; At = Stage.Confirm; _message = _shop.Line(ArmShop.Costs, Cost(Attribute));
                break;
            case Stage.Confirm:
                if (!Yes) { At = Stage.Attribute; _message = _shop.Line(ArmShop.What); break; }
                int cost = Cost(Attribute);
                if (_world.Gella < cost) { Notice(ArmShop.NotEnough, Stage.Attribute); break; }
                _world.Gella -= cost;
                Entry.Upgrade(Attribute);
                if (Entry.Upgrades >= ArmShop.MaximumUpgrades) { At = Stage.Arm; _message = _shop.Line(ArmShop.Whose); }
                else { At = Stage.Attribute; _message = _shop.Line(ArmShop.What); }
                break;
            case Stage.Notice:
                At = _after;
                _message = _after switch
                {
                    Stage.Farewell => _shop.Line(ArmShop.Farewell),
                    Stage.Attribute => _shop.Line(ArmShop.What),
                    _ => _shop.Line(ArmShop.Whose),
                };
                if (_after == Stage.Farewell) { Confirm(); return; }
                break;
            case Stage.Farewell:
                At = Stage.Closed; Visible = false; Closed?.Invoke();
                return;
        }
        QueueRedraw();
    }

    private void Notice(int line, Stage after) { _after = after; At = Stage.Notice; _message = _shop.Line(line); }

    public void Back()
    {
        switch (At)
        {
            case Stage.Member: At = Stage.Farewell; _message = _shop.Line(ArmShop.Farewell); break;
            case Stage.Arm: At = Stage.Member; _message = _shop.Line(ArmShop.Whose); break;
            case Stage.Attribute: At = Stage.Arm; _message = _shop.Line(ArmShop.Whose); break;
            case Stage.Confirm: At = Stage.Attribute; _message = _shop.Line(ArmShop.What); break;
            case Stage.Notice or Stage.Farewell: Confirm(); return;
        }
        QueueRedraw();
    }

    private void Right(string text, Rect2I area, int top, Color colour) => _art.Write(this, text, area.End.X - 8 - _art.Measure(text), top, colour);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    public override void _Draw()
    {
        if (At == Stage.Closed || _art == null) return;
        _art.DrawWindow(this, MessageArea);
        _art.Write(this, _message, MessageArea.Position.X + 8, MessageArea.Position.Y + 9, White);
        _art.DrawWindow(this, GellaArea);
        _art.Write(this, _words.ArmWords[FieldMenuText.ArmGella], GellaArea.Position.X + 8, GellaArea.Position.Y + 6, White);
        Right(Number(_world.Gella), GellaArea, GellaArea.Position.Y + 6, White);
        if (_members.Count == 0) return;
        _art.DrawWindow(this, MemberArea with { Size = new Vector2I(MemberArea.Size.X, 8 + LineStep * _members.Count) });
        for (int i = 0; i < _members.Count; i++)
        {
            int top = MemberArea.Position.Y + 4 + LineStep * i;
            if (At == Stage.Member && i == MemberAt) DrawRect(new Rect2(MemberArea.Position.X + 4, top - 1, MemberArea.Size.X - 8, LineStep), Box);
            _art.Write(this, FieldWorld.NameText(_world.CharacterNames[_members[i]]), MemberArea.Position.X + 8, top, White);
        }
        if (At is Stage.Member || At == Stage.Notice && _after is Stage.Member or Stage.Farewell) return;
        _art.DrawWindow(this, ArmArea);
        int header = ArmArea.Position.Y + 6;
        void Column(string text, int right, int top, Color colour) => _art.Write(this, text, ArmArea.Position.X + right - _art.Measure(text), top, colour);
        Column(_words.ArmWords[FieldMenuText.ArmLevel], 96, header, Grey);
        Column(_words.ArmWords[FieldMenuText.ArmAttack], 126, header, Grey);
        Column(_words.ArmWords[FieldMenuText.ArmHit], 152, header, Grey);
        Column(_words.ArmWords[FieldMenuText.ArmBullets], 178, header, Grey);
        for (int i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            int record = Record(entry), top = header + LineStep * (i + 1);
            if (i == ArmAt) DrawRect(new Rect2(ArmArea.Position.X + 4, top - 1, ArmArea.Size.X - 8, LineStep), Box);
            var colour = entry.Upgrades >= ArmShop.MaximumUpgrades ? Grey : White;
            _art.Write(this, _arms.Name(record), ArmArea.Position.X + 6, top, colour);
            Column(Number(entry.Upgrades), 96, top, colour);
            Column(Number(_arms.Power(record, entry.Power)), 126, top, colour);
            Column(Number(_arms.Accuracy(record, entry.Accuracy)), 152, top, colour);
            Column(Number(Group.Maximum(entry)), 178, top, colour);
        }
        if (At is Stage.Arm || _entries.Count == 0 || At == Stage.Notice && _after == Stage.Arm) return;
        _art.DrawWindow(this, AttributeArea);
        int[] words = [FieldMenuText.ArmAttack, FieldMenuText.ArmHit, FieldMenuText.ArmBullets];
        _art.Write(this, _words.ArmWords[FieldMenuText.ArmCost], AttributeArea.End.X - 8 - _art.Measure(_words.ArmWords[FieldMenuText.ArmCost]), AttributeArea.Position.Y + 4, Grey);
        for (int a = 1; a <= ArmShop.Attributes; a++)
        {
            int top = AttributeArea.Position.Y + 4 + LineStep * a;
            if (a == Attribute) DrawRect(new Rect2(AttributeArea.Position.X + 4, top - 1, AttributeArea.Size.X - 8, LineStep), Box);
            int cost = Cost(a);
            var colour = cost >= 0 && cost <= _world.Gella ? White : Grey;
            _art.Write(this, _words.ArmWords[words[a - 1]], AttributeArea.Position.X + 8, top, colour);
            _art.Write(this, Number(Entry.Level(a)), AttributeArea.Position.X + 48, top, colour);
            if (cost >= 0) Right(Number(cost), AttributeArea, top, colour);
        }
        if (At == Stage.Confirm)
        {
            _art.DrawWindow(this, AskArea);
            for (int i = 0; i < 2; i++)
            {
                int top = AskArea.Position.Y + 6 + LineStep * i;
                if (Yes == (i == 0)) DrawRect(new Rect2(AskArea.Position.X + 4, top - 1, AskArea.Size.X - 8, LineStep), Box);
                _art.Write(this, i == 0 ? _menuText.Yes : _menuText.No, AskArea.Position.X + 8, top, White);
            }
        }
    }
}
