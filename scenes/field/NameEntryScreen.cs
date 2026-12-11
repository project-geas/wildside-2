// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The name entry screen (opcode 0x16, screen 0; the rules are <see cref="NameEntry"/>'s): drawn over black on its own
/// canvas, with the windows and the font of <see cref="WindowArt"/> and the face from <see cref="SystemPictures"/>.
/// It cuts in and out with no fade, as in the footage (the scripts fade the field to black before and back after).
/// </summary>
/// <remarks>
/// Layout, measured on the footage of Musketeer B's entry (longplay 238.5 s) in pixels of the 240-line screen: the
/// screen is wider than the field's 320 (its windows reach both edges of the capture, 11 pixels left of where the
/// field's picture starts), so the canvas is 343 wide and placed 11 pixels left of the field's. Windows: (0, 4) 343 by
/// 26 with the prompt at (8, 11); (0, 30) 343 by 43 with the face at (99, 36) and the name box (138, 50) 105 by 15, the
/// name at (142, 53) followed by a 12 by 13 cell; (0, 73) 343 by 158 with the grid's columns 17 apart in blocks at x 40,
/// 137 and 234 (letter centres) and rows 13 apart from y 85 (centres) on a darker panel (27, 76) 287 by 131, the
/// cursor a light 15 by 13 cell; the buttons
/// ← (172, 209) 25 by 16, → (200, 209), RESET (228, 209) 54 by 16 and OK (285, 209) 29 by 16. An entry without a face
/// (a person) shows the name box 9 pixels further left and 8 pixels higher (the hostage's entry, 1060.5 s, and
/// Marina's in the main game's opening, longplay 5569 s: the name's ink sits at rows 96 to 111 of the 480-line
/// screen there and at 112 to 125 in a character's entry).
/// <para>Timing (the same footage): the screen appears <see cref="OpenFrames"/> after the field has faded to black
/// (black from 236.65 s to 237.617 s) and the field resumes <see cref="CloseFrames"/> after OK (black from 239.383 s to
/// the fade-in at 239.65 s); the blacks are the screen's and the field's loads in retail.</para>
/// </remarks>
public partial class NameEntryScreen : Node2D
{
    public const int Width = 343, Left = -11, OpenFrames = 58, CloseFrames = 16;
    private static readonly Rect2I PromptWindow = new(0, 4, Width, 26), NameWindow = new(0, 30, Width, 43), GridWindow = new(0, 73, Width, 158),
        GridPanel = new(27, 76, 287, 131);
    private static readonly int[] BlockX = [40, 137, 234];
    private const int ColumnStep = 17, FirstRowCentre = 85, RowStep = 13;
    private static readonly Rect2I[] ButtonBoxes = [new(172, 209, 25, 16), new(200, 209, 25, 16), new(228, 209, 54, 16), new(285, 209, 29, 16)];
    private static readonly string[] ButtonLabels = ["<", ">", "RESET", "OK"];
    private static readonly Color Dark = new(0f, 0f, 0f, 0.45f), Light = new(0.55f, 0.62f, 0.66f, 0.55f), Dim = new(0.4f, 0.4f, 0.4f);

    private WindowArt _art = null!;
    private Texture2D? _face;
    private string _prompt = "";
    private int _wait;
    private NameEntry? _closing;

    /// <summary>The entry asked for, or null when the screen is closed.</summary>
    public NameEntry? Entry { get; private set; }
    /// <summary>True while the screen's picture is up and takes input.</summary>
    public bool Shown => Entry != null && _wait == 0;
    /// <summary>OK was chosen: the entry holds the name.</summary>
    public event Action<NameEntry>? Closed;
    /// <summary>Resident SYSSND.BIN sound seam (0 move, 1 confirm, 2 cancel).</summary>
    public IFieldSound? Sound { get; set; }

    public NameEntryScreen()
    {
        Scale = new Vector2(640f / Width, 2);
        Position = Vector2.Zero;
        TextureFilter = TextureFilterEnum.Nearest;
        Visible = false;
    }

