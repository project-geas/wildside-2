// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The field's actor layer (<see cref="IFieldActors"/>): one <see cref="ActorSprite"/> per entry of the host's actor
/// table, placed at the entry's projected foot point on the 320 by 240 grid of <see cref="FieldHost.ActorLayer"/>. It is
/// the one owner of the actors' motion clocks: <see cref="Frame"/> advances each <see cref="SpriteMotionClock"/> once a
/// game frame (30 Hz) and hands the sprite the frame to show.
/// </summary>
/// <remarks>
/// <para><b>Which motion.</b> An actor added from a P2 record starts on the record's motion, the s16 at +0x04
/// (<see cref="EventRecord.Model"/>): it is a motion number, not a model id. Slot 70's Musketeers hold 1099 and field 249's
/// bank 1 sequence 99 is the Musketeer standing with his back turned; slot 23's ruins Musketeers hold the same, the
/// Commander 1126. Opcode 0x1A and the posing items of 0x1B then name motions directly. Which record words opcode 0x1A
/// -1 and -2 (the actor's own two motions) read is not established: none of the 3,104 reached 0x1A instructions of the
/// retail scripts uses them, so they fault here rather than guess (+0x00 and +0x02 are the candidates: the ruins
/// Musketeers' +0x02 is 107, objects' +0x00 952..999). The leader (the scenario's leading character) is drawn from its
/// character record's own set, bank 19.</para>
/// <para><b>Facing.</b> Ashley's own set (CH0 record 0, established by data inspection of its frames' cels and corners)
/// holds standing poses in 16 facings, sequences 0..15: the five heads 26, 19, 13, 7 and 0 appear unmirrored at 0, 2,
/// 4, 6, 8 (8 blinks: the face) and stored mirrored at 14, 12, 10 (the same head cels with the corners swapped); odd
/// sequences are the sixteenths between. The poses turn the other way round from the field's directions: the picture n
/// is the direction 16 - n, so the picture 4 is the west profile and the picture 12 the east one (mirrored in the
/// data), the picture 0 the back and the picture 8 the front. The footage settles which is which: Ashley talks to the
/// Musketeer on her right at longplay 284 s and faces right. Walking (16..20), starting to run (21..25), running
/// (26..30), stopping (31..35) and more hold five sequences each, in that same order of heads (the directions 0, 14,
/// 12, 10 and 8), and the east side is their mirror. The field's actor motions follow the same pattern: field 249's
/// and field 7's Musketeer at 99..103 turns step by step from his back to his face. So a motion with a facing is a
/// group of five: sequence <c>motion + k</c> for the actor's facing relative to the camera, rounded up to an eighth of
/// a turn (<see cref="Directional"/>). An actor whose facing is clear
/// (opcode 0x19 facing -2, as every actor of the truck briefing is set up) plays its motion's sequence as numbered.
/// The relative facing is the actor's direction plus the camera yaw in sixteenths: direction d walks along
/// (sin, cos)(d/16 turn) (the host's step walk) and the camera at yaw w looks along (−sin w, cos w), so direction 0 is
/// seen from behind at yaw 0. That direction 8 faces the camera agrees with the set (sequence 8 blinks).</para>
/// <para><b>Mirror bit.</b> Mode bit 7 of opcode 0x1A (238 uses) draws the motion mirrored. Data: slot 70 +0x2D96 sets
/// a row of Musketeers to 1116 and 1115 with mode 0 and to 1117 with mode 0x80, the pattern of one pose and its mirror.
/// This is a reading of the data not yet compared with footage.</para>
/// <para><b>Motion end.</b> Opcode 0x0E -4 waits until <see cref="MotionEnded"/>: a sequence that stops on a holding
/// key has ended there, a looping one at its first wrap (slot 70 +0x1A39 plays Ashley's 4001 with mode 1 and waits for
/// it before the next window; the footage's gap there is the motion's length).</para>
/// </remarks>
public partial class FieldActors : Node2D, IFieldActors
{
    /// <summary>One actor's view: its sprite and the motion it plays.</summary>
    private sealed class ActorView(ActorSprite sprite)
    {
        public readonly ActorSprite Sprite = sprite;
        public ActorMotion? Motion;
        public int Mode;
        public SpriteMotionClock? Clock;
        public int Sequence = -1;
        public bool Mirrored;
        public bool Shown = true;
        public bool Paused;
        /// <summary>Clock steps a game frame: 1, or 2 for a marker sprite (see <see cref="PlaceMarkerSprites"/>).</summary>
        public int Steps = 1;
        public int LastX, LastZ;
        public bool HasLastPosition;
        public bool Moving;
        /// <summary>The motion names a sequence the bank of the room does not hold, so the actor shows no picture.</summary>
        public bool Unresolved;
    }

