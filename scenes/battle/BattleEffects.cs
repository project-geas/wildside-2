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
/// the point's depth (the depth in world units, the GTE's own register shifted right by two). Measured against the
/// footage of [[vault:v1:2e7eb5e2-19b4-45c6-b8c9-32703d9a7090]] L (the longplay at 1453.8 s, where the shock ring stands as a pale disc about 110 of the
/// screen's pixels across): at the depth there (about 490) the retail's radius of size × 510 over the depth is the
/// hundred pixels the footage shows, where twice that rule filled the whole screen.</para>
/// <para><b>Sparks</b> (the drawer 0x800C7548). A triangle with its apex at the point and its base ±w across at h out,
/// turned by three angles; drawn as two bands, apex to half way (128/255) and half way to the base, shaded apex colour,
/// middle colour, base colour.</para>
/// <para>Both are semi-transparent gouraud primitives (code 0x3A) without a page of their own, sorted among the others
/// by depth, so they blend by the mode of the page the GPU last took: every textured primitive of every stage and unit
/// (73,481 and 132,298) and the effects' page 0x2D are in mode 1, so they add.</para>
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
        public int Segments, Size, Grow, Fade = 255, FadeStep = 15;
        public Color Inner, Middle, Outer, Rim;
        public override bool Step()
        {
            Size += Grow;
            Fade -= FadeStep;
            return Fade > 0;
        }
    }

    private sealed class Spark : Task
    {
        public int Width = 80, Height = 64, Change = 4, A, B, C;
        public override bool Step()
        {
            A += 16; B += 16; C += 16;
            Width -= Change; Height += Change;
            return Width >= 0;
        }
    }

    /// <summary>A hit's sizes: the shock ring's growth a frame, the burst's size, segments and shrinking a frame, the
    /// sparks' width and height and their change a frame, and how many sparks there are. The shock ring itself has
    /// sixteen segments and starts at nothing (0x800C9344).</summary>
    public readonly record struct HitStyle(int RingGrowth, int BurstSize, int BurstSegments, int BurstShrink,
        int SparkWidth, int SparkHeight, int SparkChange, int Sparks = 12);

    /// <summary>Effect 0's (0x800C9344, 0x800C942C, 0x800C9234).</summary>
    public static readonly HitStyle Strike = new(3, 32, 32, 2, 80, 64, 4);

    /// <summary>11400 (group 114, BATLOVR record 169: 0x801CB070, 0x801CB180/0x801CB134, 0x801CB268/0x801CB21C): effect
    /// 0's hit with sixteen-segment rings. At the user's signal key it queues the hurt (command kind 8) on a struck
    /// target, or 8 keys before it the side hop (kind 12) on one it missed (0x801CB3E0: +0x7D4 bit 0x10000000).</summary>
    public static readonly HitStyle Blow = new(3, 32, 16, 2, 80, 64, 4);

    /// <summary>Barghest's 3300 (group 33, BATLOVR record 88: 0x801CB2DC/0x801CB348, 0x801CB3F0/0x801CB458, 0x801CB500/0x801CB59C).</summary>
    public static readonly HitStyle Maul = new(6, 64, 100, 4, 160, 128, 8);

    /// <summary>
    /// Kalivos's claws (groups 37 and 59, the same program with the act key 14 or 19): the **flash** is the effect's own
    /// pictures, not a ring of primitives. The record holds two sprite sets of 64 by 64 squares on the effect's own
    /// texture page (0x2D, at x 832) -- the burst in the first set and the shock ring in the second, each eight frames
    /// (a small bright starburst, then the ring widening and brightening) -- and no model at all (the sections 16 and
    /// 17 are empty stubs). The retail draws them as sprite tasks (0x801CC530): three from the pool (0x8009E5BC) with
    /// the effect's texture and colour table, each given the target's model point 1 (0x800A2358 with the node 1) and
    /// the caster's own scale (the caster's record at +0xAE plus the cast table's index, 0x801CC8A8; the cast table
    /// stands at 0x801CCB1C: the unit 331, the index 0 and the key 19 or 14).
    /// </summary>
    /// <remarks><b>The sprite's size on the screen.</b> The retail's own rule (0x800B93BC and 0x800B9474, read from
    /// the executable): the part's corner (a halfword, the sprite's own half-width in sprite units) times the task's
    /// scale (the task's +0x112, in 4096ths) over twelve, gives the sprite unit's size in world units; the world
    /// unit then takes the projection over the depth, so a sprite unit takes the scale over sixteen times the pixels
    /// a world unit takes. The claw's burst has the corners +-32 (the disc's own) and the task starts at the scale
    /// 4096 (0x1000, the task's +0x112 set by 0x8009E528), so its unit is 32 world units and the burst stands
    /// 32 x 32 x 256 over the depth across: at the depth of the Kalivos's arena (about 490) that is the 1070 pixels
    /// the footage's own picture shows, the burst's rays across the whole screen.
    ///
    /// The footage's flash at 1455.45 s is the burst's own pictures: the bright core about forty pixels across, the
    /// orange-red spreading out to four hundred, and the dark room in the corners beyond. The room's own floor
    /// reads (74, 62, 28) before the strike and the HUD's lettering (232, 232, 227) stays white under it, so the
    /// flash is drawn over the picture and the window's own text is not tinted by it.</remarks>
    public void Claw(BattleEffectData data, Func<(int X, int Y, int Z)> target, BattleLighting? light = null,
        Action? screenColour = null)
    {
        var burst = data.Sequence(0, 0);
        var ring = data.Sequence(1, 0);
        // The flash's own size is the sprite's: the retail's task starts at the scale 4096 (0x1000, the task's +0x112
        // set by 0x8009E528) and the sprite drawer sizes it against the depth (0x800B9474: the corner times the
        // scale over twelve, then the projection over the depth), so a sprite unit takes the scale over sixteen times
        // the pixels a world unit takes. The flash's own corners are thirty-two units (the part's own, from the
        // disc), so the picture stands about a thousand pixels of the screen across, which is the footage's.
        const int Scale = 0x1000;
        _tasks.Add(new Sprite
        {
            Point = target, Data = data, Frames = burst, Left = burst.Count > 0 ? burst[0].Duration : 1,
            At = target(), Scale = Scale, Once = true, Blended = true, Follows = target,
        });
        _tasks.Add(new Sprite
        {
            Point = target, Data = data, Frames = ring, Left = ring.Count > 0 ? ring[0].Duration : 1,
            At = target(), Scale = Scale, Once = true, Blended = true, Follows = target,
        });
        // And the sixteen sparks (0x801CC474: sixteen of them, each with three numbers from the game's own
        // generator for its angles, 80 wide and 64 high).
        for (int i = 0; i < 16; i++)
            _tasks.Add(new Spark
            {
                Point = target, Width = 80, Height = 64, Change = 4,
                A = _random() & 0xFFF, B = _random() & 0xFFF, C = _random() & 0xFFF,
            });
        // And the arena washes red: the effect's own handler sets light 1 to the target's point and eases it to
        // four times red over one frame, each frame the effect runs.
        if (light != null)
            _tasks.Add(new Light { Point = target, Lit = light });
        // And the picture takes the screen colour the effect's program sets (0x801CC6EC: the red 128, the green 128
        // and the blue 32), which the retail's drawing area colour draws the whole picture toward.
        if (screenColour != null)
            _tasks.Add(new Spawner { Point = target, Frames = 1, Each = screenColour });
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
        /// <summary>An effect's own motion in place of the velocity's (false: the sprite ends); and whether the
        /// animation steps only three frames in four (a draw of <c>rand &amp; 3</c> not 0), and whether it is hidden.</summary>
        public Func<Sprite, bool>? Path;
        public bool Fitful, Hidden;
        /// <summary>The sprite is drawn semi-transparently (the retail's semi-transparent primitive, 0x800B9334).</summary>
        public bool Blended;
        public Func<int>? Dice;
        public (double X, double Y, double Z) At;
        /// <summary>
        /// The place the sprite is put each frame: the retail places its effect's sprites on the target's own point
        /// every frame it runs (0x800B705C, the target's model point by 0x800A2358), so the sprite follows the target
        /// as it moves. A sprite with no place of its own keeps where it was put.
        /// </summary>
        public Func<(int X, int Y, int Z)>? Follows;
        public (int X, int Y, int Z) Velocity, Acceleration;
        public override bool Step()
        {
            if (Path != null)
            {
                if (!Path(this)) return false;
                if (!Hidden && (!Fitful || (Dice!() & 3) != 0) && --Left <= 0 && Frames.Count > 0) { Frame = (Frame + 1) % Frames.Count; Left = Frames[Frame].Duration; }
                return true;
            }
            if (Follows is { } place)
            {
                var (x, y, z) = place();
                At = (x, y, z);
            }
            Move(ref At, ref Velocity, Acceleration);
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
        /// <summary>The height's own scale (4096ths) when it differs from <see cref="Scale"/> (0: the same).</summary>
        public int ScaleY;
        /// <summary>A motion the model plays, looping (0x800BB108), its key now, and whether it is shown.</summary>
        public BattleMotion? Motion;
        public int Key;
        public bool Hidden;
        /// <summary>The object's speed (32nds a frame) and acceleration; the place moves by the speed over 32 and,
        /// when <see cref="Bounces"/>, the object bounces on the floor (the retail's object motion, 0x800C7AD0).</summary>
        public (int X, int Y, int Z) Velocity, Acceleration;
        /// <summary>Whether the object bounces on the floor (0x800C7AD0; the sprite motion 0x800C608C does not).</summary>
        public bool Bounces;
        public Func<Model, bool> Steps = _ => true;
        public override bool Step()
        {
            if (!Steps(this)) return false;
            Move(ref At, ref Velocity, Acceleration);
            if (Bounces) Bounce(ref At, ref Velocity);
            return true;
        }
    }

    /// <summary>Barghest's 3000 (see <see cref="Whirl"/>): its clock.</summary>
    private sealed class Whirlwind : Task
    {
        public BattleEffectData Data = null!;
        public int Clock;
        public override bool Step() => ++Clock < 60;
    }


    /// <summary>A jagged arc between two points, its six inner nodes thrown out afresh each frame (see <see cref="Lightning"/>).</summary>
    private sealed class Arc : Task
    {
        /// <summary>Where the trail's curve runs this frame (its centre and spread, or from one end to the other), null to stop growing.</summary>
        public Func<((int X, int Y, int Z) From, (int X, int Y, int Z) To)?> Ends = null!;
        public BattleEffectData Data = null!;
        public int Width, Frames, Age, Clut = 0x7A40, CellWidth = 32, CellHeight = 28;
        public (int U, int V)[] Cells = [];
        /// <summary>The trail (0x801CB350; at most 72 nodes, the oldest dropped): each node's place, its width (0x100 less
        /// 0x40 a frame) and brightness (8 less 1 a frame), and its number for the cell it takes.</summary>
        public readonly List<(double X, double Y, double Z, int Width, int Bright, int Number)> Nodes = new();
        public int Count;
        /// <summary>The last curve's end, an offset from its base.</summary>
        public (int X, int Y, int Z) End;
        public override bool Step()
        {
            for (int i = Nodes.Count - 1; i >= 0; i--)
            {
                var n = Nodes[i];
                Nodes[i] = n with { Width = Math.Max(0, n.Width - 0x40), Bright = Math.Max(0, n.Bright - 1) };
            }
            return ++Age < Frames;
        }
    }

    /// <summary>Lock On's head-up panel (see <see cref="LockOn"/>).</summary>
    private sealed class Sight : Task
    {
        public int Variant;
        public Func<(double X, double Y, double Z)> Eye = null!;
        /// <summary>Whether the camera has arrived (battle flag 0x23), and what happens when a target is locked.</summary>
        public Func<bool> Settled = () => true;
        public Action? Locked;
        public Func<long> Clock = () => 0;
        /// <summary>0x801CB660's state: the phase (+0x54: 0 SEARCH, 1 LOCK, 2 FIRE!), its count (+0x50) and the fade (+0x5C).</summary>
        public int Phase, Count, FadeCount = -6;
        public override bool Step()
        {
            int count = ++Count;
            bool alive = true;
            if (Phase == 0) { if (Settled()) { Phase = 1; Count = 0; } }
            else if (Phase == 1) { if (count >= 17) { Locked?.Invoke(); Phase = 2; Count = 0; } }
            else if (count >= 17) alive = false;
            if (FadeCount < 6) FadeCount++;
            return alive;
        }
        public int Fade => Math.Max(0, FadeCount);
    }

    /// <summary>Vortex's funnel (see <see cref="Vortex"/>).</summary>
    private sealed class Funnel : Task
    {
        public BattleEffectData Data = null!;
        public (double X, double Z) At;
        public int Grow, Age, Clock;
        public Func<Funnel, bool> Steps = _ => true;
        public override bool Step() => Steps(this);
    }

    /// <summary>Aqua's 16-by-7 water sheet (see <see cref="Aqua"/>).</summary>
    private sealed class WaterSheet : Task
    {
        public BattleEffectData Data = null!;
        public (int X, int Z) At;
        public int BaseRadius, Clock;
        public override bool Step() => ++Clock < 80;
    }

    /// <summary>
    /// The battle's light as an effect's own doing (0x800C9840 through 0x800C9880): each frame the effect's handler
    /// runs, light 1's direction is set to the target's own model point 1 and the light eases to four times red and
    /// once green over one frame -- the wash the footage holds over the whole arena at the claw's strike.
    /// </summary>
    private sealed class Light : Task
    {
        public BattleLighting Lit = null!;
        public int Frames;
        public override bool Step()
        {
            var (x, y, z) = Point();
            Lit.Direct(1, x, y, z);
            Lit.Ease(1, 1, 0x4000, 0x1000, 0);
            return ++Frames < 17;
        }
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

    /// <summary>
    /// Kalivos's beam (group 36, the actor 0x801CBEB4): its clock, the hundred sprites along the line and the eight
    /// points of the line itself. The sprites stand on the points in turn and are hidden from the twentieth frame
    /// (the slot's flag at +0x10 is cleared then, 0x801CC074). The hundred sprites are the executable's hundred entries
    /// (the table at 0x801CCB24, the entries 68 bytes each), which the line's own primitive is drawn at.
    /// </summary>
    private sealed class Beamline : Task
    {
        public (double X, double Y, double Z)[] Points = [];
        public IReadOnlyList<Sprite> Sprites = [];
        /// <summary>The screen's light, sounds and hurt, and the effect's burst at the target.</summary>
        public Action<int>? Phase, Burst;
        public int Clock;
        /// <summary>Whether the beam's own sprites are shown (they are from the twentieth frame no more).</summary>
        public bool Lit => Clock < 20;
        public override bool Step()
        {
            Phase?.Invoke(Clock);
            Burst?.Invoke(Clock);
            foreach (var sprite in Sprites) sprite.Hidden = !Lit;
            return ++Clock < 40;
        }
    }

    private readonly List<Task> _tasks = new();
    private readonly List<(BattleEffectData Data, int Clut, bool Blended, ImageTexture Texture)> _pages = new();
    /// <summary>
    /// The effects' own numbers. The game's one generator serves every draw in the game, so the effects draw from
    /// it too and not from a generator of their own: the retail's effects and the retail's rules share the one seed.
    /// </summary>
    private Func<int> _random = () => 0;
    private Func<int, int, int, Vector2?> _project = null!;
    private Func<int, int, int, float> _scale = null!;
    /// <summary>The battle's light, which the retail's effect sprites are drawn through (the GTE's light matrix,
    /// 0xE200): the claw's flash, drawn with it, takes the strike's four times red light.</summary>
    private BattleLighting? _lighting;
    /// <summary>The camera's place, which the sprite's normal faces (the light's contribution to it).</summary>
    private Func<(double X, double Y, double Z)> _cameraPlace = () => (0, 0, 0);

    /// <summary>Effects running.</summary>
    public int Running => _tasks.Count;

    public override void _Ready()
    {
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        // The semi-transparent pass: a separate node over the same place, with the blend the PlayStation's
        // semi-transparent primitive uses (the texture mode 0x2C: the texture is added at half its own strength).
        var blended = new Blended { Name = "Blended", Effects = this };
        blended.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        AddChild(blended);
    }

    /// <summary>
    /// The effects' semi-transparent pass: the retail draws a sprite whose part carries the semi-transparent mark
    /// (the colour table's top bit) as a **semi-transparent primitive** (the drawer 0x800B91C8 takes the other path
    /// at 0x800B9334), which the PlayStation draws as the texture mode 0x2C: the texture is added to the picture at
    /// half its own strength, and the primitive is not lit (the GTE's light matrix is the textured mode's). The
    /// claw's flash is such a sprite: the disc's own cool colours (the burst's core is the colour 15, 248, 248, 248)
    /// over the brown arena read warm, which is the footage's red-orange wash.
    /// </summary>
    private partial class Blended : Node2D
    {
        public BattleEffects Effects = null!;
        public override void _Draw()
        {
            Effects.DrawBlended(this);
        }
    }

    private Action<BattleEffectData> _upload = _ => { };
    private readonly List<BattleEffectData> _uploaded = new();

    /// <summary>The stage's projection to the 320 by 240 screen, its pixels per unit at a point (24.8 fixed point), and
    /// where an effect's video memory goes when one of its models is first shown.</summary>
    /// <param name="lighting">The battle's light, which the effect's sprites are drawn through (the GTE's light
    /// matrix, 0xE200); null leaves them as their own colours.</param>
    /// <param name="cameraPlace">Where the camera stands, which the sprite's normal faces.</param>
    public void Setup(Func<int, int, int, Vector2?> project, Func<int, int, int, float> scale, Action<BattleEffectData> upload,
        Func<int> random, BattleLighting? lighting = null, Func<(double X, double Y, double Z)> cameraPlace = null!)
    {
        _project = project; _scale = scale; _upload = upload; _random = random;
        _lighting = lighting; _cameraPlace = cameraPlace ?? (() => (0, 0, 0));
    }

    /// <summary>The effects' models as the stage draws them, added to its vertices and primitives (with the battle's
    /// model scale <paramref name="modelScale"/>), lit as the units are (the game draws them with the same routine,
    /// 0x800C5C2C through 0x800BC1B0).</summary>
    public void AddModels(List<RoomVertex> vertices, List<RoomPrimitive> primitives, double modelScale, BattleLighting? light = null)
    {
        foreach (var task in _tasks)
        {
            if (task is not Model model || model.Hidden) continue;
            if (model.Motion is { } motion)
            {
                motion.Pose(model.Pieces, (int)model.At.X, (int)model.At.Y, (int)model.At.Z, model.Turn.Y, vertices, primitives, model.Scale / 4096.0 * modelScale, model.Key % motion.Keys, light);
                continue;
            }
            var turn = Basis.FromEuler(new Vector3(model.Turn.X, model.Turn.Y, model.Turn.Z) * (MathF.Tau / 4096));
            float scale = (float)(model.Scale / 4096.0 * modelScale);
            foreach (var piece in model.Pieces)
            {
                int first = vertices.Count;
                foreach (var v in piece.Vertices)
                {
                    float scaleY = model.ScaleY > 0 ? (float)(model.ScaleY / 4096.0 * modelScale) : scale;
                    var p = turn * new Vector3(v.X * scale, v.Y * scaleY, v.Z * scale);
                    vertices.Add(new RoomVertex((short)Math.Round(model.At.X + p.X), (short)Math.Round(model.At.Y + p.Y), (short)Math.Round(model.At.Z + p.Z), 0));
                }
                for (int i = 0; i < piece.Primitives.Count; i++)
                {
                    var primitive = piece.Primitives[i].Shifted(first);
                    if (light == null || i >= piece.Lighting.Count || piece.Lighting[i] is not { } lit) { primitives.Add(primitive); continue; }
                    var colours = new (byte, byte, byte)[primitive.Colours.Length];
                    for (int k = 0; k < colours.Length && k < 3; k++)
                    {
                        var (nx, ny, nz) = piece.Normals[lit.Normals[k]];
                        var n = (turn * new Vector3(nx, ny, nz)).Normalized();
                        colours[k] = lit.Smooth ? light.Smooth((n.X, n.Y, n.Z), 0) : light.Flat((n.X, n.Y, n.Z));
                    }
                    primitives.Add(primitive.Recoloured(colours));
                }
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
    public void Hit(Func<(int X, int Y, int Z)> point, HitStyle style)
    {
        var black = new Color(0, 0, 0);
        _tasks.Add(new Ring { Point = point, Segments = 16, Size = 0, Grow = style.RingGrowth, Inner = black, Middle = black, Outer = black, Rim = Byte(64, 64, 128) });
        _tasks.Add(new Ring { Point = point, Segments = style.BurstSegments, Size = style.BurstSize, Grow = -style.BurstShrink, Inner = Byte(255, 255, 0), Middle = Byte(255, 0, 0), Outer = Byte(255, 0, 0), Rim = black });
        for (int i = 0; i < style.Sparks; i++)
            _tasks.Add(new Spark { Point = point, Width = style.SparkWidth, Height = style.SparkHeight, Change = style.SparkChange, A = _random() & 0xFFF, B = _random() & 0xFFF, C = _random() & 0xFFF });
    }

    /// <summary>Barghest's 3300 (group 33, 0x801CB740 at the act's key): a bite (sprite set 1, sequence 0, played once at
    /// the target's point 1; 0x800C608C) with the larger hit (<see cref="Maul"/>).</summary>
    public void Bite(BattleEffectData data, (int X, int Y, int Z) point, int times = 1, int apart = 0)
    {
        if (times > 1)
        {
            // Gremalkin's 3900 (group 39, BATLOVR record 94, 0x801CB8F0): the same bite at its act's keys 0x32 and 0x3D.
            int frame = 0;
            _tasks.Add(new Spawner { Point = () => point, Frames = apart * (times - 1) + 1, Each = () => { if (frame++ % apart == 0) Bite(data, point); } });
            return;
        }
        var frames = data.Sequence(1, 0);
        _tasks.Add(new Sprite { Point = () => point, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, At = point, Once = true });
        Hit(() => point, Maul);
    }

    private static Color Byte(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    /// <summary>The retail's object motion (0x800C608C for a sprite, 0x800C7AD0 for an object): the speed takes the
    /// acceleration (a sixteen-bit value, as the game keeps it) and the place moves by the speed over 32, the division
    /// rounding towards zero as the game does (it adds 31 to a negative speed before its shift).</summary>
    private static void Move(ref (double X, double Y, double Z) place, ref (int X, int Y, int Z) velocity,
        (int X, int Y, int Z) acceleration)
    {
        velocity = ((short)(velocity.X + acceleration.X), (short)(velocity.Y + acceleration.Y), (short)(velocity.Z + acceleration.Z));
        place = (place.X + velocity.X / 32, place.Y + velocity.Y / 32, place.Z + velocity.Z / 32);
    }

    /// <summary>The retail's floor (0x800C7AD0): an object below the floor (the battle's y grows downwards) is set on
    /// it and its fall is turned back and damped to four fifths.</summary>
    private static void Bounce(ref (double X, double Y, double Z) place, ref (int X, int Y, int Z) velocity)
    {
        if (place.Y <= 0) return;
        place = (place.X, 0, place.Z);
        velocity = (velocity.X, -(velocity.Y * 80 / 100), velocity.Z);
    }

    /// <summary>The game's sine (0x800DBE70): the angle in 4096ths of a turn, the value in 4096ths. The game's quarter
    /// wave at 0x800EE494 holds exactly the rounded sine for the first, second and fourth quarters; the third
    /// quarter's own table (0x800EC494) holds other data in this game, so the sine there is the mathematical one.</summary>
    private static int Sin(int angle) => (int)Math.Round(Math.Sin((angle & 0xFFF) * Math.Tau / 4096) * 4096);

    /// <summary>The game's cosine (0x800DBF40): as <see cref="Sin"/>. Its second and fourth quarter tables (0x800EDC94
    /// and 0x800ECC94) hold the rounded cosine; the third quarter's table is missing from the game as well.</summary>
    private static int Cos(int angle) => (int)Math.Round(Math.Cos((angle & 0xFFF) * Math.Tau / 4096) * 4096);

    /// <summary>
    /// Effect group 1, variant 0 (ShotWeapon; BATLOVR record 56, 0x801CBD88 at the act's firing key): at the target's
    /// point 1 seven smoke puffs a frame for four frames (0x801CB3C4 → 0x801CB2D8: sprite set 0, sequence 0, each set
    /// off within 50 of the point (0x800C7C94), falling at 48 and pulled up by 16 a frame, at a scale of 1 to 2 shrinking
    /// by 1/16 a frame) and
    /// three rings turned at random (0x801CB278 with 0x800C6154: 16 segments, radius 25 growing 12 a frame, the bands
    /// 127/255–175/255 and 175/255–1 shaded black, (127, 127, 0), (0, 0, 255), fading 16 a frame). The shot's camera
    /// (0x800C59BC) is the screen's (BattleScreen.ShotCamera), and the target's hurt (command kind 8) the screen's too.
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
                        Scale = 0x1000 + (_random() & 0xFFF), ScaleStep = -0x100,
                    });
                }
            },
        });
        for (int i = 0; i < 3; i++)
            _tasks.Add(new Disc
            {
                Point = () => point, Segments = 16, Radius = 25, Grow = 12, FadeStep = 16, Bands = [127 / 255f, 175 / 255f, 1f],
                Colours = [Byte(0, 0, 0), Byte(127, 127, 0), Byte(0, 0, 255)],
                Turn = Basis.FromEuler(new Vector3(_random() & 0xFFF, _random() & 0xFFF, _random() & 0xFFF) * (MathF.Tau / 4096)),
            });
    }

    /// <summary>
    /// Effect group 4, variant 0 (Flame; BATLOVR record 59, 0x801CB684 at the cast's key): three fireballs ten frames
    /// apart (0x801CB434), from 120 above the caster to each target's point 1 in turn, leaving two fire sprites a frame
    /// (sprite set 1, sequence 0, turning 0x40, shrinking by 0x180 and darkening by 8 a frame; 0x801CB048); where one
    /// lands, twelve flames (set 0, sequence 0) stand on the floor round the target at its radius, darkening by 4 a frame
    /// (0x801CB000). Its sounds (the effect's XA track and 0x40001 at each landing) and the target's hurt (command kind 8)
    /// are the screen's.
    /// </summary>
    public void Flame(BattleEffectData data, (int X, int Y, int Z) caster, IReadOnlyList<((int X, int Y, int Z) Point, (int X, int Z) Place, int Radius)> targets, Action<int>? hurt = null)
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
                int aim = thrown++ % targets.Count;
                var (point, place, radius) = targets[aim];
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
                        hurt?.Invoke(aim);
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
    /// Effect group 3, variant 0 (Break; BATLOVR record 58: the start 0x801CB9B4, the update 0x801CB848, the thrower
    /// 0x801CB62C, the rock's wait 0x801CB568, its flight 0x801CB138, the burst 0x801CB2B8 and the pieces 0x801CB078):
    /// a rock is thrown at the target every ten frames, four times (the thrower's own counter, 0x801CB770). Each rock
    /// waits twenty-one frames at the caster's feet (turning 0x80 a frame on each axis, falling five a frame and
    /// growing from nothing to 0xA80, 0x801CB568), then flies to the target's point 1 in eleven frames (the place
    /// interpolated over ten steps between the place it left and the target's, 0x801CB1A0-0x801CB250), turning 0x100
    /// a frame. Where it lands a puff of dust stands (the sprite set 1, a sequence at random, the scale 3, 0x801CB000)
    /// and six pieces of the rock tumble away (0x801CB4A8), each thrown out at its own speed and falling under the
    /// game's gravity (0x800C7AD0). The target is hurt where the rock lands (the command kind 8, 0x801CB4EC) with the
    /// hit's sound (0x40001, 0x801CB4CC).
    /// </summary>
    /// <param name="hurt">The landing hurts the target: the executable queues the hurt with the first rock only (the
    /// target's own word at +0x7D4 keeps the bit 0x1000 until the blow has landed).</param>
    public void Break(BattleEffectData data, (int X, int Y, int Z) caster, Func<(int X, int Y, int Z)> target, Action? hurt = null)
    {
        Uses(data);
        var dust = new[] { data.Sequence(1, 0), data.Sequence(1, 1), data.Sequence(1, 2) };
        var rock = data.Model(16);
        int frame = 0, thrown = 0;
        _tasks.Add(new Spawner
        {
            Point = () => caster,
            Frames = 31,
            Each = () =>
            {
                // A rock every ten frames, four times (the thrower's own counter, 0x801CB770).
                if (frame++ % 10 != 0 || thrown >= 4) return;
                ThrowRock(data, rock, dust, caster, target, thrown++ == 0, hurt);
            },
        });
    }

    /// <summary>The rock the Break spell throws (the thrower 0x801CB62C): it waits at the caster's feet, turning and
    /// falling as it grows, then flies to the target and breaks where it lands.</summary>
    private void ThrowRock(BattleEffectData data, List<BattleUnitPiece> rock, IReadOnlyList<BattleSpriteFrame>[] dust,
        (int X, int Y, int Z) caster, Func<(int X, int Y, int Z)> target, bool hurts, Action? hurt)
    {
        int waited = 0, flight = 0;
        // The rock leaves the caster's own place, 0x78 above the floor (the thrower, 0x801CB6F0-0x801CB718).
        int fromX = caster.X, fromY = caster.Y - 0x78, fromZ = caster.Z;
        _tasks.Add(new Model
        {
            Point = () => target(), Pieces = rock, At = (fromX, fromY, fromZ),
            // The rock's own turn: three angles at random (the game's random, 0x801CB728-0x801CB74C).
            Turn = (_random() % 0x10000, _random() % 0x10000, _random() % 0x10000),
            Scale = 0,
            Steps = m =>
            {
                // The twenty-one frames the rock waits (0x801CB568): it turns 0x80 a frame, falls five a frame and
                // grows 0x80 a frame until it is as big as the game allows.
                if (waited < 21)
                {
                    waited++;
                    m.Turn = ((m.Turn.X + 0x80) & 0xFFFF, (m.Turn.Y + 0x80) & 0xFFFF, (m.Turn.Z + 0x80) & 0xFFFF);
                    m.At = (m.At.X, m.At.Y - 5, m.At.Z);
                    m.Scale = Math.Min(0x1000, m.Scale + 0x80);
                    // The frame the phase runs out the flight starts from (the rock's reference place, 0x801CB5E4).
                    if (waited == 21) { fromX = (int)m.At.X; fromY = (int)m.At.Y; fromZ = (int)m.At.Z; }
                    return true;
                }
                // The flight (0x801CB138): eleven frames, the place a tenth of the way on each, turning 0x100 a frame.
                var to = target();
                int phase = flight++;
                m.Turn = ((m.Turn.X + 0x100) & 0xFFFF, (m.Turn.Y + 0x100) & 0xFFFF, (m.Turn.Z + 0x100) & 0xFFFF);
                m.At = (fromX + (to.X - fromX) * phase / 10, fromY + (to.Y - fromY) * phase / 10, fromZ + (to.Z - fromZ) * phase / 10);
                if (phase < 10) return true;
                // The landing: the puff of dust and the six pieces (the burst, 0x801CB260-0x801CB4A8).
                BreakBurst(data, rock, dust, m.At, m.Turn.Y, hurts, hurt);
                return false;
            },
        });
    }

    /// <summary>Where the rock breaks (the burst 0x801CB2B8 and the pieces 0x801CB4A8): a puff of dust (the sprite set
    /// 1, a sequence at random, the scale 3) and the six pieces the rock falls into, each thrown out at its own speed
    /// and turning as it falls. The pieces are drawn from the rock's own mesh: the group's other mesh (the section 17)
    /// has no faces in the game's data, and the section the game picks beside it (the section 15, 0x801CB030) is a
    /// four-byte window onto the rock's own header.</summary>
    private void BreakBurst(BattleEffectData data, List<BattleUnitPiece> rock, IReadOnlyList<BattleSpriteFrame>[] dust,
        (double X, double Y, double Z) at, int turnY, bool hurts, Action? hurt)
    {
        // The puff of dust.
        var frames = dust[_random() % 3];
        _tasks.Add(new Sprite
        {
            Point = () => ((int)at.X, (int)at.Y, (int)at.Z), Data = data, Frames = frames,
            Left = frames.Count > 0 ? frames[0].Duration : 1, Once = true,
            At = at, Scale = 0x3000,
        });
        // The six pieces: each thrown out at its own speed, a step of 0x2AA round the circle and the rock's own turn.
        for (int k = 0; k < 6; k++)
        {
            int r1 = _random(), r2 = _random(), r3 = _random();
            int angle = turnY + 0x2AA * k + r1 % 32;
            int vx = Cos(angle - 16) / 32 + Sin(turnY) / 16;
            int vz = Sin(angle - 16) / 32 + Cos(turnY) / 16;
            int vy = -((r2 % 16 + 32) * 32);
            _tasks.Add(new Model
            {
                Point = () => ((int)at.X, (int)at.Y, (int)at.Z), Pieces = rock, At = at,
                Scale = (r3 % 30 + 70) * 4096 / 100,
                Velocity = (vx, vy, vz), Acceleration = (0, 0xC0, 0), Bounces = true,
                Steps = c =>
                {
                    // The piece turns 0x80, 0x80 and 0x100 a frame and shrinks 0x80 a frame, and is gone when it has
                    // shrunk away (0x801CB078).
                    c.Turn = ((c.Turn.X + 0x80) & 0xFFFF, (c.Turn.Y + 0x80) & 0xFFFF, (c.Turn.Z + 0x100) & 0xFFFF);
                    c.Scale -= 0x80;
                    return c.Scale >= 0;
                },
            });
        }
        if (hurts) hurt?.Invoke();
    }

    /// <summary>
    /// Effect group 6, variant 0 (Aqua; BATLOVR record 61: the start 0x801CBD74, update 0x801CC690, main 0x801CBE44
    /// and 16-by-7 water sheet mesh 0x801CB0B8, read as the user's allowed last resort). Eighty spray sprites (sprite
    /// set 0, sequence 2) rise and wrap past −300 to −(rand % 100) while a 16-column by 7-row gouraud-tinted water
    /// sheet (clut 0x7A40) swirls around the target (angle col × 256 + frame × 64, radius growing with frame). The
    /// target turns 0xCC a frame and is hurt at frame 0x4F (79).
    /// </summary>
    public void Aqua(BattleEffectData data, (int X, int Z) place, int radius, int height, Action? turnTarget = null, Action? hurt = null)
    {
        const int Frames = 80;
        Uses(data);
        var spray = data.Sequence(0, 2);
        int reach = Math.Max(24, radius * 3 / 2), tall = Math.Max(48, height * 3 / 2), clock = 0;
        _tasks.Add(new WaterSheet { Point = () => (place.X, 0, place.Z), Data = data, At = place, BaseRadius = Math.Max(36, radius) });
        _tasks.Add(new Spawner
        {
            Point = () => (place.X, 0, place.Z), Frames = Frames,
            Each = () =>
            {
                turnTarget?.Invoke();
                if (clock == 0x4F) hurt?.Invoke();
                clock++;
            },
        });
        for (int i = 0; i < 80; i++)
        {
            int wait = -(_random() % 32), step = 0;
            var at = (X: place.X + _random() % (2 * reach) - reach, Y: -(_random() % tall), Z: place.Z + _random() % (2 * reach) - reach);
            _tasks.Add(new Sprite
            {
                Point = () => (place.X, 0, place.Z), Data = data, Frames = spray,
                Left = spray.Count > 0 ? spray[0].Duration : 1, Hidden = true, At = at, Scale = 0x800,
                Tint = (96, 160, 255), Dice = _random,
                Path = s =>
                {
                    if (wait++ < 0) return clock < Frames;
                    s.Hidden = false;
                    step++;
                    double y = s.At.Y - step;
                    if (y < -300) { step = 0; y = -(_random() % 100); }
                    s.At = (s.At.X, y, s.At.Z);
                    return clock < Frames;
                },
            });
        }
    }

    /// <summary>Spark's eight-entry phase colour table (group 7, 0x801CC8C4).</summary>
    private static readonly (int R, int G, int B)[] SparkColours =
        [(64, 64, 128), (32, 32, 128), (32, 128, 32), (32, 128, 128), (128, 32, 32), (128, 32, 128), (128, 128, 32), (32, 32, 32)];

    /// <summary>
    /// Effect group 7, variant 0 (Spark; BATLOVR record 62: the entry 0x801CBE74, core state machine 0x801CC00C,
    /// bolt nodes 0x801CB3A4 and draw 0x801CB800, read as the user's allowed last resort). Runs four states: 0 (8
    /// frames, builds nodes at the caster), 1 (8 frames, arcs to the target), 2 (32 frames, crackles on the target)
    /// and 3 (frame 48, bursts at the target and hurts it). Up to fifty spark sprites (sprite set 1, sequence rand &amp;
    /// 1, scale 0x1000 + rand &amp; 0xFFF, tinted from 0x801CC8C4) scatter about the active end.
    /// </summary>
    public void SparkSpell(BattleEffectData data, (int X, int Y, int Z) from, (int X, int Y, int Z) to, Action? hurt = null)
    {
        const int Frames = 64;
        Uses(data);
        var sparks = new[] { data.Sequence(1, 0), data.Sequence(1, 1) };
        int clock = 0;
        ((int, int, int), (int, int, int))? Bolt() => clock switch
        {
            < 8 => (from, from),
            < 16 => (from, to),
            < 48 => (to, to),
            _ => null,
        };
        _tasks.Add(new Arc { Point = () => to, Ends = Bolt, Data = data, Width = 10, Frames = Frames, Cells = [(40, 8), (40, 36)] });
        _tasks.Add(new Arc { Point = () => to, Ends = Bolt, Data = data, Width = 5, Frames = Frames, Cells = [(72, 64), (72, 92)] });
        _tasks.Add(new Spawner
        {
            Point = () => to, Frames = Frames,
            Each = () =>
            {
                if (clock == 48) hurt?.Invoke();
                if (clock < 50)
                {
                    var origin = clock < 8 ? from : to;
                    var o = RandomOffset(80, 50);
                    var frames = sparks[_random() & 1];
                    var tint = SparkColours[(clock >> 3) & 7];
                    _tasks.Add(new Sprite
                    {
                        Point = () => origin, Data = data, Frames = frames,
                        Left = frames.Count > 0 ? frames[0].Duration : 1, Once = true,
                        At = (origin.X + o.X, origin.Y + o.Y, origin.Z + o.Z),
                        Scale = 0x1000 + (_random() & 0xFFF), Tint = tint,
                    });
                }
                clock++;
            },
        });
    }

    /// <summary>
    /// Support, buff, debuff and status spell aura (groups 9 Dispel, 11 Revive/Hi-Revive, 12 Shield/Quick/Air Screen/
    /// MageWeapon/Protect, 16 Rise&amp;Shine, 18 Restore, 178 Armor Down/Irresist/Slowdown/Field, 179 Reflect/HypeWeapon/
    /// Might Body): spawns 24 frames of 3 swirling sprites per frame from the group's own sprite set 0 sequence 0 around
    /// the target at its radius and height, rising for buffs/revives or descending for debuffs.
    /// </summary>
    public void SupportAura(BattleEffectData data, (int X, int Z) place, int height, int radius, (int R, int G, int B) tint, bool rising = true)
    {
        Uses(data);
        var frames = data.Sequence(0, 0);
        int angle = 0;
        _tasks.Add(new Spawner
        {
            Point = () => (place.X, 0, place.Z), Frames = 24,
            Each = () =>
            {
                for (int k = 0; k < 3; k++)
                {
                    int a = angle + k * 0x555;
                    int x = place.X + (Sin(a) * Math.Max(32, radius) >> 12);
                    int z = place.Z + (Cos(a) * Math.Max(32, radius) >> 12);
                    int y = rising ? -(_random() % Math.Max(16, height / 2)) : -Math.Max(48, height);
                    int step = 0;
                    _tasks.Add(new Sprite
                    {
                        Point = () => (place.X, 0, place.Z), Data = data, Frames = frames,
                        Left = frames.Count > 0 ? frames[0].Duration : 1,
                        At = (x, y, z), Scale = 0xAAA, Tint = tint,
                        Path = s =>
                        {
                            step++;
                            double ny = rising ? s.At.Y - step : s.At.Y + step;
                            s.At = (s.At.X, ny, s.At.Z);
                            s.Scale = Math.Max(0, s.Scale - 0x60);
                            return s.Scale > 0 && (rising ? ny > -280 : ny < 0);
                        },
                    });
                }
                angle = (angle + 0xAA) & 0xFFF;
            },
        });
    }

    /// <summary>
    /// High-tier and late-game party spell effect (groups 78 Hi-Break, 81 Hi-Flame, 83 Hi-Vortex, 85 Hi-Aqua, 88 Hi-Spark,
    /// 98 Hi-Freeze, 116 Saber, 119 Life Drain, 121 Status Lock, 147 Thunderbolt, 154 Absolute Zero, 156 Phalanx,
    /// 188 Nova Rain, 191 Cosmic Ray, 194 Turn Undead, 204 Lucky Word): renders the group's own sprite set (when present)
    /// and/or model section 16 (when present) over the target and invokes <paramref name="hurt"/> at impact.
    /// </summary>
    public void SpellImpact(BattleEffectData data, (int X, int Y, int Z) target, int spriteSet, bool hasModel, (int R, int G, int B) tint, Action? hurt = null)
    {
        const int Frames = 48;
        Uses(data);
        var frames = spriteSet >= 0 ? data.Sequence(spriteSet, 0) : null;
        if (hasModel)
        {
            var pieces = data.Model(16);
            int age = 0;
            _tasks.Add(new Model
            {
                Point = () => target, Pieces = pieces, At = (target.X, target.Y - 120, target.Z),
                Scale = 0x1000,
                Steps = m =>
                {
                    age++;
                    m.Turn = (m.Turn.X, (m.Turn.Y + 0x80) & 0xFFFF, m.Turn.Z);
                    if (age <= 20) m.At = (target.X, target.Y - 120 + age * 6, target.Z);
                    if (age == 20) hurt?.Invoke();
                    return age < Frames;
                },
            });
        }
        int clock = 0;
        _tasks.Add(new Spawner
        {
            Point = () => target, Frames = Frames,
            Each = () =>
            {
                if (!hasModel && clock == 20) hurt?.Invoke();
                if (frames != null && frames.Count > 0 && clock < 32 && (clock & 1) == 0)
                {
                    var o = RandomOffset(80, 30);
                    _tasks.Add(new Sprite
                    {
                        Point = () => target, Data = data, Frames = frames,
                        Left = frames[0].Duration, Once = true,
                        At = (target.X + o.X, target.Y + o.Y, target.Z + o.Z),
                        Scale = 0x1000 + (_random() & 0x7FF), Tint = tint,
                    });
                }
                clock++;
            },
        });
    }

    /// <summary>
    /// ARM battle effect groups 64..77: launches the ARM's own projectile model (section 0x10, when present) or a guided
    /// tracer from <paramref name="muzzle"/> to <paramref name="target"/>, leaving <paramref name="trailSet"/> sprites along
    /// the flight path and bursting <paramref name="burstSet"/> sprites at impact while invoking <paramref name="hurt"/>.
    /// </summary>
    public void ArmShot(BattleEffectData data, (int X, int Y, int Z) muzzle, (int X, int Y, int Z) target, bool hasModel,
        int trailSet, int burstSet, Action? hurt = null)
    {
        Uses(data);
        var trail = trailSet >= 0 ? data.Sequence(trailSet, 0) : null;
        var burst = burstSet >= 0 ? data.Sequence(burstSet, 0) : null;
        void BurstAtTarget()
        {
            hurt?.Invoke();
            if (burst == null || burst.Count == 0) return;
            for (int i = 0; i < 12; i++)
            {
                var o = RandomOffset(40, 20);
                _tasks.Add(new Sprite
                {
                    Point = () => target, Data = data, Frames = burst, Left = burst[0].Duration, Once = true,
                    At = (target.X + o.X, target.Y + o.Y, target.Z + o.Z),
                    Scale = 0x1000 + (_random() & 0x7FF),
                });
            }
        }
        if (hasModel)
        {
            int step = 12;
            _tasks.Add(new Model
            {
                Point = () => target, Pieces = data.Model(0x10), At = (muzzle.X, muzzle.Y, muzzle.Z), Scale = 0x800,
                Steps = shot =>
                {
                    var (x, y, z) = shot.At;
                    double dx = target.X - x, dy = target.Y - y, dz = target.Z - z, away = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    step++;
                    shot.Turn = (0, ((int)Math.Round(Math.Atan2(dx, dz) * 4096 / Math.Tau) + 0x800) & 0xFFF, (shot.Turn.Z + 0x40) & 0xFFF);
                    if (away > 0) shot.At = (x + dx / away * step, y + dy / away * step, z + dz / away * step);
                    if (trail != null && trail.Count > 0)
                        _tasks.Add(new Sprite
                        {
                            Point = () => target, Data = data, Frames = trail, Left = trail[0].Duration, Once = true,
                            At = (shot.At.X + _random() % 20 - 10, shot.At.Y + _random() % 20 - 10, shot.At.Z + _random() % 20 - 10),
                        });
                    if (away >= step) return true;
                    BurstAtTarget();
                    return false;
                },
            });
            return;
        }
        int frame = 0;
        const int Flight = 14;
        _tasks.Add(new Spawner
        {
            Point = () => target, Frames = Flight + 1,
            Each = () =>
            {
                double f = frame / (double)Flight;
                if (trail != null && trail.Count > 0 && frame < Flight)
                    _tasks.Add(new Sprite
                    {
                        Point = () => target, Data = data, Frames = trail, Left = trail[0].Duration, Once = true,
                        At = (muzzle.X + (target.X - muzzle.X) * f, muzzle.Y + (target.Y - muzzle.Y) * f, muzzle.Z + (target.Z - muzzle.Z) * f),
                    });
                if (frame == Flight) BurstAtTarget();
                frame++;
            },
        });
    }

    /// <summary>
    /// Effect group 10, variant 0 (Heal; BATLOVR record 65, 0x801CC464 at the cast's key, per target 0x801CBD74): for 24
    /// frames three sparkles a frame (sprite set 0, sequence 0) set round the target at its radius and its height, a third
    /// of a turn apart and tinted (64, 64, 128), (128, 64, 64) and (64, 128, 64), the three turning by 0xAA a frame; each
    /// falls 1, 2, 3… a frame, shrinks from 0xAAA by 0x80 a frame and ends on reaching the floor. The light it casts on
    /// the target is the screen's (<see cref="BattleScreen"/>'s HealLight, 0x801CC1BC); its sound is the screen's (the
    /// effect's XA track).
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
    /// Its cameras (0x800C59BC) and the target's hurt (command kind 8) are the screen's (BattleScreen.BazookaCamera,
    /// Hurt); the flash and the light on the shot are the screen's too (BattleScreen.BazookaFlash: light 1 red at the
    /// firing key; BattleScreen.BazookaLight: light 1 on the shot).
    /// </summary>
    public void Bazooka(BattleEffectData data, (int X, int Y, int Z) muzzle, (int X, int Y, int Z) target, Action? hurt = null,
        Action<(double X, double Y, double Z)>? flying = null)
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
                flying?.Invoke(rocket.At);
                // Two puffs of smoke: at the rocket and half way back, each within 15.
                foreach (var at in new[] { rocket.At, ((before.Item1 + rocket.At.X) / 2, (before.Item2 + rocket.At.Y) / 2, (before.Item3 + rocket.At.Z) / 2) })
                {
                    var frames = smoke[_random() % 2];
                    _tasks.Add(new Sprite
                    {
                        Point = () => target, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, Once = true,
                        At = (at.Item1 + _random() % 30 - 15, at.Item2 + _random() % 30 - 15, at.Item3 + _random() % 30 - 15),
                        Acceleration = (0, -2, 0),
                    });
                }
                if (away >= step) return true;
                hurt?.Invoke();
                for (int i = 0; i < 16; i++)
                {
                    var o = RandomOffset(25, 80);
                    _tasks.Add(new Sprite
                    {
                        Point = () => target, Data = data, Frames = fire, Left = fire.Count > 0 ? fire[0].Duration : 1,
                        At = (rocket.At.X + o.X, rocket.At.Y + o.Y, rocket.At.Z + o.Z), Velocity = o, Acceleration = (0, _random() % 6 - 6, 0),
                        Scale = 0x1000 + (_random() & 0xFFF), ScaleStep = 0x40, Colour = 0xFF, ColourStep = -8,
                    });
                }
                return false;
            },
        });
    }

    /// <summary>How a particle stream (<see cref="Stream"/>) behaves: how many particles, the greatest wait before each
    /// starts, the distance over which a frame passes (flight frames = distance / that), whether the path bows (a half
    /// sine up and to one side, as far as rand % 100, or rand % half the distance when that is under 200), whether a
    /// particle grows from scale 1 to 2 on the way (else a scale of ½ to 1), whether its animation steps three frames in
    /// four, how many frames it fades after arriving (0: it ends there), its tint, and the spread about each end
    /// (× the target's radius: the end by (rand % r − r / 2) × <c>EndSpread</c>; the start by a quarter of the user's
    /// radius and an eighth of its height when <c>StartSpread</c>).</summary>
    public readonly record struct StreamStyle(int Count, int Delay, int Pace, bool Bow, bool Grows, bool Fitful, int Fade,
        (int R, int G, int B)? Tint, int EndSpread, bool StartSpread, int BaseScale = 0x1000, int Growth = 0);

    /// <summary>Gremalkin's 4100 (group 41, BATLOVR record 96, per target 0x801CB8CC/0x801CB1B0): sixty particles from
    /// the user to the target, sprite set 0 sequence 1, tinted (96, 96, 48).</summary>
    public static readonly StreamStyle Spores = new(60, 15, 40, false, true, true, 5, (0x60, 0x60, 0x30), 5, false);

    /// <summary>The 4200 action (group 42, BATLOVR record 97, per target 0x801CB9C0/0x801CB29C): ninety-six particles
    /// from the user to the target, sprite set 0 sequence 1, tinted (64, 64, 128) (the overlay's colour table, entry 0),
    /// growing from half scale to full.</summary>
    public static readonly StreamStyle Wisps = new(96, 20, 20, false, true, true, 4, (0x40, 0x40, 0x80), 3, false, 0x800);

    /// <summary>Olivier's 5400 (group 54, BATLOVR record 109, per target 0x801CBFF8/0x801CB95C): twenty particles from
    /// the user's point 6 (Olivier's; another user's point 1) to the target, sprite set 0 sequence 1, tinted (48, 48,
    /// 96), growing from 0x2AA by 0x555.</summary>
    public static readonly StreamStyle Motes = new(20, 20, 20, false, true, true, 5, (0x30, 0x30, 0x60), 2, false, 0x2AA, 0x555);

    /// <summary>Stirge's 4600 (group 46, BATLOVR record 101, per target 0x801CBE7C/0x801CB92C): ninety-six particles
    /// from the target back to the user along bowed paths, sprite set 0 sequence 0.</summary>
    public static readonly StreamStyle Drain = new(96, 30, 20, true, false, false, 0, null, 0, true);

    /// <summary>
    /// A stream of particles from one point to another (the per-target particle tasks of effect groups 41 and 46): each
    /// waits, then flies from <paramref name="from"/> to <paramref name="to"/> over distance / pace frames, bowed by
    /// −sin(t × 2048 / frames) × the bow on each axis, as <paramref name="style"/> says.
    /// </summary>
    public void Stream(BattleEffectData data, int set, int sequence, (int X, int Y, int Z) from, (int X, int Y, int Z) to,
        int toRadius, (int Radius, int Height) user, StreamStyle style, Action? hurt = null)
    {
        var frames = data.Sequence(set, sequence);
        for (int i = 0; i < style.Count; i++)
        {
            // The target is hurt as a particle lands whose count is 1 in 5 (0x801CB5DC: count % 5 == 1).
            bool hurts = i % 5 == 1;
            int Spread(int r) => r > 0 ? _random() % r - r / 2 : 0;
            var start = style.StartSpread
                ? (X: from.X + Spread(user.Radius) / 2, Y: from.Y + Spread(Math.Max(1, user.Height / 2)) / 2, Z: from.Z + Spread(user.Radius) / 2)
                : from;
            var end = (X: to.X + Spread(toRadius) * style.EndSpread, Y: to.Y + Spread(toRadius) * style.EndSpread, Z: to.Z + Spread(toRadius) * style.EndSpread);
            double dx = end.X - start.X, dz = end.Z - start.Z;
            double distance = Math.Sqrt(dx * dx + Math.Pow(end.Y - start.Y, 2) + dz * dz);
            int duration = Math.Max(1, (int)(distance / style.Pace)), t = -(_random() % style.Delay) - 1;
            (double X, double Y, double Z) bow = (0, 0, 0);
            if (style.Bow)
            {
                int Reach() => distance / 2 > 200 ? _random() % 100 : _random() % Math.Max(1, (int)(distance / 2));
                double up = Reach(), side = Reach(), across = Math.Abs(dx) + Math.Abs(dz);
                if (across > 0) bow = (side * dz / across, up, side * Math.Abs(dx) / across);
                if ((_random() & 1) != 0) bow = (-bow.X, bow.Y, -bow.Z);
            }
            var tint = style.Tint;
            _tasks.Add(new Sprite
            {
                Point = () => to, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, Hidden = true,
                At = start, Tint = tint, Fitful = style.Fitful, Dice = _random,
                Scale = style.Grows ? style.BaseScale : 0x800 + (_random() & 0x7FF),
                Path = s =>
                {
                    t++;
                    s.Hidden = t < 0;
                    if (t < 0) return true;
                    double f = Math.Min(t, duration) / (double)duration, arc = Math.Sin(Math.Min(t, duration) * 2048.0 / duration * Math.Tau / 4096);
                    s.At = (start.X + (end.X - start.X) * f - arc * bow.X, start.Y + (end.Y - start.Y) * f - arc * bow.Y, start.Z + (end.Z - start.Z) * f - arc * bow.Z);
                    if (t == duration && hurts) hurt?.Invoke();
                    if (style.Grows) s.Scale = style.BaseScale + t * (style.Growth > 0 ? style.Growth : style.BaseScale) / duration;
                    if (t > duration && tint is { } c)
                    {
                        int over = t - duration;
                        s.Tint = (c.R - over * c.R / style.Fade, c.G - over * c.G / style.Fade, c.B - over * c.B / style.Fade);
                    }
                    return t < duration + style.Fade;
                },
            });
        }
    }

    /// <summary>
    /// Blue Book's 4800 (group 48, BATLOVR record 103, 0x801CC324/0x801CBE20): for 80 frames a column of sparkles round
    /// the target. Eighty emitters stand within 1.5 radii of it across and 1.5 heights up; each waits up to 31 frames,
    /// then sends one sparkle (sprite set 0, sequence 2, a quarter scale) up at 1, 2, 3… a frame, which starts again
    /// near the floor (up to 99 up) once past 300. Returns the frames it lasts; the target turns 0x66 a frame meanwhile
    /// (its +0x36) and is hurt every 10 frames (<paramref name="hurt"/>, 0x801CC08C).
    /// </summary>
    public int Column(BattleEffectData data, (int X, int Z) place, int radius, int height, Action? hurt = null)
    {
        const int Frames = 80;
        var frames = data.Sequence(0, 2);
        int reach = radius * 3 / 2, tall = height * 3 / 2, clock = 0;
        _tasks.Add(new Spawner { Point = () => (place.X, 0, place.Z), Frames = Frames, Each = () => { if (clock % 10 == 0) hurt?.Invoke(); clock++; } });
        for (int i = 0; i < 80; i++)
        {
            int wait = -(_random() % 32), rise = 0;
            var at = (X: place.X + (reach > 0 ? _random() % (2 * reach) - reach : 0), Y: tall > 0 ? -(_random() % tall) : 0,
                Z: place.Z + (reach > 0 ? _random() % (2 * reach) - reach : 0));
            _tasks.Add(new Sprite
            {
                Point = () => (place.X, 0, place.Z), Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1,
                Hidden = true, At = at, Scale = 0x400, Dice = _random,
                Path = s =>
                {
                    if (wait++ < 0) return clock < Frames;
                    s.Hidden = false;
                    rise++;
                    double y = s.At.Y - rise;
                    if (y < -300) { rise = 0; y = -(_random() % 100); }
                    s.At = (s.At.X, y, s.At.Z);
                    return clock < Frames;
                },
            });
        }
        return Frames;
    }

    /// <summary>
    /// Barghest's 3000 (group 30, BATLOVR record 85, 0x801CBF14; drawn by 0x801CB0E4): for 60 frames twelve ribbons
    /// spiral about the target. They are drawn in a fixed frame before the camera (the rotation 0x4B6, 0, 0x1FB6 / 0xF0,
    /// 0x2012, −0x24 / −0x1FAA, 0xF4, 0x4B6 in 4096ths and the translation (−325, 102, 984), at the projection distance
    /// 256), moved on screen to where the target's middle projects. Ribbon k takes from a generator started afresh each
    /// frame (seed 0, × 0x41C64E6D + 0x3039, the upper half & 0xEFFF) a rise a = rand % 72 − 36 a ring and a turn b; its
    /// ring i (0–19, shown from frame 20 − i) stands at radius 40 i and angle b − 64 × frame + 160 i, x = cos × r − 220,
    /// z = 200 − sin × r, from the middle's height − (a i ± 30); its colour is 255 − 7 (frame − 20 + i) (at least 0, and
    /// at most (20 − i) × 28 toward the tip) as (c, c, c / 4), on line 0 of the effect's page in palette 1, u 0 to 32
    /// across the ribbon.
    /// </summary>
    public void Whirl(BattleEffectData data, (int X, int Y, int Z) middle) => _tasks.Add(new Whirlwind { Point = () => middle, Data = data });

    private void DrawWhirl(Whirlwind whirl)
    {
        var (mx, my, mz) = whirl.Point();
        if (_project(mx << 8, my << 8, mz << 8) is not { } centre) return;
        var texture = PageOf(whirl.Data, 0x7A01);
        uint seed = 0;
        int Rand() { seed = seed * 0x41C64E6D + 0x3039; return (int)(seed >> 16) & 0xEFFF; }
        int[] m = [0x4B6, 0, 0x1FB6, 0xF0, 0x2012, -0x24, -0x1FAA, 0xF4, 0x4B6];
        Vector2? Screen(double x, double y, double z)
        {
            double X = (m[0] * x + m[1] * y + m[2] * z) / 4096 - 0x145, Y = (m[3] * x + m[4] * y + m[5] * z) / 4096 + 0x66, Z = (m[6] * x + m[7] * y + m[8] * z) / 4096 + 0x3D8;
            if (Z < 1) return null;
            return centre + new Vector2((float)(256 * X / Z), (float)(256 * Y / Z));
        }
        int clock = whirl.Clock;
        for (int k = 0; k < 12; k++)
        {
            int a = Rand() % 72 - 36, b = Rand() - 64 * clock;
            int Shade(int i)
            {
                int c = Math.Max(0, 255 - 7 * (clock - 20 + i));
                if (20 - i < 8) c = Math.Min(c, (20 - i) * 28);
                return c;
            }
            for (int i = 0; i < 20; i++)
            {
                if (clock < 20 - i) continue;
                double Angle(int n) => (b + 160 * n) * Math.Tau / 4096;
                (double X, double Z) At(int n) => (Math.Cos(Angle(n)) * 40 * n - 220, 200 - Math.Sin(Angle(n)) * 40 * n);
                var (x0, z0) = At(i);
                var (x1, z1) = At(i + 1);
                if (Screen(x0, my - (a * i + 30), z0) is not { } p0 || Screen(x0, my - (a * i - 30), z0) is not { } p1
                    || Screen(x1, my - (a * (i + 1) + 30), z1) is not { } p2 || Screen(x1, my - (a * (i + 1) - 30), z1) is not { } p3) continue;
                int c0 = Shade(i), c1 = Shade(i + 1);
                if (c0 == 0 && c1 == 0) continue;
                Color near = new(c0 / 128f, c0 / 128f, c0 / 4 / 128f), far = new(c1 / 128f, c1 / 128f, c1 / 4 / 128f);
                Vector2 top = new(0.5f / 256, 0.5f / 256), bottom = new(32.5f / 256, 0.5f / 256);
                DrawPrimitive([p0, p1, p3, p2], [near, near, far, far], [top, bottom, bottom, top], texture);
            }
        }
    }

    /// <summary>
    /// Gremalkin's 4000 (group 40, BATLOVR record 95, 0x801CB628 at the act's key; each 0x801CB310 then 0x801CB0D0):
    /// eight of the effect's creatures (model section 16 playing motion section 3) each wait up to 31 frames, then fly
    /// three times from the user's point 0 to the target's point 1 along a quadratic curve through a point up to 300 to
    /// either side and up to 300 above the target (0x801CB000), taking 17 to 32 frames and facing their way; each landing
    /// leaves a puff (sprite set 1, sequence 0, played once, within 50 of the target), and every third creature's hurts
    /// the target (<paramref name="hurt"/>, 0x801CB21C: its count % 3 == 0).
    /// </summary>
    public void Swarm(BattleEffectData data, (int X, int Y, int Z) from, (int X, int Y, int Z) to, Action? hurt = null)
    {
        Uses(data);
        var pieces = data.Model(16);
        var motion = BattleMotion.Decode(data.Section(3));
        var puff = data.Sequence(1, 0);
        for (int i = 0; i < 8; i++)
        {
            int t = -(_random() % 32), duration = 32 - _random() % 16, passes = 3;
            bool hurts = i % 3 == 0;
            var bend = (X: to.X + _random() % 601 - 300, Y: to.Y - _random() % 300, Z: to.Z + _random() % 601 - 300);
            (double X, double Y, double Z) Along(int s)
            {
                double u = (double)s / duration, a = (1 - u) * (1 - u), b = 2 * u * (1 - u), c = u * u;
                return (from.X * a + bend.X * b + to.X * c, from.Y * a + bend.Y * b + to.Y * c, from.Z * a + bend.Z * b + to.Z * c);
            }
            _tasks.Add(new Model
            {
                Point = () => to, Pieces = pieces, Motion = motion, At = from, Hidden = true,
                Steps = m =>
                {
                    t++;
                    m.Key++;
                    m.Hidden = t < 0;
                    if (t < 0) return true;
                    var now = Along(t);
                    var next = Along(Math.Min(duration, t + 1));
                    m.Turn = (0, (int)Math.Round(Math.Atan2(next.X - now.X, next.Z - now.Z) * 4096 / Math.Tau) & 0xFFF, 0);
                    m.At = now;
                    if (t < duration) return true;
                    if (hurts) hurt?.Invoke();
                    var o = RandomOffset(50, 99);
                    _tasks.Add(new Sprite
                    {
                        Point = () => to, Data = data, Frames = puff, Left = puff.Count > 0 ? puff[0].Duration : 1, Once = true,
                        At = (to.X + o.X, to.Y + o.Y, to.Z + o.Z),
                    });
                    t = 0;
                    return --passes > 0;
                },
            });
        }
    }

    /// <summary>
    /// The 3500 action (group 35, BATLOVR record 90, 0x801CC91C at the act's key, then 0x801CC43C each frame for 64
    /// frames): for 44 frames a hundred particles (sprite set 1, sequence 0, tinted (32, 32, 128)) rise about the user
    /// within its radius, each waiting up to 15 frames, climbing by a quarter of its age a frame and starting again
    /// lower once its animation has run and it is 20 frames old; at frame 44 a beam goes to the target (0x801CC600:
    /// eight nodes from the user's point k ÷ 8 of the way to the target's, 0x801CBA38, on a trail drawn by 0x801CBC70 with
    /// width 20 in colour table 0x7A00, cells (32, 0), (32, 16), (32, 32) and (32, 48), each node fading by an eighth a
    /// frame; see <see cref="DrawArc"/>) and for 16 frames a puff a frame bursts at
    /// the target within 80 (0x801CC328: set 1, sequence 0 or 1, played once, a scale of 1 to 2). Gagison's 2800 (group 28,
    /// record 83) is the same program anchored at the user's point 6: its particles start at that height less up to half
    /// the user's height (<paramref name="baseY"/>), and its beam leaves from there.
    /// </summary>
    public void Charge(BattleEffectData data, (int X, int Y, int Z) user, int radius, int height, (int X, int Y, int Z) from, (int X, int Y, int Z) to, int baseY = 0, Action? hurt = null)
    {
        var rise = data.Sequence(1, 0);
        var puffs = new[] { data.Sequence(1, 0), data.Sequence(1, 1) };
        int clock = 0;
        _tasks.Add(new Spawner
        {
            Point = () => to, Frames = 64,
            Each = () =>
            {
                // The burst's object (0x801CC6F8) hurts the target as it starts.
                if (clock == 44) hurt?.Invoke();
                if (clock == 44)
                {
                    // The beam (0x801CC600): eight nodes from the user's point to the target's, k ÷ 8 of the way each, on
                    // a trail drawn with width 20, colour table 0x7A00 and the cells (32, 0), (32, 16), (32, 32), (32, 48).
                    var beam = new Arc { Point = () => to, Ends = () => null, Data = data, Width = 20, Frames = 20, Clut = 0x7A00, CellHeight = 16, Cells = [(32, 0), (32, 16), (32, 32), (32, 48)] };
                    for (int k = 0; k < 8; k++)
                        beam.Nodes.Add((from.X + (to.X - from.X) * k / 8, from.Y + (to.Y - from.Y) * k / 8, from.Z + (to.Z - from.Z) * k / 8, 0x100, 8, beam.Count++));
                    _tasks.Add(beam);
                }
                if (clock >= 44 && clock < 60)
                {
                    var o = RandomOffset(80, 50);
                    var frames = puffs[_random() % 2];
                    _tasks.Add(new Sprite
                    {
                        Point = () => to, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, Once = true,
                        At = (to.X + o.X, to.Y + o.Y, to.Z + o.Z), Scale = 0x1000 + (_random() & 0xFFF),
                    });
                }
                clock++;
            },
        });
        for (int i = 0; i < 100; i++)
        {
            int Within(int r) => r > 0 ? _random() % (2 * r + 1) - r : 0;
            int age = -(_random() % 15) - 1;
            var at = ((double)user.X + Within(radius), (double)baseY - (height > 0 ? _random() % height : 0), (double)user.Z + Within(radius));
            _tasks.Add(new Sprite
            {
                Point = () => to, Data = data, Frames = rise, Left = rise.Count > 0 ? rise[0].Duration : 1, Hidden = true, At = at,
                Tint = (0x20, 0x20, 0x80), Dice = _random,
                Path = s =>
                {
                    if (age++ < 0) return true;
                    s.Hidden = false;
                    s.At = (s.At.X, s.At.Y - (age >> 2), s.At.Z);
                    if (s.Frame == s.Frames.Count - 1 && s.Left <= 1)
                    {
                        if (clock >= 44) return false;
                        if (age >= 20) { age = 0; s.Frame = 0; s.At = (s.At.X, baseY - (height > 1 ? _random() % (height / 2) : 0), s.At.Z); }
                    }
                    return true;
                },
            });
        }
    }

    /// <summary>
    /// Blue Book's 5100 (group 51, BATLOVR record 106, 0x801CC3FC at the act's key, then 0x801CBF50 each frame): lightning.
    /// For 8 frames sparks gather at the user's point 6 (0x801CB0D0: two sprites a frame within 80; set 1, sequence 0, played
    /// once) under two arcs; then a bolt runs to the target's point 1 (0x801CB184) and for 32 frames the sparks and arcs
    /// play there; then a last bolt, and a burst at the target as group 35's (sixteen frames of puffs, 0x801CBE08). The
    /// arcs are two trails (0x801CB350 each frame, six nodes a call along a quadratic curve, 0x801CB000: (T − t)² P0 + 2t
    /// (T − t) P1 + t² P2 over T²; at most 72 nodes): while the sparks gather or play, the curve's points are drawn
    /// within 80 of the place (0x801CB0D0), for the bolt from one end to the other through a middle within 100 of the
    /// line (0x801CB184). Drawn by 0x801CB76C: between each two nodes a semi-transparent textured quad standing across the
    /// segment on the screen by the call's width (10 and 5) times the node's width (0x100 less 0x40 a frame), grey by
    /// its brightness (8 less 1 a frame, of 8), cut from the effect's page in colour table 0x7A40 (line 489) at the trail's
    /// cells by turns (32 by 28: (40, 8) and (40, 36) for the first, (72, 64) and (72, 92) for the second).
    /// </summary>
    public void Lightning(BattleEffectData data, (int X, int Y, int Z) from, (int X, int Y, int Z) to, Action? hurt = null)
    {
        var spark = data.Sequence(1, 0);
        var puffs = new[] { data.Sequence(1, 0), data.Sequence(1, 1) };
        int clock = 0;
        void Sparks((int X, int Y, int Z) at)
        {
            for (int k = 0; k < 2; k++)
            {
                var o = RandomOffset(80, 99);
                _tasks.Add(new Sprite { Point = () => at, Data = data, Frames = spark, Left = spark.Count > 0 ? spark[0].Duration : 1, Once = true, At = (at.X + o.X, at.Y + o.Y, at.Z + o.Z) });
            }
        }
        ((int, int, int), (int, int, int))? Bolt() => clock switch
        {
            < 8 => (from, from),
            < 9 => (from, to),
            < 41 => (to, to),
            < 42 => (to, from),
            _ => null,
        };
        Uses(data);
        _tasks.Add(new Arc { Point = () => to, Ends = Bolt, Data = data, Width = 10, Frames = 58, Cells = [(40, 8), (40, 36)] });
        _tasks.Add(new Arc { Point = () => to, Ends = Bolt, Data = data, Width = 5, Frames = 58, Cells = [(72, 64), (72, 92)] });
        _tasks.Add(new Spawner
        {
            Point = () => to, Frames = 58,
            Each = () =>
            {
                if (clock < 8) Sparks(from);
                else if (clock >= 9 && clock < 41) Sparks(to);
                else if (clock >= 42)
                {
                    // The burst's object (0x801CC2C4) hurts the target as it starts.
                    if (clock == 42) hurt?.Invoke();
                    var o = RandomOffset(80, 50);
                    var frames = puffs[_random() % 2];
                    _tasks.Add(new Sprite { Point = () => to, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, Once = true, At = (to.X + o.X, to.Y + o.Y, to.Z + o.Z), Scale = 0x1000 + (_random() & 0xFFF) });
                }
                clock++;
            },
        });
    }

    /// <summary>
    /// One frame of a trail's growth (group 51, 0x801CBF50): the curve's three points are offsets from a base, kept
    /// between frames (0x801CEE18). Gathering (0x801CB0D0 with 80): the first point is the last curve's end, the middle
    /// one a random offset of 160 (0x800C7C94 with 99 to 100 hundredths), the end one of 40; the base is the place. The
    /// bolt from a to b (0x801CB184): the first point is a − b plus the last end, the middle one half of a − b, 300
    /// higher and thrown across by rand((|dx| + |dz|) ÷ 4) in x and z, the end zero; the base is b. Then six nodes
    /// (0x801CB350, its count reset each frame): the base plus the curve at t = 0 to 5 of 6 (0x801CB000).
    /// </summary>
    private void GrowArc(Arc arc)
    {
        if (arc.Ends() is not { } ends) return;
        var (a, b) = ends;
        (int X, int Y, int Z) p0, p1, p2, base_;
        if (a == b)
        {
            p0 = arc.End;
            p1 = RandomOffset(160, 99);
            p2 = RandomOffset(40, 99);
            base_ = a;
        }
        else
        {
            int dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
            p0 = (dx + arc.End.X, dy + arc.End.Y, dz + arc.End.Z);
            int across = Math.Max(1, (Math.Abs(dx) + Math.Abs(dz)) / 4);
            p1 = (dx / 2 + _random() % across, dy / 2 - 300, dz / 2 + _random() % across);
            p2 = (0, 0, 0);
            base_ = b;
        }
        arc.End = p2;
        const int Steps = 6;
        for (int t = 0; t < Steps; t++)
        {
            int u = Steps - t, w = Steps * Steps;
            double x = (u * u * p0.X + 2 * t * u * p1.X + t * t * p2.X) / (double)w, y = (u * u * p0.Y + 2 * t * u * p1.Y + t * t * p2.Y) / (double)w, z = (u * u * p0.Z + 2 * t * u * p1.Z + t * t * p2.Z) / (double)w;
            arc.Nodes.Add((base_.X + x, base_.Y + y, base_.Z + z, 0x100, 8, arc.Count++));
            if (arc.Nodes.Count > 72) arc.Nodes.RemoveAt(0);
        }
    }

    /// <summary>
    /// A trail's drawing (0x801CB76C in group 51, 0x801CBC70 in group 35): at each node the quad's edge stands across the
    /// screen direction there (the mean of the two segments' angles, 0x801CB6DC) by the call's width on either side;
    /// each quad between two nodes is a cell of the trail's table by turns (the node's number + its place), grey at
    /// 255 × its brightness ÷ 8, semi-transparent and added (page 0x2D, mode 1).
    /// </summary>
    private void DrawArc(Arc arc)
    {
        var texture = PageOf(arc.Data, arc.Clut);
        int Px(double v) => (int)(v * 256);
        var screen = new Vector2?[arc.Nodes.Count];
        for (int i = 0; i < arc.Nodes.Count; i++) screen[i] = _project(Px(arc.Nodes[i].X), Px(arc.Nodes[i].Y), Px(arc.Nodes[i].Z));
        Vector2? Across(int i)
        {
            Vector2? before = i > 0 && screen[i - 1] is { } a && screen[i] is { } b ? b - a : null;
            Vector2? after = i + 1 < screen.Length && screen[i] is { } c && screen[i + 1] is { } d ? d - c : null;
            float? angleBefore = before is { } v0 && v0.LengthSquared() > 0 ? MathF.Atan2(v0.Y, v0.X) : null;
            float? angleAfter = after is { } v1 && v1.LengthSquared() > 0 ? MathF.Atan2(v1.Y, v1.X) : null;
            float angle;
            if (angleBefore is { } x && angleAfter is { } y)
            {
                float turn = y - x;
                if (turn > MathF.PI) turn -= MathF.Tau; else if (turn < -MathF.PI) turn += MathF.Tau;
                angle = x + turn / 2;
            }
            else if (angleBefore is { } only) angle = only;
            else if (angleAfter is { } only2) angle = only2;
            else return null;
            return new Vector2(-MathF.Sin(angle), MathF.Cos(angle)) * arc.Width;
        }
        for (int i = 0; i + 1 < arc.Nodes.Count; i++)
        {
            if (screen[i] is not { } a || screen[i + 1] is not { } b || Across(i) is not { } wa || Across(i + 1) is not { } wb) continue;
            var n0 = arc.Nodes[i];
            float bright = n0.Bright / 8f;
            var colour = new Color(bright, bright, bright);
            var (u, v) = arc.Cells[(n0.Number + i) % arc.Cells.Length];
            float u0 = u / 256f, u1 = (u + arc.CellWidth) / 256f, v0 = v / 256f, v1 = (v + arc.CellHeight) / 256f;
            DrawPrimitive([a - wa, a + wa, b + wb, b - wb], [colour, colour, colour, colour],
                [new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1)], texture);
        }
    }

    /// <summary>
    /// Vortex (effect 500, group 5, BATLOVR record 60, 0x801CBF10 at the cast's key, then 0x801CB220 each frame for 32
    /// frames; read as the user's allowed last resort). The funnel (+0x54 = 15 levels, its grow +0x58 up to 8 by 1 a
    /// frame, its age +0x5C 8 more a frame) moves from target to target, ten frames each, the target it is on turning
    /// 0x180 a frame (its +0x3E) and hurt when the age is a multiple of 6 (<paramref name="hurt"/>). One frame in eight
    /// (rand &amp; 7) a flat ring at its foot (the executable's 0x800C6154: 10 segments, radius 50, 5 more and its fade
    /// 5 less a frame, 0x801CB1BC), and every other frame (rand &amp; 1) a scrap (sprite set 1, sequence 0) set off
    /// within 64 of the foot across and up to 200 high, at a scale of 0x800 + rand &amp; 0xFFF: each frame (0x801CB000)
    /// it is pulled about the funnel's centre at its bearing + 0x200 by sin and cos × 96 ÷ (24 × distance + 4096), its
    /// height by −8, its velocity in 32nds; its life (255) falls by 6 and its colour is (life ÷ 3, life ÷ 2, life).
    /// The funnel (0x801CB5D0) is a grid of 16 by 16 points: level i, point j at the angle 192 × the frame count + j ×
    /// 4096 ÷ 15, across (sin &gt;&gt; 8) × (8 + 2i) and (cos &gt;&gt; 8) × (8 + 2i), swayed by sin and cos (age × 32 +
    /// 0x300 i) × 16 i ÷ 4096, at −sin(i × 1024 ÷ 15) ÷ 8 high, all × grow ÷ 10 ÷ 2, about its place; each quad of
    /// neighbouring points is the strip u 224–247, v 0–103 of the page in table 0x7A00, grey at 128 × (256 − age) ÷ 256.
    /// </summary>
    public void Vortex(BattleEffectData data, IReadOnlyList<(int X, int Z)> places, Action<int> turnTarget, Action<int>? hurt = null)
    {
        if (places.Count == 0) return;
        var scrap = data.Sequence(1, 0);
        int clock = 0;
        _tasks.Add(new Funnel
        {
            Point = () => (places[0].X, 0, places[0].Z), Data = data, At = places[0],
            Steps = f =>
            {
                int k = Math.Min(clock / 10, places.Count - 1), n = Math.Min(k + 1, places.Count - 1);
                double u = (clock % 10) / 10.0;
                f.At = (places[k].X + (places[n].X - places[k].X) * u, places[k].Z + (places[n].Z - places[k].Z) * u);
                f.Grow = Math.Min(8, f.Grow + 1);
                if (f.Age % 6 == 0) hurt?.Invoke(k);
                turnTarget(k);
                var centre = f.At;
                var foot = ((int)f.At.X, 0, (int)f.At.Z);
                if ((_random() & 7) == 0)
                    _tasks.Add(new Disc
                    {
                        Point = () => foot, Segments = 10, Radius = 50, Grow = 5, FadeStep = 5, Bands = [127 / 255f, 175 / 255f, 1f],
                        Colours = [Byte(0, 0, 0), Byte(127, 127, 0), Byte(0, 0, 255)], Turn = Basis.Identity,
                    });
                if ((_random() & 1) == 0)
                {
                    int life = 0xFF;
                    (int X, int Y, int Z) velocity = (0, 0, 0);
                    _tasks.Add(new Sprite
                    {
                        Point = () => foot, Data = data, Frames = scrap, Left = scrap.Count > 0 ? scrap[0].Duration : 1,
                        At = (f.At.X + _random() % 128 - 64, -(_random() % 200), f.At.Z + _random() % 128 - 64),
                        Scale = 0x800 + (_random() & 0xFFF), Tint = (0xFF / 3, 0xFF / 2, 0xFF),
                        Path = sp =>
                        {
                            double dx = centre.X - sp.At.X, dz = centre.Z - sp.At.Z;
                            int bearing = (int)Math.Round(Math.Atan2(dx, dz) * 4096 / Math.Tau) + 0x200, distance = Math.Max(1, (int)Math.Sqrt(dx * dx + dz * dz));
                            int pull = distance * 24 + 0x1000;
                            int ax = (int)(Math.Sin(bearing * Math.Tau / 4096) * 4096) * 96 / pull, az = (int)(Math.Cos(bearing * Math.Tau / 4096) * 4096) * 96 / pull;
                            velocity = (velocity.X + ax, velocity.Y - 8, velocity.Z + az);
                            sp.At = (sp.At.X + (velocity.X >> 5), sp.At.Y + (velocity.Y >> 5), sp.At.Z + (velocity.Z >> 5));
                            life -= 6;
                            sp.Tint = (Math.Max(0, life) / 3, Math.Max(0, life) / 2, Math.Max(0, life));
                            return life >= 0;
                        },
                    });
                }
                f.Age += 8;
                f.Clock++;
                return ++clock < 32;
            },
        });
    }

    /// <summary>
    /// Freeze (effect 800, group 8, BATLOVR record 63, 0x801CBF7C at the cast's key; per target 0x801CB950 for 64
    /// frames): in about one frame in three, two frost sprites (set 1, sequence 0; 0x801CB6B0: velocity and acceleration
    /// in 32nds, a life of 255 less 12 a frame, about 21 frames) on opposite sides of the target, on the floor at a radius
    /// of 32 + twice the frames left, rising (acceleration −8). Then an ice crystal stands over the target (model section
    /// 16 at its foot, 0x801CB3F4/0x801CB448: its width and depth at 0x1800, its height growing 0x800 a frame from 0 to
    /// 0x1800) and the target is drawn in the effect's ice texture (its +0xA7 = 3 with a fixed texture window, through
    /// <paramref name="freeze"/>) for 15 frames; then it breaks (0x801CB828): the crystal goes, the target is hurt
    /// (<paramref name="hurt"/>) and a ring spreads at its foot (0x801CB4D8 with the executable's 0x800C6B30: 16 segments
    /// from radius 6, 5 more a frame, fading 16 a frame; cyan (0, 128, 128) within, grey (128, 128, 128) about, black at
    /// the rim).
    /// </summary>
    public void Freeze(BattleEffectData data, (int X, int Y, int Z) at, Action<bool> freeze, Action? hurt = null)
    {
        var frost = data.Sequence(1, 0);
        int left = 64, held = 15;
        bool broken = false;
        _tasks.Add(new Spawner
        {
            Point = () => at, Frames = 64 + 15 + 1,
            Each = () =>
            {
                if (left > 0)
                {
                    if (_random() % 3 == 0)
                    {
                        double a = (_random() & 0xFFF) * Math.Tau / 4096;
                        int r = 32 + 2 * left;
                        foreach (int side in new[] { 1, -1 })
                            _tasks.Add(new Sprite
                            {
                                Point = () => at, Data = data, Frames = frost, Left = frost.Count > 0 ? frost[0].Duration : 1,
                                At = (at.X + side * Math.Sin(a) * r, 0, at.Z + side * Math.Cos(a) * r), Acceleration = (0, -8, 0), ColourStep = -6,
                            });
                    }
                    if (--left == 0)
                    {
                        freeze(true);
                        Uses(data);
                        _tasks.Add(new Model
                        {
                            Point = () => at, Pieces = data.Model(16), At = (at.X, 0, at.Z), Scale = 0x1800, ScaleY = 1,
                            Steps = m => { m.ScaleY = Math.Min(0x1800, m.ScaleY + 0x800); return !broken; },
                        });
                    }
                }
                else if (held > 0 && --held == 0)
                {
                    freeze(false);
                    broken = true;
                    hurt?.Invoke();
                    var grey = Byte(128, 128, 128);
                    _tasks.Add(new Ring
                    {
                        Point = () => (at.X, 0, at.Z), Segments = 16, Size = 6, Grow = 5, FadeStep = 16,
                        Inner = Byte(0, 128, 128), Middle = grey, Outer = grey, Rim = new Color(0, 0, 0),
                    });
                }
            },
        });
    }

    /// <summary>
    /// Lock On (effect 2302, group 23, BATLOVR record 78, 0x801CC3BC at the act's key, then 0x801CC1BC; drawn each frame by
    /// 0x801CB798 for the effect's run): a head-up panel over the screen, in screen pixels of the 320 by 240 layout, in
    /// the battle's head-up page (<see cref="Wol.Games.Wild2.Battle.BattleArchive.HeadUpPage"/>), colour line 485.
    /// Its fade (+0x5C, −6 up to 6, taken at 0 or more) of 6 scales every colour. A shaded semi-transparent panel from
    /// (85, 62) to (235, 162), its top the variant's colour of the table 0x801CC554 (variant % 10: 2 = (0x20, 0x80, 0x20))
    /// and its bottom a quarter of it; six frame pieces of the table 0x801CC574 at (85, 62) + (x, y), cut at (u, v) of
    /// w by h (pieces 4 and 5 repeat the 8 by 8 cell at their (u, v): the drawer sets that texture window); a red
    /// crosshair about (160, 112) with a gap of 15 (lines 110–140 and 180–210 across, 67–97 and 127–157 down, the
    /// across ones at full strength, the down ones at half) and green lines down x 83 from 60 to 163 and across y 163
    /// from 83 to 237; the camera's eye in small digits at (205, 137) ("%5d" a line); three numbers from the frame
    /// count C at (87, 157) ("%04d %04d %04d" of 3C, C and 7C, each mod 9999); and, while C mod 4 is below 2, the phase's
    /// word in letters: SEARCH at (143, 109), LOCK at (152, 109), FIRE! at (149, 109) (ANALYZE at (142, 109) for the
    /// variants of ten or more). The phases (0x801CB660): SEARCH until the camera has arrived (battle flag 0x23, which the
    /// camera's step sets when it is within 31 of where it heads or after 61 frames, 0x800C5700); then LOCK for 17 frames,
    /// at whose end XA track 0x75 plays and the next target, if any, is sought (the camera easing to it, motion 1), else
    /// FIRE! for 17 frames, and the panel ends. The count C is the game's running count (0x800F61CC), one more every
    /// fourth frame (0x800856E0); its start comes from the window code that last reset it, so here it counts from the
    /// battle's first frame (<paramref name="clock"/> ÷ 4).
    /// </summary>
    public void LockOn(Func<(double X, double Y, double Z)> eye, (byte[] Pixels, ushort[] Colours) page, int variant, Func<bool> settled, Action locked, Func<long> clock)
    {
        _headUpPage ??= page;
        _tasks.Add(new Sight { Point = () => (0, 0, 0), Variant = variant, Eye = eye, Settled = settled, Locked = locked, Clock = clock });
    }

    private (byte[] Pixels, ushort[] Colours)? _headUpPage;
    private readonly ImageTexture?[] _headUp = new ImageTexture?[16];

    /// <summary>The head-up page in colour group <paramref name="colour"/> of its line (the drawer's x = colour × 16).</summary>
    private ImageTexture? HeadUp(int colour)
    {
        if (_headUpPage is not { } page || (uint)colour >= 16 || page.Colours.Length < 16 * (colour + 1)) return null;
        return _headUp[colour] ??= ImageTexture.CreateFromImage(PageImage(page.Pixels, page.Colours.AsSpan(16 * colour, 16)));
    }

    private static readonly (int X, int Y, int U, int V, int W, int H)[] SightPieces =
        [(-4, -8, 0, 0, 24, 8), (126, -8, 32, 0, 32, 8), (142, 0, 48, 8, 16, 16), (150, 84, 40, 8, 8, 24), (20, -8, 24, 0, 106, 8), (150, 16, 56, 24, 8, 68)];
    private static readonly (int R, int G, int B)[] SightColours =
        [(0x40, 0x40, 0x80), (0x20, 0x20, 0x80), (0x20, 0x80, 0x20), (0x20, 0x80, 0x80), (0x80, 0x20, 0x20), (0x80, 0x20, 0x80), (0x60, 0x60, 0x10), (0x20, 0x20, 0x20)];

    private void DrawSight(Sight sight)
    {
        if (HeadUp(0) is not { } headUp) return;
        float fade = sight.Fade / 6f;
        var (r, g, b) = SightColours[sight.Variant % 10 & 7];
        Color Byte3(double cr, double cg, double cb) => new((float)(cr / 255), (float)(cg / 255), (float)(cb / 255));
        var top = Byte3(r * fade, g * fade, b * fade);
        var bottom = Byte3(r * fade / 4, g * fade / 4, b * fade / 4);
        DrawPrimitive([new(85, 62), new(235, 62), new(235, 162), new(85, 162)], [top, top, bottom, bottom], null);
        var tint = new Color(fade, fade, fade);
        foreach (var (x, y, u, v, w, h) in SightPieces)
        {
            bool repeats = w > 32 || h > 32;
            if (!repeats) { DrawTextureRectRegion(headUp, new Rect2(85 + x, 62 + y, w, h), new Rect2(u, v, w, h), tint); continue; }
            for (int oy = 0; oy < h; oy += 8)
                for (int ox = 0; ox < w; ox += 8)
                {
                    int cw = Math.Min(8, w - ox), ch = Math.Min(8, h - oy);
                    DrawTextureRectRegion(headUp, new Rect2(85 + x + ox, 62 + y + oy, cw, ch), new Rect2(u, v, cw, ch), tint);
                }
        }
        var red = new Color(fade, 0, 0); var redHalf = new Color(fade * 128 / 255f, 0, 0); var green = new Color(0, fade, 0);
        DrawLine(new(160, 67), new(160, 97), redHalf); DrawLine(new(160, 127), new(160, 157), redHalf);
        DrawLine(new(110, 112), new(140, 112), red); DrawLine(new(180, 112), new(210, 112), red);
        DrawLine(new(83, 60), new(83, 163), green); DrawLine(new(83, 163), new(237, 163), green);
        var (ex, ey, ez) = sight.Eye();
        HeadUpText(205, 137, $"{(int)ex,5}\n{(int)ey,5}\n{(int)ez,5}", false, 0, tint);
        // The game's running count (0x800F61CC, one more every fourth frame: 0x800856E0): (c << 1) + c, c and 7c, each
        // mod 9999 (0x801CBDC4); the word shows while c mod 4 is below 2 (0x801CBEC8).
        long c = sight.Clock() >> 2;
        HeadUpText(87, 157, $"{3 * c % 9999:0000} {c % 9999:0000} {7 * c % 9999:0000}", false, 0, tint);
        if ((c & 3) < 2)
        {
            var (word, wx) = sight.Variant >= 10 ? ("ANALYZE", 142) : sight.Phase switch { 0 => ("SEARCH", 143), 1 => ("LOCK", 152), _ => ("FIRE!", 149) };
            HeadUpText(wx, 109, word, true, sight.Variant >= 10 ? 1 : 0, tint);
        }
    }

    /// <summary>
    /// The drawer's text (0x801CB3F0): letters in 6 by 8 cells (A–Z as cells 0–25 from v 32, '-' 26, '!' 27, digits
    /// cells 32–41; u = cell % 16 × 6, v = cell ÷ 16 × 8 + 32), a step of 6 and a new line of 9; or small digits, 4 by 5
    /// at u = digit × 4, v = 8, a step of 4 and a new line of 6 (anything else as 0); a space steps on.
    /// </summary>
    private void HeadUpText(int x, int y, string text, bool letters, int colour, Color tint)
    {
        if (HeadUp(colour) is not { } page) return;
        int left = x;
        foreach (char c in text)
        {
            if (c == '\n') { x = left; y += letters ? 9 : 6; continue; }
            if (c != ' ')
            {
                if (letters)
                {
                    int cell = c is >= 'A' and <= 'Z' ? c - 'A' : c is >= '0' and <= '9' ? c - '0' + 32 : c == '-' ? 26 : c == '!' ? 27 : 0;
                    DrawTextureRectRegion(page, new Rect2(x, y, 6, 8), new Rect2(cell % 16 * 6, cell / 16 * 8 + 32, 6, 8), tint);
                }
                else
                {
                    int digit = c is >= '0' and <= '9' ? c - '0' : 0;
                    DrawTextureRectRegion(page, new Rect2(x, y, 4, 5), new Rect2(digit * 4, 8, 4, 5), tint);
                }
            }
            x += letters ? 6 : 4;
        }
    }

    /// <summary>
    /// 5200 (group 52, BATLOVR record 107, 0x801CCD1C at the act's key; three parts, each for 48 frames). Part B
    /// (0x801CBDEC, then 0x801CB87C): a hundred sparkles (sprite set 0, sequence 2) within the target's radius and up to
    /// half its height, each after a delay of up to 30 frames rising faster and faster (its count ÷ 4 a frame) and, while
    /// the effect is under 28 frames old, starting again from a new height once it is 20 frames old; every other one is
    /// tinted (64, 64, 128) (the variant's entry of 0x801CCFEC), and all fade from 128 over the 48 frames. Part A
    /// (0x801CC990, drawn by 0x801CC828 through 0x801CC02C): rings started at frames 0 and 8, each turning a quarter over
    /// 32 frames as it widens from 30 (inner to 80, outer to 180) and comes down from 100 above the floor to it; here two
    /// flat rings of those sizes. Part C (0x801CCA8C) turns light 1 about the target (0x8009CE20, 0x100 a frame), easing
    /// its colour to blue (0, 0, 0x4000) over 8 frames and back to black from frame 29 (0x8009CCEC); the battle's models
    /// are drawn unlit here: see <see cref="Light"/>.
    /// </summary>
    public void Glimmer(BattleEffectData data, (int X, int Y, int Z) foot, int radius, int height)
    {
        var sparkle = data.Sequence(0, 2);
        const int Count = 100;
        var counts = new int[Count];
        var sprites = new Sprite[Count];
        int clock = 0;
        int Height() => height / 2 > 0 ? -(_random() % (height / 2)) : 0;
        for (int i = 0; i < Count; i++)
        {
            counts[i] = -(_random() % 30);
            double a = (_random() & 0xFFF) * Math.Tau / 4096;
            int r = radius > 0 ? _random() % radius : 0;
            int k = i;
            var s = sprites[i] = new Sprite
            {
                Point = () => foot, Data = data, Frames = sparkle, Left = sparkle.Count > 0 ? sparkle[0].Duration : 1,
                At = (foot.X + Math.Sin(a) * r, foot.Y + Height(), foot.Z + Math.Cos(a) * r), Hidden = true,
                Tint = (k & 1) != 0 ? (64, 64, 128) : null,
            };
            s.Path = p =>
            {
                if (clock >= 48) return false;
                int c = ++counts[k];
                p.Hidden = c < 0;
                if (c < 0) return true;
                p.At = (p.At.X, p.At.Y - (c >> 2), p.At.Z);
                if (clock < 28 && c >= 20) { counts[k] = 0; p.At = (p.At.X, foot.Y + Height(), p.At.Z); p.Frame = 0; }
                p.Colour = 0x80 - (clock + 1) * 128 / 48;
                return true;
            };
            _tasks.Add(s);
        }
        _tasks.Add(new Spawner
        {
            Point = () => foot, Frames = 48,
            Each = () =>
            {
                if (clock == 0 || clock == 8)
                    _tasks.Add(new Disc
                    {
                        Point = () => foot, Segments = 16, Radius = 30, Grow = 5, FadeStep = 8, Bands = [30 / 180f, 80 / 180f, 1f],
                        Colours = [Byte(0, 0, 0), Byte(64, 64, 255), Byte(0, 0, 0)], Turn = Basis.Identity,
                    });
                clock++;
            },
        });
    }

    /// <summary>
    /// Kalivos's 3600 and 3601 (group 36, BATLOVR record 91: the handler 0x801CC9F8, the actor setup 0x801CC498, the
    /// actor's per-frame routine 0x801CBEB4 and its draw 0x801CC374): a beam of a hundred sprites (sprite set 2, the
    /// effect's section 1, sequence 0, at a scale of 0x1000) standing on the eight points between the actor's point 1
    /// and the target's (0x801CC0BC: i ÷ 8 of the way each) with the line's own gouraud primitive at each of them
    /// (0x801CB1D4) and a band along them (the trail, 0x801CBD5C), and
    /// from the fourteenth frame sixteen sprites, one a frame, bursting at the target (0x801CBD5C: a random
    /// offset 40 to 80 out, a scale of 0x1000 to 0x2000, a sequence of 0 or 1 at random). The sprites stop at the
    /// twentieth frame. The light, the sounds and the hurt are the screen's: <paramref name="phase"/> is the frame.
    /// </summary>
    public void Beam(BattleEffectData data, (int X, int Y, int Z) from, (int X, int Y, int Z) to, Action<int> phase)
    {
        Uses(data);
        // The beam's eight points (0x801CC0BC: the actor's point to the target's, i ÷ 8 of the way each).
        var points = new (double X, double Y, double Z)[8];
        for (int i = 0; i < points.Length; i++)
            points[i] = (from.X + (to.X - from.X) * i / 8.0, from.Y + (to.Y - from.Y) * i / 8.0, from.Z + (to.Z - from.Z) * i / 8.0);
        var frames = data.Sequence(1, 0);
        var sprites = new Sprite[100];
        for (int i = 0; i < sprites.Length; i++)
        {
            var at = points[i % points.Length];
            sprites[i] = new Sprite
            {
                // The sprite plays its sequence once (twenty-four frames; the beam lasts twenty, so the slot's sprite
                // is never replaced) and is hidden from the twentieth frame on.
                Point = () => to, Data = data, Frames = frames, Left = frames.Count > 0 ? frames[0].Duration : 1, At = at, Scale = 0x1000, Once = true,
            };
            _tasks.Add(sprites[i]);
        }
        var sets = new[] { data.Sequence(1, 0), data.Sequence(1, 1) };
        _tasks.Add(new Beamline
        {
            Point = () => to, Points = points, Sprites = sprites, Phase = phase,
            // The burst at the target (0x801CBD5C): from the fourteenth frame sixteen sprites, one a frame (the actor's
            // own count of 16).
            Burst = frame =>
            {
                if (frame < 13 || frame > 28) return;
                var burst = sets[_random() % 2];
                var o = RandomOffset(0x50, 0x32);
                _tasks.Add(new Sprite
                {
                    Point = () => to, Data = data, Frames = burst, Left = burst.Count > 0 ? burst[0].Duration : 1, Once = true,
                    At = (to.X + o.X, to.Y + o.Y, to.Z + o.Z), Scale = 0x1000 + (_random() & 0xFFF),
                });
            },
        });
    }

    /// <summary>
    /// The beam's line (0x801CB1D4). For every one of the hundred entries the effect keeps the executable draws a
    /// gouraud polyline (the kind 0x58) at the entry's own point: three points a pixel wide — the entry's screen
    /// position (SX, SY), (SX + 1, SY) and (SX + 1, SY + 1) — the first coloured blue (0x0000FF), the second a dim
    /// grey (0x3F3F3F) and the third a grey (0x555555). The primitive carries no texture of its own and is not
    /// semi-transparent: the kind 0x5A, which the same routine uses for a point above the screen's top, is not used
    /// here, its argument being 0xFF. The effects' page is in mode 1, so the colours add. The primitive is sorted
    /// among the stage's own by its depth (the GTE's SZ3 divided by eight, kept between 1 and 2039); the effects are
    /// drawn over the stage here, so no depth is kept.
    /// </summary>
    private void DrawBeam(Beamline beam)
    {
        if (!beam.Lit) return;
        // The band along the eight points: the trail the executable draws along them (the trail object 0x801CBD5C),
        // which the repository draws as an untextured band of the ramp's greys.
        var screen = new Vector2?[beam.Points.Length];
        for (int i = 0; i < beam.Points.Length; i++)
            screen[i] = _project((int)(beam.Points[i].X * 256), (int)(beam.Points[i].Y * 256), (int)(beam.Points[i].Z * 256));
        for (int i = 0; i + 1 < screen.Length; i++)
        {
            if (screen[i] is not { } a || screen[i + 1] is not { } b) continue;
            float x = b.X - a.X, y = b.Y - a.Y, length = MathF.Sqrt(x * x + y * y);
            if (length <= 0) continue;
            var across = new Vector2(-y / length, x / length) * 2f;
            float near = (i + 1) / 16f, far = (i + 2) / 16f;
            var colour = new Color(near, near, near, 1);
            var next = new Color(far, far, far, 1);
            DrawPrimitive([a - across, a + across, b + across, b - across], [colour, colour, next, next], null);
        }
        // The line's own primitive: a gouraud polyline a pixel wide at each entry's point.
        foreach (var sprite in beam.Sprites)
        {
            var at = sprite.At;
            if (_project((int)(at.X * 256), (int)(at.Y * 256), (int)(at.Z * 256)) is not { } p) continue;
            int sx = (int)p.X, sy = (int)p.Y;
            DrawPrimitive([new Vector2(sx, sy), new Vector2(sx + 1, sy), new Vector2(sx + 1, sy + 1)],
                [LineBlue, LineDim, LineGrey], null);
        }
    }

    /// <summary>The line primitive's three vertex colours (0x801CB2F8, 0x801CB314 and 0x801CB2E8): blue, a dim grey
    /// and a grey.</summary>
    private static readonly Color LineBlue = Byte(0, 0, 255), LineDim = Byte(63, 63, 63), LineGrey = Byte(85, 85, 85);

    /// <summary>Keeps the effects' drawing inside the drawn area (x, y, width, height on the original screen), as the
    /// console draws only there; null for the whole screen.</summary>
    public void Clip((int X, int Y, int W, int H)? area)
    {
        var item = GetCanvasItem();
        if (area is { } a)
        {
            RenderingServer.CanvasItemSetCustomRect(item, true, new Rect2(a.X, a.Y, a.W, a.H));
            RenderingServer.CanvasItemSetClip(item, true);
        }
        else
        {
            RenderingServer.CanvasItemSetClip(item, false);
            RenderingServer.CanvasItemSetCustomRect(item, false);
        }
    }

    /// <summary>Runs <paramref name="frame"/> with the frame count (0, 1, …) on each of the next <paramref name="frames"/>
    /// frames of the effects' clock, as an effect's own per-frame routine does.</summary>
    public void Over(int frames, Action<int> frame)
    {
        int clock = 0;
        _tasks.Add(new Spawner { Point = () => (0, 0, 0), Frames = frames, Each = () => frame(clock++) });
    }

    private void DrawFunnel(Funnel funnel)
    {
        const int N = 15;
        var texture = PageOf(funnel.Data, 0x7A00);
        static int Sin(int a) => (int)(Math.Sin(a * Math.Tau / 4096) * 4096);
        static int Cos(int a) => (int)(Math.Cos(a * Math.Tau / 4096) * 4096);
        int shade = 0x80 * (0x100 - funnel.Age) >> 8;
        var colour = new Color(Math.Max(0, shade) / 128f, Math.Max(0, shade) / 128f, Math.Max(0, shade) / 128f);
        var points = new Vector2?[N + 1, N + 1];
        for (int i = 0; i <= N; i++)
            for (int j = 0; j <= N; j++)
            {
                int r = 8 + 2 * i, a = 192 * funnel.Clock + (j << 12) / N, sway = funnel.Age * 32 + 0x300 * i;
                int x = (Sin(a) >> 8) * r, z = (Cos(a) >> 8) * r, y = -(Sin((i << 10) / N) >> 3);
                x += (Sin(sway) << 4) * i >> 12;
                z += (Cos(sway) << 4) * i >> 12;
                x = x * funnel.Grow / 10 / 2; y = y * funnel.Grow / 10 / 2; z = z * funnel.Grow / 10 / 2;
                points[i, j] = _project((int)((funnel.At.X + x) * 256), y * 256, (int)((funnel.At.Z + z) * 256));
            }
        Vector2[] uv = [new(224 / 256f, 0), new(247 / 256f, 0), new(247 / 256f, 103 / 256f), new(224 / 256f, 103 / 256f)];
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                if (points[i, j] is not { } p0 || points[i, j + 1] is not { } p1 || points[i + 1, j + 1] is not { } p3 || points[i + 1, j] is not { } p2) continue;
                DrawPrimitive([p0, p1, p3, p2], [colour, colour, colour, colour], [uv[0], uv[1], uv[2], uv[3]], texture);
            }
    }

    private void DrawWaterSheet(WaterSheet sheet)
    {
        const int Cols = 16, Rows = 7;
        var texture = PageOf(sheet.Data, 0x7A40);
        float alpha = sheet.Clock < 60 ? Math.Min(1f, sheet.Clock / 12f) : Math.Max(0f, (80 - sheet.Clock) / 20f);
        var points = new Vector2?[Rows, Cols + 1];
        for (int r = 0; r < Rows; r++)
        {
            int radius = sheet.BaseRadius + sheet.Clock * 2 + r * 6;
            int y = -(r * 36);
            for (int c = 0; c <= Cols; c++)
            {
                int angle = (c & 15) * 256 + sheet.Clock * 64;
                int x = sheet.At.X + (Sin(angle) * radius >> 12);
                int z = sheet.At.Z + (Cos(angle) * radius >> 12);
                points[r, c] = _project(x * 256, y * 256, z * 256);
            }
        }
        float vScroll = ((sheet.Clock * 4) & 63) / 256f;
        for (int r = 0; r < Rows - 1; r++)
        {
            float shade0 = alpha * (1f - r * 0.1f), shade1 = alpha * (1f - (r + 1) * 0.1f);
            var col0 = new Color(0.35f * shade0, 0.7f * shade0, shade0, 0.75f * shade0);
            var col1 = new Color(0.35f * shade1, 0.7f * shade1, shade1, 0.75f * shade1);
            float v0 = vScroll + r * (32f / 256f), v1 = vScroll + (r + 1) * (32f / 256f);
            for (int c = 0; c < Cols; c++)
            {
                if (points[r, c] is not { } p0 || points[r, c + 1] is not { } p1 || points[r + 1, c + 1] is not { } p3 || points[r + 1, c] is not { } p2) continue;
                float u0 = (c * 16) / 256f, u1 = ((c + 1) * 16) / 256f;
                DrawPrimitive([p0, p1, p3, p2], [col0, col0, col1, col1], [new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1)], texture);
            }
        }
    }


    /// <summary>A point a random distance under <paramref name="reach"/> away in a random direction (0x800C7C94).</summary>
    private (int X, int Y, int Z) RandomOffset(int reach, int least = 0)
    {
        float length = reach * (least + _random() % (100 - least)) / 100f;
        var v = Basis.FromEuler(new Vector3(_random() & 0xFFF, _random() & 0xFFF, _random() & 0xFFF) * (MathF.Tau / 4096)) * new Vector3(0, 0, length);
        return ((int)v.X, (int)v.Y, (int)v.Z);
    }

    /// <summary>The effect's texture page in palette <paramref name="clut"/>, colour 0 clear.</summary>
    private ImageTexture PageOf(BattleEffectData data, int clut, bool blended = false)
    {
        foreach (var (d, c, b, t) in _pages) if (ReferenceEquals(d, data) && c == clut && b == blended) return t;
        var texture = ImageTexture.CreateFromImage(PageImage(data.Texture, data.Palette(clut), blended));
        _pages.Add((data, clut, blended, texture));
        return texture;
    }


    /// <summary>A 4-bit page of 256 by 256 (low nibble first) in 16 colours, colour 0x0000 clear.</summary>
    /// <remarks>The retail's semi-transparent primitive (0x800B9334) is drawn with the colour table's semi-transparent
    /// mark (its top bit), which on the PlayStation leaves the colour 0 clear and blends the other fifteen at half
    /// strength. The page is the same either way: the colour 0 is clear.</remarks>
    private static Image PageImage(byte[] pixels, ReadOnlySpan<ushort> colours, bool blended = false)
    {
        var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                // The page is a 4-bit one of 256 by 256: a row is 128 bytes, the low nibble the left texel.
                ushort c = colours[(pixels[y * 128 + x / 2] >> (x % 2 * 4)) & 0xF];
                image.SetPixel(x, y, c == 0 ? new Color(0, 0, 0, 0)
                    : new Color((c & 31) / 31f, (c >> 5 & 31) / 31f, (c >> 10 & 31) / 31f));
            }
        return image;
    }

    /// <summary>One game frame: each effect steps on and is drawn.</summary>
    public void Frame()
    {
        foreach (var task in _tasks) if (task is Arc arc) GrowArc(arc);
        for (int i = _tasks.Count - 1; i >= 0; i--)
            if (!_tasks[i].Step()) _tasks.RemoveAt(i);
        QueueRedraw();
        if (GetNodeOrNull<Blended>("Blended") is { } blended) blended.QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var task in _tasks)
        {
            if (task is Sprite sprite) { if (!sprite.Blended) DrawSprite(sprite); continue; }
            if (task is Disc disc) { DrawDisc(disc); continue; }
            if (task is Whirlwind whirl) { DrawWhirl(whirl); continue; }
            if (task is Arc arc) { DrawArc(arc); continue; }
            if (task is Funnel funnel) { DrawFunnel(funnel); continue; }
            if (task is WaterSheet sheet) { DrawWaterSheet(sheet); continue; }
            if (task is Beamline beam) { DrawBeam(beam); continue; }
            if (task is Sight sight) { DrawSight(sight); continue; }
            if (task is Spawner or Fireball or Model) continue;
            var (x, y, z) = task.Point();
            if (_project(x << 8, y << 8, z << 8) is not { } centre) continue;
            float perUnit = _scale(x << 8, y << 8, z << 8);
            switch (task)
            {
                case Ring ring: DrawRing(ring, centre, ring.Size * 510f / GameProjection * perUnit); break;
                case Spark spark: DrawSpark(spark, x, y, z); break;
            }
        }
    }

    /// <summary>The semi-transparent pass: the sprites the retail draws as semi-transparent primitives, drawn on
    /// <paramref name="item"/> (the node that carries the blend mode).</summary>
    public void DrawBlended(CanvasItem item)
    {
        foreach (var task in _tasks)
            if (task is Sprite sprite && sprite.Blended) DrawSprite(item, sprite);
    }

    private void DrawSprite(Sprite sprite) => DrawSprite(this, sprite);

    private void DrawSprite(CanvasItem item, Sprite sprite)
    {
        if (sprite.Frames.Count == 0 || sprite.Hidden) return;
        int x = (int)sprite.At.X, y = (int)sprite.At.Y, z = (int)sprite.At.Z;
        if (_project(x << 8, y << 8, z << 8) is not { } anchor) return;
        // The retail sizes its sprites against the depth (0x800B9474): the corner times the scale over twelve gives
        // the sprite unit's size in world units, and the world unit takes the projection over the depth, so a sprite
        // unit takes the scale over sixteen times the pixels a world unit takes. The scale is the task's own in
        // 4096ths and the pixels a world unit takes are the projection over the depth.
        float size = _scale(x << 8, y << 8, z << 8) * Math.Max(0, sprite.Scale) * 16f / 4096f;
        float turn = sprite.Turn * MathF.Tau / 4096, cos = MathF.Cos(turn), sin = MathF.Sin(turn);
        float shade = Math.Clamp(sprite.Colour, 0, 255) / 128f;
        var colour = sprite.Tint is { } tint ? new Color(tint.R / 128f, tint.G / 128f, tint.B / 128f) : new Color(shade, shade, shade);
        // The retail draws its effect sprites through the GTE's light matrix (0xE200), so the battle's light tints
        // them: the claw's flash, whose own picture is cool, takes the strike's four times red light and stands the
        // red-orange the footage holds. The sprite faces the camera, so its normal points at the eye.
        //
        // The GTE's light matrix (0xE200) is what a primitive's colour is multiplied by: each light's colour times
        // its direction against the normal, and the three lights' sums making the nine registers. The GTE multiplies
        // a primitive's colour by those registers over sixteen, so the factor is the matrix times sixteen.
        //
        // The strike's light 1 (four times red and once green) with its direction the target's own point tints the
        // flash's picture red, as the footage's burst core (182, 145, 35) shows over the disc's own white
        // (248, 248, 248): the factor is (0.73, 0.18, 0) there.
        if (_lighting is { } lighting)
        {
            var (cx, cy, cz) = _cameraPlace();
            var (dx, dy, dz) = (cx - x, cy - y, cz - z);
            double length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length > 0)
            {
                var (mr, mg, mb) = lighting.Matrix((dx / length, dy / length, dz / length));
                colour = new Color(colour.R * (float)mr, colour.G * (float)mg, colour.B * (float)mb, colour.A);
            }
        }
        // The PlayStation's semi-transparent texture mode (0x2C) adds the texture to the picture at half its own
        // strength, which an additive draw at half the colour's alpha is.
        if (sprite.Blended) colour = new Color(colour.R, colour.G, colour.B, colour.A / 2f);
        foreach (var part in sprite.Frames[sprite.Frame].Parts)
        {
            var c = part.Corners;
            Vector2 Corner(int i)
            {
                float cx = c[2 * i], cy = c[2 * i + 1];
                return anchor + new Vector2(cx * cos - cy * sin, cx * sin + cy * cos) * size;
            }
            float u0 = part.U / 256f, v0 = part.V / 256f, u1 = (part.U + part.Width) / 256f, v1 = (part.V + part.Height) / 256f;
            item.DrawPrimitive([Corner(0), Corner(1), Corner(3), Corner(2)], [colour, colour, colour, colour],
                [new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1)], PageOf(sprite.Data, part.Clut, sprite.Blended));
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
                DrawPrimitive([p0, p1, p2, p3], [inner, outer, outer, inner], null);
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
            DrawPrimitive([centre, centre + d0 * bend, centre + d1 * bend], [inner, middle, middle], null);
            DrawPrimitive([centre + d0 * bend, centre + d0 * radius, centre + d1 * radius, centre + d1 * bend], [outer, rim, rim, outer], null);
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
        DrawPrimitive([apex, ml, mr], [top, middle, middle], null);
        DrawPrimitive([ml, l, r, mr], [middle, bottom, bottom, middle], null);
    }
}