    /// <summary>Opens on <paramref name="entry"/> with its prompt and, for a character, its face.</summary>
    public void Open(WindowArt art, NameEntry entry, string prompt, SystemPictures? pictures)
    {
        _art = art; Entry = entry; _prompt = prompt; _wait = OpenFrames;
        _face = entry.Bank == NameBank.Character && pictures != null && entry.Index < SystemPictures.Faces
            ? ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(pictures.Face(entry.Index))) : null;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Takes a pad press while open; true when it was used.</summary>
    public bool Press(InputEvent input)
    {
        if (Entry is not { } entry || !Shown) return false;
        if (input.IsActionPressed("ps_up")) { entry.Move(0, -1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_down")) { entry.Move(0, 1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_left")) { entry.Move(-1, 0); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_right")) { entry.Move(1, 0); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_start")) { entry.ToOk(); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_circle")) { entry.Erase(); Sound?.PlaySound(2, 0); }
        else if (input.IsActionPressed("ps_cross")) { entry.Choose(); Sound?.PlaySound(1, 0); }
        else return false;
        QueueRedraw();
        if (entry.Done) { _closing = entry; Entry = null; _wait = CloseFrames; }
        return true;
    }

    /// <summary>One 60 Hz frame: counts down the black before the picture and after OK.</summary>
    public void Frame()
    {
        if (_wait == 0) return;
        if (--_wait > 0) return;
        QueueRedraw();
        if (_closing is { } done) { _closing = null; Visible = false; Closed?.Invoke(done); }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (Press(input)) GetViewport().SetInputAsHandled();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(-Left - 40, 0, Width + 80, 240), Colors.Black);
        if (Entry is not { } entry || !Shown) return;
        _art.DrawWindow(this, PromptWindow);
        _art.DrawWindow(this, NameWindow);
        _art.DrawWindow(this, GridWindow);
        DrawRect(GridPanel, Dark);
        _art.Write(this, _prompt, 8, 11, Colors.White);
        int nameX = 142, boxX = 138, nameY = 53, boxY = 50;
        if (_face != null) DrawTexture(_face, new Vector2(99, 36));
        // An entry without a face (a person) shows the name further left and higher (see the remarks).
        else { nameX -= 9; boxX -= 9; nameY -= 8; boxY -= 8; }
        DrawRect(new Rect2(boxX, boxY, 105, 15), Dark);
        // The name sits in cells of 11 pixels (the footage's "Ashley": letters 11 apart, then the caret's empty cell).
        string name = entry.Name;
        for (int i = 0; i <= name.Length; i++)
        {
            int x = nameX + 11 * i;
            if (i == entry.Caret) DrawRect(new Rect2(x - 3, nameY - 1, 12, 13), Dim, filled: false);
            if (i < name.Length) _art.Write(this, name[i].ToString(), x, nameY, Colors.White);
        }
        for (int row = 0; row < NameEntry.Rows; row++)
            for (int column = 0; column < NameEntry.Columns; column++)
            {
                var (cx, cy) = Cell(row, column);
                if (entry.Selected == NameEntryButton.Letter && entry.Row == row && entry.Column == column)
                    DrawRect(new Rect2(cx - 7, cy - 6, 15, 13), Light);
                char letter = NameEntry.Grid[row][column];
                if (letter == ' ') continue;
                int width = _art.Measure(letter.ToString());
                _art.Write(this, letter.ToString(), cx - width / 2, cy - 6, Colors.White);
            }
        for (int b = 0; b < ButtonBoxes.Length; b++)
        {
            var box = ButtonBoxes[b];
            bool chosen = entry.Row == NameEntry.Rows && entry.Column == b;
            DrawRect(box, chosen ? Light : Dark);
            Color fg = chosen ? Colors.White : Dim;
            if (b < 2)
            {
                float cx = box.Position.X + box.Size.X * 0.5f, cy = box.Position.Y + box.Size.Y * 0.5f;
                float dir = b == 0 ? -1f : 1f;
                DrawPolygon([new(cx + dir * 5, cy), new(cx + dir * 1, cy - 4), new(cx + dir * 1, cy + 4)], [fg, fg, fg]);
                DrawRect(new Rect2(dir < 0 ? cx - 1 : cx - 5, cy - 1.5f, 6, 3), fg);
            }
            else
            {
                int width = _art.Measure(ButtonLabels[b]);
                _art.Write(this, ButtonLabels[b], box.Position.X + (box.Size.X - width) / 2, box.Position.Y + 2, fg);
            }
        }
    }

    /// <summary>The centre of grid cell (<paramref name="row"/>, <paramref name="column"/>).</summary>
    private static (int X, int Y) Cell(int row, int column) =>
        (BlockX[column / 5] + column % 5 * ColumnStep, FirstRowCentre + row * RowStep);
}
