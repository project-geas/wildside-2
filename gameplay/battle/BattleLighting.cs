// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// The battle's model lighting, as the game keeps it for the GTE (read from the executable as the user's allowed last
/// resort). Three light directions (0x801020C0 + 8n, 0x8009CE20), a colour for each (the light colour matrix's columns,
/// 4096 = 1, eased to a target over some frames by 0x8009CCEC(light, frames, r, g, b) and loaded each frame by
/// 0x8009CA30), an ambient colour (0x8009CD70, bytes, the GTE's back colour × 16) and a far colour with the depth cue's
/// near and far (0x8009CDB4). At a battle's start (0x800B8D80) the directions are zero but light 0's, (0x400, −0x64, 0)
/// (0x8009CA10); the ambient and light 0's colour are the stage's (its scenery section 0x22: bytes +0x10..+0x12 and
/// halfwords +0x14..+0x18), or (0x50, 0x50, 0x50) and 0x400 each when that section is the 4-byte default; the far colour
/// is (0x60, 0x60, 0x60), the cue from 0xA00 to 0xF00.
/// </summary>
/// <remarks>
/// The unit draw (0x800BBA28) puts the directions through the battle's view matrix and then the object's: the view
/// matrix is scaled × 2 (0x800BA454), so a direction meets the object's normals (4096 long) four times over, and light 0
/// acts as a unit vector. A flat lit triangle (kind 0) is lit by NCS: its colour is (ambient × 16 + Σ colour_i ×
/// max(0, 4 L_i·n)) ÷ 16 at its one normal, the primitive's own colour unused; a smooth one (kind 1) by NCDT with the
/// colour 0xD0 (0x800BC234): 0xD0 × that sum ÷ 4096 at each corner, then moved toward the far colour by the depth cue.
/// </remarks>
public sealed class BattleLighting
{
    public const int Lights = 3, SmoothColour = 0xD0;

    private readonly (double X, double Y, double Z)[] _directions = new (double, double, double)[Lights];
    private readonly (double R, double G, double B)[] _colours = new (double, double, double)[Lights];
    private readonly (double R, double G, double B)[] _from = new (double, double, double)[Lights], _to = new (double, double, double)[Lights];
    private readonly int[] _frame = new int[Lights], _frames = new int[Lights];

    public (int R, int G, int B) Ambient { get; set; } = (0x50, 0x50, 0x50);
    public (int R, int G, int B) FarColour { get; set; } = (0x60, 0x60, 0x60);
    public int FogNear { get; set; } = 0xA00;
    public int FogFar { get; set; } = 0xF00;

    /// <summary>A battle's lighting from its stage's scenery section 0x22 (<paramref name="section"/>; 4 bytes: the default).</summary>
    public static BattleLighting ForStage(ReadOnlySpan<byte> section)
    {
        var light = new BattleLighting();
        light._directions[0] = (0x400, -0x64, 0);
        double c = 0x400;
        (double, double, double) zero = (0, 0, 0);
        if (section.Length >= 0x1A)
        {
            light.Ambient = (section[0x10], section[0x11], section[0x12]);
            light._colours[0] = (BitConverter.ToInt16(section[0x14..]), BitConverter.ToInt16(section[0x16..]), BitConverter.ToInt16(section[0x18..]));
        }
        else light._colours[0] = (c, c, c);
        for (int i = 0; i < Lights; i++) { light._from[i] = light._to[i] = light._colours[i]; if (i > 0) light._colours[i] = zero; }
        return light;
    }

    /// <summary>Light <paramref name="light"/>'s direction (0x8009CE20's vector, world units).</summary>
    public void Direct(int light, double x, double y, double z) => _directions[light] = (x, y, z);

        /// <summary>Light <paramref name="light"/>'s colour now (4096 = 1) and its direction, as the draw reads them.</summary>
        public (int R, int G, int B) Colour(int light) => ((int)_colours[light].R, (int)_colours[light].G, (int)_colours[light].B);

        /// <summary>Light <paramref name="light"/>'s direction now (world units).</summary>
        public (double X, double Y, double Z) Direction(int light) => _directions[light];

    /// <summary>0x8009CCEC: light <paramref name="light"/>'s colour eases to (r, g, b) (4096 = 1) over <paramref name="frames"/> frames (at least 1).</summary>
    public void Ease(int light, int frames, int r, int g, int b)
    {
        _from[light] = _colours[light];
        _to[light] = (r, g, b);
        _frames[light] = Math.Max(1, frames);
        _frame[light] = 0;
    }

