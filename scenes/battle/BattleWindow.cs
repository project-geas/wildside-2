// SPDX-License-Identifier: AGPL-3.0-only
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// The battle's command window for one party member, as the footage shows it when Ashley's turn comes (longplay 535.5 s):
/// the field's marble window across the bottom of the screen, the five command icons in a cross, the member's name, and
/// the HP and FP labels with their values and the FP bar. Drawn in the original screen's 320 by 240 layout; the owner
/// scales and places the node (<see cref="BattleScreen"/> fits it in a 4:3 area of the window).
/// </summary>
/// <remarks>
/// <para><b>Measured on the footage.</b> The window covers columns 0–319 and lines 171–238. The icons are 16 by 16 cells
/// around (24, 197): Equip above, Auto left, Fight in the middle, Flee right, Form below. The name starts at column 60
/// on line 188 and stands in a thin frame that runs from column 58 to 125 and from line 188 to 198 while the command
/// cross is up (the footage at 1440.75 s and 1457.5 s); the HP label's box is on columns 172–189 and lines 177–185,
/// the HP value ends at column 226, the FP value ends at column 264 and the FP bar spans columns 277–310.</para>
/// <para><b>From the disc.</b> The icons are SYS/SY0.BIN picture 1's first five 16 by 16 icons at (64, 0) (flame,
/// runner, horn, vest, arrows), icon k in colour table 82 + k: of SY0's 208 tables those five, in that order, match the
/// footage's icons best. The sheet holds each of them a second time, larger, in a 20 by 20 cell at (index * 20, 120);
/// that is the chosen command's icon. The labels are the battle's number page (<see cref="BattleSystemArt"/>).</para>
/// <para><b>From the executable.</b> The cross is the retail's state 101 (the dispatcher 0x80091CFC, the routine 0x80091DF0),
/// its cursor a halfword at the battle state's +0x18 and the previous one at gp+0x566 (0x800F625A). The commands have the
/// codes 0 = Fight (the middle), 1 = Auto (left), 2 = Equip (above), 3 = Form (below) and 4 = Escape (right), which is the
/// order the icons stand in here: the direction bits of the key word pick the code (0x1 up, 0x2 down, 0x4 left, 0x8 right,
/// none the middle) and the released direction returns the cursor to the middle, unless the game is in its fixed command
/// mode, where the edge bits (0x8000, 0x10000, 0x20000) move it instead. The key bit 0x400 toggles the game's Auto Battle
/// byte (G+0x9B6, 0x8011B0A6) and confirms; the command's own legend names it "Auto: 0: Direct actions in battle"
/// (0x8001E175). The icons and their labels stand in a table of 16-byte records at 0x800EC048 (ten of them, the five
/// commands twice: x, y, an index, the icon's x, 0, 16, 16), its icon cells the cross (16,16), (0,16), (16,0), (16,32)
/// and (32,16) of 16 by 16 pixels. The chosen command's icon is drawn from the same table's larger drawing: the
/// executable draws it as a 20 by 20 sprite from (index * 20, 120) two pixels up and left of the cell (0x800929A4:
/// the source is the index times 20, the row 120, the size 20), and the other four from the 16 by 16 cell at
/// (64 + index * 16, 0) (0x80092A18); it skips the chosen one in that loop (0x80092AE8).</para>
/// <para><b>The FP bar.</b> Measured on the footage at 547.5 s and 717 s of the longplay (the command window with 24 and
/// 29 FP): the bar's inside lies on columns 277–310 and lines 191–193, a light line runs under it on line 194 and a grey
/// cap closes its right end on column 312. The fill is a gradient of blue that runs from deep blue at its left to a bright
/// cyan at its right; its width follows the executable's gauge (0x80083DE4, which measures a value against 1000): with
/// the FP in tenths (the maximum is 100 FP, <see cref="FieldCharacter.MaxFp"/>) the fill is FP tenths × 34 / 1000
/// pixels, which is the 8 pixels the footage shows at 24 FP and the 9 at 29.</para>
/// <para><b>The Force gauge.</b> Under the bar, four cells of eight pixels lie on columns 277, 286, 295 and 304 with a
/// black line between them, on lines 195–198: they count the force abilities the member can pay for. The executable's
/// gauge is given the force level × 250 (<see cref="BattleState.ForceStep"/> is 250 tenths, that is 25 FP, and the force
/// abilities cost 25, 50, 75 and 100 FP), so the cell that is lit is the one of the ability that is affordable: the
/// footage shows none lit at 24 FP and the first lit at 29.</para>
/// <para><b>Not established.</b> The icon boxes' colours and the text colours (yellow digits, green labels and slash) are
/// measured on the footage; where the game takes them from is not established.</para>
/// </remarks>
public partial class BattleWindow : Node2D
{
    /// <summary>The original screen the layout is in.</summary>
    public static readonly Vector2I Screen = new(320, 240);
    public static readonly Rect2I Area = new(0, 171, 320, 68);
    /// <summary>The icons' cells: Fight, Flee, Auto, Equip, Form (SY0 icon order).</summary>
    public static readonly Vector2I[] IconCells = [new(24, 197), new(40, 197), new(8, 197), new(24, 181), new(24, 213)];
    /// <summary>
    /// The command cross: the five commands of the executable's list (Attack, Items, Original Powers, Custom Command
    /// and Defend) in the sheet's second five icons, which stand on the cross's own places: Attack in the middle,
    /// Items left, Original Powers above, Custom Command below and Defend right. The footage shows the cross where the
    /// Fight cross stands while the commands are chosen (longplay 536.0 s and 4604.1 s of the longplay).
    /// </summary>
    public static readonly Vector2I[] CommandIconCells = [new(24, 197), new(8, 197), new(24, 181), new(24, 213), new(40, 197)];
    /// <summary>
    /// The retail's own table of the command cross (0x800EC048, ten records of sixteen bytes: the five commands twice,
    /// each with its icon's index, its cell and its size), read from the installed executable.
    /// </summary>
    /// <remarks>
    /// The records hold the icon's index at +2 (the retail's own: the flame at 0, the pouch at 2, the vest at 3, the
    /// arrows at 4, the runner at 5), the icon's cell's x at +4, and the size at +8. The footage shows the cross's own
    /// five icons (the longplay at 1458.9 s: the horn above, the pouch to the left, the flame in the middle and the
    /// arrows below), which are the second five of the sheet (the icons at 64 + 16k).
    /// </remarks>
    public const uint CommandTable = 0x800EC048;
    public const int IconPicture = 1, IconX = 64, IconSize = 16, IconPalette = 82;
    /// <summary>The chosen command's icon is the larger drawing of the same sheet: a 20 by 20 cell at
    /// (index * 20, 120), drawn two pixels up and left of its cell.</summary>
    public const int IconBigSize = 20, IconBigY = 120, IconBigOffset = 2;
    public const int NameX = 60, TextTop = 188, FpRight = 268;
    /// <summary>The window's ink: the retail's own field text colour (the palette's colour 0, 238, 238, 230).</summary>
    public static readonly Color Ink = WindowArt.Ink0;
    /// <summary>Where the HP value starts: the footage writes it from column 186 and the maximum after the slash
    /// (the footage at 535.5 s, 1457.5 s and 4620 s: "80/80", "62/100" and "73/75", all beginning at 186).</summary>
    public const int HpValueLeft = 186;
    public static readonly Vector2I HpLabelAt = new(174, 178), FpLabelAt = new(250, 178);
    /// <summary>The name's plate: the thin frame the retail draws round the member's name while the command cross is
    /// up (the footage at 1440.75 s and 1457.5 s of the longplay): columns 58-125, lines 188-198.</summary>
    public static readonly Rect2I NameBox = new(58, 188, 68, 11);
    /// <summary>The member's status panel: the window the retail draws on the right while the item list stands on
    /// the left (the footage at 1423.75 s: its frame's gold edge on columns 150 and 314).</summary>
    public static readonly Rect2I StatusArea = new(150, 171, 165, 67);
    /// <summary>The FP bar's inside: the fill starts at its left column and its width follows the FP.</summary>
    public static readonly Rect2I FpBar = new(277, 191, 34, 3);
    /// <summary>The light line under the FP bar, and the grey cap that closes its right end.</summary>
    public const int FpBarEdge = 194, FpBarCap = 312;
    /// <summary>The force cells under the FP bar: one for each force ability the member can pay for. Each cell is
    /// seven pixels wide and the black line between them two (the footage at 1457.5 s: the cells on columns
    /// 277-283, 286-292, 295-301 and 304-310).</summary>
    public static readonly Rect2I ForceGauge = new(277, 195, 7, 4);
    public const int ForceCells = 4, ForceCellPitch = 9, ForceCost = 25;

