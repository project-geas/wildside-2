// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The pad as the field reads it each game frame: <see cref="Direction"/> in sixteenths of a turn on the screen (0 up, 4
/// right, 8 down, 12 left; −1 none), the dash button held, and Cross newly pressed.
/// </summary>
public readonly record struct FieldPad(int Direction, bool Dash, bool Confirm, bool Tool = false)
{
    public static readonly FieldPad None = new(-1, false, false);

    /// <summary>The pad direction of the d-pad's four buttons (opposite buttons cancel), or −1.</summary>
    public static int FromButtons(bool up, bool down, bool left, bool right)
    {
        int y = (up ? 1 : 0) - (down ? 1 : 0), x = (right ? 1 : 0) - (left ? 1 : 0);
        return (x, y) switch
        {
            (0, 1) => 0, (1, 1) => 2, (1, 0) => 4, (1, -1) => 6,
            (0, -1) => 8, (-1, -1) => 10, (-1, 0) => 12, (-1, 1) => 14,
            _ => -1,
        };
    }
}

/// <summary>Why a step did not go where the pad asked.</summary>
public enum LeaderBlock : byte
{
    /// <summary>The leader moved (or was not asked to).</summary>
    None,
    /// <summary>A wall: no level ground ahead.</summary>
    Wall,
    /// <summary>A floor edge above a drop (the "oops" edge, <see cref="LeaderMovement"/>).</summary>
    Drop,
}

/// <summary>The sounds a frame of the leader's movement asks for (the executable's effect requests 0x100002..4).</summary>
[Flags]
public enum LeaderSound : byte
{
    None = 0,
    /// <summary>The "oops" at an edge (effect 2 of option 0x10).</summary>
    Oops = 1,
    /// <summary>The leap of a jump or a fall (effect 3 of option 0x10).</summary>
    Jump = 2,
    /// <summary>Landing (effect 4 of option 0x10).</summary>
    Land = 4,
}

/// <summary>The flags of the game state the movement obeys (each a flag of <c>FieldWorld.Flags</c>).</summary>
/// <param name="DashJumps">Flag 1015, which the ledge lesson sets: dashing off an edge jumps instead of "oops".</param>
/// <param name="EdgesHold">Flag 971: an edge stops the leader without the "oops" state.</param>
/// <param name="Quiet">Flag 982: the leap and the landing make no sound (slot 23's entry 8 sets it around the fall into field 13).</param>
/// <param name="Scripted">
/// The input is a script's (the leader's step list), not the player's: the executable clears the pad while an event runs,
/// so the "oops" state lets go, and a scripted walk into an edge stops there without the state (see the remarks).
/// </param>
/// <param name="Terrain">
/// The world map's walking. Established from the executable's field control (0x8004CF9C, read as the user's allowed
/// last resort): on the map the leader's height is the terrain's under it (0x80059558, probed from 32 units above) and
/// the leaps a room's ground faces start (attribute bits 0x4200) are skipped, so the leader never jumps or falls. The
/// step is the rooms' thirteen-probe rule (<see cref="LeaderMovement"/>) answered by the map's own ground query
/// (0x80059558): it reaches <see cref="LeaderMovement.MapProbeReach"/> above each probe instead of 32, reads every face
/// (no attribute 0x40 skip; <see cref="RoomCollision"/>'s map form), never reports a fall, and reports the probe ahead
/// lower than the level as an edge with no further test.
/// </param>
public readonly record struct LeaderRules(bool DashJumps, bool EdgesHold, bool Quiet, bool Scripted = false, bool Terrain = false);

