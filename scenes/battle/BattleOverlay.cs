// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// What the battle draws over its picture besides the command window, in the original screen's 320 by 240 layout: the
/// top message window, the target window with the arrow over the chosen enemy, and the damage numbers.
/// </summary>
/// <remarks>
/// <para><b>Measured on the footage</b> (longplay 535–558 s): the message window spans columns 8–311 and lines 13–42,
/// one line of white text with yellow numbers; the target window spans columns 131–297 and names the enemy with its
/// letter; a green arrow bobs over the target; a damage number is white outlined digits that bounce over the struck
/// fighter and go after about a second.</para>
/// <para>The spell window's gems and the cursor's row are drawn with plain shapes; their art is not decoded.</para>
/// <para><b>Not established.</b> The target window's lines (here 140–166, above the command window), the arrow's and the
/// numbers' exact art and motion: drawn here with the window font and plain shapes.</para>
/// </remarks>
public partial class BattleOverlay : Node2D
{
    public static readonly Rect2I MessageArea = new(8, 13, 304, 30), TargetArea = new(131, 140, 167, 27);
    /// <summary>The spell window over the command window's left part (footage, Lilka's prologue, longplay 4620 s: the
    /// spells one to a line, 12 lines apart from line 178, the cost right-aligned at column 150).</summary>
    public static readonly Rect2I SpellArea = new(0, 171, 154, 68);
    public const int SpellLineTop = 177, SpellLineStep = 12, SpellCostRight = 148;
    public const double NumberSeconds = 1.0;
    private static readonly Color Yellow = new(248 / 255f, 186 / 255f, 0), ArrowGreen = new(114 / 255f, 209 / 255f, 119 / 255f),
        Green = new(92 / 255f, 167 / 255f, 96 / 255f), Purple = new(160 / 255f, 90 / 255f, 200 / 255f);

    private WindowArt? _art;
    private IReadOnlyList<BattleTextRun>? _message;
    private string? _target;
    private Vector2? _arrow;
    private readonly List<(int Value, Vector2 At, double Age)> _numbers = new();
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
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void ShowMessage(IReadOnlyList<BattleTextRun>? message) { _message = message; QueueRedraw(); }

    private IReadOnlyList<(string Name, int Cost, bool Castable)>? _spells;
    private int _spellCursor;

    /// <summary>Opens the spell window on <paramref name="spells"/> (name, whole FP cost, whether the FP suffices) with
    /// the cursor on <paramref name="cursor"/>, or closes it.</summary>
    public void ShowSpells(IReadOnlyList<(string Name, int Cost, bool Castable)>? spells, int cursor = 0) { _spells = spells; _spellCursor = cursor; QueueRedraw(); }

    /// <summary>The spells the window lists (null when it is closed) and the line under the cursor.</summary>
    public IReadOnlyList<(string Name, int Cost, bool Castable)>? SpellLines => _spells;
    public int SpellCursor => _spellCursor;

    /// <summary>Opens the target window on <paramref name="name"/> with the arrow at <paramref name="arrow"/>, or closes it.</summary>
    public void ShowTarget(string? name, Vector2? arrow) { _target = name; _arrow = arrow; QueueRedraw(); }

    /// <summary>Starts a damage number of <paramref name="value"/> at <paramref name="at"/> (screen layout).</summary>
    public void AddNumber(int value, Vector2 at) { _numbers.Add((value, at, 0)); QueueRedraw(); }

    public override void _Process(double delta)
    {
        _time += delta;
        for (int i = _numbers.Count - 1; i >= 0; i--)
        {
            var number = _numbers[i];
            number.Age += delta;
            if (number.Age >= NumberSeconds) _numbers.RemoveAt(i); else _numbers[i] = number;
        }
        if (_numbers.Count > 0 || _arrow != null) QueueRedraw();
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
            for (int i = 0; i < spells.Count; i++)
            {
                int y = SpellLineTop + SpellLineStep * i;
                if (i == _spellCursor) DrawRect(new Rect2(SpellArea.Position.X + 6, y - 1, SpellArea.Size.X - 12, SpellLineStep), new Color(1, 1, 1, 0.18f));
                var colour = spells[i].Castable ? Colors.White : new Color(0.55f, 0.55f, 0.55f);
                DrawCircle(new Vector2(SpellArea.Position.X + 12, y + 5), 3, Purple);
                _art.Write(this, spells[i].Name, SpellArea.Position.X + 18, y, colour);
                string cost = spells[i].Cost.ToString(System.Globalization.CultureInfo.InvariantCulture);
                int costX = SpellCostRight - _art.Measure(cost);
                _art.Write(this, cost, costX, y, colour);
                _art.Write(this, "FP", costX - _art.Measure("FP") - 1, y, Green);
            }
        }
        if (_target != null)
        {
            _art.DrawWindow(this, TargetArea);
            _art.Write(this, _target, TargetArea.Position.X + 12, TargetArea.Position.Y + 7, Colors.White);
        }
        if (_arrow is { } arrow)
        {
            float bob = 3f * MathF.Sin((float)_time * 8f);
            var tip = arrow + new Vector2(0, bob);
            DrawPolygon([tip, tip + new Vector2(-6, -8), tip + new Vector2(6, -8)], [ArrowGreen, ArrowGreen, ArrowGreen]);
        }
        foreach (var (value, at, age) in _numbers)
        {
            string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float rise = age < 0.3 ? 10f * MathF.Sin((float)(age / 0.3 * Math.PI)) : 0f;
            int x = (int)at.X - _art.Measure(text) / 2, y = (int)(at.Y - rise);
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }) _art.Write(this, text, x + dx, y + dy, Colors.Black);
            _art.Write(this, text, x, y, Colors.White);
        }
    }
}