    private static readonly Color Yellow = Rgb(248, 186, 0), Red = Rgb(236, 72, 72), Green = Rgb(114, 209, 119), LabelGreen = Rgb(92, 167, 96),
        BoxTop = Rgb(40, 52, 104), BoxBottom = Rgb(8, 10, 40), BoxEdge = Rgb(150, 150, 120);
    /// <summary>The name plate's frame, as the footage shows it (a faint light line, the peak of the video's
    /// stretched line at (74, 88, 85) over the marble at (40, 52, 52)).</summary>
    private static readonly Color NameFrame = Rgb(108, 128, 124);
    /// <summary>The status panel's name plate: its fill and its edge, as the footage shows them at 1423.75 s
    /// ((67, 78, 76) and (141, 151, 146)).</summary>
    private static readonly Color StatusPlate = Rgb(67, 78, 76), StatusPlateEdge = Rgb(141, 151, 146);
    /// <summary>The FP bar's colours, measured on the footage.</summary>
    private static readonly Color BarTrough = Rgb(7, 16, 30), BarTroughTop = Rgb(12, 23, 39), BarFillTop = Rgb(0, 20, 60),
        BarEdge = Rgb(85, 85, 101), BarRight = Rgb(25, 38, 61), BarCap = Rgb(69, 82, 92);
    /// <summary>The force cells' colours, measured on the footage: the top and bottom lines and the two inside ones.</summary>
    private static readonly Color ForceTop = Rgb(53, 19, 22), ForceFill = Rgb(122, 47, 60), ForceMiddle = Rgb(97, 37, 46),
        ForceBottom = Rgb(32, 12, 14), ForceTopOn = Rgb(110, 51, 49), ForceFillOn = Rgb(236, 107, 116),
        ForceMiddleOn = Rgb(205, 96, 108), ForceBottomOn = Rgb(86, 45, 46), ForceLine = Rgb(0, 0, 0);

