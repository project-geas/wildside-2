// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// The battle's effects: the tasks an action's effect (battle step 20, 0x800B81EC) starts, drawn over the stage. An
/// action's effect number is its action record's +0x0E; its handler is table 0x800ECE6C[number ÷ 100] with the variant
/// number mod 100 (0x800B02C4, 0x800B0318). Handler 0 is in the executable; the others are the code of BTL/BATLOVR.BIN's
/// record 55 + number ÷ 100 (0x18000 bytes each: two data blocks, then the code the game loads to 0x801CB000; 0x8009F37C).
/// Read as the user's allowed last resort and written here independently, one effect at a time. The host calls
/// <see cref="Frame"/> once a game frame.
/// </summary>
/// <remarks>
/// <para><b>Rings</b> (the drawer 0x800C6B30). A fan of <c>segments</c> about a point, facing the screen, in two bands:
/// from the centre to 175/255 of the radius shaded from the inner colour to the middle one, then to the full radius
/// from a third colour to the rim's; each colour scaled by the fade (255 down). Its radius on screen is size × 510 over
/// a quarter of the depth; the battle's view is scaled by 2 (0x800BA454), so at the game's projection distance 256 that
/// is a world radius of size × 2040 / 512.</para>
/// <para><b>Sparks</b> (the drawer 0x800C7548). A triangle with its apex at the point and its base ±w across at h out,
/// turned by three angles; drawn as two bands, apex to half way (128/255) and half way to the base, shaded apex colour,
/// middle colour, base colour.</para>
/// <para>Both are semi-transparent gouraud primitives (code 0x3A); the blend is taken to be additive (inferred: the
/// colours fade to black at their edges).</para>
/// </remarks>
public partial class BattleEffects : Node2D
{
    /// <summary>The game's battle projection distance (0x8002E3A4) and its view's scale (0x800BA454), which the ring size
    /// is given against.</summary>
    public const float GameProjection = 256f, ViewScale = 2f;

    private abstract class Task
    {
        public Func<(int X, int Y, int Z)> Point = null!;
        /// <summary>One game frame; false when the task ends.</summary>
        public abstract bool Step();
    }

    private sealed class Ring : Task
    {
        public int Segments, Size, Grow, Fade = 255;
        public Color Inner, Middle, Outer, Rim;
        public override bool Step()
        {
            Size += Grow;
            Fade -= 15;
            return Fade > 0;
        }
    }

    private sealed class Spark : Task
    {
        public int Width = 80, Height = 64, A, B, C;
        public override bool Step()
        {
            A += 16; B += 16; C += 16;
            Width -= 4; Height += 4;
            return Width >= 0;
        }
    }

    private readonly List<Task> _tasks = new();
    private readonly Random _random = new();
    private Func<int, int, int, Vector2?> _project = null!;
    private Func<int, int, int, float> _scale = null!;

    /// <summary>Effects running.</summary>
    public int Running => _tasks.Count;

    public override void _Ready() => Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

    /// <summary>The stage's projection to the 320 by 240 screen and its pixels per unit at a point (24.8 fixed point).</summary>
    public void Setup(Func<int, int, int, Vector2?> project, Func<int, int, int, float> scale) { _project = project; _scale = scale; }

    /// <summary>
    /// Effect 0, an attack landing (0x800C95E8 when the target is hit, 0x800C9700): at the target's point 1 a blue
    /// shock ring (0x800C9344: 16 segments, black within, (64, 64, 128) at the rim, growing 3 a frame from nothing), a
    /// burst (0x800C942C: 32 segments, (255, 255, 0) to (255, 0, 0), size 32 shrinking 2 a frame) and twelve sparks
    /// (0x800C9234: (32, 32, 0) to (32, 0, 0) to black, their angles drawn at random); each ring fades by 15 a frame.
    /// </summary>
    public void Hit(Func<(int X, int Y, int Z)> point)
    {
        var black = new Color(0, 0, 0);
        _tasks.Add(new Ring { Point = point, Segments = 16, Size = 0, Grow = 3, Inner = black, Middle = black, Outer = black, Rim = Byte(64, 64, 128) });
        _tasks.Add(new Ring { Point = point, Segments = 32, Size = 32, Grow = -2, Inner = Byte(255, 255, 0), Middle = Byte(255, 0, 0), Outer = Byte(255, 0, 0), Rim = black });
        for (int i = 0; i < 12; i++)
            _tasks.Add(new Spark { Point = point, A = _random.Next() & 0xFFF, B = _random.Next() & 0xFFF, C = _random.Next() & 0xFFF });
    }

    private static Color Byte(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    /// <summary>One game frame: each effect steps on and is drawn.</summary>
    public void Frame()
    {
        for (int i = _tasks.Count - 1; i >= 0; i--)
            if (!_tasks[i].Step()) _tasks.RemoveAt(i);
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var task in _tasks)
        {
            var (x, y, z) = task.Point();
            if (_project(x << 8, y << 8, z << 8) is not { } centre) continue;
            float perUnit = _scale(x << 8, y << 8, z << 8);
            switch (task)
            {
                case Ring ring: DrawRing(ring, centre, ring.Size * 2040f / (GameProjection * ViewScale) * perUnit); break;
                case Spark spark: DrawSpark(spark, x, y, z); break;
            }
        }
    }

    private void DrawRing(Ring ring, Vector2 centre, float radius)
    {
        if (radius <= 0 || ring.Segments <= 0) return;
        float fade = ring.Fade / 255f;
        Color inner = ring.Inner * fade, middle = ring.Middle * fade, outer = ring.Outer * fade, rim = ring.Rim * fade;
        float bend = radius * 175f / 255f;
        for (int s = 0; s < ring.Segments; s++)
        {
            float a0 = s * MathF.Tau / ring.Segments, a1 = (s + 1) * MathF.Tau / ring.Segments;
            var d0 = new Vector2(MathF.Sin(a0), MathF.Cos(a0));
            var d1 = new Vector2(MathF.Sin(a1), MathF.Cos(a1));
            DrawPolygon([centre, centre + d0 * bend, centre + d1 * bend], [inner, middle, middle]);
            DrawPolygon([centre + d0 * bend, centre + d0 * radius, centre + d1 * radius, centre + d1 * bend], [outer, rim, rim, outer]);
        }
    }

    private void DrawSpark(Spark spark, int x, int y, int z)
    {
        // The triangle (0, 0, 0), (−w, 0, h), (w, 0, h), turned by the three angles and set at the point.
        var basis = Basis.FromEuler(new Vector3(spark.A, spark.B, spark.C) * (MathF.Tau / 4096));
        Vector3 left = basis * new Vector3(-spark.Width, 0, spark.Height), right = basis * new Vector3(spark.Width, 0, spark.Height);
        Vector2? Screen(Vector3 v) => _project((int)((x + v.X) * 256), (int)((y + v.Y) * 256), (int)((z + v.Z) * 256));
        if (Screen(Vector3.Zero) is not { } apex || Screen(left) is not { } l || Screen(right) is not { } r) return;
        Color top = Byte(32, 32, 0), middle = Byte(32, 0, 0), bottom = new(0, 0, 0);
        Vector2 ml = apex.Lerp(l, 128f / 255f), mr = apex.Lerp(r, 128f / 255f);
        DrawPolygon([apex, ml, mr], [top, middle, middle]);
        DrawPolygon([ml, l, r, mr], [middle, bottom, bottom, middle]);
    }
}
