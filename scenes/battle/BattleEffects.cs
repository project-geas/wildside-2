// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;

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

    /// <summary>
    /// An effect object showing an animated sprite (0x800B90E8, stepped by 0x800B8FD4, drawn by 0x800B91C8): the object's
    /// +0x112 is the sprite's scale (4096ths), +0x114 its colour (128 the texture as it is) and +0xE8 its turn. It moves
    /// by its velocity (32nds a frame) and acceleration, kept above the floor when <see cref="Floor"/>; each frame its
    /// scale, colour and turn step on, and it ends when a falling scale or colour goes below 0.
    /// </summary>
    private sealed class Sprite : Task
    {
        public BattleEffectData Data = null!;
        public IReadOnlyList<BattleSpriteFrame> Frames = null!;
        public int Frame, Left, Scale = 0x1000, ScaleStep, Colour = 0x80, ColourStep, Turn, TurnStep;
        /// <summary>Kept above the floor; or ended on reaching it.</summary>
        public bool Floor, EndsOnFloor, Once;
        /// <summary>The colour's three channels (128 each the texture as it is) when they differ.</summary>
        public (int R, int G, int B)? Tint;
        public (double X, double Y, double Z) At;
        public (int X, int Y, int Z) Velocity, Acceleration;
        public override bool Step()
        {
            Velocity = (Velocity.X + Acceleration.X, Velocity.Y + Acceleration.Y, Velocity.Z + Acceleration.Z);
            At = (At.X + (Velocity.X >> 5), At.Y + (Velocity.Y >> 5), At.Z + (Velocity.Z >> 5));
            if (Floor && At.Y > 0) At = (At.X, 0, At.Z);
            if (--Left <= 0 && Frames.Count > 0)
            {
                // A sprite that plays its sequence once (0x800C608C) ends as it reaches the last frame.
                if (Once && Frame + 1 >= Frames.Count) return false;
                Frame = (Frame + 1) % Frames.Count; Left = Frames[Frame].Duration;
            }
            Scale += ScaleStep; Colour += ColourStep; Turn += TurnStep;
            return Scale >= 0 && Colour >= 0 && !(EndsOnFloor && At.Y > 0);
        }
    }

    /// <summary>Flame's fireball (0x801CB0F0): along an arc from its start to its end in 40 steps, two a frame, each
    /// step leaving a trail sprite; at the end, <see cref="Arrive"/>.</summary>
    private sealed class Fireball : Task
    {
        public (int X, int Y, int Z) From, To;
        public int Steps;
        public Action<(int X, int Y, int Z)> Trail = null!;
        public Action Arrive = null!;
        public override bool Step()
        {
            for (int i = 0; i < 2; i++)
            {
                int x = From.X + (To.X - From.X) * Steps / 40, y = From.Y + (To.Y - From.Y) * Steps / 40, z = From.Z + (To.Z - From.Z) * Steps / 40;
                // The arc: up by sin(steps × 2048 / 40) × 200 / 8192, at most 100 half way.
                y -= (int)((Math.Sin(Steps * 2048 / 40 * Math.Tau / 4096) * 4096 * 200 + 0x1FFF) / 8192);
                Trail((x, y, z));
                if (Steps == 40) { Arrive(); return false; }
                Steps++;
            }
            return true;
        }
    }

    /// <summary>A flat ring in its own turned plane (the drawer 0x800C6154): segments about the centre in two bands
    /// between three fractions of the radius, shaded through three colours, each scaled by the fade.</summary>
    private sealed class Disc : Task
    {
        public int Segments, Radius, Grow, Fade = 255, FadeStep;
        public float[] Bands = [];
        public Color[] Colours = [];
        public Basis Turn;
        public override bool Step()
        {
            Radius += Grow;
            Fade -= FadeStep;
            return Fade >= 0;
        }
    }

    /// <summary>A model object (0x800C5C2C): an effect's model section at a place, turned (x, y, z angles) and scaled
    /// (4096ths, × the battle's model scale), its texture in the effect's video memory.</summary>
    private sealed class Model : Task
    {
        public List<BattleUnitPiece> Pieces = null!;
        public (double X, double Y, double Z) At;
        public (int X, int Y, int Z) Turn;
        public int Scale = 0x1000;
        public Func<Model, bool> Steps = _ => true;
        public override bool Step() => Steps(this);
    }

    /// <summary>Starts something over several frames: <see cref="Each"/> runs once a frame while <see cref="Frames"/> last.</summary>
    private sealed class Spawner : Task
    {
        public int Frames;
        public Action Each = null!;
        public override bool Step()
        {
            Each();
            return --Frames > 0;
        }
    }

    private readonly List<Task> _tasks = new();
    private readonly List<(BattleEffectData Data, int Clut, ImageTexture Texture)> _pages = new();
    private readonly Random _random = new();
    private Func<int, int, int, Vector2?> _project = null!;
    private Func<int, int, int, float> _scale = null!;

    /// <summary>Effects running, and whether a shot's rings are among them.</summary>
    public int Running => _tasks.Count;
    public bool Shooting => _tasks.Exists(t => t is Disc);
    public bool Burning => _tasks.Exists(t => t is Fireball);
    public bool Healing => _tasks.Exists(t => t is Sprite { Tint: not null });
    public bool Rocketing => _tasks.Exists(t => t is Model);

    public override void _Ready() => Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

    private Action<BattleEffectData> _upload = _ => { };
    private readonly List<BattleEffectData> _uploaded = new();

    /// <summary>The stage's projection to the 320 by 240 screen, its pixels per unit at a point (24.8 fixed point), and
    /// where an effect's video memory goes when one of its models is first shown.</summary>
    public void Setup(Func<int, int, int, Vector2?> project, Func<int, int, int, float> scale, Action<BattleEffectData> upload)
    {
        _project = project; _scale = scale; _upload = upload;
    }

    /// <summary>The effects' models as the stage draws them, added to its vertices and primitives (with the battle's
    /// model scale <paramref name="modelScale"/>).</summary>
    public void AddModels(List<RoomVertex> vertices, List<RoomPrimitive> primitives, double modelScale)
    {
        foreach (var task in _tasks)
        {
            if (task is not Model model) continue;
            var turn = Basis.FromEuler(new Vector3(model.Turn.X, model.Turn.Y, model.Turn.Z) * (MathF.Tau / 4096));
            float scale = (float)(model.Scale / 4096.0 * modelScale);
            foreach (var piece in model.Pieces)
            {
                int first = vertices.Count;
                foreach (var v in piece.Vertices)
                {
                    var p = turn * new Vector3(v.X, v.Y, v.Z) * scale;
                    vertices.Add(new RoomVertex((short)Math.Round(model.At.X + p.X), (short)Math.Round(model.At.Y + p.Y), (short)Math.Round(model.At.Z + p.Z), 0));
                }
                foreach (var primitive in piece.Primitives) primitives.Add(primitive.Shifted(first));
            }
        }
    }

    private void Uses(BattleEffectData data)
    {
        if (_uploaded.Contains(data)) return;
        _uploaded.Add(data);
        _upload(data);
    }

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

    /// <summary>
    /// Effect group 1, variant 0 (ShotWeapon; BATLOVR record 56, 0x801CBD88 at the act's firing key): at the target's
    /// point 1 seven smoke puffs a frame for four frames (0x801CB3C4 → 0x801CB2D8: sprite set 0, sequence 0, each set
    /// off within 50 of the point (0x800C7C94), falling at 48 and pulled up by 16 a frame, at a scale of 1 to 2 shrinking
    /// by 1/16 a frame) and
    /// three rings turned at random (0x801CB278 with 0x800C6154: 16 segments, radius 25 growing 12 a frame, the bands
    /// 127/255–175/255 and 175/255–1 shaded black, (127, 127, 0), (0, 0, 255), fading 16 a frame). The shot's camera
    /// (0x800C59BC) and the target's shake are not built here.
    /// </summary>
    public void Shot(BattleEffectData data, (int X, int Y, int Z) point)
    {
        var frames = data.Sequence(0, 0);
        _tasks.Add(new Spawner
        {
            Point = () => point,
            Frames = 4,
            Each = () =>
            {
                for (int i = 0; i < 7; i++)
                {
                    var offset = RandomOffset(50);
                    _tasks.Add(new Sprite
                    {
                        Point = () => point, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, Floor = true,
                        At = (point.X + offset.X, point.Y + offset.Y, point.Z + offset.Z), Velocity = (0, 0x30, 0), Acceleration = (0, -0x10, 0),
                        Scale = 0x1000 + (_random.Next() & 0xFFF), ScaleStep = -0x100,
                    });
                }
            },
        });
        for (int i = 0; i < 3; i++)
            _tasks.Add(new Disc
            {
                Point = () => point, Segments = 16, Radius = 25, Grow = 12, FadeStep = 16, Bands = [127 / 255f, 175 / 255f, 1f],
                Colours = [Byte(0, 0, 0), Byte(127, 127, 0), Byte(0, 0, 255)],
                Turn = Basis.FromEuler(new Vector3(_random.Next() & 0xFFF, _random.Next() & 0xFFF, _random.Next() & 0xFFF) * (MathF.Tau / 4096)),
            });
    }

    /// <summary>
    /// Effect group 4, variant 0 (Flame; BATLOVR record 59, 0x801CB684 at the cast's key): three fireballs ten frames
    /// apart (0x801CB434), from 120 above the caster to each target's point 1 in turn, leaving two fire sprites a frame
    /// (sprite set 1, sequence 0, turning 0x40, shrinking by 0x180 and darkening by 8 a frame; 0x801CB048); where one
    /// lands, twelve flames (set 0, sequence 0) stand on the floor round the target at its radius, darkening by 4 a frame
    /// (0x801CB000). The target's shake and the sounds are not built here.
    /// </summary>
    public void Flame(BattleEffectData data, (int X, int Y, int Z) caster, IReadOnlyList<((int X, int Y, int Z) Point, (int X, int Z) Place, int Radius)> targets)
    {
        var trail = data.Sequence(1, 0);
        var flames = data.Sequence(0, 0);
        int thrown = 0, frame = 0;
        _tasks.Add(new Spawner
        {
            Point = () => caster,
            Frames = 21,
            Each = () =>
            {
                if (frame++ % 10 != 0 || thrown >= 3 || targets.Count == 0) return;
                var (point, place, radius) = targets[thrown++ % targets.Count];
                _tasks.Add(new Fireball
                {
                    Point = () => point, From = (caster.X, caster.Y - 0x78, caster.Z), To = point,
                    Trail = at => _tasks.Add(new Sprite
                    {
                        Point = () => at, Data = data, Frames = trail, Left = trail.Count > 0 ? trail[0].Duration : 1, At = at,
                        ScaleStep = -0x180, ColourStep = -8, TurnStep = 0x40,
                    }),
                    Arrive = () =>
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            int a = i * 4096 / 12;
                            var at = (place.X + Math.Cos(a * Math.Tau / 4096) * radius, 0.0, place.Z + Math.Sin(a * Math.Tau / 4096) * radius);
                            _tasks.Add(new Sprite
                            {
                                Point = () => point, Data = data, Frames = flames, Left = flames.Count > 0 ? flames[0].Duration : 1, At = at, ColourStep = -4,
                            });
                        }
                    },
                });
            },
        });
    }

    /// <summary>
    /// Effect group 10, variant 0 (Heal; BATLOVR record 65, 0x801CC464 at the cast's key, per target 0x801CBD74): for 24
    /// frames three sparkles a frame (sprite set 0, sequence 0) set round the target at its radius and its height, a third
    /// of a turn apart and tinted (64, 64, 128), (128, 64, 64) and (64, 128, 64), the three turning by 0xAA a frame; each
    /// falls 1, 2, 3… a frame, shrinks from 0xAAA by 0x80 a frame and ends on reaching the floor. The screen's tint
    /// (0x9CCEC) and the sounds are not built here.
    /// </summary>
    public void Heal(BattleEffectData data, (int X, int Z) place, int height, int radius)
    {
        var frames = data.Sequence(0, 0);
        int angle = 0;
        (int, int, int)[] tints = [(0x40, 0x40, 0x80), (0x80, 0x40, 0x40), (0x40, 0x80, 0x40)];
        _tasks.Add(new Spawner
        {
            Point = () => (place.X, -height, place.Z),
            Frames = 24,
            Each = () =>
            {
                for (int k = 0; k < 3; k++)
                {
                    double a = (angle + k * 0x555) * Math.Tau / 4096;
                    var at = (place.X + Math.Cos(a) * radius, (double)-height, place.Z + Math.Sin(a) * radius);
                    _tasks.Add(new Sprite
                    {
                        Point = () => (place.X, 0, place.Z), Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, At = at,
                        Acceleration = (0, 32, 0), Scale = 0xAAA, ScaleStep = -0x80, EndsOnFloor = true, Tint = tints[k],
                    });
                }
                angle += 0xAA;
            },
        });
    }

    /// <summary>
    /// Effect group 2, variant 0 (Bazooka; BATLOVR record 57, 0x801CBEB0 at the act's firing key): a rocket (model section
    /// 0x10 at half scale, turned toward the target and rolling 0x40 a frame; 0x801CB5B8) from the shooter's point 1 (30
    /// out at its facing + 0x9C0, 40 up) to the target's point 1 at a step of 11, 12, 13… a frame, leaving two smoke
    /// sprites a frame within 15 of its path (sprite set 0, sequence 0 or 1, drifting up, played once; 0x800C608C); where
    /// it lands sixteen fire sprites burst out (0x801CB284: set 1, sequence 0, 20–25 out, moving out at that much in
    /// 32nds a frame and rising, a scale of 1–2 growing by 1/64 and a colour of 255 darkening by 8 a frame; 0x801CB188).
    /// Its cameras (0x800C59BC), the target's shake and the screen flash (0x801CB464) are not built here.
    /// </summary>
    public void Bazooka(BattleEffectData data, (int X, int Y, int Z) muzzle, (int X, int Y, int Z) target)
    {
        Uses(data);
        var smoke = new[] { data.Sequence(0, 0), data.Sequence(0, 1) };
        var fire = data.Sequence(1, 0);
        int step = 10;
        var last = ((double)muzzle.X, (double)muzzle.Y, (double)muzzle.Z);
        _tasks.Add(new Model
        {
            Point = () => target, Pieces = data.Model(0x10), At = last, Scale = 0x800,
            Steps = rocket =>
            {
                var (x, y, z) = rocket.At;
                double dx = target.X - x, dy = target.Y - y, dz = target.Z - z, away = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                step++;
                rocket.Turn = (0, ((int)Math.Round(Math.Atan2(dx, dz) * 4096 / Math.Tau) + 0x800) & 0xFFF, (rocket.Turn.Z + 0x40) & 0xFFF);
                var before = rocket.At;
                if (away > 0) rocket.At = (x + dx / away * step, y + dy / away * step, z + dz / away * step);
                // Two puffs of smoke: at the rocket and half way back, each within 15.
                foreach (var at in new[] { rocket.At, ((before.Item1 + rocket.At.X) / 2, (before.Item2 + rocket.At.Y) / 2, (before.Item3 + rocket.At.Z) / 2) })
                {
                    var frames = smoke[_random.Next() % 2];
                    _tasks.Add(new Sprite
                    {
                        Point = () => target, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, Once = true,
                        At = (at.Item1 + _random.Next() % 30 - 15, at.Item2 + _random.Next() % 30 - 15, at.Item3 + _random.Next() % 30 - 15),
                        Acceleration = (0, -2, 0),
                    });
                }
                if (away >= step) return true;
                for (int i = 0; i < 16; i++)
                {
                    var o = RandomOffset(25, 80);
                    _tasks.Add(new Sprite
                    {
                        Point = () => target, Data = data, Frames = fire, Left = fire.Count > 0 ? fire[0].Duration : 1,
                        At = (rocket.At.X + o.X, rocket.At.Y + o.Y, rocket.At.Z + o.Z), Velocity = o, Acceleration = (0, _random.Next() % 6 - 6, 0),
                        Scale = 0x1000 + (_random.Next() & 0xFFF), ScaleStep = 0x40, Colour = 0xFF, ColourStep = -8,
                    });
                }
                return false;
            },
        });
    }

    /// <summary>A point a random distance under <paramref name="reach"/> away in a random direction (0x800C7C94).</summary>
    private (int X, int Y, int Z) RandomOffset(int reach, int least = 0)
    {
        float length = reach * (least + _random.Next() % (100 - least)) / 100f;
        var v = Basis.FromEuler(new Vector3(_random.Next() & 0xFFF, _random.Next() & 0xFFF, _random.Next() & 0xFFF) * (MathF.Tau / 4096)) * new Vector3(0, 0, length);
        return ((int)v.X, (int)v.Y, (int)v.Z);
    }

    /// <summary>The effect's texture page in palette <paramref name="clut"/>, colour 0 clear.</summary>
    private ImageTexture PageOf(BattleEffectData data, int clut)
    {
        foreach (var (d, c, t) in _pages) if (ReferenceEquals(d, data) && c == clut) return t;
        var colours = data.Palette(clut);
        var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                ushort c = colours[(data.Texture[(y * 256 + x) / 2] >> (x % 2 * 4)) & 0xF];
                image.SetPixel(x, y, c == 0 ? new Color(0, 0, 0, 0) : new Color((c & 31) / 31f, (c >> 5 & 31) / 31f, (c >> 10 & 31) / 31f));
            }
        var texture = ImageTexture.CreateFromImage(image);
        _pages.Add((data, clut, texture));
        return texture;
    }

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
            if (task is Sprite sprite) { DrawSprite(sprite); continue; }
            if (task is Disc disc) { DrawDisc(disc); continue; }
            if (task is Spawner or Fireball or Model) continue;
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

    private void DrawSprite(Sprite sprite)
    {
        if (sprite.Frames.Count == 0) return;
        int x = (int)sprite.At.X, y = (int)sprite.At.Y, z = (int)sprite.At.Z;
        if (_project(x << 8, y << 8, z << 8) is not { } anchor) return;
        // A corner's sprite units are 2 world units at scale 4096 (the battle view's scale of 2 against the 256 projection).
        float size = 2 * _scale(x << 8, y << 8, z << 8) * Math.Max(0, sprite.Scale) / 4096f;
        float turn = sprite.Turn * MathF.Tau / 4096, cos = MathF.Cos(turn), sin = MathF.Sin(turn);
        float shade = Math.Clamp(sprite.Colour, 0, 255) / 128f;
        var colour = sprite.Tint is { } tint ? new Color(tint.R / 128f, tint.G / 128f, tint.B / 128f) : new Color(shade, shade, shade);
        foreach (var part in sprite.Frames[sprite.Frame].Parts)
        {
            var c = part.Corners;
            Vector2 Corner(int i)
            {
                float cx = c[2 * i], cy = c[2 * i + 1];
                return anchor + new Vector2(cx * cos - cy * sin, cx * sin + cy * cos) * size;
            }
            float u0 = part.U / 256f, v0 = part.V / 256f, u1 = (part.U + part.Width) / 256f, v1 = (part.V + part.Height) / 256f;
            DrawPolygon([Corner(0), Corner(1), Corner(3), Corner(2)], [colour, colour, colour, colour],
                [new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1)], PageOf(sprite.Data, part.Clut));
        }
    }

    private void DrawDisc(Disc disc)
    {
        var (x, y, z) = disc.Point();
        float fade = Math.Max(0, disc.Fade) / 255f;
        Vector2? At(float angle, float fraction)
        {
            var v = disc.Turn * new Vector3(MathF.Sin(angle) * disc.Radius * fraction, 0, MathF.Cos(angle) * disc.Radius * fraction);
            return _project((int)((x + v.X) * 256), (int)((y + v.Y) * 256), (int)((z + v.Z) * 256));
        }
        for (int s = 0; s < disc.Segments; s++)
        {
            float a0 = s * MathF.Tau / disc.Segments, a1 = (s + 1) * MathF.Tau / disc.Segments;
            for (int band = 0; band + 1 < disc.Bands.Length; band++)
            {
                if (At(a0, disc.Bands[band]) is not { } p0 || At(a0, disc.Bands[band + 1]) is not { } p1
                    || At(a1, disc.Bands[band + 1]) is not { } p2 || At(a1, disc.Bands[band]) is not { } p3) continue;
                Color inner = disc.Colours[band] * fade, outer = disc.Colours[band + 1] * fade;
                DrawPolygon([p0, p1, p2, p3], [inner, outer, outer, inner]);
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
