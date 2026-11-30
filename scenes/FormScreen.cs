// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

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
/// <para><b>Not established.</b> The retail moves the cursor on two axes: the rank (the byte at gp+0x534, the up and
/// down directions, the back rank only when it holds a member) and the column within it (the record's +0x1A and
/// +0x1C), so that a place is 3 × rank + column. The cursor here is the flat place number 0–5 the field menu already
/// used, which reaches the same places in the same order; the two axes are not separated.</para>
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
    /// <summary>Where the second bar's two words stand (0x80089F88).</summary>
    public const int ChoiceGap = 100;

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);

    private WindowArt _art = null!;
    private FieldMenuText _text = null!;
    private FieldWorld _world = null!;

    /// <summary>The step the screen is on.</summary>
    public Stage At { get; private set; }
    /// <summary>The choice under the cursor (0 Change Places, 1 Change Party).</summary>
    public int FormChoice { get; private set; }
    /// <summary>The place under the cursor (0–5).</summary>
    public int PlaceAt { get; private set; }
    /// <summary>The place the change starts from.</summary>
    public int FirstPlace { get; private set; }
    /// <summary>The screen closed itself (the circle at the command choice): the host shows its own screen again.</summary>
    public event Action? Closed;

    /// <summary>Prepares the screen to draw.</summary>
    public void Setup(WindowArt art, FieldMenuText text)
    {
        _art = art; _text = text;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Opens the screen on the party's places (the executable's state 102).</summary>
    public void Open(FieldWorld world)
    {
        _world = world; At = Stage.Place; FormChoice = 0; PlaceAt = 0; FirstPlace = 0;
        QueueRedraw();
    }

    /// <summary>Moves the cursor: on the places or on the command choice.</summary>
    public void Move(int step)
    {
        switch (At)
        {
            case Stage.Place or Stage.Target: PlaceAt = Wrap(PlaceAt, step, FieldWorld.PartySize); break;
            case Stage.Choice: FormChoice ^= 1; break;
        }
        QueueRedraw();
    }

    /// <summary>The cross: the place that moves, the place it moves to, or the chosen command.</summary>
    public void Confirm()
    {
        switch (At)
        {
            case Stage.Place when _world.PartyMembers[_world.Scenario * FieldWorld.PartySize + PlaceAt] >= 0:
                // Only a place that holds a member can move.
                FirstPlace = PlaceAt; At = Stage.Target;
                break;
            case Stage.Target:
                if (PlaceAt != FirstPlace) _world.SwapPlaces(FirstPlace, PlaceAt);
                At = Stage.Place;
                break;
            case Stage.Choice when FormChoice == FieldMenuText.ChangePlaces:
                At = Stage.Place;
                break;
            case Stage.Choice:
                _world.SwapRanks();
                break;
        }
        QueueRedraw();
    }

    /// <summary>The circle: from the place it moves to back to the place that moves, from there to the command choice,
    /// and out of the screen from the choice.</summary>
    public void Back()
    {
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
                {
                    DrawRect(new Rect2(area.Position.X + 4, line - 1, area.Size.X - 8, RowStep), Box);
                    if (At == Stage.Target && place == FirstPlace) DrawRect(new Rect2(area.Position.X + 4, line - 1, area.Size.X - 8, RowStep), new Color(1, 1, 1, 0.4f));
                }
                _art.Write(this, name, area.Position.X + 8, line, member >= 0 ? White : Grey);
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