    /// <summary>One frame of the eases (0x8009CA30: from + (to − from) × frame ÷ frames).</summary>
    public void Step()
    {
        for (int i = 0; i < Lights; i++)
        {
            if (_frame[i] >= _frames[i]) { _colours[i] = _to[i]; continue; }
            _frame[i]++;
            double f = (double)_frame[i] / _frames[i];
            _colours[i] = (_from[i].R + (_to[i].R - _from[i].R) * f, _from[i].G + (_to[i].G - _from[i].G) * f, _from[i].B + (_to[i].B - _from[i].B) * f);
        }
    }

    /// <summary>The light sum at a world normal (unit length): ambient × 16 + Σ colour × max(0, 4 L·n) ÷ 4096, per channel.</summary>
    private (double R, double G, double B) Sum((double X, double Y, double Z) n)
    {
        double r = Ambient.R * 16, g = Ambient.G * 16, b = Ambient.B * 16;
        for (int i = 0; i < Lights; i++)
        {
            var (lx, ly, lz) = _directions[i];
            double ir = Math.Clamp(4 * (lx * n.X + ly * n.Y + lz * n.Z), 0, 0x7FFF);
            r += _colours[i].R * ir / 4096; g += _colours[i].G * ir / 4096; b += _colours[i].B * ir / 4096;
        }
        return (r, g, b);
    }

    private static byte Byte(double v) => (byte)Math.Clamp((int)v, 0, 255);

    /// <summary>A flat lit triangle's colour (NCS).</summary>
    public (byte R, byte G, byte B) Flat((double X, double Y, double Z) normal)
    {
        var (r, g, b) = Sum(normal);
        return (Byte(r / 16), Byte(g / 16), Byte(b / 16));
    }

    /// <summary>A smooth lit corner's colour (NCDT): 0xD0 × the sum ÷ 4096, then toward the far colour by the depth cue at
    /// screen depth <paramref name="depth"/> (0 at <see cref="FogNear"/>, 1 at <see cref="FogFar"/>, linear in 1 ÷ depth
    /// as the GTE's DQA/DQB make it).</summary>
    public (byte R, byte G, byte B) Smooth((double X, double Y, double Z) normal, double depth)
    {
        var (r, g, b) = Sum(normal);
        r = SmoothColour * r / 4096; g = SmoothColour * g / 4096; b = SmoothColour * b / 4096;
        double f = depth <= FogNear ? 0 : depth >= FogFar ? 1 : (1.0 / FogNear - 1.0 / depth) / (1.0 / FogNear - 1.0 / FogFar);
        return (Byte(r + (FarColour.R - r) * f), Byte(g + (FarColour.G - g) * f), Byte(b + (FarColour.B - b) * f));
    }

    /// <summary>
    /// <summary>
    /// The light matrix the retail loads into the GTE (0xE200), as the draw sees it: each light's colour times the
    /// light's own direction against the surface's normal.
    /// </summary>
    /// <remarks>The retail builds the matrix at 0x8009CB00 and 0x8009CBE0: each light's colour, less the ambient's,
    /// times the direction's component, over the ease's frames, and the three lights' sums and the ambient's make the
    /// nine registers the GTE's light matrix holds (0x8009CCC4 and 0x8009CCD4). The GTE multiplies a primitive's colour
    /// by that matrix against its normal, so the strike's light 1 (four times red and once green, its direction the
    /// target's own point) tints the flash's picture red.</remarks>
    /// <param name="normal">The primitive's own normal, a unit vector.</param>
    public (double R, double G, double B) Matrix((double X, double Y, double Z) normal)
    {
        // The GTE's light matrix holds the lights' own contributions (the ambient is the GTE's back colour, the
        // colour behind the picture, not a multiplier of a primitive's colour): each light's colour times its
        // direction's own component against the normal, the three lights' sums making the nine registers. The
        // matrix is then applied to a primitive's colour, so a surface facing the light takes the light's own
        // strength and one facing away from it takes none.
        double r = 0, g = 0, b = 0;
        for (int i = 0; i < Lights; i++)
        {
            var (lx, ly, lz) = _directions[i];
            var (cr, cg, cb) = _colours[i];
            // The direction's own components are the light's direction (the retail's matrix is the colour's times
            // the direction's), and the sign takes the side the light is on.
            double dot = lx * normal.X + ly * normal.Y + lz * normal.Z;
            r += cr * dot / 4096;
            g += cg * dot / 4096;
            b += cb * dot / 4096;
        }
        return (r / 4096, g / 4096, b / 4096);
    }
}
