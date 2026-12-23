// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// What the battle draws over its picture besides the command window, in the original screen's 320 by 240 layout: the
/// top message window, the target list with the arrow over the chosen enemy, the damage numbers, the item list
/// and the spell list.
/// </summary>
/// <remarks>
/// <para><b>Measured on the footage</b> (longplay 535–558 s and the Kalivos battle at 1423–1460 s): the message
/// window spans columns 8–311 and lines 13–42, one line of white text with yellow numbers; a green arrow bobs over the
/// chosen enemy; a damage number is white outlined digits that bounce over the struck fighter and go after about a
/// second.</para>
/// <para><b>The bottom of the screen holds several windows side by side.</b> The command window
/// (<see cref="BattleWindow"/>) runs across the whole width, and the lists stand over it: the target list over its
/// right part (132–297) while the command cross is up, the item list over its left part (12–149) with the member's
/// status on the right (150–314), and the power list (0–153) with the target list (154–319) beside it. Each list's
/// first row is on the window's eighth line and the next fourteen lines below it, the name at the window's ninth
/// column and the target's letter at its ninety-seventh, in a thin frame (the footage at 1440.75 s, 1442.75 s and
/// 1443.0 s).</para>
/// <para><b>From the executable.</b> The battle's windows are laid out in a table of window groups in
/// WILDARM2.EXE (0x8001174C on), which the main loop's screen setup (0x8007D7F8) turns into windows every frame
/// (the maker 0x8007D83C); the battle's command screens have their own groups (0x80011A1C). The Fight command's
/// group holds the command list's frame (132, 160, 166, 63) and the help line's strip (0, 136, 320, 24); the
/// command window itself is the group's (0, 160, 320, 64). The footage puts the command window's marble at line 171,
/// so the list and the strip are drawn here at that line.</para>
/// <para>The spell window's gems and the cursor's row are drawn with plain shapes; their art is not decoded.</para>
/// <para><b>Not established.</b> The arrow's and the numbers' exact art and motion: drawn here with the window
/// font and plain shapes. The retail's battle shows no help line above the bottom window (the footage at 1443.0 s),
/// so the executable's help strip (0, 136, 320, 24) is not drawn; the spell window's gems and the cursor's row are
/// drawn with plain shapes too, their art is not decoded.</para>
/// <para><b>The party status panel.</b> The executable's first battle record (the record at 0x80123B58, whose windows
/// are the list at 0x8001177C) holds a panel on the right, (244, 4, 76, 170), a box under it (244, 174, 76, 23) and
/// three boxes along the bottom of the screen, (0, 197, 98, 24), (98, 197, 111, 24) and (209, 197, 111, 24), with a
/// fourth over the first two (0, 197, 209, 24). Which of them the battle draws is not established: the command window
/// (<see cref="BattleWindow"/>) draws the member's name, HP and FP under the cross instead.</para>
/// </remarks>
public partial class BattleOverlay : Node2D
{
    public static readonly Rect2I MessageArea = new(8, 13, 304, 30);
    /// <summary>The target list's window: the executable's Fight command's list frame (132, 160, 166, 63), drawn where
    /// the footage puts the command window (line 171) and over its right part, so that it covers the HP and FP of the
    /// command window and leaves only the FP bar's end showing (the footage at 1440.75 s: the frame's gold edge on
    /// column 296 and the bar's dark blue from column 298).</summary>
    public static readonly Rect2I TargetArea = new(132, 171, 166, 68);
    /// <summary>The target list's window over a power list: columns 154-319 (the footage at 1443.0 s).</summary>
    public static readonly Rect2I TargetAreaPower = new(154, 171, 166, 68);
    /// <summary>The item list's window: columns 12-149 (the footage at 1423.75 s, where the command cross's left icon
    /// shows through the four columns at its left).</summary>
    public static readonly Rect2I ItemArea = new(12, 171, 138, 68);
    /// <summary>The spell window over the command window's left part (footage, Lilka's prologue, longplay 4620 s: the
    /// spells one to a line, 12 lines apart from line 178, the cost right-aligned at column 150).</summary>
    public static readonly Rect2I SpellArea = new(0, 171, 154, 68);
    /// <summary>The help line's strip: the executable's (0, 136, 320, 24), above the command window.</summary>
    public static readonly Rect2I HelpArea = new(0, 147, 320, 24);
    /// <summary>The target list's rows: the first at the window's eighth line, the next fourteen lines below it (the
    /// footage at 1443.0 s: "Kalivos" on lines 179-188 and "Left Claw" on 193-202).</summary>
    public const int TargetRowTop = 8, TargetRowStep = 14, TargetNameLeft = 8, TargetLetterAt = 96;
    /// <summary>The item list's rows: the first at the window's eighth line, the next fourteen lines below it, the
    /// icon at the window's eighteenth column and the name at its thirty-first (the footage at 1423.75 s).</summary>
    public const int ItemRowTop = 8, ItemRowStep = 14, ItemIconAt = 18, ItemNameAt = 31;
    public const int SpellLineTop = 177, SpellLineStep = 12, SpellCostRight = 148;
    public const double NumberSeconds = 1.0;
    private static readonly Color Yellow = new(248 / 255f, 186 / 255f, 0), ArrowGreen = new(114 / 255f, 209 / 255f, 119 / 255f),
        Green = new(92 / 255f, 167 / 255f, 96 / 255f), Purple = new(160 / 255f, 90 / 255f, 200 / 255f);
    /// <summary>The frame the retail draws round a target's letter (the footage at 1443.0 s).</summary>
    private static readonly Color LetterFrame = new(108 / 255f, 128 / 255f, 124 / 255f);