    private static Color Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    private WindowArt? _art;
    private ImageTexture[] _icons = [], _bigIcons = [];
    private ImageTexture[] _commandIcons = [], _commandBigIcons = [];
    private bool _commandMode;
    private int _commandCursor = -1;
    private ImageTexture? _hpLabel, _fpLabel;
    private string _name = "", _statusTag = "";
    private int _hp, _maxHp, _fp;
    private int _selected = -1;
    private System.Collections.Generic.IReadOnlyList<(string Name, int Hp, int MaxHp, int Fp, string StatusTag)>? _party;

    /// <summary>The member shown and the values drawn.</summary>
    public string MemberName => _name;
    public int Hp => _hp;
    public int MaxHp => _maxHp;
    /// <summary>The icon the cursor is on (an index into <see cref="IconCells"/>), -1 for none.</summary>
    public int Selected { get => _selected; set { _selected = value; QueueRedraw(); } }
    /// <summary>Whether the window shows the command cross (the five commands) in place of the Fight cross.</summary>
    public bool CommandMode { get => _commandMode; set { if (_commandMode == value) return; _commandMode = value; QueueRedraw(); } }
    /// <summary>Whether the member's status stands in its own panel on the right (the item list's state, where the
    /// command window's own HP and FP lie under it).</summary>
    public bool StatusPanel { get; set; }
    /// <summary>The command the cursor is on (an index into <see cref="CommandIconCells"/>), -1 for none.</summary>
    public int CommandCursor { get => _commandCursor; set { if (_commandCursor == value) return; _commandCursor = value; QueueRedraw(); } }
    /// <summary>The icons the cursor can take: Fight, Flee (the retail's Escape), Auto, Equip and Form (the retail's
    /// command codes 0 = Fight, 1 = Auto, 2 = Equip, 3 = Form and 4 = Escape, the cross's icons standing in that order).</summary>
    public const int FightIcon = 0, FleeIcon = 1, AutoIcon = 2, EquipIcon = 3, FormIcon = 4;

