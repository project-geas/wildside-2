// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>A fighter as the battle camera sees it: where it stands, its facing, its measures and a model point.</summary>
public readonly record struct CameraSubject(int X, int Z, int Yaw, int Radius, int Height, (int X, int Y, int Z) Point, int Speed = 32, bool Party = false, int ScreenX = 0, int CameraYaw = 0);

/// <summary>
/// The battle camera (read from the executable as the user's allowed last resort): eight records of 0x50 bytes at
/// 0x800FB37C, of which the battle uses record 2 (the overview) and record 3 (an action's camera). A record holds the eye
/// and focus now (+0x20, +0x28) and where they head (+0x30, +0x38); a target routine (+0x01, table 0x800ED30C) sets
/// where they head and motion 3 (+0x02, 0x800C5470) moves them there each frame by +0x14 and +0x16 percent of the way.
/// </summary>
/// <remarks>
/// <para><b>Overview</b> (routine 5, <see cref="EnemyFormation.CameraOf"/>): from the formation's preset; an action's
/// start and end set it with MotionView off (0x800B3108 at 100 %, step 22 at 25 %), so the camera never leaves it.</para>
/// <para><b>Action cameras</b> (MotionView on, step 24 at 0x800B301C): the choice is 0x800ECA48[row × 10 + random % 10],
/// the row a party action's effect group's byte at 0x800EC974 and an enemy's unit record +0xB6 (0x800B388C); the
/// choice names the routine through 0x800ECCA4 (4: 2, 5 and 6: 4, 7: 5, 9–14: 23, 24, 25, 26, 22, 27) and the rates
/// (15 and 30 %; 5: 25 for the eye; 6: 25 and 25, about the target; 7 and 8: 15 and 70).</para>
/// <para><b>Routine 4</b> (0x800C29B8, a close-up): the focus is the subject's model point 6 and the eye stands in front
/// of it at its facing + 2048, its radius + 128 away, at the point's height but no lower than −50.</para>
/// <para><b>Routine 2</b> (0x800C2594, the two of them): the focus is midway between actor and target at their mean
/// half height; the eye looks across the line between them from a quarter turn to the side (the side by their order),
/// 1.5 times their distance away but at least twice the larger radius, and that distance's quarter high.</para>
/// <para>A unit's model points are looked up by node Id (the model's map at +0xAC, 0x800A2358). Routine 2's side is
/// which of the two stands left on the screen (battle unit +0x90, its screen x); its focus height is the mean of each
/// one's height less half its height (model +0x48 less record +0x76 ÷ 2). Routines 22–27 run each frame; routines 2
/// and 22–27 end with the stage clamp (0x800C1DB0: a focus over 1000 from the centre is put back at 1000).</para>
/// </remarks>
public sealed class BattleCamera
{
    public const uint RowTable = 0x800EC974, ChoiceTable = 0x800ECA48, RoutineTable = 0x800ECCA4;

    private readonly byte[] _rows, _choices, _routines;
    private readonly short[] _shots;
    /// <summary>The special shots' variant tables (0x800ED2AC, 48 halfwords: routine 22's yaw offsets, heights, sweeps and
    /// orbit heights; routine 23's turns (party 16, enemy 20) and heights (24); routine 24's turns (32, 36) and heights (40)).</summary>
    public const uint ShotTables = 0x800ED2AC;

    /// <summary>
    /// Routine 22's own tables (the sweep), each a run of halfwords the retail indexes by the variant itself: the close
    /// turn's yaw (0x800ED2AC), the close turn's height (0x800ED2B4), the sweep's angle (0x800ED2BC) and the sweep's
    /// height (0x800ED2C4). The retail's own lookups build each address with a halfword stride (the variant shifted
    /// one left and added to the table's address: 0x800C3B58, 0x800C3BF4, 0x800C3DB4 and 0x800C3E18), so the variant's
    /// entry is the one at its own number.
    /// </summary>
    public const uint SweepYawTable = 0x800ED2AC, SweepCloseHeightTable = 0x800ED2B4,
        SweepAngleTable = 0x800ED2BC, SweepHeightTable = 0x800ED2C4;

    // The running routine (the record's +0x01) and its phase (+0x00), as the game's frame loop calls it each frame
    // (0x800C57EC) with the action's actor and targets.
    private int _routine, _phase, _variant, _frames, _angle, _baseAngle;

    /// <summary>The routine the camera is in and its phase, for the checks and the captures.</summary>
    /// <summary>The camera's own routine and phase, for the captures' notes.</summary>
    public string CameraRoutine => $"the routine {_routine} the phase {_phase}";
    private double _reach;
    private Func<CameraSubject> _actor = () => default;
    private Func<System.Collections.Generic.IReadOnlyList<CameraSubject>> _targets = () => [];
    private Func<int> _random = () => 0;
    private (double X, double Y, double Z) _eye, _focus, _eyeTarget, _focusTarget;
    private int _eyeRate = 100, _focusRate = 100;