    private readonly Dictionary<FieldActor, ActorView> _views = new(ReferenceEqualityComparer.Instance);

    /// <summary>The room's depth picture the sprites are hidden behind (<see cref="ActorSprite.Occlude"/>); null draws them over the room.</summary>
    public Texture2D? RoomDepth { get; set; }

    /// <summary>The room picture's top-left and size on the canvas the sprites draw on (the host's), for the depth test.</summary>
    public Func<(Vector2 Origin, Vector2 Size)>? RoomPicture { get; set; }
    private ActorMotionBanks? _banks;
    private FieldActor? _leader;
    private GuidedMove? _guided;
    private int _yaw;
    private bool _running;
    /// <summary>The leader's pose group this frame instead of standing or walking, or -1.</summary>
    private int _leaderPose = -1;
    private Texture2D? _shadowTexture;

    private Texture2D? GetShadowTexture()
    {
        if (_shadowTexture != null) return _shadowTexture;
        var content = GetNodeOrNull<Wol.Games.Wild2.Runtime.RetailContent>("/root/RetailContent");
        if (content?.SystemPictures is not { } pictures) return null;
        return _shadowTexture = ImageTexture.CreateFromImage(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(pictures.ActorShadow()));
    }

    /// <summary>The leader's own motions are in bank 19; standing is sequence = direction, walking starts at 16.</summary>
    public const int LeaderWalk = 16;
    /// <summary>The leader's running group (26..30), shown while it dashes at the dash record's speed 8 or more.</summary>
    public const int LeaderRun = 26;
    /// <summary>
    /// The leader's poses of the "oops" state and of a leap, groups of five in Ashley's set (CH0 record 0, bank 19),
    /// chosen by inspecting the set's frames against the footage (the executable's choice of motion was not read):
    /// 61..65 loop four keys of 6 frames, leaning forward with the arms out, the footage's "oops" (longplay 494.5–505 s,
    /// field 13); 41..45 hold one frame each, a leap with the legs drawn up (the jump); 51..55 loop two keys of 2 frames,
    /// the arms flung up, the footage's fall into field 12's pit (436.8–437.2 s); 46..50 hold a crouch with the arms out,
    /// the footage's landing in field 13 (440.3 s), also the jump's crouch before the leap.
    /// </summary>
    public const int LeaderOops = 61, LeaderLeap = 41, LeaderFlail = 51, LeaderCrouch = 46;

    /// <summary>The sprite drawn for <paramref name="actor"/>, or null.</summary>
    public ActorSprite? SpriteOf(FieldActor actor) => _views.TryGetValue(actor, out var view) ? view.Sprite : null;

    /// <summary>The sequence <paramref name="actor"/> shows and whether it is mirrored, or null.</summary>
    public (int Sequence, bool Mirrored)? Showing(FieldActor actor) =>
        _views.TryGetValue(actor, out var view) && view.Clock != null ? (view.Sequence, view.Mirrored) : null;

    public void EnterRoom(ActorMotionBanks banks, FieldActor leader, bool fresh = false)
    {
        _banks = banks;
        _leader = leader;
        foreach (var (actor, view) in _views)
            if (!ReferenceEquals(actor, leader)) view.Sprite.QueueFree();
        var kept = _views.GetValueOrDefault(leader);
        _views.Clear();
        _markerSprites.Clear();
        _effectSprites.Clear();
        _guided = null;
        // A field entry shows the leader again (the camp hides Ashley; the ruins' footage shows her from the fade-in).
        if (kept != null) { _views[leader] = kept; kept.Clock = null; kept.Sequence = -1; kept.Shown = true; if (fresh) { kept.Motion = null; kept.Mode = 0; kept.Paused = false; } }
        else _views[leader] = AddView();
    }

