// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// What the battle draws over its picture besides the command window, in the original screen's 320 by 240 layout: the
/// top message window, the target window with the arrow over the chosen enemy, the damage numbers, the command list
/// and the help line.
/// </summary>
/// <remarks>
/// <para><b>Measured on the footage</b> (longplay 535–558 s): the message window spans columns 8–311 and lines 13–42,
/// one line of white text with yellow numbers; the target window spans columns 131–297 and names the enemy with its
/// letter; a green arrow bobs over the target; a damage number is white outlined digits that bounce over the struck
/// fighter and go after about a second.</para>
/// <para><b>From the executable.</b> The battle's windows are laid out in a table of window groups in
/// WILDARM2.EXE (0x8001174C on), which the main loop's screen setup (0x8007D7F8) turns into windows every frame
/// (the maker 0x8007D83C); the battle's command screens have their own groups (0x80011A1C). The Fight command's
/// group holds the command list's frame (132, 160, 166, 63) and the help line's strip (0, 136, 320, 24); the
/// command window itself is the group's (0, 160, 320, 64). The footage puts the command window's marble at line 171,
/// so the list and the strip are drawn here at that line.</para>
/// <para>The spell window's gems and the cursor's row are drawn with plain shapes; their art is not decoded.</para>
/// <para><b>Not established.</b> The target window's lines (here 140–166, above the command window), the arrow's and the
/// numbers' exact art and motion: drawn here with the window font and plain shapes. The command list's rows are 12
/// lines apart, as the field menu's lists are; the executable draws its lists with its own code.</para>
/// <para><b>The party status panel.</b> The executable's first battle record (the record at 0x80123B58, whose windows
/// are the list at 0x8001177C) holds a panel on the right, (244, 4, 76, 170), a box under it (244, 174, 76, 23) and
/// three boxes along the bottom of the screen, (0, 197, 98, 24), (98, 197, 111, 24) and (209, 197, 111, 24), with a
/// fourth over the first two (0, 197, 209, 24). Which of them the battle draws is not established: the command window
/// (<see cref="BattleWindow"/>) draws the member's name, HP and FP under the cross instead.</para>
/// </remarks>
public partial class BattleOverlay : Node2D
{
    public static readonly Rect2I MessageArea = new(8, 13, 304, 30), TargetArea = new(131, 140, 167, 27);
    /// <summary>The spell window over the command window's left part (footage, Lilka's prologue, longplay 4620 s: the
    /// spells one to a line, 12 lines apart from line 178, the cost right-aligned at column 150).</summary>
    public static readonly Rect2I SpellArea = new(0, 171, 154, 68);
    /// <summary>The command list: the executable's frame for the Fight command's list (132, 160, 166, 63), drawn where
    /// the footage puts the command window (line 171), over its right part.</summary>
    public static readonly Rect2I CommandListArea = new(132, 171, 166, 63);
    /// <summary>The help line's strip: the executable's (0, 136, 320, 24), above the command window.</summary>
    public static readonly Rect2I HelpArea = new(0, 147, 320, 24);
    public const int CommandListTop = 175, CommandListStep = 11, CommandListLeft = 140;
    public const int SpellLineTop = 177, SpellLineStep = 12, SpellCostRight = 148;
    public const double NumberSeconds = 1.0;
    private static readonly Color Yellow = new(248 / 255f, 186 / 255f, 0), ArrowGreen = new(114 / 255f, 209 / 255f, 119 / 255f),
        Green = new(92 / 255f, 167 / 255f, 96 / 255f), Purple = new(160 / 255f, 90 / 255f, 200 / 255f);

    private WindowArt? _art;
    private Texture2D? _spellIcon, _armIcon;
    private IReadOnlyList<BattleTextRun>? _message;
    private string? _target;
    private Vector2? _arrow;
    private IReadOnlyList<Vector2>? _extraArrows;
    private readonly List<(string Text, Vector2 At, double Age, Color Colour)> _numbers = new();
    private double _time;

    /// <summary>The message line shown (null for none), its text without codes.</summary>
    public string? MessageText => _message == null ? null : string.Concat(System.Linq.Enumerable.Select(_message, run => run.Text));
    /// <summary>The target window's name (null when it is closed).</summary>
    public string? TargetName => _target;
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
    /// additional <paramref name="extraArrows"/> for multi-target spells), or closes it.</summary>
    public void ShowTarget(string? name, Vector2? arrow, IReadOnlyList<Vector2>? extraArrows = null) { _target = name; _arrow = arrow; _extraArrows = extraArrows; QueueRedraw(); }

    private IReadOnlyList<(string Name, string Help)>? _list;
    private IReadOnlyList<Texture2D?>? _listIcons;
    private int _listCursor;
    private IReadOnlyList<BattleTextRun>? _help;

    /// <summary>Opens the command list on <paramref name="entries"/> (the name and the help line of each) with the cursor
    /// on <paramref name="cursor"/>, or closes it.</summary>
    public void ShowList(IReadOnlyList<(string Name, string Help)>? entries, int cursor = 0, IReadOnlyList<Texture2D?>? icons = null)
    {
        _list = entries; _listCursor = cursor; _listIcons = icons;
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
            foreach (var run in _message) x = _art.Write(this, run.Text, x, MessageArea.Position.Y + 8, run.Colour == 1 ? Yellow : Colors.White);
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
                var colour = spells[i].Castable ? Colors.White : new Color(0.55f, 0.55f, 0.55f);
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
        if (_target != null)
        {
            _art.DrawWindow(this, TargetArea);
            _art.Write(this, _target, TargetArea.Position.X + 12, TargetArea.Position.Y + 7, Colors.White);
        }
        if (_help is { Count: > 0 })
        {
            _art.DrawWindow(this, HelpArea);
            int width = 0;
            foreach (var run in _help) width += _art.Measure(run.Text);
            int hx = _help.Count == 1 ? HelpArea.Position.X + Math.Max(8, (HelpArea.Size.X - width) / 2) : HelpArea.Position.X + 8;
            foreach (var run in _help) hx = _art.Write(this, run.Text, hx, HelpArea.Position.Y + 7, run.Colour == 1 ? Yellow : Colors.White);
        }
        if (_list is { } list)
        {
            _art.DrawWindow(this, CommandListArea);
            const int fits = 5;
            int first = Math.Max(0, Math.Min(_listCursor - fits / 2, list.Count - fits));
            for (int row = 0; row < fits && first + row < list.Count; row++)
            {
                int i = first + row;
                int y = CommandListTop + CommandListStep * row;
                if (i == _listCursor) DrawRect(new Rect2(CommandListArea.Position.X + 6, y - 1, CommandListArea.Size.X - 12, CommandListStep), new Color(1, 1, 1, 0.26f));
                int textX = CommandListLeft;
                if (_listIcons != null && i < _listIcons.Count && _listIcons[i] is { } icon)
                {
                    DrawTextureRect(icon, new Rect2(CommandListLeft, y, 10, 10), false);
                    textX += 12;
                }
                _art.Write(this, list[i].Name, textX, y, Colors.White);
            }
            DrawScrollArrows(CommandListArea, first > 0, first + fits < list.Count);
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
