// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes.Title;

/// <summary>
/// The start menu Start opens on the title, laid out as retail footage shows it on the PlayStation's 320 by 240 screen
/// (drawn twice its size): four windows in the start menu's skin (<see cref="WindowSkin"/>) running the screen's full
/// width, holding the screen's name; the items Load, New Game and MEMORY CARD Management; the two slots; and a
/// message. Words come from the installed disc (<see cref="MenuText"/>) and are written in the title's menu font
/// (<see cref="TitleArt"/>), the selected item white and the others grey, with the system's own one-pixel frame
/// round the selected one. New Game asks the new game
/// question in a window over the dimmed menu. The added Settings item, which retail lacks, sits at the right of the
/// first window because the item row is full.
/// <para>The same window is the Save screen a script opens (opcode 0x16, screen 7; footage after Ashley's prologue,
/// longplay 29:10): named Save, with the items Save and MEMORY CARD Management (WILDARM2.EXE keeps "Save" beside
/// "Load").</para>
/// <para>Load (on the start menu) and Save (on the Save screen) go to the card in slot 1 (<see cref="Card"/>), as the
/// footage's save point shows it (longplay 852–870 s): "Checking MEMORY CARD", then slot 1's fifteen blocks numbered
/// 1 to 15 under it and slot 2's crossed out under "MEMORY CARD not inserted"; the message window names the chosen
/// block's saved game (the leader's face and name, LV, the play time) or says "No games found"; Cross asks "OK to save
/// here?" (or "OK to load game?") over it, and Yes shows "Saving" with "Please do not remove MEMORY CARD" before the
/// block holds the game. Circle steps back. Not established: the block icons' pictures (drawn here as a red book for
/// an empty block, a pale one for a saved game, and a cross for slot 2), the place name the footage's summary shows
/// ("Withered Ruins", not drawn), and how long the checking and working messages stay up (here 30 and 60 frames).</para>
/// </summary>
public partial class StartMenu : Node2D
{
    public enum Item { Load, NewGame, MemoryCard, Settings }

    /// <summary>The start menu on the title, the Save screen, or the field's Load (System's Load: the card's saved
    /// games straight away; the circle closes it).</summary>
    public enum Form { Start, Save, Load }

    // Measured on retail footage (the start menu at 59.0 s of the longplay and the save screen at 862 s), in the
    // screen's 320 columns: the footage's frame is the screen itself, 1028 pixels wide, so a column is 3.2125
    // pixels there, and the frame's 720 lines are the screen's 240 at three pixels to a line; the menu's four
    // windows run the screen's full width, their border on its first and last column, the window name eight
    // columns in, the items ten and the two slots eight; the gap between the items ten columns.
    // The frame round the chosen item is the system's own: the executable's selection routine (0x80084D20) takes
    // the item's place and its length in the font and gives the frame its rectangle, and the start menu's caller
    // (0x8008C190) hands it the item's x less four, the item's advance (seven a character) plus eight, and twelve
    // rows. The frame is a one-pixel outline, not a panel: the footage's frame at 59.0 s shows the marble
    // unchanged inside it, and only its edge lit.
    private const int WindowLeft = 0, WindowWidth = 320, TextLeft = 8, ItemLeft = 10, ItemGap = 10,
        FrameLeft = 4, FrameRight = 4, FrameHeight = 12;
    private static readonly (int Top, int Height)[] Windows = { (4, 26), (30, 26), (56, 111), (167, 64) };
    // The rows the text is written on, read off the ink in the footage's own frame: the window name's ink
    // begins on the screen's row 12 (the frame's 36th pixel row) and the items' on row 38 (their 114th; the
    // video's filter spreads a row over the three pixels it lands on, so the ink's own row is the middle one).
    // The font's glyphs sit one row below the row they are written on, so the name is written on row 11 and
    // the items on row 37; ours had begun a row lower and a row higher.
    private const int NameTop = 11, ItemTop = 37, Slot1Top = 62, Slot2Top = 112, Slot2MessageTop = 131, MessageTop = 193;
    // The question's window, measured on retail footage (the start menu at 67.5 s and the save screen at 862 s):
    // its top on row 87, 65 rows high, and its width the question's own advance in the font (seven a
    // character) plus 27 columns, which is the window's 16 columns either side of the letters (the letters
    // end five columns short of the advance). The window stands on the screen's middle, 159.
    private const int QuestionWindowTop = 87, QuestionWindowHeight = 65, QuestionPadding = 27;
    private const int QuestionTop = 98, YesTop = 113, NoTop = 129;
    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Grey = new(112 / 255f, 118 / 255f, 118 / 255f);
    private static readonly Color Box = new(1, 1, 1, 0.26f), Dim = new(0, 0, 0, 0.5f);