    public void InvalidateTextures()
    {
        foreach (var view in _views.Values) view.Sprite.InvalidateTextures();
    }

    public void SwapLeaderBank(ActorMotionBanks banks)
    {
        _banks = banks;
        if (_leader != null && _views.TryGetValue(_leader, out var view))
        {
            view.Clock = null;
            view.Sequence = -1;
            view.Sprite.InvalidateTextures();
        }
    }

    private ActorView AddView()
    {
        var sprite = new ActorSprite();
        AddChild(sprite);
        return new ActorView(sprite);
    }

    private ActorView View(FieldActor actor)
    {
        if (!_views.TryGetValue(actor, out var view)) _views[actor] = view = AddView();
        return view;
    }

    /// <summary>
    /// The room's marker sprites (<see cref="EventRecord.MarkerSprite"/>: the brazier flames): one sprite playing the
    /// record's motion at each of its markers, on the ground point the marker gives, with no facing. They are not actors
    /// of the table (a record may stand at several markers) and leave with the room (<see cref="EnterRoom"/>); their
    /// clocks are this layer's like the actors', but step twice a game frame: the flames' sequence holds each of its eight
    /// frames 4 steps, and the footage's flames repeat every 16 game frames (longplay 290–295 s, field 7's flame over the
    /// walkway while a window holds the camera: the picture matches itself at a lag of 16 frames, at no shorter lag;
    /// eight distinct pictures), so a step there is a 60 Hz field. Whether other sets the game animates this way do the same is
    /// not established. A new list replaces
    /// the one placed before (a slot that takes over reads the markers by its own records).
    /// </summary>
    public void PlaceMarkerSprites(IEnumerable<(int Motion, int X, int Y, int Z)> sprites)
    {
        foreach (var placed in _markerSprites)
            if (_views.Remove(placed, out var old)) old.Sprite.QueueFree();
        _markerSprites.Clear();
        foreach (var (motion, x, y, z) in sprites)
        {
            var sprite = new FieldActor();
            sprite.Position.Set(x << 8, y << 8, z << 8);
            var view = View(sprite);
            view.Motion = new ActorMotion(ActorMotionKind.Motion, motion);
            view.Steps = 2;
            _markerSprites.Add(sprite);
        }
    }

    /// <summary>
    /// The room's effect sprites (FieldHost.Gems.cs: the gems' sparkles): one sprite playing <paramref name="motion"/> at
    /// each point (whole units), a pool kept across frames so each keeps its clock; the sprites past the points' count are
    /// hidden. They leave with the room like the marker sprites.
    /// </summary>
    public void ShowEffectSprites(int motion, IReadOnlyList<(int X, int Y, int Z)> points)
    {
        while (_effectSprites.Count < points.Count)
        {
            var sprite = new FieldActor();
            View(sprite).Motion = new ActorMotion(ActorMotionKind.Motion, motion);
            _effectSprites.Add(sprite);
        }
        for (int i = 0; i < _effectSprites.Count; i++)
        {
            var view = View(_effectSprites[i]);
            view.Shown = i < points.Count;
            if (i < points.Count) _effectSprites[i].Position.Set(points[i].X << 8, points[i].Y << 8, points[i].Z << 8);
        }
    }

    private readonly List<FieldActor> _effectSprites = new();

    /// <summary>The marker sprites placed in the room, for the checks.</summary>
    public IReadOnlyList<FieldActor> MarkerSprites => _markerSprites;

    private readonly List<FieldActor> _markerSprites = new();

    public void Add(FieldActor actor, EventRecord? record)
    {
        var view = View(actor);
        view.LastX = actor.Position.X; view.LastZ = actor.Position.Z; view.HasLastPosition = true;
        // An object's +0x04 is a room model (drawn by the room view), not a motion: it shows no sprite.
        if (record is { Model: >= 0 } r && (r.Kind & 0x80) == 0) view.Motion = new ActorMotion(ActorMotionKind.Motion, r.Model);
    }