/// <summary>
/// The leader's words of the field-state block (G+0x818) that the movement owns and the event code reads or sets: the
/// "oops" state (+0x5C state, +0x5E facing, +0x60 frame count) and the air state (+0x64 state, +0x66 direction, +0x68
/// fall speed, +0x6A frame count, byte +0x6C the fall's kind, byte +0x6D no forward motion). The fall-out frame count is
/// the executable's global 0x800F5E14.
/// </summary>
public sealed class LeaderState
{
    /// <summary>+0x5C: 0 none, 1 the leader teeters at an edge, 2 it is letting go of the edge.</summary>
    public int Oops;
    /// <summary>+0x5E: the field direction (sixteenths, even) the leader faces over the edge.</summary>
    public int OopsFacing;
    /// <summary>+0x60: frames in the "oops" state.</summary>
    public int OopsCounter;

    /// <summary>+0x64: 0 on the ground, 1 in the air (<see cref="LeaderMovement.Airborne"/>), 2 landed (<see cref="LeaderMovement.Landed"/>).</summary>
    public int Air;
    /// <summary>+0x66: the field direction (sixteenths) of the leap.</summary>
    public int AirDirection;
    /// <summary>+0x68: the fall speed, 24.8 field units a game frame (y grows downward).</summary>
    public int AirVelocity;
    /// <summary>+0x6A: frames of the leap: the crouch counts to <see cref="LeaderMovement.WindUpFrames"/>, landing to <see cref="LeaderMovement.LandedFrames"/>.</summary>
    public int AirCounter;
    /// <summary>
    /// +0x6C: 0 a jump that lands; 1 a fall out of the room (a face of attribute 0x4000 below: the leader falls on,
    /// the screen darkens and the room restarts, <see cref="LeaderMovement.FallOutFadeFrame"/>); 2 a fall onto a face of
    /// attribute 0x200 (field 180 only; not modelled beyond 1).
    /// </summary>
    public int FallOut;
    /// <summary>+0x6D: the leap has no forward motion.</summary>
    public bool AirHold;
    /// <summary>Frames since <see cref="FallOut"/> became non-zero (the executable's 0x800F5E14).</summary>
    public int FallFrames;

    /// <summary>The air state ends (the executable's reset of +0x64..+0x6D on landing).</summary>
    public void ClearAir() { Air = 0; AirDirection = 0; AirVelocity = 0; AirCounter = 0; FallOut = 0; AirHold = false; FallFrames = 0; }

    /// <summary>The "oops" state ends.</summary>
    public void ClearOops() { Oops = 0; OopsFacing = 0; OopsCounter = 0; }
}