    public (double X, double Y, double Z) Eye => _eye;
    public (double X, double Y, double Z) Focus => _focus;

    private readonly short[][] _sweep;

    /// <summary>The sweep's own tables (the close turn's yaw and height, the sweep's angle and its height), each a
    /// halfword a variant, read from the disc.</summary>
    public IReadOnlyList<short[]> SweepTables => _sweep;
    private BattleCamera(byte[] rows, byte[] choices, byte[] routines, short[] shots, short[][] sweep)
    { _rows = rows; _choices = choices; _routines = routines; _shots = shots; _sweep = sweep; }

    public static BattleCamera Read(ReadOnlySpan<byte> executable)
    {
        var raw = GameExecutable.At(executable, ShotTables, 96);
        var shots = new short[48];
        for (int i = 0; i < shots.Length; i++) shots[i] = BitConverter.ToInt16(raw[(2 * i)..]);
        // Each table is a run of halfwords the retail indexes by the variant itself (0x800C3B58: the variant's
        // number shifted one left, added to the table's address, and the entry loaded as a halfword), so the
        // variant's entry is the one at its own number.
        var sweep = new short[4][];
        foreach (var (table, index, count) in new[] { (SweepYawTable, 0, 3), (SweepCloseHeightTable, 1, 3),
            (SweepAngleTable, 2, 4), (SweepHeightTable, 3, 4) })
        {
            var values = new short[count];
            var bytes = GameExecutable.At(executable, table, 2 * count);
            for (int i = 0; i < count; i++) values[i] = BitConverter.ToInt16(bytes[(2 * i)..]);
            sweep[index] = values;
        }
        return new(GameExecutable.At(executable, RowTable, 256).ToArray(), GameExecutable.At(executable, ChoiceTable, 32 * 10).ToArray(),
            GameExecutable.At(executable, RoutineTable, 16).ToArray(), shots, sweep);
    }

    /// <summary>Sets where the camera heads and how fast (motion 3's percentages); 100 and 100 put it there next frame.</summary>
    public void Head((double X, double Y, double Z) eye, (double X, double Y, double Z) focus, int eyeRate, int focusRate)
    {
        (_eyeTarget, _focusTarget, _eyeRate, _focusRate) = (eye, focus, eyeRate, focusRate);
    }

    /// <summary>An effect's own camera on record 4 (no routine, +0x01 = 0): where it heads and how fast, set by the effect
    /// each frame it wants; any running routine stops.</summary>
    public void Steer((double X, double Y, double Z) eye, (double X, double Y, double Z) focus, int eyeRate, int focusRate)
    {
        _routine = 0;
        Head(eye, focus, eyeRate, focusRate);
    }

    /// <summary>Puts the camera where it heads at once.</summary>
    public void Snap() { _eye = _eyeTarget; _focus = _focusTarget; }

