// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes;

/// <summary>
/// The Form screen: the executable's own command screen (the battle's record at 0x80123C48, the handler 0x8008A4FC,
/// which opens the real screen 0x8008939C), the very screen the field menu's Form command opens (the field menu opens
/// the record at index (command word + 1) and Form's word is 4, 0x8008DB88). It shows the party's two ranks of three
/// places and offers Change Places (two members trade places) and Change Party (the ranks trade places).
/// </summary>
/// <remarks>
/// <para><b>From the executable.</b> The screen's windows are the list at 0x800118F0: a title bar over the whole screen
/// (0, 4, 320, 24), a second bar (0, 28, 320, 24), the two ranks' panels (0, 52, 160, 172) and (160, 52, 160, 172),
/// the two rank names along the bottom (22, 199, 116, 21) and (182, 199, 116, 21) and a box in the middle
/// (40, 86, 240, 52). The draw routine (0x80089E50) writes the title "Form" in the first window (the command name at
/// 0x80083690), the two words "Change Places" and "Change Party" side by side in the second bar (0x80089F88, the
/// selection box over the one at 0x80089FFC), the forward rank's members in the third window and the back rank's in the
/// fourth (0x8008A02C picks the panel by the rank), "Forward" and "Back" in the two bottom boxes and
/// "&lt;You can move here&gt;" in the middle box while the place that moves is chosen (0x8008A1B4). The words are the
/// table at 0x80018BCC: Change Places, Change Party, Forward, Back and "&lt;You can move here&gt;".</para>
/// <para><b>The screen's states.</b> The tick (0x800894F8) dispatches the byte at the record's +0x0A through the table
/// at 0x80011FB4: 100 (0x80089580) opens on the place list and clears the choice, 101 (0x800895EC) is the command
/// choice, 102 (0x8008986C) the place that moves, 103 (0x800899D8) the place it moves to and 104 (0x80089D0C) the
/// closing. The circle goes from the place list to the command choice (0x80089980) and from the command choice closes
/// the screen (0x800897EC); the cross runs the command: Change Places returns to the place list (0x80089698) and
/// Change Party trades the ranks (0x800896C8).</para>
/// <para><b>The cursor.</b> The retail moves the cursor on two axes: the rank (the byte at gp+0x534, the left and
/// right directions, the back rank only when it holds a member) and the column within it (the record's +0x1A and
/// +0x1C, the up and down directions), so that a place is 3 × rank + column (0x800899A0). The column is kept inside
/// the rank's members (the counts at 0x80123AF0 and 0x80123AF1, 0x80088D4C).</para>
/// </remarks>
public partial class FormScreen : Node2D
{
    /// <summary>The screen's three steps: the place that moves, the place it moves to and the command choice (the
    /// executable's states 102, 103 and 101).</summary>
    public enum Stage { Place, Target, Choice }