/// <summary>
/// The leader's movement on the field under the pad, one step a game frame (30 Hz): direction, speed, the dash, the
/// room's collision (<see cref="RoomCollision"/>), the "oops" at an edge, jumping down and falling. Positions are field
/// units in 24.8 fixed point (y negative up); directions are sixteenths of a turn in the field, direction d walking along
/// (sin, cos)(d / 16 turn), so 0 is +z and 4 is +x, the convention of the actor layer and the dash record. The state the
/// event code shares is <see cref="State"/>.
/// </summary>
/// <remarks>
/// <para><b>Measured on the footage</b> (longplay 276–316 s, the Withered Ruins entrance, camera pitch 512, distance 512,
/// following the leader; the picture's shift between game frames by phase correlation). The 320-wide field picture fills
/// the footage's 686 columns, so a field unit at the leader's depth spans 686 / 320 × 512 / 512 = 2.14 footage pixels
/// across (the field camera's projection distance H 512 at the camera distance 512). Walking moves 9 pixels a frame
/// across in every frame of each walk (4.2 units), from the first frame the pad is held, and stops at once; diagonally (6, 4) pixels, the same speed. The dash
/// ramps from the walking pace (9, 9, 9, 11, 11, 11, 13, 13, 13, 15–17 …) to a steady 17–19 pixels, 17.6 on average:
/// twice the walk. With the dash record's speed 8 (below) that makes the walk 4 units (<see cref="WalkSpeed"/>), the
/// dash 8 (<see cref="DashSpeed"/>) and the ramp about a unit every three frames (<see cref="DashAcceleration"/>). From
/// standing the dash starts slower (the entrance: 4–6 pixels down the screen at first, about 3 units). The camera keeps
/// the leader at the same screen point, walking and dashing (no lag in any measured frame).</para>
/// <para><b>From the executable</b> (its field movement, 0x8004CF9C and the routines it calls, read as the user's allowed
/// last resort; the code's structure is not followed, its rules are): the dash starts while the dash button is held (a
/// dash record of mode 1, speed 8, the leader's facing); the leader's direction of travel is the mean of its facing and
/// the pad's direction, so a turn takes a frame. Each frame the ground query (<see cref="RoomCollision"/>, 32-unit
/// reach from the leader's height) answers thirteen probes ahead (<see cref="Probe"/>): at the step's length 45° left,
/// ahead and 45° right (0–2), at 16 units 90° and 45° left, ahead, 45° and 90° right (3–7) and at 8 units the same
/// (8–12), each with its height, attribute and tilt. The probes at the step's length are <i>level</i> when within
/// <see cref="Level"/> of the leader's height on a face tilted no more than <see cref="SteepTilt"/> (45°),
/// <i>lower</i> when more than that below (a steep face a little below also counts lower), otherwise blocked. The decision over the
/// probes (0x8005A700) reads their heights: the 16-unit probes ahead and 45° to each side must exist, lie no more than 24 below
/// the probe ahead and no more than 12 below the 8-unit probes beside them. Then:
/// <list type="bullet">
/// <item><b>Ahead</b>: the probe ahead is level and the 16-unit probes ahead and 45° to each side exist, lie no more than
/// 24 below it and no more than 12 below the 8-unit probes beside them: the leader steps onto the probe's point (its
/// height too). A face of attribute 0x200 there is a fall instead.</item>
/// <item><b>Slide</b>: otherwise, unless the face ahead is an untextured one (attribute 0x4000), when exactly one 45°
/// side is level with its 16-unit probes (90°, 45°, ahead on that side) existing and no more than 24 below it and no
/// more than 12 below their 8-unit probes, the leader steps onto that side's probe.</item>
/// <item><b>Edge</b>: otherwise, when the probe ahead is lower, the 16-unit probes ahead and 45° to each side exist and
/// the one ahead lies more than 8 below the leader: when the face ahead (or the 8-unit one) has attribute 0x4000 or
/// 0x200 the leader <b>falls</b> (it walks over a pit); otherwise it is at an edge. At an edge the leader stops and,
/// walking, goes into the "oops" state with its sound; dashing, it goes into the "oops" state silently, or once flag
/// 1015 is set (the ledge lesson's end) jumps off without it. Flag 971 makes an edge a plain stop.</item>
/// <item>Otherwise the leader stops (a wall).</item>
/// </list>
/// <b>"Oops"</b> (<see cref="LeaderState.Oops"/> 1): the leader does not move; its first frame does nothing; then Cross
/// jumps, the pad held towards the edge (the same eighth of a turn) keeps the state, and anything else lets go (state
/// 2), which ends the next frame unless only the dash button is held. <b>A jump</b> crouches
/// <see cref="WindUpFrames"/> frames, then leaps with the jump sound (unless flag 982): each frame the fall speed grows
/// by <see cref="Gravity"/> up to <see cref="MaxFallSpeed"/> and is added to the height; while it is below
/// <see cref="StraightFall"/> the leader also moves <see cref="JumpReach"/> units a frame along its direction (a fall
/// out of the room <see cref="FallReach"/>; none when held), onto the probe ahead when that is no higher than the leader
/// and its 16-unit probe exists no more than 24 above it. It lands, with the landing sound, once its height reaches the
/// ground there, and stays landed until its frame count reaches <see cref="LandedFrames"/>. A dash's jump and a fall into
/// a pit start without the crouch. A landing face, or a face under the leap, of attribute 0x4000 makes it a fall out of
/// the room (<see cref="LeaderState.FallOut"/>): the leader never lands; the host darkens the screen from
/// <see cref="FallOutFadeFrame"/> and restarts the room with flag 966 (see FieldHost.Control.cs).</para>
/// <para><b>Not from the executable.</b> Where the probe ahead does not give a valid landing, the retail code keeps
/// testing the landing against that probe's height; here the ground under the leader is used. A leader with no ground
/// within <see cref="Level"/> under it (a script placed it in the air: slot 23's entry 8 puts Ashley 256 units above
/// field 13's floor and the footage, 439.8–440.3 s, shows her drop onto it) falls straight down, as a held leap; the
/// executable's own path for this was not found. A fall of kind 2 (attribute 0x200) is treated as kind 1. The leader's
/// step list (opcode 0x1B) is taken as input under these rules (FieldHost.Control.cs); with the pad cleared during the
/// event the "oops" state lets go within two frames, and an edge met by the list stops the leader without "oops" again:
/// the footage's ledge lesson keeps Ashley at the edge through its narration and then walks her 16 game frames away.</para>
/// <para><b>A script's walk has its own speed.</b> The leader under a step list moves at the speed its actor record holds
/// (opcode 0x19's speed, 24.8 units a tick), not at the player's walk speed: the footage's town of Meria (longplay 5641
/// to 5644.5 s) has the leader walk out of the bakery at the two units a tick slot 3's 0x19 (+0x079BD) gives him, and
/// he stops at the doorstep at (1229, -32, 802), which the projection inverted on the footage's leader gives; the walk
/// at two units a tick reaches (1232, -32, 804), and at the player's four it would go twice as far (1232, -32, 712).
/// The retail's data agrees: of the 5,225 leader step lists in the 128 slots, 4,435 are given a speed first (256 units a
/// tick in 2,540 of them and 512 in 1,471), and the leader's record keeps that speed until another 0x19 changes it.</para>
/// </remarks>
public sealed class LeaderMovement
{
    /// <summary>Walking speed: 4 field units a game frame (24.8).</summary>
    public const int WalkSpeed = 4 << 8;
    /// <summary>The dash's top speed, the dash record's speed 8: 8 field units a game frame (24.8).</summary>
    public const int DashSpeed = 8 << 8;
    /// <summary>A dash's speed from standing: 3 units a frame (the entrance's first dash frames, 24.8).</summary>
    public const int DashStart = 3 << 8;
    /// <summary>The dash's gain a frame: a third of a unit (24.8).</summary>
    public const int DashAcceleration = 0x55;
    /// <summary>A probe within this many units of the leader's height (on a gentle face) is level ground.</summary>
    public const int Level = 8;
    /// <summary>The map's ground query's reach for the step probes (0x80059558 with no reach given: 0x38).</summary>
    public const int MapProbeReach = 56;
    /// <summary>The steepest walkable tilt: 512 4096ths of a turn (45°).</summary>
    public const int SteepTilt = 512;
    /// <summary>A scripted dash's length in game frames when nothing stops it first (an assumption: Length 4096 / 256).</summary>
    public const int ScriptedDashFrames = 16;
    /// <summary><see cref="LeaderState.Air"/> in the air.</summary>
    public const int Airborne = 1;
    /// <summary><see cref="LeaderState.Air"/> just landed.</summary>
    public const int Landed = 2;
    /// <summary>The jump's crouch: frames before the leap.</summary>
    public const int WindUpFrames = 8;
    /// <summary>The landed state lasts until the leap's frame count reaches 16 (7 frames after the leap's 9).</summary>
    public const int LandedFrames = 16;
    /// <summary>The fall speed's gain a frame: 2 units (24.8).</summary>
    public const int Gravity = 0x200;
    /// <summary>The fastest fall: 16 units a frame (24.8).</summary>
    public const int MaxFallSpeed = 0x1000;
    /// <summary>From this fall speed (8 units a frame) the leap has no forward motion.</summary>
    public const int StraightFall = 0x800;
    /// <summary>A jump's forward motion: 8 units a frame.</summary>
    public const int JumpReach = 8;
    /// <summary>A fall out of the room's forward motion: 4 units a frame.</summary>
    public const int FallReach = 4;
    /// <summary>The fall-out frame on which the screen starts to darken (the executable's count reaching 14).</summary>
    public const int FallOutFadeFrame = 14;
    /// <summary>Attribute bit of an untextured face: below the leader it is a fall out of the room.</summary>
    public const ushort FallOutFace = 0x4000;
    /// <summary>Attribute bit of a face the leader falls onto (field 180).</summary>
    public const ushort FallFace = 0x200;

