// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// System's Call on screen: the communicator's scope, a green trace running across the screen that leaps as the caller's
/// words print, with a green glow at the screen's sides. UTIL.OVR's mode-10 module (its system screen's handlers at
/// 0x8017A3F0: setup 0x801798D0, a frame 0x80179C0C, the draw 0x80179F0C), read as the user's allowed last resort and
/// written here independently. The host calls <see cref="Frame"/> once a game frame.
/// </summary>
/// <remarks>
/// <para><b>Trace</b> (0x80179F0C). Sixty bars of (x, h), the first forty laid at x 0, 8, … 312 with no height and the
/// rest idle (x −8, 0x80179B5C). Each frame a new bar starts at x 0 in the first idle place (0x80179ECC) with the height
/// three times the characters the message window printed that frame (0x800F691C, counted by the printer 0x8007B640);
/// when none printed, one frame in eight (a draw of 7 in 8) gives a blip of 2 × (a draw mod 8), else none. Each bar
/// is three lines about y 126: (x, 126) to (x + 2, 126 − h), to (x + 6, 126 + h), to (x + 8, 126); it then moves 8 to
/// the right and goes idle at x 320.</para>
/// <para><b>Glow</b> (0x801798D0). Two shaded quads from line 28 to line 224, moved by ScreenLocation: x 0–96 green at
/// its left edge and black at its right, x 224–320 the other way about.</para>
/// <para><b>Colour.</b> Every green is (0, level ÷ 4, 0), the level starting at 0 as the screen opens and rising by 16 a
/// frame while under 256. The lines and quads are drawn opaque, as their codes say (0x40, 0x38); the module's draw mode
/// (0x80179B1C) asks for dithering, which the shaded quads use (its additive blend rule has no semi-transparent
/// primitive to act on). Not compared with footage.</para>
/// <para><b>When.</b> The module draws while its screen is open (its window +0x00 = 3); here: while the call's program
/// runs (inferred to match).</para>
/// </remarks>
public partial class CommunicatorView : Node2D
{
    public const int Bars = 60, Laid = 40, BarStep = 8, Middle = 126, Width = 320, LevelStep = 16, LevelTop = 256;
    public const int GlowTop = 28, GlowBottom = 224, GlowWidth = 96;

    private readonly (int X, int Height)[] _bars = new (int, int)[Bars], _shown = new (int, int)[Bars];
    private readonly Random _random = new();
    private int _level, _shownLevel;
    private Vector2I _offset;

    /// <summary>The level now (green = level ÷ 4) and the bars, for checks.</summary>
    public int Level => _level;
    public ReadOnlySpan<(int X, int Height)> Trace => _shown;

    public override void _Ready()
    {
        Scale = new Vector2(2, 2);
        Visible = false;
    }

    /// <summary>The screen opening (0x801798D0, 0x80179B5C).</summary>
    public void Open()
    {
        for (int i = 0; i < Bars; i++) _bars[i] = (i < Laid ? i * BarStep : -BarStep, 0);
        _bars.CopyTo(_shown, 0);
        _level = _shownLevel = 0;
        Visible = true;
    }

    public void Close() => Visible = false;

    /// <summary>One game frame while the call runs: the characters printed this frame and the ScreenLocation offset.</summary>
    public void Frame(int printed, Vector2I offset)
    {
        if (!Visible) return;
        _offset = offset;
        int height;
        if (printed > 0) height = printed * 3;
        else height = _random.Next() % 8 == 7 ? _random.Next() % 8 * 2 : 0;
        for (int i = 0; i < Bars; i++)
            if (_bars[i].X == -BarStep) { _bars[i] = (0, height); break; }
        // The frame is drawn as it stands; then each bar moves on 8, idle past the screen, and the level rises while
        // under 256.
        _bars.CopyTo(_shown, 0);
        _shownLevel = _level;
        for (int i = 0; i < Bars; i++)
        {
            if (_bars[i].X < 0) continue;
            int x = _bars[i].X + BarStep;
            _bars[i] = (x >= Width ? -BarStep : x, _bars[i].Height);
        }
        if (_level < LevelTop) _level += LevelStep;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var green = new Color(0, _shownLevel / 4 / 255f, 0);
        foreach (var (x, h) in _shown)
        {
            if (x < 0) continue;
            DrawLine(new Vector2(x, Middle), new Vector2(x + 2, Middle - h), green);
            DrawLine(new Vector2(x + 2, Middle - h), new Vector2(x + 6, Middle + h), green);
            DrawLine(new Vector2(x + 6, Middle + h), new Vector2(x + 8, Middle), green);
        }
        float top = _offset.Y + GlowTop, bottom = _offset.Y + GlowBottom;
        DrawPolygon([new(_offset.X, top), new(_offset.X + GlowWidth, top), new(_offset.X + GlowWidth, bottom), new(_offset.X, bottom)],
            [green, Colors.Black, Colors.Black, green]);
        float right = _offset.X + Width - GlowWidth;
        DrawPolygon([new(right, top), new(right + GlowWidth, top), new(right + GlowWidth, bottom), new(right, bottom)],
            [Colors.Black, green, green, Colors.Black]);
    }
}
