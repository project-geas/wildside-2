// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The field menu, on the 320 by 240 screen: the eight commands of the executable (<see cref="FieldMenuText"/>), of which
/// Items, Equip and Status work. Items lists the carried items with their counts, and an item usable in the field
/// (<see cref="ItemStats.FieldUsable"/>) is used on a member of the running scenario's party (<see cref="FieldWorld.UseItem"/>).
/// Status shows a member's level, HP, FP, EXP, the EXP to the next level (<see cref="CharacterGrowth"/>), the nine stats,
/// the equipment, the Gella, the Gimel Coins (Continue) and, for a member with ARMs, the bullets left. Equip puts on a
/// member, in a slot, an item of the bag the member can wear there (<see cref="ItemStats.Wearable"/>; the item taken off
/// goes back to the bag), or None; the weapon cannot be removed. Up and Down move, the cross chooses, the circle goes back.
/// </summary>
/// <remarks>
/// <para><b>The main menu.</b> The executable's module of the menu (the handler 0x8008E664, the routine that draws it
/// 0x8008DF44) lays its windows out in the table at 0x8001177C: the command column (244, 4, 76, 170), the box of the
/// played time under it (244, 174, 76, 23) and the three cells of the bottom bar (0, 197, 98, 24) (98, 197, 111, 24)
/// (209, 197, 111, 24). The party panel is a module of its own (the handler 0x80086D60, the routine that draws it
/// 0x80086B78) with one window, (0, 4, 244, 193), and six slots: the slot i at x = 8 + 116·(i / 3) and
/// y = 6 + 61·(i % 3), the portrait at the slot's +4, +2, the name at +40, +2, the HP at +40, +14, the FP at +40, +23,
/// the level at +4, +35, the EXP to the next level at +40, +41 and the bar of the EXP, 52 wide, at +58, +32. The
/// commands are twenty apart and their words stand at the column's +30. The retail writes the party panel's labels and
/// numbers in the field's own small font (SYS/SY0.BIN's picture 0) and the names and the commands in the gothic one;
/// the small font's glyph cells are six by eight pixels and its advance six, so the panel's rows stand nine apart as
/// the retail writes them.</para>
/// <para><b>Not established.</b> The button that opens the menu (here Triangle), the windows' places and sizes, the item
/// list's order (here by item number), what the Status screen shows beyond the executable's labels and how, and what the
/// other five commands do: the executable's menu code (SYS/MENU.OVR, loaded at 0x80188C00, with the screens in
/// WILDARM2.EXE from 0x8007E000) was not read beyond the item use, and no footage of the menu was measured.
/// <para><b>The menu module's screens.</b> The executable's menu code chooses a screen by its number: the dispatcher
/// (0x8009999C) takes the number from the field script interpreter (0x80031100, 0x80031388), keeps it when it is below
/// twelve and calls the table at 0x80012238 (0x80099A18, 0x80099A2C, 0x80099AA0, 0x80099A48, 0x80099A64, 0x80099AA0,
/// 0x80099AA0, 0x80099A84, 0x80099AA0, 0x80099AA8, 0x80099AA0, 0x80099AA0), each of which prepares the screen and then
/// calls its handler, the function pointer in the screen's own record (the records at 0x80124350, 0x30 bytes each, the
/// handler at +4, the flags at +8, the screen's own number at +0x25 and the number of its windows at +0x27). The
/// screens' windows lie in the executable's own table, the twelve lists at 0x80011B50 (a count and the windows as
/// (x, y, width, height)): the first screen (0,4,320,24) (0,28,320,40) (0,68,320,148) (0,68,320,48) (75,134,170,52); the
/// second (0,4,320,24) (0,28,160,164) (160,28,160,164) (0,28,180,44) (180,28,140,44) (0,72,320,120) (0,192,320,28)
/// (0,150,52,42); the third (0,4,320,24) (0,28,320,166) (0,28,196,51) (196,28,124,51) (0,79,320,115) (0,194,320,28)
/// (0,152,52,42); the fourth (0,4,320,24) (0,28,320,24) (0,52,144,68) (0,120,144,73) (144,52,176,117) (144,169,176,24)
/// (144,52,176,141) (0,193,320,28) (0,151,56,42); the fifth (0,4,320,24) (0,28,156,24) (0,52,156,141) (156,28,164,47)
/// (156,75,164,118) (0,193,320,28) (0,151,52,42) (0,119,156,24) (0,143,156,50); the sixth (0,4,320,24) (0,28,320,24)
/// (0,52,192,164) (192,52,128,164) (180,180,108,36) (62,86,196,52); the seventh (0,4,320,24) (0,28,320,24) (0,52,192,164)
/// (192,52,128,164) (180,180,108,36) (32,61,196,124) (32,185,196,24) (32,94,196,52) (32,146,196,24) (68,86,184,52); the
/// eighth (0,4,320,24) (0,28,320,24) (0,52,320,104) (0,156,320,60) (74,80,172,63) (110,84,100,56); the ninth (0,4,320,24)
/// (0,28,320,24) (0,52,142,167) (40,86,240,52); the tenth (105,32,110,160); the eleventh and the twelfth (0,4,320,24)
/// (0,28,320,188). The executable's data is written little-endian (its code is big-endian), so the tables are read as
/// they lie. The handler is a run-time pointer and the only module of the disc that refers to the records is
/// SYS/UTIL.OVR (five times, twice passing their base to a routine of its own), so the screens' own code is there; what
/// the twelve numbers stand for, and which of them a script opens, is in the disc's scripts and was not read.</para>
/// </remarks>
public partial class FieldMenu : Node2D
{
    public enum Stage { Closed, Commands, Items, ItemMember, StatusMember, Status, EquipMember, EquipSlot, EquipItem, System, Setting, ScreenLocation, Controller, ControllerButton, Design, DesignCorner, DesignColour, IconDesign, Screensaver, ScreensaverChoice, ScreensaverTime, Album, Auto, AutoMember, AutoStyle, Form, FormPlace, FormTarget, EquipChoice }

    /// <summary>The field's words stand in the colours the disc's palettes hold them in (the window art's inks); the
    /// commands that are not built stand in the title menu's grey, the retail's own colour for them not being
    /// established.</summary>
    private static readonly Color White = WindowArt.Ink0, Gold = WindowArt.Ink1, Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = WindowArt.Box;
    /// <summary>The main menu's windows, as the executable's module of the menu lays them out (the layout table at
    /// 0x8001177C): the command column on the right, the box of the played time under it and the three cells of the
    /// bottom bar.</summary>
    private static readonly Rect2I CommandArea = new(244, 4, 76, 170), TimeArea = new(244, 174, 76, 23),
        ContinueArea = new(0, 197, 98, 24), ToolsArea = new(98, 197, 111, 24), GellaArea = new(209, 197, 111, 24);
    /// <summary>The party panel's own window (the layout table at 0x800119C0) and the lists of the menu's other
    /// screens, which take its place.</summary>
    private static readonly Rect2I PartyArea = new(0, 4, 244, 193), ListArea = new(0, 4, 240, 160),
        MemberArea = new(0, 164, 240, 60), StatusArea = new(0, 4, 240, 224);
    /// <summary>The Auto screen's three windows (the executable's group of three at 0x80011888): the bar the member
    /// stands in, the bar the two words stand in and the grid's own.</summary>
    private static readonly Rect2I AutoTitleArea = new(0, 4, 320, 24), AutoBarArea = new(0, 28, 320, 24),
        AutoGridArea = new(0, 52, 320, 172);
    /// <summary>How far the words and the members' cells stand from the top of their own window (the executable draws
    /// both six below the window's top).</summary>
    private const int AutoWordTop = 6, AutoCellTop = 6;
    /// <summary>The title bar's picture and word: the executable's Auto screen draws the picture of index 2 of the
    /// system's sheet, the Auto command's own icon, at the window's +6, +4 (the routine 0x80083690, which the
    /// equip screen calls with index 1 and the item screen with index 0), and the command's name stands at the
    /// window's +24.</summary>
    private const int AutoTitlePictureX = 6, AutoTitlePictureY = 4, AutoTitleX = 24;
    /// <summary>The Auto screen's grid: two columns of three, the columns 156 apart and the rows 54, and the frames
    /// round the member under the cursor and round his style (the executable's draw at 0x80086594).</summary>
    public const int AutoColumnStep = 156, AutoRowStep = 54, AutoFrameWidth = 152, AutoFrameHeight = 52,
        AutoStyleFrameWidth = 104, AutoStyleFrameHeight = 10;
    private const int LineStep = 12, ListLines = 12;
    /// <summary>The command column's rows, as the executable draws them (the module of the menu, the routine
    /// 0x8008DF44): the rows twenty apart, the command's word at the column's +30 and nine below its top.</summary>
    private const int CommandRowStep = 20, CommandWordX = 30, CommandWordY = 9;
    /// <summary>The command icon's place in the column (the executable's module of the menu, 0x8008DF44: the icon
    /// at the column's +8, seven below its top) and the six frames each of its two sizes is shown.</summary>
    private const int CommandIconX = 8, CommandIconY = 7, CommandIconFrames = 6;
    /// <summary>The party panel's six slots, as the executable's module of the party lays them out (the routine
    /// 0x80086B78): the slot i at x = 8 + 116·(i / 3) and y = 6 + 61·(i % 3), the portrait at the slot's +4, +2, the
    /// name at +40, +2, the HP at +40, +14, the FP at +40, +23, the level at +4, +35, the EXP to the next level at
    /// +40, +41 and the EXP bar, 52 wide, at +58, +32.</summary>
    public const int PartySlots = 6, PartyColumnStep = 116, PartyRowStep = 61, PartyPortrait = 32;
    /// <summary>The party panel's EXP bar: its trough and the fill the EXP of the level has won.</summary>
    private static readonly Color ExpTrough = new(28 / 255f, 20 / 255f, 32 / 255f),
        ExpFill = new(178 / 255f, 78 / 255f, 106 / 255f);
    /// <summary>The item screen's windows, as the executable's module of the item list lays them out (the layout
    /// table at 0x800117BC): the title bar, the bar of the three item commands and the list panel.</summary>
    private static readonly Rect2I ItemTitleArea = new(0, 4, 320, 24), ItemCommandArea = new(0, 28, 320, 24),
        ItemPanelArea = new(0, 52, 320, 167), ItemHelpArea = new(0, 219, 320, 21);
    /// <summary>The grid in the list panel (the executable's 0x8008C038): two columns of twelve rows, the column 140
    /// and the row 13 apart; the item's picture (12 by 12) at the cell's +2, the name at +14, the count at +98 (right
    /// aligned in two cells) and the selection frame 116 by 12 at the cell's left edge.</summary>
    public const int ItemColumns = 2, ItemRows = 12, ItemColumnStep = 140, ItemRowStep = 13, ItemCellWidth = 116,
        ItemCellLeft = 22, ItemIconOffset = 2, ItemNameOffset = 14, ItemCountOffset = 98;
    /// <summary>The title's word and the three item commands' places, as the executable writes them (the item screen
    /// 0x8008C038: the title's word at the window's +24, the commands at the bar's +10, +41 and +100, each word's
    /// place a tenth past the last one's end plus the word's own length in sevens).</summary>
    private const int ItemTitleX = 24;
    /// <summary>The title bar's picture: the executable's item screen draws the command's own icon there (0x8008C0B4
    /// draws the picture of index 0 of the system's sheet, the bag of the Items command, at the window's +6, +4).</summary>
    private const int ItemTitlePictureX = 6, ItemTitlePictureY = 4;
    /// <summary>The list panel's scrollbar, as the manual's photograph of the item screen (page 19) shows it: the rail
    /// at the panel's right, nine pixels wide from x 304, its middle the groove the thumb slides in, and the thumb
    /// four pixels wide. Its colours are the window skin's (SYS/WICON.BIN's skin 1: the rail's blue grey 65, 82, 90,
    /// the groove 74, 90, 90, the right edge 57, 74, 74 and the thumb's near black 16, 16, 16).</summary>
    private const int ScrollbarX = 304, ScrollbarWidth = 9, ScrollbarGrooveX = 307, ScrollbarGrooveWidth = 4,
        ScrollbarEdgeX = 311, ScrollbarEdgeWidth = 2, ScrollbarThumbWidth = 4;
    private static readonly Color ScrollbarRail = new(65 / 255f, 82 / 255f, 90 / 255f),
        ScrollbarGroove = new(74 / 255f, 90 / 255f, 90 / 255f), ScrollbarEdge = new(57 / 255f, 74 / 255f, 74 / 255f),
        ScrollbarThumb = new(16 / 255f, 16 / 255f, 16 / 255f);
    private static readonly int[] ItemCommandX = [10, 41, 100];
    /// <summary>The Gimel Coin, whose count the Status screen shows as Continue.</summary>
    private const int GimelCoin = 47;
    /// <summary>The Tools cell's picture: the executable draws the leader's tool at the cell's +6, +4 (0x8008E4F4).</summary>
    private const int ToolsIconX = 6, ToolsIconY = 4;