    /// <summary>The leader's words the event code shares (the field-state block's).</summary>
    public LeaderState State { get; set; } = new();
    /// <summary>The leader's speed this frame (24.8 units a game frame); 0 standing.</summary>
    public int Speed { get; private set; }
    /// <summary>True while the leader dashes (the dash record's mode 1).</summary>
    public bool Dashing { get; private set; }
    /// <summary>The direction the leader faces (field sixteenths).</summary>
    public int Facing { get; set; }
    /// <summary>True in the "oops" state.</summary>
    public bool Oops => State.Oops != 0;
    /// <summary>True while the leader is in the air or landing.</summary>
    public bool InAir => State.Air != 0;
    /// <summary>Why the last step did not go where asked.</summary>
    public LeaderBlock Blocked { get; private set; }
    /// <summary>The sounds the last step asked for.</summary>
    public LeaderSound Sound { get; private set; }

    private int _scriptedFrames = -1;
    private int _scriptedDirection;

    /// <summary>
    /// A scripted dash (player.dash, player.dash_forward): the leader dashes in <paramref name="padDirection"/> (seen
    /// from the camera) without the pad until it is stopped or its frames run out; <see cref="Step"/> ends it.
    /// </summary>
    public void StartScriptedDash(int padDirection)
    {
        _scriptedFrames = ScriptedDashFrames;
        _scriptedDirection = padDirection & 15;
        Dashing = true;
        Speed = Math.Max(Speed, DashStart);
    }