    public void Show(FieldActor actor, bool shown) => View(actor).Shown = shown;

    public bool Shown(FieldActor actor) => _views.TryGetValue(actor, out var view) && view.Shown;

    public void PlayMotion(FieldActor actor, ActorMotion motion, int mode)
    {
        if (motion.Kind != ActorMotionKind.Motion)
            throw new InvalidOperationException($"actor {actor.Id} plays its own motion {motion.Kind}: which record word that is has not been established (no retail script uses it).");
        var view = View(actor);
        view.Motion = motion; view.Mode = mode; view.Paused = false;
        view.Sequence = -1; view.Clock = null;
        // The motion starts now: this game frame's Frame already advances it.
        if (_banks != null) Choose(actor, view, _yaw);
    }

    public void RestartMotion(FieldActor actor)
    {
        if (_views.TryGetValue(actor, out var view)) view.Clock?.Restart();
    }

    public void ToggleMotionPause(FieldActor actor) => View(actor).Paused ^= true;

    /// <summary>An actor without a running motion shows its last frame of one: its animation has ended (as
    /// <see cref="MotionEnded"/> holds for it).</summary>
    private static void Ended(FieldActor actor)
    {
        actor.AnimationByte22 = 1;
        actor.AnimationByte21 = 0;
    }

    /// <summary>
    /// True once the motion has reached its holding key or wrapped; a motion the bank of the room cannot resolve has
    /// ended (it cannot play), and a motion not resolved yet has not ended.
    /// </summary>
    public bool MotionEnded(FieldActor actor) =>
        !_views.TryGetValue(actor, out var view) || view.Motion == null || view.Unresolved
        || view.Clock is { } clock && (clock.Ended || clock.Loops > 0);

    /// <summary>
    /// Opcode 0x1F: the actor walks to the point at its speed, one step a game frame, in a straight line (the retail
    /// path finding, if any, is not established).
    /// </summary>
    public void StartGuidedMove(in GuidedMove move) => _guided = move;

    public bool GuidedMoveRunning => _guided != null;

    /// <summary>Scene objects (opcodes 0x23, 0x24) are the room's models, which are not drawn yet: their clips end at once.</summary>
    public void SetSceneObjectRate(in SceneObjectRate rate) { }
    public void PlaySceneObjectAnimation(in SceneObjectAnimation animation) { }
    public bool SceneObjectDone(int id) => true;
    /// <summary>The shared animation sets (opcode 0x25) belong to the scene objects: there is nothing to load yet.</summary>
    public void RequestSharedAnimations(int set) { }
    public bool SharedAnimationsLoaded => true;
    /// <summary>World objects (opcode 0x29) are not drawn yet.</summary>
    public void PlaceWorldObject(in WorldObject placement) { }

    /// <summary>
    /// Group offset and mirroring for a facing seen from the camera (<paramref name="relative"/>, 0..15 sixteenths):
    /// rounded up to an eighth, 0..4 for directions 0..8 and 3, 2, 1 for 10, 12, 14.
    /// </summary>
    /// <remarks>
    /// The set's poses turn the other way round: its picture n is the direction 16 - n (its picture 4 is the west
    /// profile and its picture 12 the east one, the same head cel with the corners swapped), so the head for the east
    /// side is the west one mirrored: the directions 2, 4 and 6 are the heads 1, 2 and 3 mirrored, and the
    /// directions 10, 12 and 14 are the heads 3, 2 and 1 as they are. Established from the footage (Ashley talks to
    /// the Musketeer on her right at longplay 284 s and faces right) against the set's own pictures.
    /// </remarks>
    public static (int Offset, bool Mirrored) Directional(int relative)
    {
        int eighth = ((relative + 1) >> 1) & 7;
        if (eighth == 0 || eighth == 4) return (eighth, false);  // north and south: the head itself
        if (eighth < 4) return (eighth, true);                    // north-east, east, south-east: the head mirrored
        return (8 - eighth, false);                               // south-west, west, north-west: the head itself
    }