    private WindowArt _art = null!;
    private FieldMenuText _text = null!;
    private FieldWorld _world = null!;
    private ItemStats _items = null!;
    private ItemNames _names = null!;
    private CharacterGrowth _growth = null!;
    /// <summary>The item's picture (the executable's 0x80083B20), asked of the content that owns it.</summary>
    private Func<int, Texture2D?> _icons = null!;
    private List<int> _carried = new();
    /// <summary>Active Items command: 0 Use, 1 Reorder, 2 Organize (switched via L1/R1 or <see cref="SelectItemCommand"/>).</summary>
    public int ItemCommandAt { get; private set; }
    private int _reorderFrom = -1;

    public void SelectItemCommand(int command)
    {
        ItemCommandAt = ((command % 3) + 3) % 3;
        _reorderFrom = -1;
        if (ItemCommandAt == 2 && _carried.Count > 1) { _world.PackBag(); ListItems(); ItemAt = 0; _itemScroll = 0; }
        QueueRedraw();
    }
    private List<int> _members = new();
    /// <summary>The first item the grid shows: the retail's list scrolls with the cursor (the panel shows two columns
    /// of twelve rows).</summary>
    private int _itemScroll;

    public Stage At { get; private set; }
    /// <summary>The command under the cursor (its word number, <see cref="FieldMenuText"/>).</summary>
    public int Command => _text.CommandOrder[_shown[CommandAt]];
    /// <summary>The cursor's place among the commands shown.</summary>
    public int CommandAt { get; private set; }
    /// <summary>The screen rows (0–7) of the commands shown.</summary>
    private readonly List<int> _shown = new();
    public int ItemAt { get; private set; }
    /// <summary>The Status screen's current page (0 Parameters, 1 Personal Skills, 2 Original Powers, 3 Force Abilities, 4 Custom Command).</summary>
    public int StatusPage { get; private set; }
    public const int StatusPageCount = 5;
    /// <summary>Optional retail tables for the Status screen's Personal Skills, Original Powers and Force Abilities pages.</summary>
    public PersonalSkills? PersonalSkills { get; set; }
    public Wol.Games.Wild2.Battle.BattleArms? Arms { get; set; }
    public Wol.Games.Wild2.Battle.BattleSpells? Spells { get; set; }
    public Wol.Games.Wild2.Battle.BattleActions? Actions { get; set; }
    /// <summary>The member under the cursor: the Equip screen's own while it is open.</summary>
    public int MemberAt { get => _equip.Visible ? _equip.MemberAt : _memberAt; private set => _memberAt = value; }
    private int _memberAt;
    public int SystemAt { get; private set; }
    /// <summary>The word under the cursor while a System setting is chosen (0 or 1).</summary>
    public int SettingChoice { get; private set; }
    /// <summary>Auto's choice: 0 Auto Battle on, 1 off.</summary>
    public int AutoChoice { get; private set; }
    /// <summary>The style under the cursor in the Auto screen's grid (the executable's record +0x1C): 0 Manual,
    /// 1 Normal and 2 the character's own.</summary>
    public int AutoStyleAt { get; private set; }
    /// <summary>ScreenLocation's place as it was when its screen opened (Cancel puts it back).</summary>
    private Vector2I _screenBefore;
    /// <summary>Controller: the row (an action, then Restore defaults, Save and quit, Cancel), the button row chosen and
    /// the assignment as it was when the screen opened.</summary>
    public int ControllerAt { get; private set; }
    /// <summary>WindowDesign: the choice under the cursor (0 Custom, 1–4 Type A–D), Custom's corner and colour (0 R, 1 G, 2 B).</summary>
    public int DesignAt { get; private set; }
    public int CornerAt { get; private set; }
    /// <summary>The Screensaver screen's row (0 Setting, 1 Time) and the Time being set: hours, minutes and which of the
    /// two the directions change (MENU.OVR 0x8018A3A4: hours 0–99, minutes 0–59, 0:00 not kept).</summary>
    public int ScreensaverAt { get; private set; }
    /// <summary>The Album (the command shown with flag 1001): the monsters in the Album's order
    /// (<see cref="Wol.Games.Wild2.Battle.EnemyNames.AlbumOrder"/>), a held card by its name, one not held as "???"; its
    /// cursor. The list's own layout (MENU.OVR 0x8019252C) is not read: it is drawn as the menu's other lists.</summary>
    public int AlbumAt { get; private set; }
    public Wol.Games.Wild2.Battle.EnemyNames? Monsters { get; set; }
    private int _hours, _minutes;
    private bool _onMinutes;
    /// <summary>The menu cursor's four types (IconDesign): SY0.BIN picture 1's 16 by 16 cursors at x = 16 × type, y 192,
    /// each in palette 16 + type (the boot puts SY0's palettes 16–31 at colour rows 0x1F0–0x1FF, 0x80030384, and MENU.OVR
    /// draws type t with row 0x1F0 + t, 0x8018C4E8).</summary>
    private Texture2D[] _cursors = [];
    /// <summary>The main menu's command icons, the small 16 by 16 ones and the big 20 by 20 ones (the executable
    /// draws one or the other, alternating every six frames).</summary>
    private Texture2D[] _commandIcons = [], _commandIconsBig = [];
    /// <summary>The icons of the twenty-four field tools (the system pictures' picture 1), the Tools cell's picture.</summary>
    private Texture2D[] _toolIcons = [];
    /// <summary>The characters' faces, the party panel's portraits (the system pictures' picture 3).</summary>
    private Texture2D[] _faces = [];
    /// <summary>The Auto screen's checkbox, the ticked one and the empty one (the system pictures' picture 1).</summary>
    private Texture2D _autoTicked = null!, _autoEmpty = null!;
    /// <summary>The equip screen's arrows: the eight frames of the one that points up and then of the one that points
    /// down (the system pictures' picture 1).</summary>
    private readonly Texture2D[] _arrows = new Texture2D[2 * Wol.Games.Wild2.Field.SystemPictures.ArrowFrames];
    public const int CursorPicture = 1, CursorTop = 192, CursorPalette = 16, CursorSize = 16;
    public Wol.Games.Wild2.Field.SystemPictures Pictures
    {
        set
        {
            _cursors = Enumerable.Range(0, 4).Select(t => (Texture2D)ImageTexture.CreateFromImage(
                Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.Cut(CursorPicture, t * CursorSize, CursorTop, CursorSize, CursorSize, CursorPalette + t)))).ToArray();
            _commandIcons = Enumerable.Range(0, FieldMenuText.Commands).Select(i => (Texture2D)ImageTexture.CreateFromImage(
                Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.CommandIcon(i, false)))).ToArray();
            _commandIconsBig = Enumerable.Range(0, FieldMenuText.Commands).Select(i => (Texture2D)ImageTexture.CreateFromImage(
                Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.CommandIcon(i, true)))).ToArray();
            _toolIcons = Enumerable.Range(0, Wol.Games.Wild2.Field.SystemPictures.ToolIcons).Select(t => (Texture2D)ImageTexture.CreateFromImage(
                Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.ToolIcon(t)))).ToArray();
            _faces = Enumerable.Range(0, Wol.Games.Wild2.Field.SystemPictures.Faces).Select(f => (Texture2D)ImageTexture.CreateFromImage(
                Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.Face(f)))).ToArray();
            _autoTicked = ImageTexture.CreateFromImage(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.AutoMarker(true)));
            _autoEmpty = ImageTexture.CreateFromImage(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.AutoMarker(false)));
            for (int frame = 0; frame < Wol.Games.Wild2.Field.SystemPictures.ArrowFrames; frame++)
                for (int up = 0; up < 2; up++)
                    _arrows[frame + up * Wol.Games.Wild2.Field.SystemPictures.ArrowFrames] = ImageTexture.CreateFromImage(
                        Wol.Games.Wild2.Runtime.RetailContent.ImageOf(value.Arrow(frame, up == 0)));
            // The field's own small font, the one the panel's labels and numbers are written in.
            _art.UseSmallFont(value);
        }
    }
    public int ColourAt { get; private set; }
    public int ButtonAt { get; private set; }
    private byte[] _controllerBefore = [];
    private Wol.Games.Wild2.Field.ControllerAssignment? _controllerDefaults;
    /// <summary>The Controller's defaults (the executable's), for Restore defaults.</summary>
    public Wol.Games.Wild2.Field.ControllerAssignment ControllerDefaults { set => _controllerDefaults = value; }
    private const int ControllerRows = Wol.Games.Wild2.Field.ControllerAssignment.Actions + 3;
    /// <summary>The buttons' names as the Controller lists them (the game shows the buttons' pictures).</summary>
    private static string ButtonName(int bit) => bit switch
    {
        0 => "L2", 1 => "R2", 2 => "L1", 3 => "R1", 4 => "Triangle", 5 => "Circle", 6 => "Cross", 7 => "Square", 8 => "Select", 11 => "Start", _ => "",
    };
    /// <summary>Form's choice (0 Change Places, 1 Change Party), the place under the cursor (0–5) and the place
    /// chosen first: the Form screen's own (<see cref="FormScreen"/>).</summary>
    public int FormChoice => _form.FormChoice;
    public int PlaceAt => _form.PlaceAt;
    public int FirstPlace => _form.FirstPlace;
    /// <summary>The Equip and Form screens: the executable's own (the records at 0x80123BB8 and 0x80123C48), which the
    /// battle opens as well.</summary>
    public EquipScreen Equip => _equip;
    public FormScreen Form => _form;
    private EquipScreen _equip = null!;
    private FormScreen _form = null!;

    /// <summary>The word a two-word System item shows now (0 or 1).</summary>
    public int SettingShown(int item) => FieldMenuText.Toggle(item) is { } toggle
        ? (_world.Settings[toggle.Setting] != 0) ^ toggle.Inverted ? 1 : 0
        : throw new ArgumentOutOfRangeException(nameof(item));

    /// <summary>System's Load was chosen: the field shows the card's saved games over the menu.</summary>
    public event Action? LoadChosen;

    /// <summary>The menu closed: the field goes on.</summary>
    public event Action? Closed;
    /// <summary>The field's sound player, for the screens' own sounds (the executable's refusals and changes).</summary>
    public FieldSound? Sound { get; set; }
    /// <summary>The Call command was chosen.</summary>
    public event Action? CallRequested;

    /// <summary>
    /// The field's own use of an item on the spot the leader stands at (the executable's item use, 0x8008AF90): it
    /// uses the item and starts the spot's program, and says whether it did. The field scene sets it; it is null when
    /// the menu is used away from the field.
    /// </summary>
    public Func<int, bool>? UseItemOnSpot { get; set; }

    public void Setup(WindowArt art, FieldMenuText text, ItemStats items, ItemNames names, Func<int, Texture2D?> icons, CharacterGrowth growth)
    {
        _art = art; _text = text; _items = items; _names = names; _icons = icons; _growth = growth;
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
        // The executable's own Equip and Form screens (the records at 0x80123BB8 and 0x80123C48, the handlers
        // 0x80088BF4 and 0x8008A4FC), which the battle opens as well.
        _equip = new EquipScreen { Name = "Equip", Visible = false };
        AddChild(_equip);
        _equip.Setup(art, text, items, names, icons, face => face >= 0 && face < _faces.Length ? _faces[face] : null,
            (frame, up) => _arrows[frame % Wol.Games.Wild2.Field.SystemPictures.ArrowFrames + (up ? 0 : Wol.Games.Wild2.Field.SystemPictures.ArrowFrames)],
            index => index >= 0 && index < _commandIcons.Length ? _commandIcons[index] : null);
        _equip.Sound = Sound;
        _equip.Closed += CloseScreens;
        _form = new FormScreen { Name = "Form", Visible = false };
        AddChild(_form);
        _form.Setup(art, text);
        _form.Sound = Sound;
        _form.Closed += CloseScreens;
    }

    /// <summary>The screen closed itself: the menu's commands come back.</summary>
    private void CloseScreens()
    {
        _equip.Visible = false;
        _form.Visible = false;
        At = Stage.Commands;
    }

    /// <summary>The menu's stage follows the screen's own step.</summary>
    private void SyncScreen()
    {
        if (_equip.Visible) At = _equip.At switch
        {
            EquipScreen.Stage.Member => Stage.EquipMember,
            EquipScreen.Stage.Slot => Stage.EquipSlot,
            EquipScreen.Stage.Choice => Stage.EquipChoice,
            _ => Stage.EquipItem,
        };
        else if (_form.Visible) At = _form.At switch
        {
            FormScreen.Stage.Choice => Stage.Form,
            FormScreen.Stage.Place => Stage.FormPlace,
            _ => Stage.FormTarget,
        };
    }

    /// <summary>The items listed (item numbers), the members offered (character numbers) and the items the equip list
    /// offers (-1 for None), for the checks.</summary>
    public IReadOnlyList<int> Carried => _carried;
    public IReadOnlyList<int> Members => _members;
    /// <summary>The items the equip list offers (-1 for None): the Equip screen's own.</summary>
    public IReadOnlyList<int> Wearable => _equip.Wearable;
    /// <summary>The slot under the cursor in the equip list: the Equip screen's own.</summary>
    public int SlotAt => _equip.SlotAt;
    /// <summary>The item under the cursor in the equip list: the Equip screen's own.</summary>
    public int WearAt => _equip.WearAt;

    private bool _albumOnly;

    public void Open(FieldWorld world)
    {
        _world = world;
        _albumOnly = false;
        // CursorLocation: Return puts the cursor back on Items, Remember keeps it where it was.
        _shown.Clear();
        for (int row = 0; row < FieldMenuText.Commands; row++)
        {
            int word = _text.CommandOrder[row];
            if (word == FieldMenuText.CallCommand && world.Flags[FieldMenuText.CallFlag] == 0) continue;
            if (word == FieldMenuText.AlbumCommand && world.Flags[FieldMenuText.AlbumFlag] == 0) continue;
            _shown.Add(row);
        }
        if (world.Settings[FieldWorld.CursorSetting] == 0 || CommandAt >= _shown.Count) CommandAt = 0;
        At = Stage.Commands;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Opens the Monster Album directly (opcode 0x16, <see cref="SystemScreen.Album"/>); Circle closes the menu.</summary>
    public void OpenAlbum(FieldWorld world)
    {
        _world = world;
        _albumOnly = true;
        At = Stage.Album;
        AlbumAt = 0;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Closes the menu (also when a game is loaded from System).</summary>
    public void Close()
    {
        At = Stage.Closed;
        Visible = false;
        Closed?.Invoke();
    }

    /// <summary>Handles a button while the menu is open; true when it was the menu's.</summary>
    public bool Press(InputEvent input)
    {
        if (At == Stage.Closed) return false;
        // Custom's colours: left and right change the one under the cursor by 8.
        if (At == Stage.DesignColour && (input.IsActionPressed("ps_left") || input.IsActionPressed("ps_right")))
        {
            int at = FieldWorld.CornerSetting + 4 * CornerAt + ColourAt;
            _world.Settings[at] = (byte)Math.Clamp(_world.Settings[at] + (input.IsActionPressed("ps_right") ? 8 : -8), 0, 255);
            QueueRedraw();
            return true;
        }
        if (At == Stage.ScreensaverTime)
        {
            if (input.IsActionPressed("ps_left") || input.IsActionPressed("ps_right")) _onMinutes = !_onMinutes;
            else if (input.IsActionPressed("ps_up") || input.IsActionPressed("ps_down"))
            {
                int step = input.IsActionPressed("ps_up") ? 1 : -1;
                if (_onMinutes) _minutes = Wrap(_minutes, step, 60); else _hours = Wrap(_hours, step, 100);
            }
            else if (input.IsActionPressed("ps_cross"))
            {
                if (_hours == 0 && _minutes == 0) _minutes = 59;
                _world.Settings[FieldWorld.ScreensaverHours] = (byte)_hours;
                _world.Settings[FieldWorld.ScreensaverMinutes] = (byte)_minutes;
                At = Stage.Screensaver;
            }
            else if (input.IsActionPressed("ps_circle")) At = Stage.Screensaver;
            else return false;
            QueueRedraw();
            return true;
        }
        // ScreenLocation (MENU.OVR 0x8018A588): the directions move the picture a pixel, kept to −8..8; the square
        // restores the default (0, 0); the cross keeps it and the circle puts it back.
        if (At == Stage.ScreenLocation)
        {
            var at = _world.ScreenLocation;
            if (input.IsActionPressed("ps_left")) at.X--;
            else if (input.IsActionPressed("ps_right")) at.X++;
            else if (input.IsActionPressed("ps_up")) at.Y--;
            else if (input.IsActionPressed("ps_down")) at.Y++;
            else if (input.IsActionPressed("ps_square")) at = Vector2I.Zero;
            else if (input.IsActionPressed("ps_cross")) { At = Stage.System; QueueRedraw(); return true; }
            else if (input.IsActionPressed("ps_circle")) { _world.ScreenLocation = _screenBefore; At = Stage.System; QueueRedraw(); return true; }
            else return false;
            _world.ScreenLocation = at;
            QueueRedraw();
            return true;
        }
        if (At == Stage.Items && input.IsActionPressed("ps_l1")) { SelectItemCommand(ItemCommandAt - 1); return true; }
        if (At == Stage.Items && input.IsActionPressed("ps_r1")) { SelectItemCommand(ItemCommandAt + 1); return true; }
        if (At == Stage.Status && input.IsActionPressed("ps_l1")) { Move(-1); return true; }
        if (At == Stage.Status && input.IsActionPressed("ps_r1")) { Move(1); return true; }
        if (At == Stage.EquipSlot && input.IsActionPressed("ps_l1")) { _equip.SwitchMember(-1); SyncScreen(); return true; }
        if (At == Stage.EquipSlot && input.IsActionPressed("ps_r1")) { _equip.SwitchMember(1); SyncScreen(); return true; }
        // The item list is a grid of two columns: up and down move a row, left and right a column.
        int row = At == Stage.Items ? ItemColumns : 1;
        if (input.IsActionPressed("ps_up")) Move(-row);
        else if (input.IsActionPressed("ps_down")) Move(row);
        else if (input.IsActionPressed("ps_left")) MoveRank(-1);
        else if (input.IsActionPressed("ps_right")) MoveRank(1);
        else if (input.IsActionPressed("ps_cross")) Confirm();
        else if (input.IsActionPressed("ps_circle") || input.IsActionPressed("ps_triangle")) Back();
        else return false;
        return true;
    }

    private static int Wrap(int value, int step, int count) => count == 0 ? 0 : (value + step + count) % count;

    public void Move(int step)
    {
        if (_equip.Visible) { _equip.Move(step); SyncScreen(); return; }
        if (_form.Visible) { _form.Move(step); SyncScreen(); return; }
        switch (At)
        {
            case Stage.Commands: CommandAt = Wrap(CommandAt, step, _shown.Count); break;
            case Stage.Items: ItemAt = Wrap(ItemAt, step, _carried.Count); ScrollToItem(); break;
            case Stage.ItemMember or Stage.StatusMember or Stage.Status: MemberAt = Wrap(MemberAt, step, _members.Count); break;
            case Stage.System: SystemAt = Wrap(SystemAt, step, FieldMenuText.SystemItemCount); break;
            case Stage.Setting: SettingChoice ^= 1; break;
            case Stage.Controller: ControllerAt = Wrap(ControllerAt, step, ControllerRows); break;
            case Stage.Design: DesignAt = Wrap(DesignAt, step, 5); _world.Settings[FieldWorld.WindowDesignSetting] = (byte)DesignAt; break;
            case Stage.Screensaver: ScreensaverAt ^= 1; break;
            case Stage.Album: AlbumAt = Wrap(AlbumAt, step, Monsters?.AlbumOrder.Count ?? 0); break;
            case Stage.ScreensaverChoice: _world.Settings[FieldWorld.ScreensaverSetting] = (byte)Wrap(_world.Settings[FieldWorld.ScreensaverSetting], step, FieldMenuText.ScreensaverChoices); break;
            case Stage.IconDesign: _world.Settings[FieldWorld.IconDesignSetting] = (byte)Wrap(_world.Settings[FieldWorld.IconDesignSetting], step, 4); break;
            case Stage.DesignCorner: CornerAt = Wrap(CornerAt, step, 4); break;
            case Stage.DesignColour: ColourAt = Wrap(ColourAt, step, 3); break;
            case Stage.ControllerButton: ButtonAt = Wrap(ButtonAt, step, Wol.Games.Wild2.Field.ControllerAssignment.Buttons.Length + 1); break;
            case Stage.Auto: AutoChoice ^= 1; break;
            case Stage.AutoStyle: AutoStyleAt = Wrap(AutoStyleAt, step, 3); break;
            case Stage.AutoMember: MemberAt = Wrap(MemberAt, step, _members.Count); break;
        }
        Sound?.PlaySound(0, 0);
        QueueRedraw();
    }

    /// <summary>Moves the cursor between the ranks of the open screen (the left and right directions; the
    /// executable's two rank panels stand side by side).</summary>
    public void MoveRank(int step)
    {
        if (_equip.Visible) { _equip.MoveRank(step); SyncScreen(); return; }
        if (_form.Visible) { _form.MoveRank(step); SyncScreen(); return; }
        if (At == Stage.Items)
        {
            ItemAt = Wrap(ItemAt, step, _carried.Count);
            ScrollToItem();
            Sound?.PlaySound(0, 0);
            QueueRedraw();
        }
        else if (At == Stage.Auto)
        {
            AutoChoice ^= 1;
            Sound?.PlaySound(0, 0);
            QueueRedraw();
        }
        else if (At == Stage.AutoMember && _members.Count > 3)
        {
            MemberAt = Wrap(MemberAt, step * 3, _members.Count);
            Sound?.PlaySound(0, 0);
            QueueRedraw();
        }
        else if (At == Stage.Status)
        {
            StatusPage = Wrap(StatusPage, step, StatusPageCount);
            Sound?.PlaySound(0, 0);
            QueueRedraw();
        }
    }

    public void Confirm()
    {
        if (_equip.Visible) { _equip.Confirm(); SyncScreen(); return; }
        if (_form.Visible) { _form.Confirm(); SyncScreen(); return; }
        switch (At)
        {
            case Stage.Commands when Command == FieldMenuText.ItemsCommand:
                ListItems();
                At = Stage.Items; ItemAt = 0; _itemScroll = 0;
                break;
            case Stage.Commands when Command == FieldMenuText.StatusCommand:
                ListMembers(); At = Stage.StatusMember;
                break;
            case Stage.Commands when Command == FieldMenuText.AutoCommand:
                AutoChoice = _world.Settings[FieldWorld.AutoSetting] != 0 ? 0 : 1; At = Stage.Auto;
                break;
            // 0x80085FEC: on sets G+0x9B6 and goes on to the members' styles, off clears it and stays on the words.
            case Stage.Auto when AutoChoice == 0:
                _world.Settings[FieldWorld.AutoSetting] = 1;
                ListMembers(); At = Stage.AutoMember;
                break;
            case Stage.Auto:
                _world.Settings[FieldWorld.AutoSetting] = 0;
                break;
            case Stage.AutoMember when MemberAt < _members.Count:
                AutoStyleAt = _world.Characters[_members[MemberAt]].AutoStyle; At = Stage.AutoStyle;
                break;
            case Stage.AutoStyle:
                _world.Characters[_members[MemberAt]].AutoStyle = AutoStyleAt;
                At = Stage.AutoMember;
                break;
            case Stage.Commands when Command == FieldMenuText.FormCommand:
                // The executable's Form screen opens on the party's places (its state 102), the command choice
                // behind the circle.
                _form.Open(_world);
                _form.Visible = true;
                At = Stage.FormPlace;
                break;
            case Stage.Commands when Command == FieldMenuText.CallCommand:
                // Call: the menu closes and the communicator's conversation runs in the field.
                CallRequested?.Invoke();
                break;
            case Stage.Commands when Command == FieldMenuText.AlbumCommand && Monsters != null:
                At = Stage.Album;
                AlbumAt = 0;
                break;
            case Stage.Commands when Command == FieldMenuText.SystemCommand:
                At = Stage.System;
                break;
            case Stage.System when SystemAt == FieldMenuText.ScreensaverItem:
                At = Stage.Screensaver; ScreensaverAt = 0;
                break;
            case Stage.Screensaver when ScreensaverAt == 0:
                At = Stage.ScreensaverChoice;
                break;
            case Stage.Screensaver:
                (_hours, _minutes, _onMinutes) = (_world.Settings[FieldWorld.ScreensaverHours], _world.Settings[FieldWorld.ScreensaverMinutes], false);
                At = Stage.ScreensaverTime;
                break;
            case Stage.ScreensaverChoice:
                At = Stage.Screensaver;
                break;
            case Stage.System when SystemAt == FieldMenuText.IconDesignItem:
                At = Stage.IconDesign;
                break;
            case Stage.IconDesign:
                At = Stage.System;
                break;
            case Stage.System when SystemAt == FieldMenuText.WindowDesignItem:
                DesignAt = _world.Settings[FieldWorld.WindowDesignSetting]; At = Stage.Design;
                break;
            case Stage.Design when DesignAt == 0:
                CornerAt = 0; At = Stage.DesignCorner;
                break;
            case Stage.Design:
                At = Stage.System;
                break;
            case Stage.DesignCorner:
                ColourAt = 0; At = Stage.DesignColour;
                break;
            case Stage.DesignColour:
                At = Stage.DesignCorner;
                break;
            case Stage.System when SystemAt == FieldMenuText.ControllerItem:
                _controllerBefore = (byte[])_world.Controller.Clone(); ControllerAt = 0; At = Stage.Controller;
                break;
            case Stage.Controller when ControllerAt < Wol.Games.Wild2.Field.ControllerAssignment.Actions:
            {
                int button = _world.Controller[ControllerAt * Wol.Games.Wild2.Field.ControllerAssignment.Slots];
                ButtonAt = button == 0 ? Wol.Games.Wild2.Field.ControllerAssignment.Buttons.Length : Array.IndexOf(Wol.Games.Wild2.Field.ControllerAssignment.Buttons, button - 1);
                At = Stage.ControllerButton;
                break;
            }
            case Stage.Controller when ControllerAt == Wol.Games.Wild2.Field.ControllerAssignment.Actions:
                _controllerDefaults?.Restore(_world.Controller);
                break;
            case Stage.Controller when ControllerAt == Wol.Games.Wild2.Field.ControllerAssignment.Actions + 1:
                At = Stage.System;
                break;
            case Stage.Controller:
                _controllerBefore.CopyTo(_world.Controller, 0); At = Stage.System;
                break;
            case Stage.ControllerButton:
                _world.Controller[ControllerAt * Wol.Games.Wild2.Field.ControllerAssignment.Slots] =
                    (byte)(ButtonAt < Wol.Games.Wild2.Field.ControllerAssignment.Buttons.Length ? Wol.Games.Wild2.Field.ControllerAssignment.Buttons[ButtonAt] + 1 : 0);
                At = Stage.Controller;
                break;
            case Stage.System when SystemAt == FieldMenuText.ScreenLocationItem:
                _screenBefore = _world.ScreenLocation; At = Stage.ScreenLocation;
                break;
            case Stage.System when FieldMenuText.Toggle(SystemAt) is not null:
                SettingChoice = SettingShown(SystemAt); At = Stage.Setting;
                break;
            case Stage.Setting when FieldMenuText.Toggle(SystemAt) is { } toggle:
                _world.Settings[toggle.Setting] = (byte)(SettingChoice ^ (toggle.Inverted ? 1 : 0));
                At = Stage.System;
                break;
            case Stage.System when SystemAt == FieldMenuText.LoadItem:
                LoadChosen?.Invoke();
                break;
            case Stage.Commands when Command == FieldMenuText.EquipCommand:
                _equip.Open(_world, _world.PartyLeaders[_world.Scenario]);
                _equip.Visible = true;
                At = Stage.EquipMember;
                break;
            case Stage.Items when ItemAt < _carried.Count && ItemCommandAt == 2:
                if (_carried.Count > 1) { _world.PackBag(); ListItems(); ItemAt = 0; _itemScroll = 0; }
                break;
            case Stage.Items when ItemAt < _carried.Count && ItemCommandAt == 1:
                if (_reorderFrom < 0) _reorderFrom = ItemAt;
                else
                {
                    _world.SwapBagItems(_carried[_reorderFrom], _carried[ItemAt]);
                    ListItems();
                    _reorderFrom = -1;
                }
                break;
            case Stage.Items when ItemAt < _carried.Count && _items.SpotUsable(_carried[ItemAt]):
                // The item goes on the spot the leader stands at (the executable's item use, 0x8008AF90): the field
                // starts the spot's program with the flag the item use sets and var[11] = the item.
                if (UseItemOnSpot?.Invoke(_carried[ItemAt]) != true) { Sound?.PlaySound(3, 0); QueueRedraw(); return; }
                Sound?.PlaySound(1, 0);
                Close();
                return;
            case Stage.Items when ItemAt < _carried.Count && _items.FieldUsable(_carried[ItemAt]):
                ListMembers(); At = Stage.ItemMember;
                break;
            case Stage.Items when ItemAt < _carried.Count:
                Sound?.PlaySound(3, 0);
                QueueRedraw();
                return;
            case Stage.ItemMember when MemberAt < _members.Count:
                int item = _carried[ItemAt];
                if (!_world.UseItem(item, _members[MemberAt], _items)) { Sound?.PlaySound(3, 0); QueueRedraw(); return; }
                if (_world.ItemCounts[item] == 0)
                {
                    ListItems();
                    ItemAt = Math.Min(ItemAt, Math.Max(0, _carried.Count - 1));
                    ScrollToItem();
                    At = Stage.Items;
                }
                break;
            case Stage.StatusMember when MemberAt < _members.Count:
                StatusPage = 0;
                At = Stage.Status;
                break;
            default:
                QueueRedraw();
                return;
        }
        Sound?.PlaySound(1, 0);
        QueueRedraw();
    }

    public void Back()
    {
        if (_equip.Visible) { _equip.Back(); SyncScreen(); return; }
        if (_form.Visible) { _form.Back(); SyncScreen(); return; }
        Sound?.PlaySound(2, 0);
        if (At == Stage.Items && _reorderFrom >= 0) { _reorderFrom = -1; QueueRedraw(); return; }
        if (At == Stage.Album && _albumOnly) { _albumOnly = false; Close(); return; }
        At = At switch
        {
            Stage.ItemMember => Stage.Items,
            Stage.Items or Stage.StatusMember or Stage.EquipMember or Stage.System => Stage.Commands,
            Stage.Status => Stage.StatusMember,
            Stage.Setting => Stage.System,
            Stage.ControllerButton => Stage.Controller,
            Stage.Design or Stage.IconDesign or Stage.Screensaver => Stage.System,
            Stage.Album => Stage.Commands,
            Stage.ScreensaverChoice => Stage.Screensaver,
            Stage.DesignCorner => Stage.Design,
            Stage.DesignColour => Stage.DesignCorner,
            Stage.Controller => Stage.System,
            Stage.Auto or Stage.AutoMember => Stage.Commands,
            Stage.AutoStyle => Stage.AutoMember,
            _ => Stage.Closed,
        };
        if (At == Stage.Closed) { Close(); return; }
        QueueRedraw();
    }

    private void ListItems() =>
        _carried = _world.CarriedItems().Where(item => !string.IsNullOrEmpty(_names[item])).ToList();

    private string ItemName(int item) => item < 0 ? _text.None : new string((_names[item] ?? "").Where(c => c >= ' ').ToArray());

    private void ListMembers()
    {
        _members.Clear();
        for (int i = 0; i < FieldWorld.PartySize; i++)
            if (_world.PartyMembers[_world.Scenario * FieldWorld.PartySize + i] is var member and >= 0) _members.Add(member);
        if (_members.Count == 0) _members.Add(_world.PartyLeaders[_world.Scenario]);
        MemberAt = Math.Min(MemberAt, _members.Count - 1);
    }

    /// <summary>Whether the command icons are drawn in their big size: the executable changes it every six frames.</summary>
    private bool CommandIconBig => (int)(Godot.Engine.GetProcessFrames() % (CommandIconFrames * 2)) < CommandIconFrames;

    public override void _Draw()
    {
        if (At == Stage.Closed || _art == null) return;
        // The executable's Equip and Form screens replace the menu's windows; they draw themselves.
        if (_equip.Visible || _form.Visible) return;
        if (At == Stage.Items || At == Stage.ItemMember)
        {
            // The item screen takes the whole screen: the title bar, the bar of the three item commands and the
            // list panel with the grid of the carried items.
            DrawItems();
            if (At == Stage.ItemMember) DrawItemMembers();
            return;
        }
        _art.DrawWindow(this, CommandArea);
        for (int i = 0; i < FieldMenuText.Commands; i++)
        {
            if (!_shown.Contains(i)) continue;
            int top = CommandArea.Position.Y + CommandWordY + CommandRowStep * i;
            if (i == _shown[CommandAt]) DrawRect(new Rect2(CommandArea.Position.X + 4, top - 4, CommandArea.Size.X - 8, 18), Box);
            int word = _text.CommandOrder[i];
            bool built = word is FieldMenuText.ItemsCommand or FieldMenuText.EquipCommand or FieldMenuText.StatusCommand or FieldMenuText.SystemCommand
                or FieldMenuText.AutoCommand or FieldMenuText.FormCommand or FieldMenuText.CallCommand or FieldMenuText.AlbumCommand;
            // The command's icon, its own picture of the system sheet (the executable's module of the menu,
            // 0x8008DF44): the icon of the command's word number at the column's +8, seven below the column's top,
            // drawn in two sizes that alternate every six frames (0x8008E094: the frame counter mod twelve, the
            // 20 by 20 one while it is under six).
            var icon = CommandIconBig ? _commandIconsBig[word] : _commandIcons[word];
            if (icon != null) DrawTexture(icon, new Vector2(CommandArea.Position.X + CommandIconX, CommandArea.Position.Y + CommandIconY + CommandRowStep * i));
            _art.Write(this, _text.CommandNames[word], CommandArea.Position.X + CommandWordX, top, built ? White : Grey);
        }
        if (At == Stage.Commands)
        {
            // The main menu itself: the party panel on the left and the bottom bar under it.
            DrawParty();
            DrawBottomBar();
        }
        switch (At)
        {
            case Stage.StatusMember or Stage.EquipMember:
                DrawMembers();
                break;
            case Stage.Form or Stage.FormPlace or Stage.FormTarget:
            {
                var lines = new List<(string, string, bool)>();
                int at = _world.Scenario * FieldWorld.PartySize;
                for (int place = 0; place < FieldWorld.PartySize; place++)
                {
                    int member = _world.PartyMembers[at + place];
                    string rank = place % FieldWorld.RankSize == 0 ? _text.FormWords[place < FieldWorld.RankSize ? FieldMenuText.Forward : FieldMenuText.Back] : "";
                    lines.Add((member >= 0 ? FieldWorld.NameText(_world.CharacterNames[member]) : At == Stage.FormTarget ? _text.FormWords[FieldMenuText.MoveHere] : "",
                        rank, member < 0 || _world.CanFight(place)));
                }
                DrawList(ListArea, lines, At == Stage.Form ? -1 : PlaceAt);
                DrawList(MemberArea, [(_text.FormWords[FieldMenuText.ChangePlaces], "", true), (_text.FormWords[FieldMenuText.ChangeParty], "", _world.RankCanFight(1))],
                    At == Stage.Form ? FormChoice : -1);
                break;
            }
            case Stage.Album when Monsters != null:
            {
                var order = Monsters.AlbumOrder;
                DrawList(ListArea, order.Select((unit, i) => (_world.HasCard(unit - Wol.Games.Wild2.Battle.BattleState.FirstCardUnit)
                    ? Monsters[unit] ?? Wol.Games.Wild2.Battle.EnemyNames.NotHeld : Wol.Games.Wild2.Battle.EnemyNames.NotHeld, $"{i + 1}", _world.HasCard(unit - Wol.Games.Wild2.Battle.BattleState.FirstCardUnit))).ToList(), AlbumAt);
                int held = order.Count(unit => _world.HasCard(unit - Wol.Games.Wild2.Battle.BattleState.FirstCardUnit));
                DrawList(MemberArea, [($"{held}/{order.Count}", "", true)], -1);
                break;
            }
            case Stage.Screensaver or Stage.ScreensaverChoice or Stage.ScreensaverTime:
            {
                var s = _world.Settings;
                int hours = At == Stage.ScreensaverTime ? _hours : s[FieldWorld.ScreensaverHours], minutes = At == Stage.ScreensaverTime ? _minutes : s[FieldWorld.ScreensaverMinutes];
                DrawList(ListArea, [(_text.OptionWords[FieldMenuText.ScreensaverRowWord], _text.OptionWords[FieldMenuText.ScreensaverWord + s[FieldWorld.ScreensaverSetting]], true),
                    (_text.OptionWords[FieldMenuText.ScreensaverRowWord + 1], At == Stage.ScreensaverTime ? (_onMinutes ? $"{hours}:[{minutes:00}]" : $"[{hours}]:{minutes:00}") : $"{hours}:{minutes:00}", true)],
                    At == Stage.Screensaver ? ScreensaverAt : -1);
                if (At == Stage.ScreensaverChoice)
                    DrawList(MemberArea, Enumerable.Range(0, FieldMenuText.ScreensaverChoices).Select(i => (_text.OptionWords[FieldMenuText.ScreensaverWord + i], "", true)).ToList(),
                        s[FieldWorld.ScreensaverSetting]);
                break;
            }
            case Stage.IconDesign:
                DrawList(ListArea, Enumerable.Range(1, 4).Select(i => (_text.OptionWords[FieldMenuText.DesignWord + i], "", true)).ToList(),
                    _world.Settings[FieldWorld.IconDesignSetting]);
                break;
            case Stage.Design or Stage.DesignCorner or Stage.DesignColour:
            {
                DrawList(ListArea, Enumerable.Range(0, 5).Select(i => (_text.OptionWords[FieldMenuText.DesignWord + i], "", true)).ToList(), DesignAt);
                if (At != Stage.Design)
                {
                    var corners = Enumerable.Range(0, 4).Select(k =>
                    {
                        int at = FieldWorld.CornerSetting + 4 * k;
                        return (_text.OptionWords[FieldMenuText.CornerWord + k],
                            string.Join(" ", Enumerable.Range(0, 3).Select(c => $"{_text.OptionWords[FieldMenuText.ColourWord + c]}{_world.Settings[at + c]}")), true);
                    }).ToList();
                    DrawList(MemberArea, corners, CornerAt);
                    if (At == Stage.DesignColour)
                    {
                        var area = new Rect2I(84, 200, 228, 24);
                        _art.DrawWindow(this, area);
                        _art.Write(this, $"{_text.OptionWords[FieldMenuText.CornerWord + CornerAt]} {_text.OptionWords[FieldMenuText.ColourWord + ColourAt]} {_world.Settings[FieldWorld.CornerSetting + 4 * CornerAt + ColourAt]}",
                            area.Position.X + 8, area.Position.Y + 6, White);
                    }
                }
                break;
            }
            case Stage.Controller or Stage.ControllerButton:
            {
                var rows = new List<(string, string, bool)>();
                for (int action = 0; action < Wol.Games.Wild2.Field.ControllerAssignment.Actions; action++)
                {
                    var names = Enumerable.Range(0, Wol.Games.Wild2.Field.ControllerAssignment.Slots)
                        .Select(slot => _world.Controller[action * Wol.Games.Wild2.Field.ControllerAssignment.Slots + slot])
                        .Where(b => b != 0).Select(b => ButtonName(b - 1));
                    rows.Add((_text.OptionWords[FieldMenuText.ActionWord + action], string.Join(" ", names), true));
                }
                rows.Add((_text.OptionWords[FieldMenuText.RestoreWord], "", true));
                rows.Add((_text.OptionWords[FieldMenuText.SaveQuitWord], "", true));
                rows.Add((_text.OptionWords[FieldMenuText.CancelWord], "", true));
                DrawList(StatusArea, rows, ControllerAt);
                if (At == Stage.ControllerButton)
                    DrawList(MemberArea, Wol.Games.Wild2.Field.ControllerAssignment.Buttons.Select(b => (ButtonName(b), "", true))
                        .Append((_text.None, "", true)).ToList(), ButtonAt);
                break;
            }
            case Stage.ScreenLocation:
                DrawList(MemberArea, Enumerable.Range(FieldMenuText.AdjustWord, 4).Select(w => (_text.OptionWords[w], "", true)).ToList(), -1);
                break;
            case Stage.Auto or Stage.AutoMember or Stage.AutoStyle:
                DrawAuto();
                break;
            case Stage.System or Stage.Setting:
                DrawList(ListArea, _text.SystemItems.Select((name, i) => (name,
                    FieldMenuText.Toggle(i) is { } toggle ? _text.OptionWords[toggle.FirstWord + SettingShown(i)] : "",
                    i is FieldMenuText.LoadItem or FieldMenuText.ScreenLocationItem or FieldMenuText.ControllerItem or FieldMenuText.WindowDesignItem or FieldMenuText.IconDesignItem or FieldMenuText.ScreensaverItem
                    || FieldMenuText.Toggle(i) is not null)).ToList(), SystemAt);
                if (At == Stage.Setting && FieldMenuText.Toggle(SystemAt) is { } chosen)
                    DrawList(MemberArea, [(_text.OptionWords[chosen.FirstWord], "", true), (_text.OptionWords[chosen.FirstWord + 1], "", true)], SettingChoice);
                break;
            case Stage.Status:
                DrawStatus(_members[MemberAt]);
                break;
        }
    }

    /// <summary>The party panel, as the executable's module of the party draws it (the routine 0x80086B78): the six
    /// slots of the running scenario's party, each with the character's face, name, HP, FP, level, the EXP to the next
    /// level and the bar of the EXP the level has won.</summary>
    private void DrawParty()
    {
        _art.DrawWindow(this, PartyArea);
        int first = _world.Scenario * FieldWorld.PartySize;
        for (int slot = 0; slot < PartySlots; slot++)
        {
            int member = _world.PartyMembers[first + slot];
            if (member < 0 || member >= _world.Characters.Length) continue;
            int x = 8 + PartyColumnStep * (slot / 3), y = 6 + PartyRowStep * (slot % 3);
            var record = _world.Characters[member];
            if (member < _faces.Length && _faces[member] != null) DrawTexture(_faces[member], new Vector2(x + 4, y + 2));
            _art.Write(this, FieldWorld.NameText(_world.CharacterNames[member]), x + 40, y + 2, White);
            string tag = FieldStatusTag(record.Status);
            if (tag.Length > 0) _art.WriteSmall(this, tag, x + 96, y + 4, SystemPictures.HpLowPalette);
            // The rows of the panel, as the retail's own party panel (0x80086B78) writes them: the HP at +40, +14 with
            // its number at +58, the level at +4, +35 with its number at +22, the FP at +40, +23 with its number at +64
            // and the EXP to the next level at +40, +41 with its number at +64. The labels and the numbers stand in the
            // field's own small font (SYS/SY0.BIN's picture 0); the number of the EXP to the next level is the one the
            // retail writes in the gothic font.
            // The numbers stand in the fields the retail writes them in, each of a fixed width: the HP in four
            // characters (the executable's HP writer 0x80082658 writes it with "%4d"), the FP and the largest FP in
            // three (the FP writer 0x80082908 writes both with "%3d") and the level in two (the level writer
            // 0x80082388 writes it with "%2d"), so that every number in the panel stands in its own column.
            _art.WriteSmall(this, _text.LabelNames[FieldMenuText.Hp], x + 40, y + 14, SystemPictures.LabelPalette);
            _art.WriteSmall(this, record.Hp.ToString(CultureInfo.InvariantCulture).PadLeft(4), x + 58, y + 14, HpPalette(record));
            _art.WriteSmall(this, "/", x + 82, y + 14, SystemPictures.LabelPalette);
            _art.WriteSmall(this, record.MaxHp.ToString(CultureInfo.InvariantCulture), x + 88, y + 14, HpPalette(record));
            _art.WriteSmall(this, _text.LabelNames[FieldMenuText.Fp], x + 40, y + 23, SystemPictures.LabelPalette);
            _art.WriteSmall(this, (record.Fp / 10).ToString(CultureInfo.InvariantCulture).PadLeft(3), x + 64, y + 23, SystemPictures.ValuePalette);
            _art.WriteSmall(this, "/", x + 82, y + 23, SystemPictures.LabelPalette);
            _art.WriteSmall(this, (FieldCharacter.MaxFp / 10).ToString(CultureInfo.InvariantCulture).PadLeft(3), x + 88, y + 23, SystemPictures.ValuePalette);
            _art.WriteSmall(this, _text.LabelNames[FieldMenuText.Lv], x + 4, y + 35, SystemPictures.LabelPalette);
            _art.WriteSmall(this, (record.Level + 1).ToString(CultureInfo.InvariantCulture).PadLeft(2), x + 22, y + 35, SystemPictures.ValuePalette);
            _art.WriteSmall(this, _text.LabelNames[FieldMenuText.Next], x + 40, y + 41, SystemPictures.LabelPalette);
            int level = record.Level;
            int next = level + 1 < CharacterGrowth.Levels ? Math.Max(0, _growth.Step(member, level + 1).Exp - record.Exp) : 0;
            // The EXP still to be won stands in the seven characters the retail writes it in (the executable's writer
            // 0x80082BB8 writes it with "%7d"), in the gothic font.
            _art.Write(this, next.ToString(CultureInfo.InvariantCulture).PadLeft(7), x + 64, y + 41, White);
            // The bar of the EXP the level has won: from the level's own EXP to the next level's (full at max level).
            int span = level + 1 < CharacterGrowth.Levels ? _growth.Step(member, level + 1).Exp - _growth.Step(member, level).Exp : 0;
            int won = span > 0 ? Math.Clamp(record.Exp - _growth.Step(member, level).Exp, 0, span) : 0;
            DrawRect(new Rect2(x + 58, y + 32, 52, 6), ExpTrough);
            DrawRect(new Rect2(x + 58, y + 32, level + 1 >= CharacterGrowth.Levels ? 52 : span > 0 ? 52 * won / span : 0, 6), ExpFill);
        }
    }

    private static string FieldStatusTag(int status) =>
        (status & 0x02) != 0 ? "VPS" : (status & 0x04) != 0 ? "PSN" : (status & 0x08) != 0 ? "DIS"
        : (status & 0x10) != 0 ? "FRG" : (status & 0x20) != 0 ? "BLK" : (status & 0x40) != 0 ? "DNH" : "";

    /// <summary>
    /// The palette the HP's number stands in: the retail's 0x8003703C gives a full HP the gold, an HP above a third of
    /// the maximum the grey and one at or below that third the red; an HP of nothing takes the colour the party panel
    /// passes the writer (the colour 6, the near-black), which the executable hands back untouched.
    /// </summary>
    private static int HpPalette(FieldCharacter record) => record.Hp == 0 ? SystemPictures.EmptyPalette
        : record.Hp == record.MaxHp ? SystemPictures.HpFullPalette
        : record.Hp > record.MaxHp / 3 ? SystemPictures.GreyPalette : SystemPictures.HpLowPalette;

    /// <summary>The bottom bar of the main menu: the Gimel Coins (the continues the party has), the Tools cell and the
    /// Gella the party owns; the time the game has been played stands in the box under the commands.</summary>
    private void DrawBottomBar()
    {
        _art.DrawWindow(this, ContinueArea);
        _art.Write(this, _text.LabelNames[FieldMenuText.Continue], ContinueArea.Position.X + 8, ContinueArea.Position.Y + 6, White);
        string coins = _world.ItemCounts[GimelCoin].ToString(CultureInfo.InvariantCulture);
        _art.Write(this, coins, ContinueArea.Position.X + ContinueArea.Size.X - 8 - _art.Measure(coins), ContinueArea.Position.Y + 6, White);
        _art.DrawWindow(this, ToolsArea);
        // The cell's picture: the tool the leader has chosen (the executable reads the leader's record's +0x6A, the
        // tool the +0x69 byte picks, and draws its picture at the cell's +6, +4; a leader without a tool has none).
        int tool = LeaderTool();
        if (tool >= 0 && tool < _toolIcons.Length && _toolIcons[tool] != null)
            DrawTexture(_toolIcons[tool], new Vector2(ToolsArea.Position.X + ToolsIconX, ToolsArea.Position.Y + ToolsIconY));
        _art.Write(this, _text.Tools, ToolsArea.Position.X + 24, ToolsArea.Position.Y + 6, White);
        _art.DrawWindow(this, GellaArea);
        _art.Write(this, _text.LabelNames[FieldMenuText.Gella], GellaArea.Position.X + 8, GellaArea.Position.Y + 6, White);
        string gella = _world.Gella.ToString(CultureInfo.InvariantCulture);
        // The retail writes the money in a field of seven characters, so it stands at the right of its cell.
        _art.Write(this, gella, GellaArea.Position.X + 40 + _art.Measure(gella.PadLeft(7)) - _art.Measure(gella),
            GellaArea.Position.Y + 6, White);
        _art.DrawWindow(this, TimeArea);
        long minutes = _world.PlayFrames / 3600;
        string time = $"{minutes / 60}:{minutes % 60:00}";
        _art.Write(this, time, TimeArea.End.X - 8 - _art.Measure(time), TimeArea.Position.Y + 6, White);
    }

    /// <summary>The leader's chosen tool (its number), or -1 when the leader holds none.</summary>
    private int LeaderTool()
    {
        int leader = _world.PartyLeaders[_world.Scenario];
        if (leader < 0 || leader >= _world.Characters.Length) return -1;
        int tool = _world.Characters[leader].CurrentTool;
        return tool == FieldWorld.NoTool ? -1 : tool;
    }

    /// <summary>Writes <paramref name="text"/> with its last glyph's right edge at <paramref name="right"/>.</summary>

    /// <summary>The item screen, as the executable draws it (the module of the item list, the routine 0x8008C038):
    /// the title bar with the command's name, the bar of the three item commands and the list panel with the grid of
    /// the carried items: two columns of twelve rows, each cell with the item's picture, its name and the count.</summary>
    private void DrawItems()
    {
        _art.DrawWindow(this, ItemTitleArea);
        _art.DrawWindow(this, ItemCommandArea);
        _art.DrawWindow(this, ItemPanelArea);
        // The title bar's picture: the command's own icon (the bag), as the executable draws it at the window's +6, +4.
        if (_commandIcons.Length > 0 && _commandIcons[FieldMenuText.ItemsCommand] != null)
            DrawTexture(_commandIcons[FieldMenuText.ItemsCommand], new Vector2(ItemTitlePictureX, ItemTitlePictureY));
        _art.Write(this, _text.CommandNames[FieldMenuText.ItemsCommand], ItemTitleX, ItemTitleArea.Position.Y + 6, White);
        // The three commands are all written in the same colour (the executable gives the text writer colour zero
        // for each of them); the cursor's command is marked with a frame, which the retail draws round the word.
        for (int i = 0; i < _text.ItemCommands.Length; i++)
        {
            int cx = ItemCommandArea.Position.X + ItemCommandX[i], cy = ItemCommandArea.Position.Y + 6;
            if (i == ItemCommandAt) DrawRect(new Rect2(cx - 4, cy - 1, _art.Measure(_text.ItemCommands[i]) + 8, 12), Box);
            _art.Write(this, _text.ItemCommands[i], cx, cy, White);
        }
        for (int slot = 0; slot < ItemColumns * ItemRows; slot++)
        {
            int index = _itemScroll + slot;
            if (index >= _carried.Count) break;
            int item = _carried[index];
            int column = slot % ItemColumns, row = slot / ItemColumns;
            int x = ItemPanelArea.Position.X + ItemCellLeft + ItemColumnStep * column;
            int y = ItemPanelArea.Position.Y + 6 + ItemRowStep * row;
            bool usable = _items.FieldUsable(item);
            // The selection frame (116 by 12) round the chosen cell.
            if (index == ItemAt) DrawRect(new Rect2(x, y, ItemCellWidth, ItemRowStep - 1), Box);
            var icon = _icons(item);
            if (icon != null) DrawTexture(icon, new Vector2(x + ItemIconOffset, y));
            var ink = index == _reorderFrom ? Gold : usable ? White : Grey;
            _art.Write(this, ItemName(item), x + ItemNameOffset, y, ink);
            // The count stands eighty-four past the name's own place (the executable's 0x80083CE4) and is written
            // there in the same font as the name, as the two characters the retail's own format gives it: the count is
            // written with "%2d" (the format string at 0x8001861F, the table's pointer at 0x800185CC), so a single
            // digit stands in the second character and the numbers line up in one column.
            string count = _world.ItemCounts[item].ToString(CultureInfo.InvariantCulture).PadLeft(2);
            _art.Write(this, count, x + ItemCountOffset, y, ink);
        }
        DrawItemScrollbar();
        _art.DrawWindow(this, ItemHelpArea);
        if (ItemAt >= 0 && ItemAt < _carried.Count)
        {
            string desc = _names.Description(_carried[ItemAt]);
            if (desc.Length > 0) _art.Write(this, desc, ItemHelpArea.Position.X + 8, ItemHelpArea.Position.Y + 5, White);
        }
    }

    /// <summary>The list panel's scrollbar, as the executable draws it (the routine 0x80080AB8): the thumb's height is
    /// (track − 16)·visible/total and its place (track − thumb)·scroll/(total − visible), and it is not drawn at all
    /// when the list fits (the routine returns when the visible count is not under the total).</summary>
    private void DrawItemScrollbar()
    {
        int visible = ItemColumns * ItemRows, total = _carried.Count;
        if (total <= visible) return;
        int track = ItemPanelArea.Size.Y;
        int thumb = (track - 16) * visible / total;
        if (thumb > track - 16) thumb = track - 16;
        int y = ItemPanelArea.Position.Y + Math.Min(track - thumb, (track - thumb) * _itemScroll / (total - visible));
        DrawRect(new Rect2(ScrollbarX, ItemPanelArea.Position.Y, ScrollbarWidth, track), ScrollbarRail);
        DrawRect(new Rect2(ScrollbarGrooveX, ItemPanelArea.Position.Y, ScrollbarGrooveWidth, track), ScrollbarGroove);
        DrawRect(new Rect2(ScrollbarEdgeX, ItemPanelArea.Position.Y, ScrollbarEdgeWidth, track), ScrollbarEdge);
        DrawRect(new Rect2(ScrollbarGrooveX, y, ScrollbarThumbWidth, thumb), ScrollbarThumb);
    }

    /// <summary>The item screen's member list: the party the item can be used on, in the list panel's place.</summary>
    private void DrawItemMembers() =>
        DrawList(ItemPanelArea, _members.Select(member =>
        {
            var record = _world.Characters[member];
            string tag = FieldStatusTag(record.Status);
            string right = tag.Length > 0 ? $"{tag}  {record.Hp}/{record.MaxHp}" : $"{record.Hp}/{record.MaxHp}";
            return (FieldWorld.NameText(_world.CharacterNames[member]), right, true);
        }).ToList(), MemberAt);

    /// <summary>Keeps the cursor's row in the grid's window: the retail's list scrolls a row at a time.</summary>
    private void ScrollToItem()
    {
        int slots = ItemColumns * ItemRows;
        if (ItemAt < _itemScroll) _itemScroll = ItemAt & ~1;
        else if (ItemAt >= _itemScroll + slots) _itemScroll = (ItemAt - slots + ItemColumns) & ~1;
        int last = Math.Max(0, (_carried.Count - 1) / ItemColumns * ItemColumns);
        if (_itemScroll > last) _itemScroll = last;
        _itemScroll &= ~1;
    }

    private void DrawList(Rect2I area, IReadOnlyList<(string Left, string Right, bool Bright)> lines, int cursor)
    {
        _art.DrawWindow(this, area);
        int fits = (area.Size.Y - 8) / LineStep;
        int first = Math.Max(0, Math.Min(cursor - fits / 2, lines.Count - fits));
        for (int line = 0; line < fits && first + line < lines.Count; line++)
        {
            var (left, right, bright) = lines[first + line];
            int top = area.Position.Y + 6 + LineStep * line;
            if (first + line == cursor)
            {
                DrawRect(new Rect2(area.Position.X + 4, top - 1, area.Size.X - 8, LineStep), Box);
                // The cursor of the chosen type (IconDesign) at the row's left.
                if (_cursors.Length > 0 && _world != null)
                    DrawTexture(_cursors[_world.Settings[FieldWorld.IconDesignSetting] & 3], new Vector2(area.Position.X - 10, top - 3));
            }
            var colour = bright ? White : Grey;
            _art.Write(this, left, area.Position.X + 8, top, colour);
            _art.Write(this, right, area.End.X - 8 - _art.Measure(right), top, colour);
        }
    }

    private void DrawMembers() =>
        DrawList(MemberArea, _members.Select(member =>
        {
            var record = _world.Characters[member];
            string tag = FieldStatusTag(record.Status);
            string right = tag.Length > 0 ? $"{tag}  {record.Hp}/{record.MaxHp}" : $"{record.Hp}/{record.MaxHp}";
            return (FieldWorld.NameText(_world.CharacterNames[member]), right, true);
        }).ToList(), MemberAt);

    /// <summary>
    /// The Auto screen (the executable's screen group 1, the draw at 0x80086594): the two words in the bar under the
    /// member's own bar and the members on the two by three grid below them, every cell with the member's portrait,
    /// his name and his three styles. The executable draws the words and the grid in one go, so the two always stand
    /// together; only the frames and the checkboxes tell which of them the cursor is on.
    /// </summary>
    private void DrawAuto()
    {
        _art.DrawWindow(this, AutoTitleArea);
        _art.DrawWindow(this, AutoBarArea);
        _art.DrawWindow(this, AutoGridArea);
        // The title bar: the Auto command's own icon and its name, as the item screen's title bar carries the bag
        // and the word "Items".
        if (_commandIcons.Length > 0 && _commandIcons[FieldMenuText.AutoCommand] != null)
            DrawTexture(_commandIcons[FieldMenuText.AutoCommand], new Vector2(AutoTitlePictureX, AutoTitlePictureY));
        _art.Write(this, _text.CommandNames[FieldMenuText.AutoCommand], AutoTitleX, AutoTitleArea.Position.Y + 6, White);
        // The words: the first at the x 22 and the second at the x 138, each with its checkbox at the x 10 and the
        // x 126 and its frame at the x 6 and the x 122, twelve high and as wide as the word.
        string on = _text.SkillWords[FieldMenuText.AutoOn], off = _text.SkillWords[FieldMenuText.AutoOff];
        int top = AutoBarArea.Position.Y + AutoWordTop;
        _art.Write(this, on, 22, top, White);
        _art.Write(this, off, 138, top, White);
        // The box of the word the setting stands in is ticked, the other is empty.
        DrawTexture(AutoChoice == 0 ? _autoTicked : _autoEmpty, new Vector2(10, top));
        DrawTexture(AutoChoice == 1 ? _autoTicked : _autoEmpty, new Vector2(126, top));
        DrawRect(new Rect2(AutoChoice == 0 ? 6 : 122, top, 7 * (AutoChoice == 0 ? on.Length : off.Length) + 16, 12), Box);
        // The members' grid: the portrait at the cell's +2, +2, the name at the +34, +2 and the three styles at the
        // +54, +14, +26 and +38, each with its box at the +42.
        int first = _world.Scenario * FieldWorld.PartySize, chosen = MemberAt < _members.Count ? _members[MemberAt] : -1;
        for (int slot = 0; slot < PartySlots; slot++)
        {
            int member = _world.PartyMembers[first + slot];
            if (member < 0 || member >= _world.Characters.Length) continue;
            int x = 8 + AutoColumnStep * (slot / 3), y = AutoGridArea.Position.Y + AutoCellTop + AutoRowStep * (slot % 3);
            if (member < _faces.Length && _faces[member] != null) DrawTexture(_faces[member], new Vector2(x + 2, y + 2));
            _art.Write(this, FieldWorld.NameText(_world.CharacterNames[member]), x + 34, y + 2, White);
            int style = _world.Characters[member].AutoStyle;
            for (int choice = 0; choice < 3; choice++)
            {
                // The styles' names: the executable's own table (0x80024494) holds "Manual", "Normal" and, for each
                // character, his own ("Balanced" in this build).
                string name = choice == 2 ? _text.AutoStyleNames[2 + member] : _text.AutoStyleNames[choice];
                // The style the member stands in now is written in the gold, the others in the white (the executable
                // writes the one that matches the character's own style byte with its colour 1 and the rest with 0).
                _art.Write(this, name, x + 54, y + 14 + 12 * choice, choice == style ? Gold : White);
                DrawTexture(choice == style ? _autoTicked : _autoEmpty, new Vector2(x + 42, y + 14 + 12 * choice));
            }
            if (member != chosen) continue;
            // The frame round the member under the cursor, and the one round his style (the executable draws the
            // member's frame in the states 102 and 103 and the style's one only in the state 103).
            if (At is not (Stage.AutoMember or Stage.AutoStyle)) continue;
            DrawRect(new Rect2(x - 2, y, AutoFrameWidth, AutoFrameHeight), Box);
            if (At == Stage.AutoStyle)
                DrawRect(new Rect2(x + 40, y + 12 * (AutoStyleAt + 1) + 3, AutoStyleFrameWidth, AutoStyleFrameHeight), Box);
        }
    }

    private void DrawStatus(int character)
    {
        var record = _world.Characters[character];
        var labels = _text.LabelNames;
        var titleBar = new Rect2I(0, 4, 320, 24);
        var panel = new Rect2I(0, 28, 320, 196);
        _art.DrawWindow(this, titleBar);
        if (_commandIcons.Length > FieldMenuText.StatusCommand && _commandIcons[FieldMenuText.StatusCommand] is { } icon)
            DrawTextureRect(icon, new Rect2(titleBar.Position.X + ItemTitlePictureX, titleBar.Position.Y + ItemTitlePictureY, 16, 16), false);
        string pageTitle = StatusPage switch
        {
            1 => _text.SkillWords[FieldMenuText.PsPoints],
            2 => _text.SkillWords[FieldMenuText.OriginalPowers],
            3 => _text.SkillWords[FieldMenuText.ForceAbilities],
            4 => _text.SkillWords[FieldMenuText.CustomCommand],
            _ => _text.CommandNames[FieldMenuText.StatusCommand],
        };
        _art.Write(this, pageTitle, titleBar.Position.X + ItemTitleX, titleBar.Position.Y + 6, White);
        string pageMark = $"{StatusPage + 1}/{StatusPageCount}";
        _art.Write(this, pageMark, titleBar.End.X - 8 - _art.Measure(pageMark), titleBar.Position.Y + 6, Gold);

        _art.DrawWindow(this, panel);
        int left = panel.Position.X + 8, right = panel.End.X - 8, top = panel.Position.Y + 6;
        void Line(string label, string value, int x0, int x1, Color? colour = null)
        {
            var c = colour ?? White;
            _art.Write(this, label, x0, top, c);
            _art.Write(this, value, x1 - _art.Measure(value), top, c);
        }
        int headerLeft = left;
        if (character >= 0 && character < _faces.Length && _faces[character] is { } face)
        {
            DrawTextureRect(face, new Rect2(left, top, PartyPortrait, PartyPortrait), false);
            headerLeft = left + PartyPortrait + 6;
        }
        string charName = FieldWorld.NameText(_world.CharacterNames[character]);
        _art.Write(this, charName, headerLeft, top, White);
        string statusTag = FieldStatusTag(record.Status);
        if (statusTag.Length > 0) _art.WriteSmall(this, statusTag, headerLeft + _art.Measure(charName) + 6, top + 2, SystemPictures.HpLowPalette);
        Line(labels[FieldMenuText.Lv], (record.Level + 1).ToString(CultureInfo.InvariantCulture), headerLeft + 110, right);
        top += LineStep;
        Line(labels[FieldMenuText.Hp], $"{record.Hp}/{record.MaxHp}", headerLeft, headerLeft + 104);
        Line(labels[FieldMenuText.Fp], (record.Fp / 10).ToString(CultureInfo.InvariantCulture), headerLeft + 110, right);
        top += LineStep;
        int next = record.Level + 1 < CharacterGrowth.Levels ? Math.Max(0, _growth.Step(character, record.Level + 1).Exp - record.Exp) : 0;
        Line(labels[FieldMenuText.Exp], record.Exp.ToString(CultureInfo.InvariantCulture), headerLeft, headerLeft + 104);
        Line(labels[FieldMenuText.Next], next.ToString(CultureInfo.InvariantCulture), headerLeft + 110, right);
        top = panel.Position.Y + 6 + PartyPortrait + 5;

        switch (StatusPage)
        {
            case 0:
                for (int k = 0; k < FieldMenuText.Stats; k++)
                {
                    int x0 = k % 2 == 0 ? left : left + 152, x1 = k % 2 == 0 ? left + 140 : right;
                    string val = k == FieldCharacter.Stat7 ? $"{record.Stats[k].Current}%"
                        : k == FieldCharacter.Luck ? _text.LockGrades[Math.Clamp(record.Stats[k].Current, 0, _text.LockGrades.Length - 1)]
                        : record.Stats[k].Current.ToString(CultureInfo.InvariantCulture);
                    Line(_text.StatNames[k], val, x0, x1);
                    if (k % 2 == 1 || k == FieldMenuText.Stats - 1) top += LineStep;
                }
                top += 2;
                for (int slot = 0; slot < FieldMenuText.Slots; slot++)
                {
                    Line(_text.SlotNames[slot], ItemName(record.Equipment(slot)), left, right);
                    top += LineStep;
                }
                top += 2;
                Line(labels[FieldMenuText.Gella], _world.Gella.ToString(CultureInfo.InvariantCulture), left, left + 140);
                Line(labels[FieldMenuText.Continue], _world.ItemCounts[GimelCoin].ToString(CultureInfo.InvariantCulture), left + 152, right);
                if ((uint)character < (uint)_world.PartyGroups.Length)
                {
                    top += LineStep;
                    int bullets = _world.PartyGroups[character].Entries.Where(entry => entry.Member >= 0).Sum(entry => entry.Charge);
                    Line(labels[FieldMenuText.Bullets], bullets.ToString(CultureInfo.InvariantCulture), left, left + 140);
                }
                break;

            case 1:
                Line(_text.SkillWords[FieldMenuText.PsPoints], record.SkillPoints.ToString(CultureInfo.InvariantCulture), left, right, Gold);
                top += LineStep + 4;
                if (PersonalSkills != null)
                {
                    int shown = 0;
                    for (int s = 0; s < PersonalSkills.Count; s++)
                    {
                        int level = record.SkillLevel(s);
                        if (level <= 0) continue;
                        int x0 = shown % 2 == 0 ? left : left + 152, x1 = shown % 2 == 0 ? left + 144 : right;
                        Line(PersonalSkills.Names[s], $"{labels[FieldMenuText.Lv]}{level}", x0, x1);
                        if (shown % 2 == 1) top += LineStep;
                        shown++;
                    }
                    if (shown == 0) _art.Write(this, _text.None, left, top, Grey);
                }
                break;

            case 2:
                if ((uint)character < (uint)_world.PartyGroups.Length && Arms != null)
                {
                    var group = _world.PartyGroups[character];
                    int shown = 0;
                    foreach (var entry in group.Entries)
                    {
                        if (entry.Member < 0) continue;
                        int armRecord = group.RecordBase + entry.Member;
                        if ((uint)armRecord >= Wol.Games.Wild2.Battle.BattleArms.Count) continue;
                        int max = group.Maximum(entry);
                        Line(Arms.Name(armRecord), $"{labels[FieldMenuText.Bullets]} {entry.Charge}/{max}", left, right);
                        top += LineStep;
                        shown++;
                    }
                    if (shown == 0) _art.Write(this, _text.None, left, top, Grey);
                }
                else if (Spells != null)
                {
                    var ids = new List<int>();
                    if (character == FieldWorld.SpellCaster)
                    {
                        for (int i = 0; i < _world.Spells.Length && ids.Count < 18; i++)
                            if (_world.Spells[i] is var s and >= 0 and < Wol.Games.Wild2.Battle.BattleSpells.Count) ids.Add(s);
                    }
                    else if (character == 3)
                    {
                        int medium = record.Words[Wol.Games.Wild2.Battle.BattleState.MediumPlace] - Wol.Games.Wild2.Battle.BattleState.FirstMedium;
                        if ((uint)medium < Wol.Games.Wild2.Battle.BattleState.Mediums) { ids.Add(32 + 2 * medium); ids.Add(33 + 2 * medium); }
                    }
                    else if (character == 4)
                    {
                        int count = Math.Clamp(1 + record.Level / 6, 1, 8);
                        for (int i = 0; i < count; i++) ids.Add(66 + i);
                    }
                    else if (character == 5)
                    {
                        ids.Add(74); ids.Add(75);
                        for (int bit = 2; bit < 32 && ids.Count < 18; bit++)
                            if ((_world.RedMagicMask & 1u << bit) != 0) ids.Add(74 + bit);
                    }
                    for (int shown = 0; shown < ids.Count; shown++)
                    {
                        var spell = Spells[ids[shown]];
                        int x0 = shown % 2 == 0 ? left : left + 152, x1 = shown % 2 == 0 ? left + 144 : right;
                        Line(spell.Name, $"{spell.FpCost / 10} {labels[FieldMenuText.Fp]}", x0, x1);
                        if (shown % 2 == 1) top += LineStep;
                    }
                    if (ids.Count == 0) _art.Write(this, _text.None, left, top, Grey);
                }
                else _art.Write(this, _text.None, left, top, Grey);
                break;

            case 3:
                if (Actions != null)
                {
                    var forces = Actions.ForceSkills(character);
                    for (int k = 0; k < forces.Length; k++)
                    {
                        int skill = forces[k];
                        string name = skill >= 0 ? Actions.SkillName(skill) : _text.None;
                        bool known = skill >= 0 && (k == 0 || ((record.Mark >> (28 + k)) & 1) != 0);
                        Line($"LV{k + 1}  {name}", $"{(k + 1) * 25} {labels[FieldMenuText.Fp]}", left, right, known ? White : Grey);
                        top += LineStep;
                        if (skill >= 0)
                        {
                            string help = Actions.SkillHelp(skill);
                            if (help.Length > 0) _art.Write(this, help, left + 16, top, known ? Gold : Grey);
                        }
                        top += LineStep + 2;
                    }
                }
                break;

            case 4:
            {
                int style = Math.Clamp(record.AutoStyle, 0, 2);
                string styleName = style < 2 ? _text.AutoStyleNames[style]
                    : _text.AutoStyleNames[Math.Clamp(2 + character, 0, _text.AutoStyleNames.Length - 1)];
                Line(_text.SkillWords[FieldMenuText.CustomCommand], styleName, left, right, Gold);
                break;
            }
        }
    }
}