    /// <summary>True while a scripted dash runs.</summary>
    public bool ScriptedDash => _scriptedFrames >= 0;

    /// <summary>The leader stops where it is (control taken away).</summary>
    public void Stop() { Speed = 0; Dashing = false; _scriptedFrames = -1; }

    /// <summary>A field direction from a screen (pad) direction under the camera's yaw (4096ths of a turn).</summary>
    public static int FieldDirection(int padDirection, int yaw) => (padDirection - ((yaw + 128) >> 8)) & 15;

    /// <summary>
    /// The point of probe <paramref name="probe"/> (0..12, the executable's order) around (x, z) for a step of
    /// <paramref name="length"/> units along field angle <paramref name="angle"/> (4096ths of a turn): 0–2 at the step's
    /// length 45° left, ahead and 45° right; 3–7 at 16 units 90° left to 90° right; 8–12 at 8 units the same.
    /// </summary>
    public static (int X, int Z) Probe(int x, int z, int angle, int length, int probe)
    {
        (int turn, int distance) = probe switch
        {
            < 3 => (512 - 512 * probe, length),
            < 8 => (1024 - 512 * (probe - 3), 16),
            _ => (1024 - 512 * (probe - 8), 8),
        };
        double a = (angle + turn) * Math.Tau / 4096;
        return (x + (int)Math.Round(Math.Sin(a) * distance), z + (int)Math.Round(Math.Cos(a) * distance));
    }

    /// <summary>One probe's answer: its point, the ground's height there (null: none within reach), attribute and tilt.</summary>
    private readonly record struct ProbeHit(int X, int Z, int? Y, ushort Attribute, int Tilt);

    /// <summary>What the probes decide for a step (see the remarks).</summary>
    private enum StepKind { Blocked, SlideLeft, Ahead, SlideRight, Edge, Fall }

