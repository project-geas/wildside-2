// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Battle;

/// <summary>A fighter as the battle camera sees it: where it stands, its facing, its measures and a model point.</summary>
public readonly record struct CameraSubject(int X, int Z, int Yaw, int Radius, int Height, (int X, int Y, int Z) Point);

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
/// <para>Inferred here: a unit's model object n is the motion setup's n-th node; routine 2's side is taken from which of
/// the two stands nearer the camera's side of the stage (the game compares battle unit +0x90); its focus height is the
/// mean of their half heights. Routines 22–27 (choices 9–14, the effect groups' special shots) are not built: those
/// choices keep the camera where it is. The clamp to the stage (0x800C1DB0) is not built either.</para>
/// </remarks>
public sealed class BattleCamera
{
    public const uint RowTable = 0x800EC974, ChoiceTable = 0x800ECA48, RoutineTable = 0x800ECCA4;

    private readonly byte[] _rows, _choices, _routines;
    private (double X, double Y, double Z) _eye, _focus, _eyeTarget, _focusTarget;
    private int _eyeRate = 100, _focusRate = 100;

    public (double X, double Y, double Z) Eye => _eye;
    public (double X, double Y, double Z) Focus => _focus;

    private BattleCamera(byte[] rows, byte[] choices, byte[] routines) { _rows = rows; _choices = choices; _routines = routines; }

    public static BattleCamera Read(ReadOnlySpan<byte> executable) => new(
        GameExecutable.At(executable, RowTable, 256).ToArray(),
        GameExecutable.At(executable, ChoiceTable, 32 * 10).ToArray(),
        GameExecutable.At(executable, RoutineTable, 16).ToArray());

    /// <summary>Sets where the camera heads and how fast (motion 3's percentages); 100 and 100 put it there next frame.</summary>
    public void Head((double X, double Y, double Z) eye, (double X, double Y, double Z) focus, int eyeRate, int focusRate)
    {
        (_eyeTarget, _focusTarget, _eyeRate, _focusRate) = (eye, focus, eyeRate, focusRate);
    }

    /// <summary>Puts the camera where it heads at once.</summary>
    public void Snap() { _eye = _eyeTarget; _focus = _focusTarget; }

    /// <summary>One frame of motion 3.</summary>
    public void Frame()
    {
        static (double, double, double) Toward((double X, double Y, double Z) now, (double X, double Y, double Z) to, int rate) =>
            (now.X + (to.X - now.X) * rate / 100, now.Y + (to.Y - now.Y) * rate / 100, now.Z + (to.Z - now.Z) * rate / 100);
        _eye = Toward(_eye, _eyeTarget, _eyeRate);
        _focus = Toward(_focus, _focusTarget, _focusRate);
    }

    /// <summary>The overview (routine 5) from the formation's preset, at <paramref name="rate"/> percent.</summary>
    public void Overview(ReadOnlySpan<byte> executable, int preset, int layout, int rate)
    {
        var (eye, focus) = EnemyFormation.CameraOf(executable, preset, layout);
        Head(eye, focus, rate, rate);
    }

    /// <summary>An action's camera choice (4..14): the row's ten choices, one drawn.</summary>
    public int Choice(int row, Func<int> random) => _choices[Math.Clamp(row, 0, 31) * 10 + random() % 10];

    /// <summary>A party action's camera row: its effect group's byte.</summary>
    public int RowOf(int effectGroup) => (uint)effectGroup < (uint)_rows.Length ? _rows[effectGroup] : 0;

    /// <summary>The target routine a choice names (0x800ECCA4).</summary>
    public int RoutineOf(int choice) => (uint)choice < (uint)_routines.Length ? _routines[choice] : 0;

    /// <summary>
    /// An action's camera (MotionView on): the choice's routine with the step's rates; false when the routine is not built
    /// (the camera keeps where it is).
    /// </summary>
    public bool Action(int choice, CameraSubject actor, CameraSubject target)
    {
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
            case 2: TwoShot(actor, target, eyeRate, focusRate); return true;
            case 4: CloseUp(subject, eyeRate, focusRate); return true;
            default: return false;
        }
    }

    private static int Sin(int angle) => (int)Math.Round(Math.Sin(angle * Math.Tau / 4096) * 4096);
    private static int Cos(int angle) => (int)Math.Round(Math.Cos(angle * Math.Tau / 4096) * 4096);

    private void CloseUp(CameraSubject subject, int eyeRate, int focusRate)
    {
        var focus = (X: (double)subject.Point.X, Y: (double)subject.Point.Y, Z: (double)subject.Point.Z);
        int reach = subject.Radius + 0x80, a = subject.Yaw + 0x800;
        var eye = (subject.X + (Sin(a) * reach >> 12), Math.Min(focus.Y, -50), subject.Z + (Cos(a) * reach >> 12));
        Head(eye, focus, eyeRate, focusRate);
    }

    private void TwoShot(CameraSubject actor, CameraSubject target, int eyeRate, int focusRate)
    {
        double fx = (actor.X + target.X) / 2.0, fz = (actor.Z + target.Z) / 2.0;
        double fy = -(actor.Height / 2.0 + target.Height / 2.0) / 2.0;
        double dx = target.X - actor.X, dz = target.Z - actor.Z;
        double reach = Math.Max(Math.Sqrt(dx * dx + dz * dz) * 3 / 2, 2 * Math.Max(actor.Radius, target.Radius));
        int side = target.Z > actor.Z ? 1 : -1;
        int line = (int)Math.Round(Math.Atan2(dx, dz) * 4096 / Math.Tau) - 0x400 * side;
        var eye = (fx + Sin(line) * reach / 4096, -reach / 4, fz + Cos(line) * reach / 4096);
        Head(eye, (fx, fy, fz), eyeRate, focusRate);
    }
}
