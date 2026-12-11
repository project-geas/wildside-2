// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The Personal Skill Shop on the 320 by 240 screen: system screen 2 with its seven lines (var[1]; slot 1's shop calls
/// entry 0's opener at +0x15F9 with +0x3FC0): "Who is the skill for?", "Which skill do you want?", "You can't change
/// later, OK?", "Ooh, you look tough now.", "Oops. Not enough skill points." and "You've already mastered it.". A party
/// member and their PS points, then the offered skills (<see cref="PersonalSkills"/>) with the member's levels and the
/// cost, and the skill's description; a level bought takes its cost from the PS points (UTIL.OVR module 7, 0x80179BC0).
/// The circle goes back; from the members it closes.
/// </summary>
/// <remarks><b>Not established.</b> The windows' places and sizes: the shop's drawing code was not read beyond its
/// words, and no footage of the shop was measured.</remarks>
public partial class SkillShopScreen : Node2D
{
    public enum Stage { Closed, Member, Skill, Confirm, Notice }

    public const int Title = 0, Who = 1, Which = 2, Final = 3, Learned = 4, NotEnough = 5, Mastered = 6, LineCount = 7;

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);
    private static readonly Rect2I MessageArea = new(8, 12, 304, 28), MemberArea = new(8, 42, 96, 80), SkillArea = new(108, 42, 204, 144),
        DescriptionArea = new(10, 189, 300, 28), AskArea = new(8, 128, 72, 32);
    private const int LineStep = 12;

    private WindowArt _art = null!;
    private FieldMenuText _words = null!;
    private Wol.Games.Wild2.Title.MenuText _menuText = null!;
    private PersonalSkills _skills = null!;
    private FieldWorld _world = null!;
    private ShopLines _lines = null!;
    private readonly List<int> _members = new();
    private readonly List<int> _offered = new();
    private string _message = "";

    public Stage At { get; private set; }
    public int MemberAt { get; private set; }
    public int SkillAt { get; private set; }
    public bool Yes { get; private set; } = true;
    public string Message => _message;
    /// <summary>The member the shop serves (a character number).</summary>
    public int Member => _members[MemberAt];
    public int Skill => _offered[SkillAt];

    /// <summary>The shop closed: the field goes on.</summary>
    public event Action? Closed;

    public void Setup(WindowArt art, FieldMenuText words, Wol.Games.Wild2.Title.MenuText menuText, PersonalSkills skills)
    {
        _art = art; _words = words; _menuText = menuText; _skills = skills;
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void Open(FieldWorld world, ShopLines lines)
    {
        _world = world; _lines = lines;
        _members.Clear();
        for (int i = 0; i < FieldWorld.PartySize; i++)
            if (world.PartyMembers[world.Scenario * FieldWorld.PartySize + i] is var member and >= 0 && !_members.Contains(member)) _members.Add(member);
        if (_members.Count == 0) _members.Add(world.PartyLeaders[world.Scenario]);
        _offered.Clear();
        for (int s = 0; s < PersonalSkills.Count; s++) if (_skills.Offered(s)) _offered.Add(s);
        MemberAt = 0; SkillAt = 0;
        At = Stage.Member; _message = lines.Line(Who);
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
            case Stage.Skill: SkillAt = Wrap(SkillAt, step, _offered.Count); break;
            case Stage.Confirm: Yes = !Yes; break;
        }
        QueueRedraw();
    }

    private FieldCharacter Record => _world.Characters[Member];

    public void Confirm()
    {
        switch (At)
        {
            case Stage.Member:
                SkillAt = 0; At = Stage.Skill; _message = _lines.Line(Which);
                break;
            case Stage.Skill when _offered.Count > 0:
                // 0x80179F68: a mastered skill first, then the points.
                if (Record.SkillLevel(Skill) >= _skills.Maximum(Skill)) Notice(Mastered);
                else if (Record.SkillPoints < _skills.Cost(Skill)) Notice(NotEnough);
                else { Yes = true; At = Stage.Confirm; _message = _lines.Line(Final); }
                break;
            case Stage.Confirm:
                if (!Yes) { At = Stage.Skill; _message = _lines.Line(Which); break; }
                Record.SkillPoints -= _skills.Cost(Skill);
                Record.RaiseSkill(Skill, _skills.Maximum(Skill));
                Notice(Learned);
                break;
            case Stage.Notice:
                At = Stage.Skill; _message = _lines.Line(Which);
                break;
        }
        QueueRedraw();
    }

    private void Notice(int line) { At = Stage.Notice; _message = _lines.Line(line); }

    public void Back()
    {
        switch (At)
        {
            case Stage.Member: At = Stage.Closed; Visible = false; Closed?.Invoke(); return;
            case Stage.Skill: At = Stage.Member; _message = _lines.Line(Who); break;
            case Stage.Confirm or Stage.Notice: At = Stage.Skill; _message = _lines.Line(Which); break;
        }
        QueueRedraw();
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private void Right(string text, int right, int top, Color colour) => _art.Write(this, text, right - _art.Measure(text), top, colour);

    public override void _Draw()
    {
        if (At == Stage.Closed || _art == null) return;
        _art.DrawWindow(this, MessageArea);
        _art.Write(this, _message, MessageArea.Position.X + 8, MessageArea.Position.Y + 9, White);
        int memberFits = Math.Min(_members.Count, 5);
        int memberFirst = Math.Max(0, Math.Min(MemberAt - memberFits / 2, _members.Count - memberFits));
        var members = MemberArea with { Size = new Vector2I(MemberArea.Size.X, 8 + 2 * LineStep * Math.Max(1, memberFits)) };
        _art.DrawWindow(this, members);
        for (int row = 0; row < memberFits && memberFirst + row < _members.Count; row++)
        {
            int i = memberFirst + row;
            int top = members.Position.Y + 4 + 2 * LineStep * row;
            if (i == MemberAt) DrawRect(new Rect2(members.Position.X + 4, top - 1, members.Size.X - 8, 2 * LineStep), Box);
            _art.Write(this, FieldWorld.NameText(_world.CharacterNames[_members[i]]), members.Position.X + 8, top, White);
            _art.Write(this, _words.SkillWords[FieldMenuText.PsPoints], members.Position.X + 8, top + LineStep, White);
            Right(Number(_world.Characters[_members[i]].SkillPoints), members.End.X - 8, top + LineStep, White);
        }
        if (At == Stage.Member) return;
        _art.DrawWindow(this, SkillArea);
        int header = SkillArea.Position.Y + 6;
        Right(_words.SkillWords[FieldMenuText.Required], SkillArea.End.X - 8, header, Grey);
        int fits = (SkillArea.Size.Y - 8) / LineStep - 1;
        int first = Math.Max(0, Math.Min(SkillAt - fits / 2, _offered.Count - fits));
        for (int line = 0; line < fits && first + line < _offered.Count; line++)
        {
            int skill = _offered[first + line], top = header + LineStep * (line + 1);
            if (first + line == SkillAt) DrawRect(new Rect2(SkillArea.Position.X + 4, top - 1, SkillArea.Size.X - 8, LineStep), Box);
            bool mastered = Record.SkillLevel(skill) >= _skills.Maximum(skill);
            var colour = mastered || Record.SkillPoints < _skills.Cost(skill) ? Grey : White;
            _art.Write(this, _skills.Names[skill], SkillArea.Position.X + 8, top, colour);
            _art.Write(this, $"{Record.SkillLevel(skill)}/{_skills.Maximum(skill)}", SkillArea.Position.X + 128, top, colour);
            Right(Number(_skills.Cost(skill)), SkillArea.End.X - 8, top, colour);
        }
        if (_offered.Count > 0)
        {
            _art.DrawWindow(this, DescriptionArea);
            _art.Write(this, _skills.Descriptions[Skill], DescriptionArea.Position.X + 8, DescriptionArea.Position.Y + 6, White);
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