    /// <summary>
    /// One game frame: the pad (or a running scripted dash) moves the leader at (x, y, z) (24.8) through the room, or the
    /// "oops" state or a leap runs (see the remarks). <paramref name="obstacle"/> answers whether a whole-unit point
    /// (x, z) lies in another actor's box. <paramref name="listedSpeed"/> is the speed a script's step list moves the
    /// leader at (24.8 units a tick, the speed its actor record holds); 0 leaves the leader at the walk speed.
    /// Returns true when the leader moved.
    /// </summary>
    public bool Step(ref int x, ref int y, ref int z, FieldPad pad, int yaw, RoomCollision? room, Func<int, int, bool>? obstacle, LeaderRules rules = default, int listedSpeed = 0)
    {
        Blocked = LeaderBlock.None;
        Sound = LeaderSound.None;
        var state = State;
        if (state.FallOut != 0) state.FallFrames++;
        if (state.Air == Landed)
        {
            Speed = 0;
            if (++state.AirCounter >= LandedFrames) state.ClearAir();
            return false;
        }
        if (state.Air == Airborne)
        {
            Stop();
            return Leap(ref x, ref y, ref z, room, rules);
        }
        if (state.Oops != 0)
        {
            Speed = 0;
            Blocked = LeaderBlock.Drop;
            OopsFrame(rules.Scripted ? FieldPad.None : pad, yaw);
            return false;
        }
        int padDirection = pad.Direction;
        if (_scriptedFrames >= 0)
        {
            if (_scriptedFrames-- == 0) { _scriptedFrames = -1; Dashing = false; padDirection = pad.Direction; }
            else padDirection = _scriptedDirection;
        }
        else
        {
            if (pad.Dash && !Dashing) { Dashing = true; Speed = Math.Max(Speed, DashStart); }
            else if (!pad.Dash) Dashing = false;
            // A dash without a direction runs where the leader faces.
            if (Dashing && padDirection < 0) padDirection = -2;
        }
        int wx = x >> 8, wy = y >> 8, wz = z >> 8;
        bool mapRule = rules.Terrain;
        // A leader with nothing under it within the level drops straight down (see the remarks).
        if (!mapRule && room?.Ground(wx, wy, wz, RoomCollision.MoveReach, out ushort under) is int floor && floor > wy + Level)
        {
            Stop();
            StartLeap(Facing, crouch: false, (under & FallOutFace) != 0 ? 1 : 0);
            state.AirHold = true;
            return false;
        }
        if (padDirection == -1) { Speed = 0; Dashing = false; return false; }
        int target = padDirection == -2 ? Facing : FieldDirection(padDirection, yaw);
        // A script's step list moves the leader at the speed its actor record holds (opcode 0x19), not at the player's
        // walk speed: the footage's town of Meria (longplay 5641 to 5644.5 s) has the leader walk out of the bakery to
        // the orphans at two units a tick, the speed slot 3's 0x19 (+0x079BD) gives him, while the player walks at four.
        Speed = Dashing || _scriptedFrames >= 0 ? Math.Min(DashSpeed, Math.Max(Speed, DashStart) + DashAcceleration) : listedSpeed > 0 ? listedSpeed : WalkSpeed;
        // The direction of travel is the mean of the facing and the target, the short way round.
        int turn = ((target - Facing + 8) & 15) - 8;
        int travel = (Facing + turn / 2) & 15;
        Facing = target;
        if (room == null) return false;
        int length = Math.Max(1, Speed >> 8);
        var probes = new ProbeHit[13];
        for (int i = 0; i < probes.Length; i++)
        {
            var (px, pz) = Probe(wx, wz, travel << 8, length, i);
            int? ground = room.Ground(px, wy, pz, mapRule ? MapProbeReach : RoomCollision.MoveReach, out ushort attribute, out int tilt);
            if (mapRule) attribute = 0;
            if (obstacle?.Invoke(px, pz) == true) ground = null;
            probes[i] = new ProbeHit(px, pz, ground, attribute, tilt);
        }
        var (kind, record) = Decide(probes, wy, mapRule);
        switch (kind)
        {
            case StepKind.Ahead or StepKind.SlideLeft or StepKind.SlideRight:
            {
                var to = probes[kind == StepKind.SlideLeft ? 0 : kind == StepKind.Ahead ? 1 : 2];
                x = to.X << 8; z = to.Z << 8; y = to.Y!.Value << 8;
                return true;
            }
            case StepKind.Fall:
                Stop();
                StartLeap(Dashing ? travel : Facing & ~1, crouch: false, (probes[record].Attribute & FallOutFace) != 0 ? 1 : 2);
                return false;
            case StepKind.Edge:
                Blocked = LeaderBlock.Drop;
                bool dashing = Dashing;
                Stop();
                if (rules.EdgesHold) return false;
                // A scripted walk stops at the edge; its Cross (a list step's bit 0x80) jumps off as Cross does in the
                // "oops" state: slot 25's list 02, 82 walks Lilka to block 55's edge and hops her down onto block 61, as the
                // footage shows (clip 4:47 of her prologue).
                if (rules.Scripted) { if (pad.Confirm) { StartLeap(Facing & ~1, crouch: true, 0); State.AirCounter = 1; } return false; }
                if (dashing && rules.DashJumps) { StartLeap(travel, crouch: false, 0); return false; }
                state.Oops = 1; state.OopsCounter = 0;
                state.OopsFacing = dashing ? travel : Facing & ~1;
                if (!dashing) Sound |= LeaderSound.Oops;
                return false;
            default:
                Blocked = LeaderBlock.Wall;
                if (_scriptedFrames >= 0) { _scriptedFrames = -1; Dashing = false; }
                Speed = 0;
                return false;
        }
    }