    /// <summary>A direction relative to the camera: the actor's direction plus the camera's yaw, in sixteenths of a turn.</summary>
    public static int Relative(int direction, int yaw) => ((direction << 8) + yaw + 128) >> 8 & 15;

    /// <summary>
    /// The game frame (30 Hz): the actors' motions advance and each actor's picture is chosen, before the camera moves
    /// (the retail's order: the field's actors are updated, then the camera follows the world, then the frame is
    /// drawn; see <see cref="FieldHost.Frame"/>).
    /// </summary>
    public void Frame(FieldWorld world)
    {
        if (_banks == null) { foreach (var view in _views.Values) view.Sprite.Visible = false; return; }
        if (_guided is { } guided) Guide(world, guided);
        int yaw = _yaw = world.Camera.YawApplied;
        _running = world.Dash.Mode != 0 && world.Dash.Speed >= 8;
        var state = world.LeaderState;
        _leaderPose = state.Oops != 0 ? LeaderOops
            : state.Air == LeaderMovement.Landed ? LeaderCrouch
            : state.Air != LeaderMovement.Airborne ? -1
            : state.AirCounter < LeaderMovement.WindUpFrames ? LeaderCrouch
            : state.FallOut != 0 || state.AirHold || state.AirVelocity >= LeaderMovement.StraightFall ? LeaderFlail
            : LeaderLeap;
        foreach (var actor in world.Actors)
            if (!_views.ContainsKey(actor)) Ended(actor);
        foreach (var (actor, view) in _views)
        {
            view.Moving = view.HasLastPosition && (actor.Position.X != view.LastX || actor.Position.Z != view.LastZ);
            view.LastX = actor.Position.X; view.LastZ = actor.Position.Z; view.HasLastPosition = true;
            if (view.Clock is { } running && !view.Paused) for (int step = 0; step < view.Steps; step++) running.Advance();
            Choose(actor, view, yaw);
            if (actor.MotionOffset is { } offset && view.Clock is { } offsetClock) { offsetClock.Offset(offset); actor.MotionOffset = null; }
            // The actor's frame bytes follow the ANIMATION as the executable's actor update keeps them (0x800641B0:
            // the frame advances once a field tick while it is below the frame count less one, and the count is the
            // animation block's first byte); the animation-end task waits for the last frame. The executable's
            // animation lives on the model and is started by the script (actor_set_anim, C0020); the animation's block
            // is in the table the loader 0x8002ECF8 gives for the id 0xDA, whose disc source is not established, so
            // the repository cannot read the frame count. The animation the script's motion (opcode 0x1A) plays stands
            // in for it: the field's own poses - the leader's standing, walking and running, which the field picks as
            // the camera turns - are not the model's animation, so an actor without a motion the script chose has no
            // animation running and its animation is over. (Taking the frame from the field's poses would hold it at
            // the first key for ever, as the poses change every few frames: the main game's slot 3 waits for the
            // leader's animation to end, and its leader only ever stands.)
            if (view.Motion != null && view.Clock is { } shown)
            {
                var sequence = shown.Set.Sequences[shown.Sequence];
                actor.AnimationByte22 = (byte)sequence.KeyCount;
                actor.AnimationByte21 = (byte)(shown.Key - sequence.FirstKey);
            }
            else Ended(actor);
        }
    }