    /// <summary>The screen's windows (the list at 0x800118F0).</summary>
    public static readonly Rect2I TitleArea = new(0, 4, 320, 24), BarArea = new(0, 28, 320, 24),
        FrontArea = new(0, 52, 160, 172), BackArea = new(160, 52, 160, 172),
        ForwardLabel = new(22, 199, 116, 21), BackLabel = new(182, 199, 116, 21), MessageArea = new(40, 86, 240, 52);
    /// <summary>The rank panels' member rows are 47 apart (the draw routine's 0x8008A080).</summary>
    public const int RowStep = 47;
    /// <summary>The lists' lines are 12 apart, as the field menu's are.</summary>
    public const int LineStep = 12;
    /// <summary>Where the second bar's two words stand (0x80089F88, with clear spacing after "Change Places").</summary>
    public const int ChoiceGap = 116;

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);

    private WindowArt _art = null!;
    private FieldMenuText _text = null!;
    private FieldWorld _world = null!;

    /// <summary>The step the screen is on.</summary>
    public Stage At { get; private set; }
    /// <summary>The choice under the cursor (0 Change Places, 1 Change Party).</summary>
    public int FormChoice { get; private set; }
    /// <summary>The rank under the cursor: 0 the forward rank, 1 the back rank (the retail's row, the byte at
    /// gp+0x534; the left and right directions choose it).</summary>
    public int Rank { get; private set; }
    /// <summary>The place within the rank under the cursor (0–2; the retail's column, the record's +0x1A; the up and
    /// down directions move it).</summary>
    public int Column { get; private set; }
    /// <summary>The place under the cursor (0–5): the retail's 3 × rank + column.</summary>
    public int PlaceAt => Rank * FieldWorld.RankSize + Column;
    /// <summary>The place the change starts from.</summary>
    public int FirstPlace { get; private set; }
    /// <summary>The screen closed itself (the circle at the command choice): the host shows its own screen again.</summary>
    public event Action? Closed;
    /// <summary>The field's sound player, for the screen's own sounds (the executable's refusals and changes).</summary>
    public FieldSound? Sound { get; set; }

    /// <summary>Prepares the screen to draw.</summary>
    public void Setup(WindowArt art, FieldMenuText text)
    {
        _art = art; _text = text;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Opens the screen on the party's places (the executable's state 102), the cursor on the leader's
    /// place (the place lookup 0x80081B28).</summary>
    public void Open(FieldWorld world)
    {
        _world = world; At = Stage.Place; FormChoice = 0; FirstPlace = 0;
        Rank = 0; Column = 0;
        int leader = world.PartyLeaders[world.Scenario];
        for (int place = 0; place < FieldWorld.PartySize; place++)
            if (world.PartyMembers[world.Scenario * FieldWorld.PartySize + place] == leader)
            {
                Rank = place / FieldWorld.RankSize; Column = place % FieldWorld.RankSize;
                break;
            }
        Clamp();
        QueueRedraw();
    }

    /// <summary>Moves the cursor within the rank (the up and down directions), or on the command choice.</summary>
    public void Move(int step)
    {
        if (At == Stage.Choice) FormChoice ^= 1;
        else Column = Wrap(Column, step, FieldWorld.RankSize);
        Clamp();
        Sound?.PlaySound(0, 0);
        QueueRedraw();
    }

    /// <summary>Moves the cursor between the ranks or toggles the horizontal command bar (left and right).</summary>
    public void MoveRank(int step)
    {
        if (At == Stage.Choice) { FormChoice ^= 1; Sound?.PlaySound(0, 0); QueueRedraw(); return; }
        Rank = Wrap(Rank, step, 2);
        Clamp();
        Sound?.PlaySound(0, 0);
        QueueRedraw();
    }

    /// <summary>The cursor stays inside the party: the back rank only when it holds a member, and the column inside
    /// the rank's members (the retail's clamps at 0x80089888 and 0x800898B0).</summary>
    private void Clamp()
    {
        if (_world is null) return;
        if (Rank == 1 && _world.RankMembers(1) == 0) Rank = 0;
        int members = _world.RankMembers(Rank);
        if (Column > members - 1) Column = members - 1;
        if (Column < 0) Column = 0;
    }

    /// <summary>The cross: the place that moves, the place it moves to, or the chosen command.</summary>
    public void Confirm()
    {
        switch (At)
        {
            case Stage.Place when _world.PartyMembers[_world.Scenario * FieldWorld.PartySize + PlaceAt] >= 0:
                // Only a place that holds a member can move.
                FirstPlace = PlaceAt; At = Stage.Target;
                Sound?.PlaySound(1, 0);
                break;
            case Stage.Target:
                ChangePlaces();
                break;
            case Stage.Choice when FormChoice == FieldMenuText.ChangePlaces:
                At = Stage.Place;
                Sound?.PlaySound(1, 0);
                break;
            case Stage.Choice:
                ChangeParty();
                break;
        }
        QueueRedraw();
    }

    /// <summary>
    /// The place that moves trades with the place under the cursor (the executable's state 103, 0x80089AEC). The
    /// trade is refused when the forward rank would keep no fighter, and the refusal sounds (0x80089B00); a trade
    /// sounds as it happens (0x80089CAC). A refused trade leaves the cursor on the place that moves (0x80089CD4).
    /// </summary>
    private void ChangePlaces()
    {
        if (PlaceAt == FirstPlace) { Sound?.PlaySound(4, 0); At = Stage.Place; return; }
        if (_world.SwapPlaces(FirstPlace, PlaceAt)) { Sound?.PlaySound(4, 0); At = Stage.Place; return; }
        Sound?.PlaySound(3, 0);
        Rank = FirstPlace / FieldWorld.RankSize; Column = FirstPlace % FieldWorld.RankSize;
        At = Stage.Place;
    }

    /// <summary>
    /// The ranks trade places (the executable's state 101, 0x800896C8). The trade is refused when the back rank holds
    /// no fighter, and the refusal sounds (0x800897DC); a trade sounds as it happens (0x800896F0). The screen returns
    /// to the place list either way (0x8008984C).
    /// </summary>
    private void ChangeParty()
    {
        if (_world.SwapRanks()) Sound?.PlaySound(1, 0); else Sound?.PlaySound(3, 0);
        Clamp();
        At = Stage.Place;
    }

    /// <summary>The circle: from the place it moves to back to the place that moves, from there to the command choice,
    /// and out of the screen from the choice.</summary>
    public void Back()
    {
        Sound?.PlaySound(2, 0);
        switch (At)
        {
            case Stage.Place: At = Stage.Choice; break;
            case Stage.Target: At = Stage.Place; break;
            case Stage.Choice: Closed?.Invoke(); return;
        }
        QueueRedraw();
    }

    private static int Wrap(int value, int step, int count) => count == 0 ? 0 : (value + step + count) % count;

    /// <summary>The party member in place <paramref name="place"/> (-1 for an empty place).</summary>
    public int MemberAt(int place) => _world.PartyMembers[_world.Scenario * FieldWorld.PartySize + place];

    public override void _Draw()
    {
        if (_art is null || _world is null) return;
        _art.DrawWindow(this, TitleArea);
        _art.Write(this, _text.CommandNames[FieldMenuText.FormCommand], TitleArea.Position.X + 8, TitleArea.Position.Y + 6, White);
        // The second bar holds the two commands, the selection box over the chosen one.
        _art.DrawWindow(this, BarArea);
        _art.Write(this, _text.FormWords[FieldMenuText.ChangePlaces], BarArea.Position.X + 6, BarArea.Position.Y + 6, White);
        _art.Write(this, _text.FormWords[FieldMenuText.ChangeParty], BarArea.Position.X + ChoiceGap, BarArea.Position.Y + 6, White);
        if (At == Stage.Choice)
        {
            int x = BarArea.Position.X + (FormChoice == 0 ? 6 : ChoiceGap);
            DrawRect(new Rect2(x - 2, BarArea.Position.Y + 4, _art.Measure(_text.FormWords[FormChoice == 0 ? FieldMenuText.ChangePlaces : FieldMenuText.ChangeParty]) + 4, LineStep), Box);
        }
        // The two rank panels: the forward rank on the left, the back rank on the right.
        for (int rank = 0; rank < 2; rank++)
        {
            var area = rank == 0 ? FrontArea : BackArea;
            _art.DrawWindow(this, area);
            for (int column = 0; column < FieldWorld.RankSize; column++)
            {
                int place = rank * FieldWorld.RankSize + column;
                int member = MemberAt(place);
                string name = member >= 0 ? FieldWorld.NameText(_world.CharacterNames[member]) : "";
                int line = area.Position.Y + 6 + RowStep * column;
                if (At is Stage.Place or Stage.Target && place == PlaceAt)
                    DrawRect(new Rect2(area.Position.X + 4, line - 1, area.Size.X - 8, RowStep), Box);
                if (At == Stage.Target && place == FirstPlace)
                    DrawRect(new Rect2(area.Position.X + 4, line - 1, area.Size.X - 8, RowStep), new Color(1, 1, 1, 0.35f));
                _art.Write(this, name, area.Position.X + 8, line, At == Stage.Target && place == FirstPlace ? WindowArt.Ink1 : member >= 0 ? White : Grey);
            }
        }
        _art.DrawWindow(this, ForwardLabel);
        _art.Write(this, _text.FormWords[FieldMenuText.Forward], ForwardLabel.Position.X + 8, ForwardLabel.Position.Y + 5, White);
        _art.DrawWindow(this, BackLabel);
        _art.Write(this, _text.FormWords[FieldMenuText.Back], BackLabel.Position.X + 8, BackLabel.Position.Y + 5, White);
        if (At == Stage.Target)
        {
            _art.DrawWindow(this, MessageArea);
            _art.Write(this, _text.FormWords[FieldMenuText.MoveHere], MessageArea.Position.X + 8, MessageArea.Position.Y + 6, White);
        }
    }
}