    /// <summary>Puts the leader in the air (see the remarks): a jump crouches first, a dash's jump or a fall does not.</summary>
    private void StartLeap(int direction, bool crouch, int fallOut)
    {
        var state = State;
        state.ClearOops();
        state.Air = Airborne;
        state.AirDirection = direction & 15;
        state.AirVelocity = 0;
        state.AirCounter = crouch ? 0 : WindUpFrames;
        state.FallOut = fallOut;
        state.AirHold = false;
        state.FallFrames = 0;
    }

    /// <summary>One frame of the "oops" state (see the remarks).</summary>
    private void OopsFrame(FieldPad pad, int yaw)
    {
        var state = State;
        if (state.Oops == 1)
        {
            if (state.OopsCounter == 0) { state.OopsCounter = 1; return; }
            state.OopsCounter++;
            if (pad.Confirm)
            {
                // The crouch's first frame is this one: the executable's air handler runs after the "oops" one.
                StartLeap(state.OopsFacing, crouch: true, 0);
                state.AirCounter = 1;
                return;
            }
            if (pad.Direction >= 0)
            {
                int held = FieldDirection(pad.Direction, yaw);
                Facing = held;
                if ((held & ~1) != state.OopsFacing) state.Oops = 2;
            }
            else state.Oops = 2;
            return;
        }
        if (!(pad.Dash && pad.Direction < 0)) state.ClearOops();
    }

    /// <summary>One frame in the air (see the remarks).</summary>