    /// <summary>
    /// The display frame (60 Hz), after the camera has moved: each sprite is placed where the camera's picture puts its
    /// actor, and the sprites are ordered by their distance, so that nearer ones cover farther ones.
    /// </summary>
    /// <remarks>
    /// The room is drawn from the camera as it stands now, so the sprites must be placed with the same camera: placed
    /// with the camera of the frame before, a sprite stood a whole game frame's walk behind the room it stands in, and
    /// the sprites of the actors that stand still (the ruins' Musketeers) jumped as the camera moved on.
    /// </remarks>
    public void Place(IFieldCamera camera)
    {
        if (_banks == null) { foreach (var view in _views.Values) view.Sprite.Visible = false; return; }
        foreach (var (actor, view) in _views)
        {
            var point = view.Clock != null && view.Shown ? camera.Project(actor.Position.X, actor.Position.Y, actor.Position.Z) : null;
            view.Sprite.Visible = point != null;
            if (point is not { } at || view.Clock is not { } clock) continue;
            view.Sprite.Position = at;
            // A sprite pixel is a field unit at the actor's depth (the truck briefing's sprites match the footage's size
            // only so), and nearer sprites cover farther ones. Sprites keep the field's projection distance 512 where the
            // world map sets H 256: Brad by the map's two posts stands about 30 lines tall in the footage (longplay
            // ~50:45), as 512 / depth gives and H / depth would halve (inferred from the footage).
            float scale = camera.ScaleAt(actor.Position.X, actor.Position.Y, actor.Position.Z) * SpriteProjection / camera.ProjectionDistance;
            view.Sprite.Scale = new Vector2(scale, scale);
            // The room's picture starts at this layer's origin (the layer is the room picture's, scaled to its pixels).
            float distance = camera.DepthAt(actor.Position.X, actor.Position.Y, actor.Position.Z);
            // One field unit up (y falls going up) changes the distance by this much; a unit is scale × the layer's 2 canvas pixels.
            float up = camera.DepthAt(actor.Position.X, actor.Position.Y - 256, actor.Position.Z) - distance;
            var (origin, size) = RoomPicture?.Invoke() ?? (Vector2.Zero, new Vector2(640, 480));
            // A field unit at the sprite is scale × the layer's global scale canvas pixels (the layer is scaled to the output).
            // On the world map (ProjectionDistance 256, shallow pitch), flat ground immediately in front of the leader's
            // legs sits closer than the 16-unit field bias, so scale the occlusion bias with the projection ratio.
            float bias = ActorSprite.DepthBias * MathF.Max(1f, SpriteProjection / camera.ProjectionDistance * 3f);
            view.Sprite.Occlude(RoomDepth, distance, scale > 0 ? up / (scale * GetParent<Node2D>().GlobalScale.Y) : 0, origin, size,
                camera.ProjectionDistance < SpriteProjection ? bias : ActorSprite.DepthBias);
            view.Sprite.ShadowTexture = view.Steps == 1 ? GetShadowTexture() : null;
            view.Sprite.Show(clock.Set, Pictures(clock.Set), clock.Frame, view.Mirrored);
        }
        // Draw order: farther (smaller scale) first, so nearer sprites cover them; by child order, so the layer stays
        // under the host's fade and windows.
        var order = new List<ActorSprite>();
        foreach (var view in _views.Values) order.Add(view.Sprite);
        order.Sort((a, b) => a.Scale.X.CompareTo(b.Scale.X));
        for (int i = 0; i < order.Count; i++) MoveChild(order[i], i);
    }

    /// <summary>The projection distance field sprites are sized for (see <see cref="Frame"/>).</summary>
    private const float SpriteProjection = 512f;

    private Wol.Games.Wild2.Field.ISpritePictures Pictures(SpriteSet set) => _banks!.Pictures(set);