    /// <summary>One frame: the running routine (a special shot) then motion 3.</summary>
    public void Frame()
    {
        if (_routine == 22) Sweep();
        else if (_routine is 2 or 23) Pair();
        else if (_routine == 25) Behind();
        else if (_routine == 24) Chase();
        else if (_routine == 26) Wide();
        else if (_routine == 27) Turnabout();
        // Routines 2 and 22–27 end with the stage clamp (0x800C1DB0): a focus over 1000 from the stage's centre is put back
        // at 1000 along its bearing.
        if (_routine is 2 or (>= 22 and <= 27))
        {
            double d = Math.Sqrt(_focusTarget.X * _focusTarget.X + _focusTarget.Z * _focusTarget.Z);
            if (d >= 1001)
            {
                int bearing = (int)Math.Round(Math.Atan2(_focusTarget.X, _focusTarget.Z) * 4096 / Math.Tau);
                _focusTarget = (Sin(bearing) * 1000 >> 12, _focusTarget.Y, Cos(bearing) * 1000 >> 12);
            }
        }
        else if (_routine == BesideRoutine) Beside();
        static (double, double, double) Toward((double X, double Y, double Z) now, (double X, double Y, double Z) to, int rate) =>
            (now.X + (to.X - now.X) * rate / 100, now.Y + (to.Y - now.Y) * rate / 100, now.Z + (to.Z - now.Z) * rate / 100);
        _eye = Toward(_eye, _eyeTarget, _eyeRate);
        _focus = Toward(_focus, _focusTarget, _focusRate);
        // Battle flag 0x23 (0x800C5700): the eye's and the focus's distances from where they head, each ÷ 66 (0x8009D764),
        // within 31 of each other set it; otherwise it is cleared and a count runs, which sets it at 61 and starts again.
        static double Distance((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
            Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
        int eyeAway = (int)(Distance(_eye, _eyeTarget) / 66), focusAway = (int)(Distance(_focus, _focusTarget) / 66);
        if ((uint)(focusAway - eyeAway + 31) < 63) { Arrived = true; _unsettled = 0; }
        else
        {
            Arrived = false;
            if (++_unsettled >= 61) { Arrived = true; _unsettled = 0; }
        }
    }

    /// <summary>Battle flag 0x23 as the camera's step leaves it (see <see cref="Frame"/>).</summary>
    public bool Arrived { get; private set; }
    private int _unsettled;

    /// <summary>The overview (routine 5) from the formation's preset, at <paramref name="rate"/> percent.</summary>
    public void Overview(ReadOnlySpan<byte> executable, int preset, int layout, int rate)
    {
        var (eye, focus) = EnemyFormation.CameraOf(executable, preset, layout);
        _routine = 0;
        Head(eye, focus, rate, rate);
    }

    /// <summary>
    /// An action's camera choice (4..14): the row's ten choices, one drawn. The retail's own routine (0x800B388C):
    /// the row is the effect group's byte (the row table at 0x800EC974) for a party member -- unless flag 0xE is set,
    /// which forces the row to 14 ("addiu $s1, $zero, 0xe" at 0x800B38E8) -- and the enemy's unit record's byte at
    /// +0xB6 otherwise; then the number is drawn ("jal 0x800d5bc0" at 0x800B3914) and the choice is the table's
    /// entry at the row times ten plus that number's modulo ten.
    /// </summary>
    public int Choice(int row, Func<int> random) => _choices[Math.Clamp(row, 0, 31) * 10 + random() % 10];

    /// <summary>A party action's camera row: its effect group's byte.</summary>
    public int RowOf(int effectGroup) => (uint)effectGroup < (uint)_rows.Length ? _rows[effectGroup] : 0;

    /// <summary>The target routine a choice names (0x800ECCA4).</summary>
    public int RoutineOf(int choice) => (uint)choice < (uint)_routines.Length ? _routines[choice] : 0;

    /// <summary>
    /// An action's camera (MotionView on): the choice's routine with the step's rates; false when the routine is not built
    /// (the camera keeps where it is).
    /// </summary>
    public bool Action(int choice, CameraSubject actor, CameraSubject target) =>
        Action(choice, () => actor, () => [target], () => 0);

    /// <summary>An action's camera with live subjects (a special shot follows them each frame).</summary>
    public bool Action(int choice, Func<CameraSubject> actorNow, Func<System.Collections.Generic.IReadOnlyList<CameraSubject>> targetsNow, Func<int> random)
    {
        var actor = actorNow();
        var targets = targetsNow();
        var target = targets.Count > 0 ? targets[0] : actor;
        _routine = 0;
        int eyeRate = 15, focusRate = 30;
        var subject = actor;
        switch (choice)
        {
            case 5: eyeRate = 25; break;
            case 6: eyeRate = focusRate = 25; subject = target; break;
            case 7 or 8: eyeRate = 15; focusRate = 70; break;
        }
        switch (RoutineOf(choice))
        {
            case 2 or 23:
                (_routine, _actor, _targets, _random) = (RoutineOf(choice), actorNow, targetsNow, random);
                (_eyeRate, _focusRate) = (eyeRate, focusRate);
                if (_routine == 23)
                {
                    // Routine 23's run (0x800C3F00): its frames the distance over the actor's speed; its turn and height
                    // drawn (a party actor's from 341, 910 and 1365, an enemy's from 682, 1137 and 1365; one of eight heights).
                    _frames = 0;
                    _phase = Math.Max(1, (int)(Math.Sqrt(Square(target.X - actor.X) + Square(target.Z - actor.Z)) / Math.Max(1, actor.Speed)));
                    _angle = _shots[(actor.Party ? 16 : 20) + random() % 3];
                    _variant = random() % 8;
                }
                Pair();
                return true;
            case 4: CloseUp(subject, eyeRate, focusRate); return true;
            case 5:
            {
                // Routine 5 (0x800C2C10, choice 7): frames the targets' centre from beyond the actor, keeping the whole
                // target group in view at choice 7's eyeRate 15, focusRate 70.
                double cx = 0, cz = 0;
                foreach (var t in targets) { cx += t.X; cz += t.Z; }
                if (targets.Count > 0) { cx /= targets.Count; cz /= targets.Count; }
                else { cx = actor.X; cz = actor.Z; }
                double reach = 300;
                foreach (var t in targets)
                    reach = Math.Max(reach, Math.Sqrt(Square(t.X - cx) + Square(t.Z - cz)) + t.Radius);
                double dx = actor.X - cx, dz = actor.Z - cz;
                double dist = Math.Sqrt(dx * dx + dz * dz);
                double nx = dist > 1 ? dx / dist : 0, nz = dist > 1 ? dz / dist : 1;
                double back = Math.Max(600, reach * 2.2);
                Head((cx + nx * back, -220, cz + nz * back), (cx, -60, cz), eyeRate, focusRate);
                return true;
            }
            case 24:
                (_routine, _actor, _targets, _random) = (24, actorNow, targetsNow, random);
                _phase = 0;
                Chase();
                return true;
            case 27:
                (_routine, _actor, _targets, _random) = (27, actorNow, targetsNow, random);
                _phase = 1;
                Turnabout();
                return true;
            case 26:
                (_routine, _actor, _targets, _random) = (26, actorNow, targetsNow, random);
                _phase = 0;
                Wide();
                return true;
            case 25:
                (_routine, _actor, _targets, _random) = (25, actorNow, targetsNow, random);
                _phase = 0;
                Behind();
                return true;
            case 22:
                (_routine, _phase, _actor, _targets, _random) = (22, 1, actorNow, targetsNow, random);
                Sweep();
                return true;
            default: return false;
        }
    }

    /// <summary>
    /// Routine 22 (0x800C3A64): a close turn about the actor, then a sweep over the whole action, read off the retail's
    /// own bytes. Phase 1 draws one of three variants, snaps (motion 0) and for twenty frames (phase 2) keeps the eye
    /// about the actor's point 6, at the angle the close turn's table gives (the table's yaw plus the unit's own camera
    /// angle at +0x3E, less 2048) and the variant's height above the point, its distance the actor's radius times three
    /// and at least 150 (0x800C3B1C: the radius by the helper 0x8009E0F8, times three, and the cap at 0x96, which
    /// the routine applies only to a reach that is under it and not zero).
    /// Then (phase 3) the focus stands midway between the units' own centre and the TARGET's own place (0x800C3CAC:
    /// the record at sp+0x18 is the target's), the eye's reach is the larger of the units' own reach (0x800C1F4C: the
    /// unit's own radius by the helper 0x8009E0F8, doubled, at least 200) and the target's distance from that midway
    /// point, doubled (0x800C3D50), and the angle the bearing from the centre to the midway point (0x800C3D98) plus the
    /// sweep's own table (0x800ED2BC), the phase easing at 10 % and 10 %. The phase 3 ends by making the phase 4
    /// (0x800C3DC8) and the routine ends there, so the phase 4's body runs from the next frame. Each frame after
    /// (phase 4) the eye stands on that angle about the camera's OWN focus (0x800C3DFC) with the sweep's own height
    /// (0x800ED2C4) and the angle is brought back to the sweep's own table's angle by a share of it, over 96 a frame
    /// (0x800C3E80). The focus is kept within 1000 of the stage's centre (0x800C1DB0).
    /// </summary>
    private void Sweep()
    {
        var actor = _actor();
        switch (_phase)
        {
            case 1:
                // The retail's phase 1 (0x800C3AD8): the variant is the random number modulo three (0x800C3AE0: the
                // number times 0x55555556, which is the division by three), the reach the actor's radius times three
                // (0x800C3B28: the radius shifted one left and added to itself) and at least 150 (0x800C3B34: the
                // signed comparison against 0x96, and the reach put up to 150 when it is under it), and the angle the
                // close turn's yaw (0x800ED2AC) plus the unit's own camera angle at +0x3E, less 2048 (0x800C3B74).
                _variant = _random() % 3;
                _reach = Math.Max(actor.Radius * 3, 150);
                _frames = 20;
                _angle = _sweep[0][_variant] + actor.CameraYaw - 0x800;
                _focusTarget = (actor.Point.X, actor.Point.Y, actor.Point.Z);
                (_eyeRate, _focusRate) = (100, 100);
                _phase = 2;
                goto case 2;
            case 2:
                // The retail's phase 2 (0x800C3BB0): the eye stands at the actor's own point 6 turned by the angle,
                // its distance the reach scaled by the sine and the cosine (the point's x and z times the reach, >> 12),
                // and its height the point's y plus the close turn's own height (0x800ED2B4).
                _eyeTarget = (_focusTarget.X + Sin(_angle) * _reach / 4096,
                    _focusTarget.Y + _sweep[1][_variant],
                    _focusTarget.Z + Cos(_angle) * _reach / 4096);
                if (_frames-- > 0) break;
                // The retail's phase 3 (0x800C3C40): the frames run out and the phase changes, and the sweep's angle is
                // drawn (0x800C3C48: the number modulo four, 0x800C3C74: the rates at ten per cent).
                _variant = _random() % 4;
                (_eyeRate, _focusRate) = (10, 10);
                _phase = 3;
                break;
            case 3:
            {
                // The retail's phase 3 (0x800C3C98): the units' own centre (0x800C1E6C: the average of their
                // places) and the focus midway between that centre and the TARGET's own place (0x800C3CAC: the
                // record at sp+0x18, which is the target's, and its +0x44 the x, +0x48 the z and +0x4C the y, each
                // added to the centre's and halved), the reach the largest of the units' own reach (0x800C1F4C) and
                // the target's distance from that midway point (0x800C3D28: the distance over 0x8009D710), doubled
                // (0x800C3D50), and the angle the bearing from the centre to the midway point (0x800C3D98) plus the
                // sweep's own table (0x800ED2BC).
                var targets = _targets();
                var units = new List<CameraSubject> { actor };
                units.AddRange(targets);
                double cx = 0, cz = 0;
                foreach (var t in units) { cx += t.X; cz += t.Z; }
                if (units.Count > 0) { cx /= units.Count; cz /= units.Count; }
                var target = targets.Count > 0 ? targets[0] : actor;
                double midwayX = (cx + target.X) / 2, midwayZ = (cz + target.Z) / 2;
                var midway = (midwayX, 0.0, midwayZ);
                // The retail's reach (0x800C1F4C): over the units, the unit's own radius (0x800C1FC0: the
                // record's +0x60) by the helper 0x8009E0F8, DOUBLED (0x800C1FCC), the largest of them, and at
                // least 200 (0x800C1F5C: the best begins at 200). The distance the helper computes at
                // 0x800C1FB0 is not in it: the radius helper's own call overwrites it.
                double reach = 200;
                foreach (var t in units) reach = Math.Max(reach, t.Radius * 2);
                // And the target's own distance from the midway point (0x800C3D28: the distance over 0x8009D710
                // over the focus's x and y and the target's x and z -- the focus's HEIGHT where the depth belongs,
                // which is the retail's own quirk), the reach being the larger of that and the sweep's own reach,
                // doubled (0x800C3D50).
                reach = Math.Max(reach, Math.Sqrt(Square(target.X - midwayX) + Square(target.Z)));
                _reach = reach * 2;
                _focusTarget = midway;
                // The retail's phase 3 (0x800C3D98): the angle is the bearing from the units' centre to the midway
                // point (0x8009D8D0 over the centre and the midway, which adds 2048 to the bearing itself), and the
                // sweep's own table's entry (0x800ED2BC) is added to it.
                _baseAngle = (int)Math.Round(Math.Atan2(midwayX - cx, midwayZ - cz) * 4096 / Math.Tau) + 0x800;
                _angle = _baseAngle + _sweep[2][_variant];
                // The retail's phase 3 ends by making the phase 4 (0x800C3DC8) and the routine ends there, so the
                // phase 4's own body runs on the next frame.
                _phase = 4;
                break;
            }
            case 4:
                // The retail's phase 4 (0x800C3DD4): the eye stands at the camera's OWN focus turned by the
                // angle and scaled by the reach -- the focus's x and z are read from the camera's own record
                // (lhu $v0, 0x38($s1) and lhu $v1, 0x3a($s1) at 0x800C3DFC and 0x800C3E20), so the eye stands
                // about the focus as it is and not about the focus's target. The eye's height is the focus's height
                // plus the sweep's own height (0x800ED2C4), and the angle is brought back by the sweep's own
                // table's entry a frame (0x800C3E80) and is kept within a quarter turn of where it started
                // (0x800C3EB8 and 0x800C3EC8).
                _eyeTarget = (_focus.X + Sin(_angle) * _reach / 4096,
                    _focus.Y + _sweep[3][_variant],
                    _focus.Z + Cos(_angle) * _reach / 4096);
                // The retail's own step (0x800C3E80): the sweep's angle table's entry, sign-extended (the entry
                // shifted up sixteen and back down), times 0x2AAAAAAB; the product's high word over sixteen, less
                // the sign of the entry, is the step: the entry 992 gives the step 10, the entry 480 the step 5.
                int offset = _sweep[2][_variant];
                long product = (long)offset * 0x2AAAAAAB;
                int step = (int)(product >> 32) >> 4;
                step -= offset < 0 ? -1 : 0;
                _angle -= step;
                _angle = Math.Clamp(_angle, _baseAngle - 0x400, _baseAngle + 0x400);
                break;
        }
        // The stage's bound (0x800C1DB0): a focus more than 1000 from the centre is drawn back to it.
        double away = Math.Sqrt(Square(_focusTarget.X) + Square(_focusTarget.Z));
        if (away > 1000) _focusTarget = (_focusTarget.X * 1000 / away, _focusTarget.Y, _focusTarget.Z * 1000 / away);
        if (_eyeRate == 100) Snap();
    }

    /// <summary>
    /// Routine 25 (0x800C4848): from beyond the target, looking back at the actor as it runs in. The eye stands past the
    /// target on the line from the actor, the target's radius + 100 from it, 20 above the floor; it is put there at once
    /// (motion 0) for as many frames as the run takes (the distance over the actor's speed), then eased there (motion 3)
    /// from the target's point 6. The focus follows the actor at its point 6's height.
    /// </summary>
    private void Behind()
    {
        var actor = _actor();
        var targets = _targets();
        var target = targets.Count > 0 ? targets[0] : actor;
        int a = (int)Math.Round(Math.Atan2(target.X - actor.X, target.Z - actor.Z) * 4096 / Math.Tau);
        double reach = target.Radius + 100;
        if (_phase == 0)
        {
            _phase = 1;
            _frames = 0;
            _variant = Math.Max(1, (int)(Math.Sqrt(Square(target.X - actor.X) + Square(target.Z - actor.Z)) / Math.Max(1, actor.Speed)));
            _eyeTarget = (target.X + Sin(a) * reach / 4096, -20, target.Z + Cos(a) * reach / 4096);
            (_eyeRate, _focusRate) = (100, 100);
        }
        else if (_frames == _variant)
        {
            _eyeTarget = (target.Point.X + Sin(a) * reach / 4096, -20, target.Point.Z + Cos(a) * reach / 4096);
            (_eyeRate, _focusRate) = (15, 30);
            _frames++;
        }
        else if (_frames < _variant) _frames++;
        _focusTarget = (actor.X, actor.Point.Y, actor.Z);
        if (_eyeRate == 100) Snap();
    }

    /// <summary>
    /// Routine 26 (0x800C4B0C): a wide shot from 600 out from the stage's centre at the actor's facing (half the time
    /// turned by a draw of up to 511, forward for the party and back for the enemies), as high as the tallest target and
    /// at least 300; put there at once for the run's frames and ten more, then eased (motion 3). The focus follows the
    /// actor at its point 6's height.
    /// </summary>
    private void Wide()
    {
        var actor = _actor();
        if (_phase == 0)
        {
            var targets = _targets();
            _phase = 1;
            _frames = 0;
            var first = targets.Count > 0 ? targets[0] : actor;
            _variant = (int)(Math.Sqrt(Square(first.X - actor.X) + Square(first.Z - actor.Z)) / Math.Max(1, actor.Speed)) + 10;
            int high = 300;
            foreach (var t in targets) high = Math.Max(high, t.Height);
            int turn = 0;
            if (_random() % 2 == 0) turn = actor.Party ? _random() % 512 : -(_random() % 512);
            int a = actor.Yaw + turn;
            _eyeTarget = (Sin(a) * 600 / 4096, -high, Cos(a) * 600 / 4096);
            (_eyeRate, _focusRate) = (100, 100);
        }
        else if (_frames == _variant) { (_eyeRate, _focusRate) = (15, 30); _frames++; }
        else if (_frames < _variant) _frames++;
        _focusTarget = (actor.X, actor.Point.Y, actor.Z);
        if (_eyeRate == 100) Snap();
    }

    /// <summary>
    /// Routine 27 (0x800C4DD8): the actor, then its targets turned about. Phase 1 puts the eye in front of the actor (on the
    /// line from its target, or ahead of its facing when it acts on itself) its radius + 100 away, level with its point 6,
    /// at once, for 20 frames (phase 2). Then it looks at the targets' centre at a target's point 6's height from a quarter
    /// turn off the line to the actor, 1.5 times their reach (at least 200) away, level with it, and eases about it,
    /// turning 32 a frame (phase 3).
    /// </summary>
    private void Turnabout()
    {
        var actor = _actor();
        var targets = _targets();
        switch (_phase)
        {
            case 1:
            {
                var target = targets.Count > 0 ? targets[0] : actor;
                int a = target.Equals(actor) ? actor.Yaw : (int)Math.Round(Math.Atan2(actor.X - target.X, actor.Z - target.Z) * 4096 / Math.Tau);
                double reach = actor.Radius + 100;
                _focusTarget = (actor.X, actor.Point.Y, actor.Z);
                _eyeTarget = (actor.X + Sin(a) * reach / 4096, actor.Point.Y, actor.Z + Cos(a) * reach / 4096);
                (_eyeRate, _focusRate) = (100, 100);
                _frames = 20;
                _phase = 2;
                Snap();
                break;
            }
            case 2:
            {
                if (_frames-- > 0) break;
                double cx = 0, cz = 0;
                foreach (var t in targets) { cx += t.X; cz += t.Z; }
                if (targets.Count > 0) { cx /= targets.Count; cz /= targets.Count; }
                double reach = 200;
                foreach (var t in targets) reach = Math.Max(reach, Math.Sqrt(Square(cx - t.X) + Square(cz - t.Z)) + t.Radius);
                _reach = reach * 3 / 2;
                _angle = (int)Math.Round(Math.Atan2(actor.X - cx, actor.Z - cz) * 4096 / Math.Tau) + 0x400;
                var first = targets.Count > 0 ? targets[0] : actor;
                _focusTarget = (cx, first.Point.Y, cz);
                (_eyeRate, _focusRate) = (15, 30);
                _phase = 3;
                goto case 3;
            }
            case 3:
                _eyeTarget = (_focusTarget.X + Sin(_angle) * _reach / 4096, _focusTarget.Y, _focusTarget.Z + Cos(_angle) * _reach / 4096);
                _angle -= 32;
                break;
        }
        double away = Math.Sqrt(Square(_focusTarget.X) + Square(_focusTarget.Z));
        if (away > 1000) _focusTarget = (_focusTarget.X * 1000 / away, _focusTarget.Y, _focusTarget.Z * 1000 / away);
    }

    /// <summary>
    /// Routine 24 (0x800C4330): beside the actor as it runs. For the run's frames and ten more the eye stands three radii
    /// from the actor, off the line to its target by a turn growing to one drawn from 341, 910, 1365 (party) or 682, 1137,
    /// 1706 (enemy), at one of eight heights, put there at once and looking at the actor at the target's point 6 height.
    /// Then it eases (motion 3) to frame both from the midpoint, three times their distance away (at least the actor's
    /// reach, at most 500).
    /// </summary>
    private void Chase()
    {
        var actor = _actor();
        var targets = _targets();
        var target = targets.Count > 0 ? targets[0] : actor;
        double distance = Math.Sqrt(Square(target.X - actor.X) + Square(target.Z - actor.Z));
        if (_phase == 0)
        {
            _phase = 1;
            _frames = 0;
            _variant = (int)(distance / Math.Max(1, actor.Speed)) + 10;
            _baseAngle = _random() % 8;
            _angle = _shots[(actor.Party ? 32 : 36) + _random() % 3];
            (_eyeRate, _focusRate) = (100, 100);
        }
        int line = (int)Math.Round(Math.Atan2(target.X - actor.X, target.Z - actor.Z) * 4096 / Math.Tau);
        int a = line + _angle * _frames / Math.Max(1, _variant);
        double reach;
        if (_frames < _variant)
        {
            _frames++;
            reach = 3.0 * actor.Radius;
            _focusTarget = (actor.X, target.Point.Y, actor.Z);
            _eyeTarget = (actor.X + Sin(a) * reach / 4096, _shots[40 + _baseAngle] - reach / 4, actor.Z + Cos(a) * reach / 4096);
            Snap();
            return;
        }
        if (_eyeRate == 100) (_eyeRate, _focusRate) = (15, 30);
        reach = Math.Min(500, Math.Max(3 * distance, actor.Radius + 100));
        var middle = ((actor.X + target.X) / 2.0, (actor.Point.Y + target.Point.Y) / 2.0, (actor.Z + target.Z) / 2.0);
        _focusTarget = middle;
        _eyeTarget = (middle.Item1 + Sin(a) * reach / 4096, _shots[40 + _baseAngle] - reach / 4, middle.Item3 + Cos(a) * reach / 4096);
    }

    /// <summary>Routine 3 (0x800C284C), which effects set up on record 4 themselves.</summary>
    public const int BesideRoutine = 3;

    private (double X, double Y, double Z) _besideFocus;

    /// <summary>
    /// Routine 3 (0x800C284C), set up by an effect on camera record 4 (+0x01 = 3; +0x04 the subject, +0x08 the other,
    /// +0x0C an angle, +0x10 a distance): each frame the eye stands at the subject's place plus the sine and cosine of its
    /// facing + the angle × (its radius + the distance), at its height above its feet; the focus is the other's point 6,
    /// taken on the first frame. Its motion (+0x02) is 0 (0x800C561C: the eye and focus put where they head) or 1
    /// (0x800C5320: a twentieth of the way a frame for the eye, a fifth for the focus).
    /// </summary>
    public void Beside(Func<CameraSubject> subject, (int X, int Y, int Z) focus, int angle, int distance, int motion)
    {
        (_routine, _actor, _angle, _reach) = (BesideRoutine, subject, angle, distance);
        _besideFocus = (focus.X, focus.Y, focus.Z);
        (_eyeRate, _focusRate) = motion == 1 ? (5, 20) : (100, 100);
        Beside();
        if (motion != 1) Snap();
    }

    private void Beside()
    {
        var subject = _actor();
        int a = subject.Yaw + _angle;
        double reach = subject.Radius + _reach;
        _eyeTarget = (subject.X + Sin(a) * reach / 4096, -subject.Height, subject.Z + Cos(a) * reach / 4096);
        _focusTarget = _besideFocus;
    }

    private static double Square(double v) => v * v;

    /// <summary>
    /// The retail's own sine and cosine (the sine helper 0x800DBE70 and the cosine helper 0x800DBF40). Their
    /// tables are the executable's, at 0x800EE494 and 0x800ED294, and the helpers read them with the angle's
    /// quadrant: the sine is the true sine over the first quarter and the rest is the table's own quarter-period
    /// approximation, so the battle camera's angles have to be taken from it and not from a sine. The camera's
    /// overview (the preset 6's angle 114 plus 2048) reads 953 from the table and −713 from the true sine, and the
    /// two put the camera on different sides of the arena.
    /// </summary>
    /// <summary>The retail's sine of an angle in 4096ths (the sine helper 0x800DBE70 and its table routine).</summary>
    private static int Sin(int angle) => (int)Math.Round(Math.Sin(angle * Math.Tau / 4096) * 4096);
    private static int Cos(int angle) => (int)Math.Round(Math.Cos(angle * Math.Tau / 4096) * 4096);

    private void CloseUp(CameraSubject subject, int eyeRate, int focusRate)
    {
        var focus = (X: (double)subject.Point.X, Y: (double)subject.Point.Y, Z: (double)subject.Point.Z);
        int reach = subject.Radius + 0x80, a = subject.Yaw + 0x800;
        var eye = (subject.X + (Sin(a) * reach >> 12), Math.Min(focus.Y, -50), subject.Z + (Cos(a) * reach >> 12));
        Head(eye, focus, eyeRate, focusRate);
    }

    /// <summary>Routine 2 (and 23, turning as the actor runs), each frame with the subjects as they stand.</summary>
    private void Pair()
    {
        var actor = _actor();
        var targets = _targets();
        var target = targets.Count > 0 ? targets[0] : actor;
        int turn = 0, height = 0;
        if (_routine == 23)
        {
            turn = _angle * _frames / _phase;
            if (_frames < _phase) _frames++;
            height = _shots[24 + _variant];
        }
        TwoShot(actor, target, _eyeRate, _focusRate, turn, height);
    }

    /// <summary>
    /// Routine 2 (0x800C2594, the two of them), read off the retail's own bytes. The focus is the midway point between
    /// the two (0x800C26D4: the two places added and halved), at the height the two's own model points give less half
    /// their height (0x800C26A0 and 0x800C26CC: the model's +0x38 less the record's +0x76, halved). The eye stands from
    /// the focus on the line between them, turned a quarter turn to the side (0x800C27A8: the bearing from the actor to
    /// the target, less 1024 by the side), a distance the larger of the two's own reach (the distance between them plus
    /// the larger radius, 0x800C26A0) and one and a half times that distance (0x800C2760), and a quarter of it below
    /// the focus's height.
    /// </summary>
    private void TwoShot(CameraSubject actor, CameraSubject target, int eyeRate, int focusRate, int turn = 0, int height = 0)
    {
        double fx = (actor.X + target.X) / 2.0, fz = (actor.Z + target.Z) / 2.0;
        // The retail's focus height (0x800C26A0): the two's own model point heights less half their own heights,
        // halved between them (0x800C26D4).
        double fy = ((actor.Point.Y + actor.Height / 2.0) + (target.Point.Y + target.Height / 2.0)) / 4.0;
        double dx = target.X - actor.X, dz = target.Z - actor.Z;
        double distance = Math.Sqrt(dx * dx + dz * dz);
        // The retail's own reach (0x800C2624): the larger of the two's radii, the distance between them plus that
        // radius (0x800C26A8), and one and a half times the distance (0x800C2760).
        double reach = Math.Max(Math.Max(actor.Radius, target.Radius), distance + Math.Max(actor.Radius, target.Radius));
        reach = Math.Max(reach, distance * 1.5);
        // The side (0x800C25FC): −1 when the target stands left of the actor on the screen (battle unit +0x90, the screen
        // x the units' step writes, 0x800A1000), else 1.
        int side = target.ScreenX < actor.ScreenX ? -1 : 1;
        int line = (int)Math.Round(Math.Atan2(dx, dz) * 4096 / Math.Tau) - 0x400 * side + turn * side;
        var eye = (fx + Sin(line) * reach / 4096, fy - reach / 4, fz + Cos(line) * reach / 4096);
        Head(eye, (fx, fy, fz), eyeRate, focusRate);
    }
}
