// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes.Title;

/// <summary>
/// The start menu Start opens on the title, laid out as retail footage shows it on the PlayStation's 320 by 240 screen
/// (drawn twice its size): four windows in the start menu's skin (<see cref="WindowSkin"/>) running past both sides of
/// the screen, holding the screen's name; the items Load, New Game and MEMORY CARD Management; the two slots; and a
/// message. Words come from the installed disc (<see cref="MenuText"/>) and are written in the title's menu font
/// (<see cref="TitleArt"/>), the selected item white on a lighter box and the others grey. New Game asks the new game
/// question in a window over the dimmed menu. The added Settings item, which retail lacks, sits at the right of the
/// first window because the item row is full.
/// <para>The same window is the Save screen a script opens (opcode 0x16, screen 7; footage after Ashley's prologue,
/// longplay 29:10): named Save, with the items Save and MEMORY CARD Management (WILDARM2.EXE keeps "Save" beside
/// "Load"). Writing a game to a MEMORY CARD is not built: the screen shows the card as the start menu does and is left
/// with Circle.</para>
/// </summary>
public partial class StartMenu : Node2D
{
    public enum Item { Load, NewGame, MemoryCard, Settings }

    /// <summary>The start menu on the title, or the Save screen.</summary>
    public enum Form { Start, Save }

    // Measured on retail footage, in screen pixels: windows (top, height), text tops and left edges, the item gap,
    // the question window, and the box behind a selected item reaching 5 pixels left and 7 right of its letters.
    private const int WindowLeft = -8, WindowWidth = 336, TextLeft = 0, ItemGap = 8, BoxLeft = 5, BoxRight = 7, BoxHeight = 14;
    private static readonly (int Top, int Height)[] Windows = { (4, 26), (30, 26), (56, 111), (167, 64) };
    private const int NameTop = 12, ItemTop = 36, Slot1Top = 62, Slot2Top = 112, Slot2MessageTop = 131, MessageTop = 193;
    private static readonly Rect2I Question = new(65, 87, 188, 65);
    private const int QuestionTop = 98, YesTop = 113, NoTop = 129;
    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f);
    private static readonly Color Box = new(1, 1, 1, 0.26f), Dim = new(0, 0, 0, 0.5f);

    public event Action? NewGameConfirmed;
    public event Action? SettingsChosen;
    public event Action? Closed;

    public Form Shown { get; private set; }
    public Item Selected { get; private set; }
    public bool Confirming { get; private set; }
    /// <summary>0 for Yes, 1 for No, while <see cref="Confirming"/>.</summary>
    public int ConfirmChoice { get; private set; }
    /// <summary>What the message window says now.</summary>
    public string Message => Selected switch
    {
        Item.Load => _text.NoGamesFound,
        Item.MemoryCard => _text.NotInserted,
        _ => "",
    };

    private WindowArt _art = null!;
    private MenuText _text = null!;
    private string _settings = "";

    /// <summary>Gives the menu its disc art and words, and the added Settings item's name.</summary>
    public void Setup(TitleArt art, WindowSkin skin, MenuText text, string settings)
    {
        _art = new WindowArt(art, skin);
        _text = text;
        _settings = settings;
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Shows the menu as <paramref name="form"/> on its first item (Load, or Save).</summary>
    public void Open(Form form = Form.Start)
    {
        Shown = form;
        Selected = Item.Load;
        Confirming = false;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Acts on a pad press; returns whether the menu used it.</summary>
    public bool Press(InputEvent input)
    {
        if (Confirming)
        {
            if (input.IsActionPressed("ps_up") || input.IsActionPressed("ps_down")) ConfirmChoice ^= 1;
            else if (input.IsActionPressed("ps_circle")) Confirming = false;
            else if (input.IsActionPressed("ps_cross"))
            {
                Confirming = false;
                if (ConfirmChoice == 0) NewGameConfirmed?.Invoke();
            }
            else return false;
            QueueRedraw();
            return true;
        }
        if (Shown == Form.Save)
        {
            // Save and MEMORY CARD Management (held as Load and MemoryCard).
            if (input.IsActionPressed("ps_left") || input.IsActionPressed("ps_right")) Selected = Selected == Item.Load ? Item.MemoryCard : Item.Load;
            else if (input.IsActionPressed("ps_circle")) { Visible = false; Closed?.Invoke(); }
            else return false;
            QueueRedraw();
            return true;
        }
        if (input.IsActionPressed("ps_left")) Selected = (Item)(((int)Selected + 3) % 4);
        else if (input.IsActionPressed("ps_right")) Selected = (Item)(((int)Selected + 1) % 4);
        else if (input.IsActionPressed("ps_circle")) Closed?.Invoke();
        else if (input.IsActionPressed("ps_cross") || input.IsActionPressed("ps_start"))
        {
            if (Selected == Item.NewGame) { Confirming = true; ConfirmChoice = 0; }
            else if (Selected == Item.Settings) SettingsChosen?.Invoke();
        }
        else return false;
        QueueRedraw();
        return true;
    }

    public override void _Draw()
    {
        foreach (var (top, height) in Windows) _art.DrawWindow(this, new Rect2I(WindowLeft, top, WindowWidth, height));
        bool save = Shown == Form.Save;
        _art.Write(this, save ? _text.Save : _text.Load, TextLeft, NameTop, White);

        (string Text, Item Item)[] items = save
            ? [(_text.Save, Item.Load), (_text.MemoryCardManagement, Item.MemoryCard)]
            : [(_text.Load, Item.Load), (_text.NewGame, Item.NewGame), (_text.MemoryCardManagement, Item.MemoryCard)];
        int x = TextLeft;
        foreach (var (text, item) in items)
        {
            WriteItem(text, x, ItemTop, Selected == item);
            x += _art.Measure(text) + ItemGap;
        }
        if (!save) WriteItem(_settings, 320 - TextLeft - _art.Measure(_settings), NameTop, Selected == Item.Settings);

        _art.Write(this, _text.Slot1, TextLeft, Slot1Top, White);
        _art.Write(this, _text.Slot2, TextLeft, Slot2Top, Grey);
        WriteCentred(_text.NotInserted, Slot2MessageTop, Grey);
        WriteCentred(Message, MessageTop, White);

        if (!Confirming) return;
        DrawRect(new Rect2(0, 0, 320, 240), Dim);
        _art.DrawWindow(this, Question);
        WriteCentred(_text.ConfirmNewGame, QuestionTop, White);
        string[] answers = { _text.Yes, _text.No };
        int[] tops = { YesTop, NoTop };
        for (int i = 0; i < 2; i++) WriteItem(answers[i], 160 - (_art.Measure(answers[i]) - 1) / 2, tops[i], ConfirmChoice == i, White);
    }

    private void WriteItem(string text, int x, int top, bool selected, Color? unselected = null)
    {
        if (selected) DrawRect(new Rect2(x - BoxLeft, top - 1, _art.Measure(text) - 1 + BoxLeft + BoxRight, BoxHeight), Box);
        _art.Write(this, text, x, top, selected ? White : unselected ?? Grey);
    }

    private void WriteCentred(string text, int top, Color colour)
    {
        if (text.Length > 0) _art.Write(this, text, 160 - (_art.Measure(text) - 1) / 2, top, colour);
    }
}