    /// <summary>Shows the window for <paramref name="name"/> with its HP and FP.</summary>
    public void Setup(RetailContent content, string name, int hp, int maxHp, int fp)
    {
        _art = new WindowArt(content.Title, content.MenuSkin);
        var pictures = content.SystemPictures;
        _icons = new ImageTexture[IconCells.Length];
        _bigIcons = new ImageTexture[IconCells.Length];
        for (int k = 0; k < _icons.Length; k++)
        {
            _icons[k] = ImageTexture.CreateFromImage(RetailContent.ImageOf(pictures.Cut(IconPicture, IconX + IconSize * k, 0, IconSize, IconSize, IconPalette + k)));
            _bigIcons[k] = ImageTexture.CreateFromImage(RetailContent.ImageOf(pictures.Cut(IconPicture, IconBigSize * k, IconBigY, IconBigSize, IconBigSize, IconPalette + k)));
        }
        _commandIcons = new ImageTexture[CommandIconCells.Length];
        _commandBigIcons = new ImageTexture[CommandIconCells.Length];
        // The retail's own table (0x800EC048): the first five records are the five commands, each with its icon's
        // index at +4. The commands stand in the cross's own order (Fight, Flee, Auto, Equip and Form), so the table's
        // records are read in the order the retail's own list names them.
        var table = Wol.Games.Wild2.Installation.GameExecutable.At(content.Executable, CommandTable, 5 * 16).ToArray();
        for (int k = 0; k < _commandIcons.Length; k++)
        {
            int icon = System.BitConverter.ToUInt16(table, 16 * k + 4);
            _commandIcons[k] = ImageTexture.CreateFromImage(RetailContent.ImageOf(pictures.Cut(IconPicture, IconX + IconSize * icon, 0, IconSize, IconSize, IconPalette + icon)));
            _commandBigIcons[k] = ImageTexture.CreateFromImage(RetailContent.ImageOf(pictures.Cut(IconPicture, IconBigSize * icon, IconBigY, IconBigSize, IconBigSize, IconPalette + icon)));
        }
        var art = BattleSystemArt.Decode(content.Battle);
        _hpLabel = Label(art, BattleSystemArt.HpLabel);
        _fpLabel = Label(art, BattleSystemArt.FpLabel);
        TextureFilter = TextureFilterEnum.Nearest;
        Show(name, hp, maxHp, fp);
    }

    /// <summary>Shows <paramref name="name"/>'s HP and FP (<paramref name="fp"/> whole FP, 0..100).</summary>
    public void Show(string name, int hp, int maxHp, int fp, string statusTag = "")
    {
        _name = name; _hp = hp; _maxHp = maxHp; _fp = fp; _statusTag = statusTag;
        QueueRedraw();
    }

    /// <summary>Updates all active party members for the multi-member running status strip.</summary>
    public void ShowParty(System.Collections.Generic.IReadOnlyList<(string Name, int Hp, int MaxHp, int Fp, string StatusTag)> members)
    {
        _party = members;
        if (members.Count > 0)
        {
            var first = members[0];
            _name = first.Name; _hp = first.Hp; _maxHp = first.MaxHp; _fp = first.Fp; _statusTag = first.StatusTag;
        }
        QueueRedraw();
    }