    private bool Leap(ref int x, ref int y, ref int z, RoomCollision? room, LeaderRules rules)
    {
        var state = State;
        if (state.AirCounter < WindUpFrames) { state.AirCounter++; return false; }
        if (state.AirCounter == WindUpFrames)
        {
            if (!rules.Quiet) Sound |= LeaderSound.Jump;
            state.AirCounter++;
        }
        state.AirVelocity = Math.Min(state.AirVelocity + Gravity, MaxFallSpeed);
        int reach = state.AirVelocity >= StraightFall || state.AirHold ? 0 : state.FallOut == 0 ? JumpReach : FallReach;
        int wx = x >> 8, wy = y >> 8, wz = z >> 8;
        y += state.AirVelocity;
        if (room == null) return true;
        int angle = state.AirDirection << 8;
        var (ax, az) = Probe(wx, wz, angle, reach, 1);
        var (fx, fz) = Probe(wx, wz, angle, reach, 5);
        int? ahead = room.Ground(ax, wy, az, RoomCollision.MoveReach, out ushort aheadAttribute);
        int? further = room.Ground(fx, wy, fz, RoomCollision.MoveReach);
        int? land;
        ushort landAttribute;
        if (ahead is int a && a >= wy && further is int f && f >= a - 24)
        {
            x = ax << 8; z = az << 8;
            land = a; landAttribute = aheadAttribute;
        }
        else land = room.Ground(wx, wy, wz, RoomCollision.MoveReach, out landAttribute);
        if (state.FallOut == 0 && (landAttribute & FallOutFace) != 0) { state.FallOut = 1; state.FallFrames = 0; }
        if (state.FallOut != 0 || land is not int ground || y < ground << 8) return true;
        y = ground << 8;
        state.Air = Landed;
        if (!rules.Quiet) Sound |= LeaderSound.Land;
        return true;
    }

    /// <summary>The executable's decision over the probes (see the remarks): the kind of step and the probe that decided a fall.</summary>
    private static (StepKind Kind, int Record) Decide(ProbeHit[] p, int y, bool map)
    {
        int Class(ProbeHit hit)
        {
            if (hit.Y is not int h) return 0;
            if (h < y - Level) return 0;
            if (h > y + Level) return 2;
            if (hit.Tilt <= SteepTilt) return 1;
            return h > y ? 2 : 0;
        }
        bool Under(int k, int limit) => p[k].Y is int h && h >= limit;
        bool Near(int k, int inner) => p[k].Y is int h && p[inner].Y is int i && h >= i - 12;
        int c0 = Class(p[0]), c1 = Class(p[1]), c2 = Class(p[2]);
        if (c1 == 1 && p[1].Y is int y1
            && Under(4, y1 - 24) && Under(5, y1 - 24) && Under(6, y1 - 24) && Near(4, 9) && Near(5, 10) && Near(6, 11))
            return ((p[1].Attribute & FallFace) != 0 ? StepKind.Fall : StepKind.Ahead, 1);
        if ((p[1].Attribute & FallOutFace) == 0)
        {
            // The 8-unit probe ahead lower than the level (or missing) spares the 16-unit probe ahead its test.
            bool dipAhead = p[10].Y is not int y10 || y + Level < y10;
            bool left = c0 == 1 && p[0].Y is int y0 && Under(3, y0 - 24) && Under(4, y0 - 24) && Under(5, y0 - 24)
                && Near(3, 8) && Near(4, 9) && (dipAhead || Near(5, 10));
            bool right = c2 == 1 && p[2].Y is int y2 && Under(5, y2 - 24) && Under(6, y2 - 24) && Under(7, y2 - 24)
                && (dipAhead || Near(5, 10)) && Near(6, 11) && Near(7, 12);
            if (left && !right) return ((p[0].Attribute & FallFace) != 0 ? StepKind.Fall : StepKind.SlideLeft, 0);
            if (right && !left) return ((p[2].Attribute & FallFace) != 0 ? StepKind.Fall : StepKind.SlideRight, 2);
        }
        if (c1 != 2) return (StepKind.Blocked, 1);
        // The map's query reports the probe ahead lower as an edge with no further test (0x8005AAD0).
        if (map) return (StepKind.Edge, 1);
        if (p[5].Y is not int y5 || y5 < y + Level || p[4].Y == null || p[6].Y == null) return (StepKind.Blocked, 1);
        if ((p[1].Attribute & (FallOutFace | FallFace)) != 0) return (StepKind.Fall, 1);
        if ((p[10].Attribute & (FallOutFace | FallFace)) != 0) return (StepKind.Fall, 10);
        return (StepKind.Edge, 1);
    }
}