    private WindowArt? _art;
    private Texture2D? _spellIcon, _armIcon;
    private IReadOnlyList<BattleTextRun>? _message;
    private string? _target;
    private string _targetLetter = "";
    private IReadOnlyList<(string Name, string Letter)>? _targets;
    private int _targetCursor;
    private Rect2I _targetWindow = TargetArea;
    private Vector2? _arrow;
    private IReadOnlyList<Vector2>? _extraArrows;
    private readonly List<(string Text, Vector2 At, double Age, Color Colour)> _numbers = new();
    private double _time;

    /// <summary>The message line shown (null for none), its text without codes.</summary>
    public string? MessageText => _message == null ? null : string.Concat(System.Linq.Enumerable.Select(_message, run => run.Text));
    /// <summary>The target window's name (null when it is closed).</summary>
    public string? TargetName => _target ?? (_targets is { Count: > 0 } list ? list[_targetCursor].Name : null);
    /// <summary>The damage numbers showing.</summary>
    public int Numbers => _numbers.Count;

    public void Setup(RetailContent content)
    {
        _art = new WindowArt(content.Title, content.MenuSkin);
        _spellIcon = content.ItemIcon(20);
        _armIcon = content.ItemIcon(113);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void ShowMessage(IReadOnlyList<BattleTextRun>? message) { _message = message; QueueRedraw(); }

    private IReadOnlyList<(string Name, int Cost, bool Castable)>? _spells;
    private IReadOnlyList<string>? _spellLabels;
    private bool _spellIsForce;
    private int _spellCursor;

    /// <summary>Opens the spell/ARM/Force window on <paramref name="spells"/> (name, whole FP cost, whether usable)
    /// with the cursor on <paramref name="cursor"/>, or closes it. When <paramref name="costLabels"/> is provided
    /// (ARMs), each row shows that bullet label (e.g. <c>7/7</c>) alongside its FP cost; when
    /// <paramref name="forceList"/> is set, each row shows its <c>LV1</c>–<c>LV4</c> prefix.</summary>
    public void ShowSpells(IReadOnlyList<(string Name, int Cost, bool Castable)>? spells, int cursor = 0, IReadOnlyList<string>? costLabels = null, bool forceList = false)
    {
        _spells = spells;
        _spellCursor = cursor;
        _spellLabels = costLabels;
        _spellIsForce = forceList;
        QueueRedraw();
    }

    /// <summary>The spells the window lists (null when it is closed) and the line under the cursor.</summary>
    public IReadOnlyList<(string Name, int Cost, bool Castable)>? SpellLines => _spells;
    public int SpellCursor => _spellCursor;

    /// <summary>Opens the target window on <paramref name="name"/> with the arrow at <paramref name="arrow"/> (and any
    /// additional <paramref name="extraArrows"/> for multi-target spells), or closes it. The window is the one the
    /// command cross's state uses (<see cref="TargetArea"/>) unless <paramref name="window"/> names another.</summary>
    public void ShowTarget(string? name, Vector2? arrow, IReadOnlyList<Vector2>? extraArrows = null, string? letter = null,
        Rect2I? window = null)
    {
        _target = name; _arrow = arrow; _extraArrows = extraArrows; _targetLetter = letter ?? ""; _targets = null;
        if (window is { } w) _targetWindow = w;
        QueueRedraw();
    }

    /// <summary>Opens the target list on <paramref name="targets"/> (the name and the letter of each) with the cursor on
    /// <paramref name="cursor"/>, the arrow over the chosen one, or closes it. The retail lists the targets one to a
    /// line (the footage at 1443.0 s: "Kalivos" and "Left Claw" one under the other).</summary>
    public void ShowTargets(IReadOnlyList<(string Name, string Letter)>? targets, int cursor, Vector2? arrow,
        IReadOnlyList<Vector2>? extraArrows = null, Rect2I? window = null)
    {
        _targets = targets; _targetCursor = cursor; _target = null; _targetLetter = "";
        _arrow = arrow; _extraArrows = extraArrows;
        if (window is { } w) _targetWindow = w;
        QueueRedraw();
    }

    private IReadOnlyList<(string Name, string Help)>? _list;
    private IReadOnlyList<Texture2D?>? _listIcons;
    private IReadOnlyList<string>? _listCounts;
    private int _listCursor;
    private IReadOnlyList<BattleTextRun>? _help;

    /// <summary>Opens the command list on <paramref name="entries"/> (the name and the help line of each) with the cursor
    /// on <paramref name="cursor"/>, or closes it. Each entry may carry a count, which the retail shows in its own
    /// column at the list's right (the footage at 1423.75 s: "Heal Berry" and "14").</summary>
    public void ShowList(IReadOnlyList<(string Name, string Help)>? entries, int cursor = 0, IReadOnlyList<Texture2D?>? icons = null,
        IReadOnlyList<string>? counts = null)
    {
        _list = entries; _listCursor = cursor; _listIcons = icons; _listCounts = counts;
        QueueRedraw();
    }

    /// <summary>The command list's entries (null when it is closed) and the line under the cursor.</summary>
    public IReadOnlyList<(string Name, string Help)>? ListLines => _list;
    public int ListCursor => _listCursor;

    /// <summary>Shows the help line (the executable's legend for the command under the cursor) or clears it.</summary>
    public void ShowHelp(IReadOnlyList<BattleTextRun>? help) { _help = help; QueueRedraw(); }

    /// <summary>The help line's runs (null when there is none).</summary>
    public IReadOnlyList<BattleTextRun>? HelpRuns => _help;

    /// <summary>Starts a damage or healing number of <paramref name="value"/> at <paramref name="at"/> (screen layout).</summary>
    public void AddNumber(int value, Vector2 at, bool heal = false) { _numbers.Add((value.ToString(System.Globalization.CultureInfo.InvariantCulture), at, 0, heal ? ArrowGreen : Colors.White)); QueueRedraw(); }

    /// <summary>Starts a retail "MISS" pop-up at <paramref name="at"/> (screen layout).</summary>
    public void AddMiss(Vector2 at) { _numbers.Add(("MISS", at, 0, Colors.White)); QueueRedraw(); }

    public override void _Process(double delta)
    {
        _time += delta;
        bool expired = false;
        for (int i = _numbers.Count - 1; i >= 0; i--)
        {
            var number = _numbers[i];
            number.Age += delta;
            if (number.Age >= NumberSeconds) { _numbers.RemoveAt(i); expired = true; } else _numbers[i] = number;
        }
        if (_numbers.Count > 0 || expired || _arrow != null) QueueRedraw();
    }

    public override void _Draw()
    {
        if (_art is null) return;
        if (_message is { Count: > 0 })
        {
            _art.DrawWindow(this, MessageArea);
            int width = 0;
            foreach (var run in _message) width += _art.Measure(run.Text);
            int x = MessageArea.Position.X + (MessageArea.Size.X - width) / 2;
            foreach (var run in _message) x = _art.Write(this, run.Text, x, MessageArea.Position.Y + 8, run.Colour == 1 ? Yellow : WindowArt.Ink0);
        }
        if (_spells is { } spells)
        {
            _art.DrawWindow(this, SpellArea);
            const int fits = 5;
            int first = Math.Max(0, Math.Min(_spellCursor - fits / 2, spells.Count - fits));
            for (int row = 0; row < fits && first + row < spells.Count; row++)
            {
                int i = first + row;
                int y = SpellLineTop + SpellLineStep * row;
                if (i == _spellCursor) DrawRect(new Rect2(SpellArea.Position.X + 6, y - 1, SpellArea.Size.X - 12, SpellLineStep), new Color(1, 1, 1, 0.18f));
                var colour = spells[i].Castable ? WindowArt.Ink0 : new Color(0.55f, 0.55f, 0.55f);
                bool hasLabel = _spellLabels is { } labels && i < labels.Count;
                if (_spellIsForce)
                {
                    int lvX = _art.Write(this, "LV", SpellArea.Position.X + 8, y, Green);
                    _art.Write(this, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), lvX, y, colour);
                    _art.Write(this, spells[i].Name, SpellArea.Position.X + 30, y, colour);
                    if (spells[i].Cost > 0 && spells[i].Name != "--------")
                    {
                        string cost = spells[i].Cost.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        int costX = SpellCostRight - _art.Measure(cost);
                        _art.Write(this, cost, costX, y, colour);
                        _art.Write(this, "FP", costX - _art.Measure("FP") - 3, y, Green);
                    }
                }
                else if (hasLabel)
                {
                    if (_armIcon != null) DrawTextureRect(_armIcon, new Rect2(SpellArea.Position.X + 7, y, 10, 10), false);
                    else DrawRect(new Rect2(SpellArea.Position.X + 9, y + 3, 5, 4), new Color(0.85f, 0.72f, 0.45f));
                    _art.Write(this, spells[i].Name, SpellArea.Position.X + 18, y, colour);
                    string label = _spellLabels![i];
                    int right = SpellCostRight;
                    if (spells[i].Cost > 0)
                    {
                        string cost = spells[i].Cost.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        int costX = SpellCostRight - _art.Measure(cost);
                        _art.Write(this, cost, costX, y, colour);
                        int fpX = costX - _art.Measure("FP") - 3;
                        _art.Write(this, "FP", fpX, y, Green);
                        right = fpX - 4;
                    }
                    _art.Write(this, label, right - _art.Measure(label), y, colour);
                }
                else
                {
                    if (_spellIcon != null) DrawTextureRect(_spellIcon, new Rect2(SpellArea.Position.X + 7, y, 10, 10), false);
                    else DrawCircle(new Vector2(SpellArea.Position.X + 12, y + 5), 3, Purple);
                    _art.Write(this, spells[i].Name, SpellArea.Position.X + 18, y, colour);
                    string cost = spells[i].Cost.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    int costX = SpellCostRight - _art.Measure(cost);
                    _art.Write(this, cost, costX, y, colour);
                    _art.Write(this, "FP", costX - _art.Measure("FP") - 3, y, Green);
                }
            }
            DrawScrollArrows(SpellArea, first > 0, first + fits < spells.Count);
        }
        if (_targets is { Count: > 0 } targets)
        {
            // The target list stands in the command window's right part (the footage at 1440.75 s), not in a window
            // of its own above it, and it lists the targets one to a line.
            _art.DrawWindow(this, _targetWindow);
            int lx = _targetWindow.Position.X + TargetLetterAt;
            for (int i = 0; i < targets.Count; i++)
            {
                int ty = _targetWindow.Position.Y + TargetRowTop + TargetRowStep * i;
                _art.Write(this, targets[i].Name, _targetWindow.Position.X + TargetNameLeft, ty, WindowArt.Ink0);
                _art.Write(this, targets[i].Letter, lx + 1, ty, WindowArt.Ink0);
                if (i == _targetCursor) DrawRect(new Rect2(lx, ty - 2, 10, 12), LetterFrame, filled: false, width: 1);
            }
        }
        else if (_target != null)
        {
            _art.DrawWindow(this, _targetWindow);
            int ty = _targetWindow.Position.Y + TargetRowTop;
            _art.Write(this, _target, _targetWindow.Position.X + TargetNameLeft, ty, Colors.White);
            if (_targetLetter.Length > 0)
            {
                int lx = _targetWindow.Position.X + TargetLetterAt;
                _art.Write(this, _targetLetter, lx + 1, ty, Colors.White);
                DrawRect(new Rect2(lx, ty - 2, 10, 12), LetterFrame, filled: false, width: 1);
            }
        }
        if (_help is { Count: > 0 })
        {
            _art.DrawWindow(this, HelpArea);
            int width = 0;
            foreach (var run in _help) width += _art.Measure(run.Text);
            int hx = _help.Count == 1 ? HelpArea.Position.X + Math.Max(8, (HelpArea.Size.X - width) / 2) : HelpArea.Position.X + 8;
            foreach (var run in _help) hx = _art.Write(this, run.Text, hx, HelpArea.Position.Y + 7, run.Colour == 1 ? Yellow : WindowArt.Ink0);
        }
        if (_list is { } list)
        {
            // The item list stands in the command window's left part (the footage at 1423.75 s), not in a window of
            // its own on its right.
            _art.DrawWindow(this, ItemArea);
            const int fits = 5;
            int first = Math.Max(0, Math.Min(_listCursor - fits / 2, list.Count - fits));
            for (int row = 0; row < fits && first + row < list.Count; row++)
            {
                int i = first + row;
                int y = ItemArea.Position.Y + ItemRowTop + ItemRowStep * row;
                if (i == _listCursor) DrawRect(new Rect2(ItemArea.Position.X + 6, y - 1, ItemArea.Size.X - 12, ItemRowStep), new Color(1, 1, 1, 0.26f));
                if (_listIcons != null && i < _listIcons.Count && _listIcons[i] is { } icon)
                    DrawTextureRect(icon, new Rect2(ItemArea.Position.X + ItemIconAt, y, 12, 12), false);
                _art.Write(this, list[i].Name, ItemArea.Position.X + ItemNameAt, y, Colors.White);
                if (_listCounts != null && i < _listCounts.Count)
                {
                    string count = _listCounts[i];
                    _art.Write(this, count, ItemArea.End.X - 4 - _art.Measure(count), y, Colors.White);
                }
            }
            DrawScrollArrows(ItemArea, first > 0, first + fits < list.Count);
        }
        if (_arrow is { } arrow)
        {
            float bob = 3f * MathF.Sin((float)_time * 8f);
            void DrawArrowAt(Vector2 at)
            {
                var tip = at + new Vector2(0, bob);
                DrawPolygon([tip, tip + new Vector2(-6, -8), tip + new Vector2(6, -8)], [ArrowGreen, ArrowGreen, ArrowGreen]);
            }
            DrawArrowAt(arrow);
            if (_extraArrows != null) foreach (var extra in _extraArrows) DrawArrowAt(extra);
        }
        foreach (var (text, at, age, colour) in _numbers)
        {
            float rise = age < 0.3 ? 10f * MathF.Sin((float)(age / 0.3 * Math.PI)) : 0f;
            int x = (int)at.X - _art.Measure(text) / 2, y = (int)(at.Y - rise);
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }) _art.Write(this, text, x + dx, y + dy, Colors.Black);
            _art.Write(this, text, x, y, colour);
        }
    }

    private void DrawScrollArrows(Rect2I area, bool moreAbove, bool moreBelow)
    {
        float cx = area.End.X - 7;
        if (moreAbove) DrawColoredPolygon([new(cx, area.Position.Y + 4), new(cx - 3, area.Position.Y + 7), new(cx + 3, area.Position.Y + 7)], Yellow);
        if (moreBelow) DrawColoredPolygon([new(cx, area.End.Y - 4), new(cx - 3, area.End.Y - 7), new(cx + 3, area.End.Y - 7)], Yellow);
    }
}