    private static ImageTexture Label(BattleSystemArt art, (int X, int Y, int Width, int Height) at)
    {
        var image = Image.CreateEmpty(at.Width, at.Height, false, Image.Format.Rgba8);
        for (int y = 0; y < at.Height; y++)
            for (int x = 0; x < at.Width; x++)
                image.SetPixel(x, y, art.Index(at.X + x, at.Y + y) == 8 ? LabelGreen : new Color(0, 0, 0, 0));
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    /// The band's own colour when the drawing area colour is set (0x8009D33C), else null for the band's own black.
    /// The footage's band reads (0, 0, 0) before the strike and (200, 40, 0) under it, and the band's own
    /// lettering keeps its colour over it.
    /// </summary>
    public Color? BandColour { get; set; }

    public override void _Draw()
    {
        if (_art is null || _hpLabel is null || _fpLabel is null) return;
        if (_selected < 0 && _party is { Count: > 0 } party)
        {
            DrawRect(new Rect2(0, 196, Screen.X, 44), BandColour ?? new Color(0, 0, 0, 0.72f));
            const int colW = 104;
            int startX = (Screen.X - colW * party.Count) / 2;
            for (int i = 0; i < party.Count; i++)
            {
                var m = party[i];
                int left = startX + i * colW + 4;
                _art.Write(this, m.Name, left, 200, Ink);
                if (m.StatusTag.Length > 0) _art.Write(this, m.StatusTag, left + _art.Measure(m.Name) + 4, 200, Yellow);
                string hpStr = m.Hp.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    maxStr = m.MaxHp.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var hpColour = HpColour(m.Hp, m.MaxHp);
                _art.Write(this, "HP", left, 213, LabelGreen);
                int hx = _art.Write(this, hpStr, left + 22, 213, hpColour);
                hx = _art.Write(this, "/", hx + 1, 213, Green);
                _art.Write(this, maxStr, hx + 1, 213, hpColour);
                _art.Write(this, "FP", left, 226, LabelGreen);
                _art.Write(this, m.Fp.ToString(System.Globalization.CultureInfo.InvariantCulture), left + 22, 226, Ink);
                DrawFpBarAt(new Rect2I(left + 44, 228, 34, 3), m.Fp);
                DrawForceGaugeAt(new Rect2I(left + 44, 232, 8, 4), m.Fp);
            }
            return;
        }
        _art.DrawWindow(this, Area);
        if (_commandMode) DrawCommandCross();
        else if (_selected >= 0) DrawFightCross();
        // The name's plate: the retail draws it round the name while the command cross is up (the footage at
        // 1440.75 s and 1457.5 s), and not with the Fight cross.
        if (_commandMode) DrawRect(new Rect2(NameBox.Position, new Vector2(NameBox.Size.X, NameBox.Size.Y)), NameFrame, filled: false, width: 1);
        _art.Write(this, _name, NameX, TextTop, Ink);
        if (_statusTag.Length > 0) _art.Write(this, _statusTag, NameX + _art.Measure(_name) + 6, TextTop, Yellow);
        DrawLabel(_hpLabel, HpLabelAt);
        DrawLabel(_fpLabel, FpLabelAt);
        string max = _maxHp.ToString(System.Globalization.CultureInfo.InvariantCulture), hp = _hp.ToString(System.Globalization.CultureInfo.InvariantCulture),
            fp = _fp.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var soloHpColour = HpColour(_hp, _maxHp);
        _art.Write(this, hp, HpValueLeft, TextTop, soloHpColour);
        int slash = HpValueLeft + _art.Measure(hp) + 4;
        _art.Write(this, "/", slash, TextTop, Green);
        _art.Write(this, max, slash + 7, TextTop, soloHpColour);
        _art.Write(this, fp, FpRight - _art.Measure(fp), TextTop, Ink);
        DrawFpBar();
        DrawForceGauge();
        if (StatusPanel) DrawStatusPanel();
    }

    /// <summary>The member's status panel: its name on the plate, the HP label and the HP value (the footage at
    /// 1423.75 s: the name's plate on columns 157-214, the HP label's box at 221 and the value at 235-282).</summary>
    private void DrawStatusPanel()
    {
        if (_art is null || _hpLabel is null) return;
        _art.DrawWindow(this, StatusArea);
        int x = StatusArea.Position.X + 7, y = StatusArea.Position.Y + 8;
        var plate = new Rect2(x - 1, y - 2, 58, 13);
        DrawRect(plate, StatusPlate);
        DrawRect(plate, StatusPlateEdge, filled: false, width: 1);
        _art.Write(this, _name, x, y, Ink);
        if (_statusTag.Length > 0) _art.Write(this, _statusTag, x + _art.Measure(_name) + 6, y, Yellow);
        DrawLabel(_hpLabel, new Vector2I(StatusArea.Position.X + 73, 178));
        string max = _maxHp.ToString(System.Globalization.CultureInfo.InvariantCulture),
            hp = _hp.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var colour = HpColour(_hp, _maxHp);
        int value = StatusArea.Position.X + 85;
        _art.Write(this, hp, value, y, colour);
        int slash = value + _art.Measure(hp) + 4;
        _art.Write(this, "/", slash, y, Green);
        _art.Write(this, max, slash + 7, y, colour);
    }

    /// <summary>Retail HP colour rule (0x8003703C): gold at full HP, white above 1/3 max, red at or below 1/3 max.</summary>
    private static Color HpColour(int hp, int maxHp) =>
        maxHp > 0 && hp >= maxHp ? Yellow : maxHp > 0 && hp > maxHp / 3 ? Ink : Red;

    /// <summary>The Fight cross: its five icons in their boxes, the one under the cursor the larger drawing.</summary>
    private void DrawFightCross()
    {
        for (int k = 0; k < IconCells.Length; k++) DrawIcon(IconCells[k], _icons[k], _bigIcons[k], k == _selected);
    }

    /// <summary>The command cross: the five commands in their boxes, the one under the cursor the larger drawing.</summary>
    private void DrawCommandCross()
    {
        for (int k = 0; k < CommandIconCells.Length; k++) DrawIcon(CommandIconCells[k], _commandIcons[k], _commandBigIcons[k], k == _commandCursor);
    }

    /// <summary>One icon of a cross in its box: the larger drawing of the sheet for the one under the cursor, put two
    /// pixels up and left of its cell.</summary>
    private void DrawIcon(Vector2I at, Texture2D icon, Texture2D big, bool chosen)
    {
        var cell = new Rect2(at, new Vector2(IconSize, IconSize));
        DrawPolygon([cell.Position, cell.Position + new Vector2(IconSize, 0), cell.End, cell.Position + new Vector2(0, IconSize)],
            [BoxTop, BoxTop, BoxBottom, BoxBottom]);
        if (chosen) DrawTexture(big, at - new Vector2I(IconBigOffset, IconBigOffset));
        else DrawTexture(icon, at);
        DrawRect(cell, chosen ? Yellow : BoxEdge, filled: false, width: chosen ? 2 : 1);
    }

    /// <summary>The FP bar: the trough, the gradient fill, the light line under it and the cap at its right end.</summary>
    private void DrawFpBar() => DrawFpBarAt(FpBar, _fp);

    private void DrawFpBarAt(Rect2I bar, int fp)
    {
        DrawRect(bar, BarTrough);
        DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X, 1)), BarTroughTop);
        int width = System.Math.Clamp(fp * bar.Size.X / 100, 0, bar.Size.X);
        for (int k = 0; k < width; k++)
        {
            float step = width > 1 ? k / (float)(width - 1) : 0f;
            DrawRect(new Rect2(bar.Position + new Vector2(k, 1), new Vector2(1, 2)), new Color(0f, step, 1f));
        }
        if (width > 0) DrawRect(new Rect2(bar.Position, new Vector2(width, 1)), BarFillTop);
        DrawRect(new Rect2(bar.Position.X, bar.Position.Y + bar.Size.Y, bar.Size.X + 1, 1), BarEdge);
        DrawRect(new Rect2(bar.Position.X + bar.Size.X, bar.Position.Y, 1, bar.Size.Y), BarRight);
        DrawRect(new Rect2(bar.Position.X + bar.Size.X + 1, bar.Position.Y, 1, bar.Size.Y + 1), BarCap);
    }

    /// <summary>The four force cells under the FP bar: one for each force ability the member can pay for.</summary>
    private void DrawForceGauge() => DrawForceGaugeAt(ForceGauge, _fp);

    private void DrawForceGaugeAt(Rect2I gauge, int fp)
    {
        int lit = System.Math.Clamp(fp / ForceCost, 0, ForceCells);
        for (int k = 0; k < ForceCells; k++)
        {
            int x = gauge.Position.X + ForceCellPitch * k;
            bool on = k < lit;
            DrawRect(new Rect2(x, gauge.Position.Y, gauge.Size.X, 1), on ? ForceTopOn : ForceTop);
            DrawRect(new Rect2(x, gauge.Position.Y + 1, gauge.Size.X, 1), on ? ForceFillOn : ForceFill);
            DrawRect(new Rect2(x, gauge.Position.Y + 2, gauge.Size.X, 1), on ? ForceMiddleOn : ForceMiddle);
            DrawRect(new Rect2(x, gauge.Position.Y + 3, gauge.Size.X, 1), on ? ForceBottomOn : ForceBottom);
        }
        for (int k = 1; k < ForceCells; k++)
        {
            int x = gauge.Position.X + ForceCellPitch * k - 2;
            DrawRect(new Rect2(x, gauge.Position.Y, 2, gauge.Size.Y), ForceBottom);
        }
    }

    private void DrawLabel(Texture2D label, Vector2I at)
    {
        DrawTexture(label, at);
        DrawRect(new Rect2(at - new Vector2I(2, 1), new Vector2(label.GetWidth() + 4, label.GetHeight() + 2)), LabelGreen, filled: false, width: 1);
    }
}
