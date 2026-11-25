// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The pad as the field reads it each game frame: <see cref="Direction"/> in sixteenths of a turn on the screen (0 up, 4
/// right, 8 down, 12 left; −1 none), the dash button held, and Cross newly pressed.
/// </summary>
public readonly record struct FieldPad(int Direction, bool Dash, bool Confirm)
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
    /// <summary>A wall: no ground within reach ahead.</summary>
    Wall,
    /// <summary>A floor edge above a drop: the ground ahead lies more than <see cref="LeaderMovement.Drop"/> below.</summary>
    Drop,
}

/// <summary>
/// The leader's movement on the field under the pad, one step a game frame (30 Hz): direction, speed, the dash, and the
/// room's collision (<see cref="RoomCollision"/>). Positions are field units in 24.8 fixed point (y negative up);
/// directions are sixteenths of a turn in the field, direction d walking along (sin, cos)(d / 16 turn), so 0 is +z and 4
/// is +x, the convention of the actor layer and the dash record.
/// </summary>
/// <remarks>
/// <para><b>Measured on the footage</b> (longplay 276–316 s, the Withered Ruins entrance, camera pitch 512, distance 512,
/// following the leader; the picture's shift between game frames by phase correlation). The 320-wide field picture fills
/// the footage's 686 columns, so a field unit at the leader's depth spans 686 / 320 × 560 / 512 = 2.34 footage pixels
/// across (H = 560 ± 20 gives 2.26–2.43). Walking moves 9 pixels a frame across in every frame of each walk (3.7–4.0
/// units), from the first frame the pad is held, and stops at once; diagonally (6, 4) pixels, the same speed. The dash
/// ramps from the walking pace (9, 9, 9, 11, 11, 11, 13, 13, 13, 15–17 …) to a steady 17–19 pixels, 17.6 on average:
/// twice the walk. With the dash record's speed 8 (below) that makes the walk 4 units (<see cref="WalkSpeed"/>), the
/// dash 8 (<see cref="DashSpeed"/>) and the ramp about a unit every three frames (<see cref="DashAcceleration"/>). From
/// standing the dash starts slower (the entrance: 4–6 pixels down the screen at first, about 3 units). The camera keeps
/// the leader at the same screen point, walking and dashing (no lag in any measured frame).</para>
/// <para><b>From the executable</b> (read as the user's allowed last resort): the dash starts while the dash button is
/// held (a dash record of mode 1, speed 8, the leader's facing); the run animation shows while the dash speed is at
/// least 8; the movement probes the room ahead at thirteen points: at the step's own length along the direction and
/// 45° to each side, at 16 units along the direction and 45° and 90° to each side, and at 8 units the same
/// (<see cref="Probe"/>), each answered by the ground query with a 32-unit reach (<see cref="RoomCollision.MoveReach"/>);
/// the leader's direction of travel is the mean of its facing and the pad's direction, so a turn takes a frame on the
/// way; the field state's "oops" word is set at a floor edge above a drop.</para>
/// <para><b>Not established</b> (the executable's decision over the probes was not read): a step goes ahead when the
/// probes along the direction (at the step, 16 and 8) all find ground less than <see cref="Drop"/> below the leader;
/// otherwise it slides along whichever 45° side passes the same test alone (a wall or edge met at an angle), and stops
/// when neither or both pass; a drop that stops it sets <see cref="Oops"/>. These choices give the footage's stops at
/// the entrance's walls. The drop: in the footage's first "oops" (longplay 494.5 s, field 13) Ashley stops at the edge
/// of the middle platform, 32 units above the floor around it, so a floor 32 below is a drop; smaller drops are not
/// established.</para>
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
    /// <summary>A floor this far or further below the leader ahead is a drop (see the remarks).</summary>
    public const int Drop = 32;
    /// <summary>A scripted dash's length in game frames when nothing stops it first (an assumption: Length 4096 / 256).</summary>
    public const int ScriptedDashFrames = 16;

    /// <summary>The leader's speed this frame (24.8 units a game frame); 0 standing.</summary>
    public int Speed { get; private set; }
    /// <summary>True while the leader dashes (the dash record's mode 1).</summary>
    public bool Dashing { get; private set; }
    /// <summary>The direction the leader faces (field sixteenths).</summary>
    public int Facing { get; set; }
    /// <summary>The field state's "oops": the last step stopped at a floor edge above a drop.</summary>
    public bool Oops { get; private set; }
    /// <summary>Why the last step did not go where asked.</summary>
    public LeaderBlock Blocked { get; private set; }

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

    /// <summary>
    /// One game frame: the pad (or a running scripted dash) moves the leader at (x, y, z) (24.8) through the room.
    /// <paramref name="obstacle"/> answers whether a whole-unit point (x, z) lies in another actor's box. Returns true
    /// when the leader moved.
    /// </summary>
    public bool Step(ref int x, ref int y, ref int z, FieldPad pad, int yaw, RoomCollision? room, Func<int, int, bool>? obstacle)
    {
        Blocked = LeaderBlock.None;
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
        if (padDirection == -1) { Speed = 0; Dashing = false; return false; }
        int target = padDirection == -2 ? Facing : FieldDirection(padDirection, yaw);
        Speed = Dashing || _scriptedFrames >= 0 ? Math.Min(DashSpeed, Math.Max(Speed, DashStart) + DashAcceleration) : WalkSpeed;
        // The direction of travel is the mean of the facing and the target, the short way round.
        int turn = ((target - Facing + 8) & 15) - 8;
        int travel = (Facing + turn / 2) & 15;
        Facing = target;
        if (room == null) return false;
        int wx = x >> 8, wy = y >> 8, wz = z >> 8, length = Math.Max(1, Speed >> 8);
        var ahead = Probe(room, obstacle, wx, wy, wz, travel << 8, length, 1, 5, 10);
        int angle = travel << 8;
        if (ahead != LeaderBlock.None)
        {
            var left = Probe(room, obstacle, wx, wy, wz, (angle + 512) & 4095, length, 1, 5, 10);
            var right = Probe(room, obstacle, wx, wy, wz, (angle - 512) & 4095, length, 1, 5, 10);
            if (left == LeaderBlock.None && right != LeaderBlock.None) angle += 512;
            else if (right == LeaderBlock.None && left != LeaderBlock.None) angle -= 512;
            else
            {
                Blocked = ahead;
                Oops = ahead == LeaderBlock.Drop;
                if (_scriptedFrames >= 0) { _scriptedFrames = -1; Dashing = false; }
                Speed = 0;
                return false;
            }
        }
        Oops = false;
        double radians = angle * Math.Tau / 4096;
        int nx = x + (int)Math.Round(Math.Sin(radians) * Speed), nz = z + (int)Math.Round(Math.Cos(radians) * Speed);
        if (room.Ground(nx >> 8, wy, nz >> 8, RoomCollision.MoveReach) is not int ground) return false;
        x = nx; z = nz; y = ground << 8;
        return true;
    }

    /// <summary>The probes <paramref name="probes"/> (along one direction) for a step: a wall, a drop, or clear.</summary>
    private static LeaderBlock Probe(RoomCollision room, Func<int, int, bool>? obstacle, int x, int y, int z, int angle, int length, params int[] probes)
    {
        foreach (int probe in probes)
        {
            // Probes 1, 5 and 10 lie straight along the angle; the side test passes the side's angle as straight.
            var (px, pz) = Probe(x, z, angle, length, probe);
            if (obstacle?.Invoke(px, pz) == true) return LeaderBlock.Wall;
            if (room.Ground(px, y, pz, RoomCollision.MoveReach) is not int ground) return LeaderBlock.Wall;
            if (ground - y >= Drop) return LeaderBlock.Drop;        }
        return LeaderBlock.None;
    }
}