    /// <summary>Picks the sequence the actor shows this frame and restarts its clock when it changes.</summary>
    private void Choose(FieldActor actor, ActorView view, int yaw)
    {
        int bank, sequence;
        bool mirrored;
        if (ReferenceEquals(actor, _leader) && view.Motion == null)
        {
            // The leader's own set: standing in 16 facings, or walking in a group of five while it moves.
            int direction = actor.Facing.Kind == ActorFacingKind.Direction ? actor.Facing.Direction : 8;
            int relative = Relative(direction, yaw);
            bank = ActorMotionBanks.CharacterBank;
            if (_leaderPose >= 0)
            {
                var (offset, mirror) = Directional(relative);
                sequence = _leaderPose + offset; mirrored = mirror;
            }
            else if (view.Moving)
            {
                var (offset, mirror) = Directional(relative);
                sequence = (_running ? LeaderRun : LeaderWalk) + offset; mirrored = mirror;
            }
            else { sequence = (16 - relative) & 15; mirrored = false; }
        }
        else if (view.Motion is { } motion)
        {
            bank = motion.Bank; sequence = motion.Sequence; mirrored = (view.Mode & 0x80) != 0;
            if (actor.Facing.Kind == ActorFacingKind.Direction)
            {
                // The retail's directional selector (0x8005D2E4, established from WILDARM2.EXE): when an actor walks
                // (moving, or behaviour 1 in 0x8005D8F4) it indexes the second half of the 16-entry table — +5 for
                // mirrored 5-direction sprites (0x800EB808/0x800EB818) and +8 for asymmetric 8-direction sprites
                // (Flags bit 0x40, 0x800EB828/0x800EB838). That switches standing poses (e.g. Brad's guards 1052 and
                // Buddy 1062 in field 58) to their 4-key walking loops (1057..1061, 1067..1071) while they move.
                int relative = Relative(actor.Facing.Direction, yaw);
                bool walking = view.Moving || actor.Behaviour == 1;
                var set = _banks!.Bank(bank)?.Set;
                if (set != null)
                {
                    int standOffset;
                    bool mirror;
                    int walkStride;
                    if ((actor.Flags & 0x40) != 0)
                    {
                        standOffset = ((relative + 1) >> 1) & 7;
                        mirror = false;
                        walkStride = 8;
                    }
                    else
                    {
                        (standOffset, mirror) = Directional(relative);
                        walkStride = 5;
                    }
                    int offset = walking && sequence + standOffset + walkStride < set.Sequences.Count
                        ? standOffset + walkStride
                        : standOffset;
                    if (sequence + offset < set.Sequences.Count) { sequence += offset; mirrored ^= mirror; }
                }
            }
        }
        else { view.Clock = null; return; }
        if (!_banks!.TryResolve(bank * 1000 + sequence, out var resolved))
        {
            // The bank of the room holds no such sequence: the retail's own data names one motion like
            // that (the Guild Galad Master's 1103 in field 568), and the retail reads past the set's
            // sequences; the actor shows no picture here and its motion is over.
            view.Unresolved = true;
            view.Clock = null;
            return;
        }
        view.Unresolved = false;
        if (view.Clock != null && ReferenceEquals(view.Clock.Set, resolved.Set) && view.Sequence == sequence) { view.Mirrored = mirrored; return; }
        view.Clock = new SpriteMotionClock(resolved.Set, resolved.Sequence);
        view.Sequence = sequence;
        view.Mirrored = mirrored;
    }

    private void Guide(FieldWorld world, GuidedMove move)
    {
        // The running actor is nobody while no actor's script runs, and the retail's statement does nothing then.
        if (world.Actor(move.Actor) is not { } actor) { _guided = null; return; }
        int Target(ActorCoordinate axis, int own, int leader) => axis.Kind switch
        {
            ActorCoordinateKind.Value => axis.Value << 8,
            ActorCoordinateKind.Leader => leader,
            _ => own,
        };
        int tx = Target(move.X, actor.Position.X, world.Leader.Position.X), ty = Target(move.Y, actor.Position.Y, world.Leader.Position.Y),
            tz = Target(move.Z, actor.Position.Z, world.Leader.Position.Z);
        long dx = tx - actor.Position.X, dz = tz - actor.Position.Z;
        double length = Math.Sqrt(dx * dx + dz * dz);
        int speed = Math.Max(256, actor.Speed);
        // The retail's 0x1F arrival check (0x8004EEC4, 0x8004EF28) settles the two axes on their own: each is
        // checked against the target's own value and, when the frame's step reaches it, written into the actor's
        // position; the actor's y is never written. So the move ends exactly on the point and the actor keeps the
        // height of the ground it stands on, which lets a scripted walk follow it (slot 23 entry 68's +0x0368C
        // walks Ashley 8 units south from the point (252, -16, 152) to (252, -32, 144)).
        if (length <= speed) { actor.Position.Set(tx, ReferenceEquals(actor, world.Leader) ? actor.Position.Y : ty, tz); _guided = null; return; }
        actor.Position.X += (int)Math.Round(dx * speed / length);
        actor.Position.Z += (int)Math.Round(dz * speed / length);
        actor.Facing = new ActorFacing(ActorFacingKind.Direction, (int)Math.Round(Math.Atan2(dx, dz) * 8 / Math.PI) & 15);
    }
}

