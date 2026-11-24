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
/// </summary>
public partial class StartMenu : Node2D
{
    public enum Item { Load, NewGame, MemoryCard, Settings }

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

    private TitleArt _art = null!;
    private MenuText _text = null!;
    private Texture2D _skin = null!, _font = null!;
    private string _settings = "";

    /// <summary>Gives the menu its disc art and words, and the added Settings item's name.</summary>
    public void Setup(TitleArt art, WindowSkin skin, MenuText text, string settings)
    {
        _art = art;
        _text = text;
        _settings = settings;
        _skin = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(skin.Picture));
        _font = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(art.Font));
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Shows the menu on its first item.</summary>
    public void Open()
    {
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
        foreach (var (top, height) in Windows) DrawWindow(new Rect2I(WindowLeft, top, WindowWidth, height));
        Write(_text.Load, TextLeft, NameTop, White);

        string[] items = { _text.Load, _text.NewGame, _text.MemoryCardManagement };
        int x = TextLeft;
        for (int i = 0; i < items.Length; i++)
        {
            WriteItem(items[i], x, ItemTop, (int)Selected == i);
            x += _art.Measure(items[i]) + ItemGap;
        }
        WriteItem(_settings, 320 - TextLeft - _art.Measure(_settings), NameTop, Selected == Item.Settings);

        Write(_text.Slot1, TextLeft, Slot1Top, White);
        Write(_text.Slot2, TextLeft, Slot2Top, Grey);
        WriteCentred(_text.NotInserted, Slot2MessageTop, Grey);
        WriteCentred(Message, MessageTop, White);

        if (!Confirming) return;
        DrawRect(new Rect2(0, 0, 320, 240), Dim);
        DrawWindow(Question);
        WriteCentred(_text.ConfirmNewGame, QuestionTop, White);
        string[] answers = { _text.Yes, _text.No };
        int[] tops = { YesTop, NoTop };
        for (int i = 0; i < 2; i++) WriteItem(answers[i], 160 - (_art.Measure(answers[i]) - 1) / 2, tops[i], ConfirmChoice == i, White);
    }

    private void WriteItem(string text, int x, int top, bool selected, Color? unselected = null)
    {
        if (selected) DrawRect(new Rect2(x - BoxLeft, top - 1, _art.Measure(text) - 1 + BoxLeft + BoxRight, BoxHeight), Box);
        Write(text, x, top, selected ? White : unselected ?? Grey);
    }

    private void WriteCentred(string text, int top, Color colour)
    {
        if (text.Length > 0) Write(text, 160 - (_art.Measure(text) - 1) / 2, top, colour);
    }

    private void Write(string text, int x, int top, Color colour)
    {
        foreach (char code in text)
        {
            if (code != ' ')
            {
                var (gx, gy) = TitleArt.Glyph(code);
                DrawTextureRectRegion(_font, new Rect2(x, top, TitleArt.GlyphWidth, TitleArt.GlyphHeight),
                    new Rect2(gx, gy, TitleArt.GlyphWidth, TitleArt.GlyphHeight), colour);
            }
            x += _art.Advance(code);
        }
    }

    /// <summary>A window: the skin's background tiled over it, then its edges.</summary>
    private void DrawWindow(Rect2I area)
    {
        var (_, _, tile, _) = WindowSkin.Background;
        for (int y = area.Position.Y; y < area.End.Y; y += tile)
            for (int x = area.Position.X; x < area.End.X; x += tile)
                Piece(WindowSkin.Background, x, y, Math.Min(tile, area.End.X - x), Math.Min(tile, area.End.Y - y));
        var (_, _, run, edge) = WindowSkin.TopEdge;
        for (int x = area.Position.X; x < area.End.X; x += run)
        {
            int width = Math.Min(run, area.End.X - x);
            Piece(WindowSkin.TopEdge, x, area.Position.Y, width, edge);
            Piece(WindowSkin.BottomEdge, x, area.End.Y - edge, width, edge);
        }
        for (int y = area.Position.Y + edge; y < area.End.Y - edge; y += run)
        {
            int height = Math.Min(run, area.End.Y - edge - y);
            Piece(WindowSkin.LeftEdge, area.Position.X, y, edge, height);
            Piece(WindowSkin.RightEdge, area.End.X - edge, y, edge, height);
        }
    }

    private void Piece((int X, int Y, int Width, int Height) piece, int x, int y, int width, int height) =>
        DrawTextureRectRegion(_skin, new Rect2(x, y, width, height), new Rect2(piece.X, piece.Y, width, height));
}