    /// <summary>Where the menu stands: its items, memory card management, the card being checked, a block being chosen, the card at work.</summary>
    public enum Stage { Items, Manage, Checking, Blocks, Working }

    /// <summary>The action chosen inside MEMORY CARD Management.</summary>
    public enum ManageItem { Delete, CancelDelete }

    public event Action? NewGameConfirmed;
    /// <summary>A saved game was chosen to load (start menu).</summary>
    public event Action<Wol.Games.Wild2.Runtime.SavedGame>? LoadChosen;
    /// <summary>A block was written with the game to save (Save screen), with the block.</summary>
    public event Action<int>? Saved;
    public event Action? SettingsChosen;
    public event Action? Closed;

    public Form Shown { get; private set; }
    public Item Selected { get; private set; }
    public bool Confirming { get; private set; }
    /// <summary>0 for Yes, 1 for No, while <see cref="Confirming"/>.</summary>
    public int ConfirmChoice { get; private set; }
    public Stage At { get; private set; }
    /// <summary>The selected MEMORY CARD Management item while <see cref="At"/> is <see cref="Stage.Manage"/>.</summary>
    public ManageItem ManageSelected { get; private set; }
    /// <summary>The block the cursor is on while choosing one (0..14).</summary>
    public int Block { get; private set; }
    /// <summary>The card in slot 1 (none: the slot reads as empty).</summary>
    public Wol.Games.Wild2.Runtime.MemoryCard? Card { get; set; }
    /// <summary>The game the Save screen writes (taken when the block is written).</summary>
    public Func<Wol.Games.Wild2.Runtime.SavedGame>? GameToSave { get; set; }
    /// <summary>The system pictures the saved game summary takes the leader's face from.</summary>
    public Wol.Games.Wild2.Field.SystemPictures? Pictures { get; set; }
    private readonly Texture2D?[] _faces = new Texture2D?[Wol.Games.Wild2.Field.SystemPictures.Faces];

    /// <summary>What the message window says now (lines).</summary>
    public string[] Message => At switch
    {
        Stage.Checking => [_text.Checking],
        Stage.Working => [_work switch { WorkKind.Save => _text.Saving, WorkKind.Delete => _text.Deleting, _ => _text.Loading }, _text.DoNotRemove],
        Stage.Manage when _status.Length > 0 => [_status],
        Stage.Manage => [ManageSelected == ManageItem.Delete ? _text.DeleteDescription : _text.RestoreDescription],
        Stage.Blocks when _status.Length > 0 => [_status],
        Stage.Blocks when _blocks[Block] == null => [_text.NoGamesFound],
        Stage.Blocks => [],
        _ => Selected switch
        {
            // The footage's menu at 59.0 s, on Load with no card, shows an empty message window; "No games
            // found" is the card's own message, when a block of the fifteen is chosen and holds no game.
            Item.Load => [],
            Item.MemoryCard when Card != null => [],
            Item.MemoryCard => [_text.NotInserted],
            _ => [],
        },
    };

    private enum WorkKind { Load, Save, Delete }
    private readonly Wol.Games.Wild2.Runtime.SavedGame?[] _blocks = new Wol.Games.Wild2.Runtime.SavedGame?[Wol.Games.Wild2.Runtime.MemoryCard.Blocks];
    private (int Block, Wol.Games.Wild2.Runtime.SavedGame Game)? _lastDeleted;
    private string _status = "";
    private bool _managing;
    private WorkKind _work;
    private int _waited;
    private const int CheckingFrames = 30, WorkingFrames = 60;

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
        At = Stage.Items;
        ManageSelected = ManageItem.Delete;
        _managing = false;
        _status = "";
        ReadCard();
        Visible = true;
        if (form == Form.Load) Begin(Stage.Checking);
        QueueRedraw();
    }

    private void ReadCard()
    {
        for (int block = 0; block < _blocks.Length; block++) _blocks[block] = Card?.Read(block);
    }

    /// <summary>One 60 Hz frame of whoever shows the menu (the title, or the field under the Save screen): the card's
    /// checking and working messages stay up for their frames, then the menu goes on.</summary>
    public void Tick()
    {
        if (!Visible || At is not (Stage.Checking or Stage.Working)) return;
        _waited++;
        if (At == Stage.Checking && _waited >= CheckingFrames)
        {
            ReadCard();
            At = Stage.Blocks;
            Block = 0;
            if (_managing)
            {
                if (_blocks.All(game => game == null)) { At = Stage.Manage; _status = _text.NoGamesFound; }
                else Block = Array.FindIndex(_blocks, game => game != null);
            }
            else if (Shown == Form.Load && _blocks.All(game => game == null)) { Visible = false; Closed?.Invoke(); return; }
            // The chosen block is the first one with a game, or the first block when the card holds none: the
            // footage's Load window with an empty card (from 66.75 s) keeps the first block chosen and the
            // message window says "No games found".
            else if (Shown != Form.Save)
            {
                int first = Array.FindIndex(_blocks, game => game != null);
                Block = first < 0 ? 0 : first;
            }
            QueueRedraw();
        }
        else if (At == Stage.Working && _waited >= WorkingFrames) Finish();
    }

    /// <summary>The card's work is done: the block is written (Save), deleted (Delete) or the game is handed on (Load).</summary>
    private void Finish()
    {
        At = Stage.Blocks;
        if (_work == WorkKind.Save)
        {
            try
            {
                Card!.Write(Block, GameToSave!());
                _status = "";
                Saved?.Invoke(Block);
            }
            catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException) { _status = _text.SaveFailed; GD.PrintErr($"SAVE: {exception.Message}"); }
            ReadCard();
        }
        else if (_work == WorkKind.Delete)
        {
            try
            {
                var deleted = _blocks[Block];
                Card!.Delete(Block);
                if (deleted != null) _lastDeleted = (Block, deleted);
                _status = _text.DeleteCompleted;
            }
            catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException) { _status = _text.DeleteFailed; GD.PrintErr($"DELETE: {exception.Message}"); }
            ReadCard();
        }
        else if (_blocks[Block] is { } game) LoadChosen?.Invoke(game);
        else _status = _text.LoadFailed;
        QueueRedraw();
    }

    private void Begin(Stage stage)
    {
        At = stage;
        _waited = 0;
        _status = "";
    }

    /// <summary>Optional sound effect callback (resident SYSSND.BIN effect id: 0 move, 1 confirm, 2 cancel, 3 error; WILDARM2.EXE 0x8008B890–0x8008BE80).</summary>
    public Action<int>? PlaySound { get; set; }

    /// <summary>Acts on a pad press; returns whether the menu used it.</summary>
    public bool Press(InputEvent input)
    {
        if (Confirming)
        {
            if (input.IsActionPressed("ps_up") || input.IsActionPressed("ps_down")) { ConfirmChoice ^= 1; PlaySound?.Invoke(0); }
            else if (input.IsActionPressed("ps_circle")) { Confirming = false; PlaySound?.Invoke(2); }
            else if (input.IsActionPressed("ps_cross"))
            {
                Confirming = false;
                PlaySound?.Invoke(ConfirmChoice == 0 ? 1 : 2);
                if (ConfirmChoice == 0 && At == Stage.Blocks)
                {
                    _work = _managing ? WorkKind.Delete : Shown == Form.Save ? WorkKind.Save : WorkKind.Load;
                    Begin(Stage.Working);
                }
                else if (ConfirmChoice == 0 && At == Stage.Manage && _lastDeleted is { } restore)
                {
                    try
                    {
                        Card!.Write(restore.Block, restore.Game);
                        _lastDeleted = null;
                        _status = _text.RestoreCompleted;
                    }
                    catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException) { _status = _text.RestoreFailed; GD.PrintErr($"RESTORE: {exception.Message}"); }
                    ReadCard();
                }
                else if (ConfirmChoice == 0) NewGameConfirmed?.Invoke();
            }
            else return false;
            QueueRedraw();
            return true;
        }
        if (At is Stage.Checking or Stage.Working) return true;
        if (At == Stage.Manage)
        {
            if (input.IsActionPressed("ps_left") || input.IsActionPressed("ps_right"))
            {
                ManageSelected = ManageSelected == ManageItem.Delete ? ManageItem.CancelDelete : ManageItem.Delete;
                _status = "";
                PlaySound?.Invoke(0);
            }
            else if (input.IsActionPressed("ps_circle")) { At = Stage.Items; _managing = false; _status = ""; PlaySound?.Invoke(2); }
            else if (input.IsActionPressed("ps_cross") || input.IsActionPressed("ps_start"))
            {
                if (ManageSelected == ManageItem.Delete && Card != null) { PlaySound?.Invoke(1); Begin(Stage.Checking); }
                else if (ManageSelected == ManageItem.CancelDelete)
                {
                    if (_lastDeleted != null && Card != null) { PlaySound?.Invoke(1); Confirming = true; ConfirmChoice = 0; _status = ""; }
                    else { PlaySound?.Invoke(3); _status = _text.NoGamesFound; }
                }
            }
            else return false;
            QueueRedraw();
            return true;
        }
        if (At == Stage.Blocks)
        {
            if (input.IsActionPressed("ps_left")) { Block = (Block + _blocks.Length - 1) % _blocks.Length; _status = ""; PlaySound?.Invoke(0); }
            else if (input.IsActionPressed("ps_right")) { Block = (Block + 1) % _blocks.Length; _status = ""; PlaySound?.Invoke(0); }
            else if (input.IsActionPressed("ps_circle") && _managing) { At = Stage.Manage; _status = ""; PlaySound?.Invoke(2); }
            else if (input.IsActionPressed("ps_circle") && Shown == Form.Load) { Visible = false; PlaySound?.Invoke(2); Closed?.Invoke(); }
            else if (input.IsActionPressed("ps_circle")) { At = Stage.Items; _status = ""; PlaySound?.Invoke(2); }
            else if (input.IsActionPressed("ps_cross"))
            {
                // Save asks over any block; Load and Delete only over a saved game.
                if ((!_managing && Shown == Form.Save) || _blocks[Block] != null) { PlaySound?.Invoke(1); Confirming = true; ConfirmChoice = 0; _status = ""; }
                else PlaySound?.Invoke(3);
            }
            else return false;
            QueueRedraw();
            return true;
        }
        if (Shown == Form.Save)
        {
            // Save and MEMORY CARD Management (held as Load and MemoryCard).
            if (input.IsActionPressed("ps_left") || input.IsActionPressed("ps_right")) { Selected = Selected == Item.Load ? Item.MemoryCard : Item.Load; PlaySound?.Invoke(0); }
            else if (input.IsActionPressed("ps_cross") && Selected == Item.Load && Card != null && GameToSave != null) { _managing = false; PlaySound?.Invoke(1); Begin(Stage.Checking); }
            else if (input.IsActionPressed("ps_cross") && Selected == Item.MemoryCard && Card != null) { _managing = true; ManageSelected = ManageItem.Delete; At = Stage.Manage; _status = ""; PlaySound?.Invoke(1); }
            else if (input.IsActionPressed("ps_circle")) { Visible = false; PlaySound?.Invoke(2); Closed?.Invoke(); }
            else return false;
            QueueRedraw();
            return true;
        }
        if (input.IsActionPressed("ps_left")) { Selected = (Item)(((int)Selected + 3) % 4); PlaySound?.Invoke(0); }
        else if (input.IsActionPressed("ps_right")) { Selected = (Item)(((int)Selected + 1) % 4); PlaySound?.Invoke(0); }
        else if (input.IsActionPressed("ps_circle")) { PlaySound?.Invoke(2); Closed?.Invoke(); }
        else if (input.IsActionPressed("ps_cross") || input.IsActionPressed("ps_start"))
        {
            if (Selected == Item.NewGame) { PlaySound?.Invoke(1); Confirming = true; ConfirmChoice = 0; }
            else if (Selected == Item.Load && Card != null) { _managing = false; PlaySound?.Invoke(1); Begin(Stage.Checking); }
            else if (Selected == Item.MemoryCard && Card != null) { _managing = true; ManageSelected = ManageItem.Delete; At = Stage.Manage; _status = ""; PlaySound?.Invoke(1); }
            else if (Selected == Item.Settings) { PlaySound?.Invoke(1); SettingsChosen?.Invoke(); }
        }
        else return false;
        QueueRedraw();
        return true;
    }

    public override void _Draw()
    {
        foreach (var (top, height) in Windows) _art.DrawWindow(this, new Rect2I(WindowLeft, top, WindowWidth, height));
        bool save = Shown == Form.Save;
        _art.Write(this, _managing ? _text.MemoryCardManagement : save ? _text.Save : _text.Load, TextLeft, NameTop, White);

        int x = ItemLeft;
        if (_managing)
        {
            foreach (var (text, item) in ((string, ManageItem)[])[(_text.Delete, ManageItem.Delete), (_text.CancelDelete, ManageItem.CancelDelete)])
            {
                WriteItem(text, x, ItemTop, ManageSelected == item, White);
                x += _art.Measure(text) + ItemGap;
            }
        }
        else
        {
            (string Text, Item Item)[] items = Shown switch
            {
                Form.Save => [(_text.Save, Item.Load), (_text.MemoryCardManagement, Item.MemoryCard)],
                // System's Load offers only the load.
                Form.Load => [(_text.Load, Item.Load)],
                _ => [(_text.Load, Item.Load), (_text.NewGame, Item.NewGame), (_text.MemoryCardManagement, Item.MemoryCard)],
            };
            foreach (var (text, item) in items)
            {
                WriteItem(text, x, ItemTop, Selected == item, White);
                x += _art.Measure(text) + ItemGap;
            }
            if (Shown == Form.Start) WriteItem(_settings, WindowLeft + WindowWidth - 1 - _art.Measure(_settings), NameTop, Selected == Item.Settings);
        }

        // The footage's start menu (63.0 s) shows the items row and nothing else -- no slots. The Load window
        // (64.37-70.55 s of the longplay) shows slot 1's name in white, slot 2's in grey with "MEMORY CARD not
        // inserted" over its row, and no books and no crosses -- the card is not read yet. So the slots stand with
        // the card's own window (the checking, the blocks and the working stages) and the books and the crosses
        // only once the card has been read.
        bool window = At is Stage.Checking or Stage.Blocks or Stage.Working;
        bool read = At is Stage.Blocks or Stage.Working;
        if (window)
        {
            _art.Write(this, _text.Slot1, TextLeft, Slot1Top, White);
            _art.Write(this, _text.Slot2, TextLeft, Slot2Top, Grey);
            WriteCentred(_text.NotInserted, Slot2MessageTop, Grey);
        }
        if (read)
        {
            for (int block = 0; block < _blocks.Length; block++)
            {
                int left = BlockLeft + BlockStep * block;
                if (block == Block) DrawRect(new Rect2(left - 3, BlockTop - 2, BlockSize + 6, BlockSize + 14), Box);
                DrawBlock(block, left, _blocks[block] != null);
                // The second slot's crossed row carries its own numbers, dimmed: the footage's Load window (from
                // 66.75 s) shows 1 to 15 under the crosses as well as under the books.
                int cross = BlockTop + Slot2Top - Slot1Top;
                DrawCross(left, cross);
                string number = (block + 1).ToString();
                _art.Write(this, number, left + BlockSize / 2 - (_art.Measure(number) - 1) / 2, cross + BlockSize + 1, Grey);
            }
        }
        var message = Message;
        if (At == Stage.Blocks && message.Length == 0 && _blocks[Block] is { } game) DrawSummary(game);
        else for (int line = 0; line < message.Length; line++) WriteCentred(message[line], MessageTop + (message.Length == 1 ? 0 : line * 14 - 7), White);

        if (!Confirming) return;
        if (At != Stage.Blocks) DrawRect(new Rect2(0, 0, 320, 240), Dim);
        string question = At == Stage.Blocks
            ? _managing ? $"{Block + 1:D2}{_text.ConfirmDelete}" : Shown == Form.Save ? (_blocks[Block] != null ? _text.ConfirmOverwrite : _text.ConfirmSave) : _text.ConfirmLoad
            : At == Stage.Manage ? _text.ConfirmRestore
            : _text.ConfirmNewGame;
        int qWidth = _art.Measure(question) + QuestionPadding;
        _art.DrawWindow(this, new Rect2I(159 - qWidth / 2, QuestionWindowTop, qWidth, QuestionWindowHeight));
        WriteCentred(question, QuestionTop, White);
        string[] answers = { _text.Yes, _text.No };
        int[] tops = { YesTop, NoTop };
        for (int i = 0; i < 2; i++) WriteItem(answers[i], 159 - (_art.Measure(answers[i]) - 1) / 2, tops[i], ConfirmChoice == i, White);
    }

    // Slot 1's blocks: 15 icons 20 pixels apart under the slot's name, numbered below (footage 852–870 s).
    private const int BlockLeft = 12, BlockStep = 20, BlockTop = 74, BlockSize = 12;
    private static readonly Color BlockRed = new(0.62f, 0.12f, 0.10f), BlockPale = new(0.92f, 0.88f, 0.74f), BlockEdge = new(0.18f, 0.06f, 0.05f);

    private void DrawBlock(int block, int left, bool saved)
    {
        DrawRect(new Rect2(left, BlockTop, BlockSize, BlockSize), saved ? BlockPale : BlockRed);
        DrawRect(new Rect2(left, BlockTop, BlockSize, BlockSize), BlockEdge, filled: false);
        string number = (block + 1).ToString();
        _art.Write(this, number, left + BlockSize / 2 - (_art.Measure(number) - 1) / 2, BlockTop + BlockSize + 1, White);
    }

    private void DrawCross(int x, int top)
    {
        DrawRect(new Rect2(x, top, BlockSize, BlockSize), BlockEdge);
        DrawLine(new Vector2(x + 2, top + 2), new Vector2(x + BlockSize - 2, top + BlockSize - 2), Grey);
        DrawLine(new Vector2(x + BlockSize - 2, top + 2), new Vector2(x + 2, top + BlockSize - 2), Grey);
    }

    /// <summary>The message window's summary of a saved game: the leader's face, name and LV, and the play time.</summary>
    private void DrawSummary(Wol.Games.Wild2.Runtime.SavedGame game)
    {
        int top = Windows[3].Top;
        if (Pictures != null && (uint)game.Leader < _faces.Length)
            DrawTexture(_faces[game.Leader] ??= ImageTexture.CreateFromImage(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(Pictures.Face(game.Leader))), new Vector2(8, top + 6));
        _art.Write(this, game.Name, 46, top + 7, White);
        _art.Write(this, $"{_text.Level} {game.Level}", 46, top + 21, White);
        long minutes = game.PlayFrames / 3600;
        string time = $"{_text.PlayTime} {minutes / 60:D2}:{minutes % 60:D2}";
        _art.Write(this, time, 320 - 8 - _art.Measure(time), top + 44, White);
    }

    private void WriteItem(string text, int x, int top, bool selected, Color? unselected = null)
    {
        if (selected)
        {
            // The system's frame round the chosen item (see the remarks): a one-pixel outline four columns left of
            // the letters, the item's advance plus eight columns wide and twelve rows high.
            var rect = new Rect2(x - FrameLeft, top, _art.Measure(text) + FrameLeft + FrameRight, FrameHeight);
            DrawRect(rect, Box, filled: false);
        }
        _art.Write(this, text, x, top, selected ? White : unselected ?? Grey);
    }

    private void WriteCentred(string text, int top, Color colour)
    {
        if (text.Length > 0) _art.Write(this, text, 159 - (_art.Measure(text) - 1) / 2, top, colour);
    }
}
