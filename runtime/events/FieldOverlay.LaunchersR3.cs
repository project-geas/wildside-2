// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3 task launchers and the overlay globals they fill for their handlers. Each was established by reading
/// the launcher's code (the user's allowed last resort) and is written independently. Offsets are those of the overlay
/// globals or of the 16-byte task record, for cross-reference with the handler, which reads them.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- spoke effect (0x80c74f651f3f6560) --------------------------------------------------------------------------

    /// <summary>
    /// One of the six spokes of the spoke effect: three parallel 8-byte entries of the block (+0x08, +0x38, +0x68). The
    /// launcher clears <see cref="A"/>[0..1], sets the phase <see cref="A"/>[2] to 0 or 32 (a random bit times 32) and the
    /// angle <see cref="A"/>[3] to 682 × spoke (a sixth of a turn each), sets <see cref="B"/> to (6 × spoke, 32, 0, 0) and
    /// clears <see cref="C"/>.
    /// </summary>
    public sealed class Spoke
    {
        public readonly short[] A = new short[4], B = new short[4], C = new short[3];
    }

    /// <summary>
    /// The spoke effect's block (overlay globals): the count the script passes (+0x00), three halfwords cleared on
    /// start (+0x02..+0x06), the six <see cref="Spoke"/>s, thirty 4-halfword entries cleared on start (+0x98..+0x187)
    /// and the script data address it draws with (+0x188).
    /// </summary>
    public sealed class SpokeEffect
    {
        public short Count, Word2, Word4, Word6;
        public readonly Spoke[] Spokes = [new(), new(), new(), new(), new(), new()];
        public readonly short[,] Trail = new short[30, 4];
        public int Data;
    }

    public readonly SpokeEffect Spokes = new();

    /// <summary>
    /// spoke_effect(task, count, data) (9 sites in slots 37, 60, 78..81 and 83..85; for example (13, 55, data)): starts
    /// the task in the first free record without looking for a running one, then, whether or not a record was free,
    /// fills <see cref="Spokes"/> as <see cref="Spoke"/> says, with the count and data, and clears the record's halfwords
    /// +0x04..+0x0E (the routine writes them through a null record when none is free, which is not modelled). The random
    /// bit is <see cref="FieldWorld.NextRandom"/>(2) (the retail generator's (r × 32) mod 64), drawn spoke by spoke.
    /// </summary>
    public void StartSpokes(FieldWorld world, int task, int count, int data)
    {
        int record = StartTask(task);
        var effect = Spokes;
        effect.Count = (short)count;
        for (int i = 0; i < effect.Spokes.Length; i++)
        {
            var spoke = effect.Spokes[i];
            spoke.A[0] = 0; spoke.A[1] = 0;
            spoke.A[2] = (short)(world.NextRandom(2) * 32);
            spoke.A[3] = (short)(682 * i);
            spoke.B[0] = (short)(6 * i); spoke.B[1] = 32; spoke.B[2] = 0; spoke.B[3] = 0;
            Array.Clear(spoke.C);
            effect.Data = data;
        }
        Array.Clear(effect.Trail);
        if (record >= 0) for (int word = 2; word < 8; word++) RecordWords[record, word] = 0;
        effect.Word2 = 0; effect.Word4 = 0; effect.Word6 = 0;
    }

    // ---- sparkle effect (0xd095bd6e8ff01af3) ------------------------------------------------------------------------

    /// <summary>One of the sixteen 8-byte sparkle entries (+0x0C): a halfword cleared on start, an angle 0..4095, a bit and a size 32..35.</summary>
    public sealed class Sparkle
    {
        public short Word0, Angle, Bit, Size;
    }

    /// <summary>
    /// The sparkle effect's block (overlay globals): the mode the script passes (+0x00), two halfwords cleared on start
    /// (+0x02, +0x04), the colour (+0x08..+0x0A, one byte each), the sixteen <see cref="Sparkle"/>s and 32 angles
    /// (words +0x90.., 0..4095).
    /// </summary>
    public sealed class SparkleEffect
    {
        public short Mode, Word2, Word4;
        public byte Red, Green, Blue;
        public readonly Sparkle[] Sparkles = new Sparkle[16];
        public readonly int[] Angles = new int[32];

        public SparkleEffect() { for (int i = 0; i < Sparkles.Length; i++) Sparkles[i] = new Sparkle(); }
    }

    public readonly SparkleEffect Sparkles = new();

    /// <summary>
    /// sparkle_effect(task, mode, r, g, b) (slots 7, 55 and 70, 10 sites; for example (3, 9, 255, 0, 0) and (16, 1, 128,
    /// 128, 128)): stops the task when it runs. Otherwise, when a record is free, starts it, stores the mode and colour,
    /// clears +0x02 and +0x04, and draws each sparkle's angle (r mod 4096), bit (r mod 2) and size (32 + r mod 4) in that
    /// order, then the 32 angles (r mod 4096), from <see cref="FieldWorld.NextRandom"/> (the retail generator's sequence is
    /// not reproduced).
    /// </summary>
    public void StartSparkles(FieldWorld world, int task, int mode, int red, int green, int blue)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var effect = Sparkles;
        effect.Mode = (short)mode; effect.Word2 = 0; effect.Word4 = 0;
        effect.Red = (byte)red; effect.Green = (byte)green; effect.Blue = (byte)blue;
        foreach (var sparkle in effect.Sparkles)
        {
            sparkle.Word0 = 0;
            sparkle.Angle = (short)world.NextRandom(4096);
            sparkle.Bit = (short)world.NextRandom(2);
            sparkle.Size = (short)(world.NextRandom(4) + 32);
        }
        for (int i = 0; i < effect.Angles.Length; i++) effect.Angles[i] = world.NextRandom(4096);
    }

    // ---- slot 24: the hinge task (0xe6417d53cb715185) ---------------------------------------------------------------

    /// <summary>Slot 24's overlay word that <see cref="StartHinge"/> clears for its handler.</summary>
    public int HingeWord;

    /// <summary>
    /// Slot 24's hinge(task) (6 sites, task 28): stops the task when it runs. Otherwise, when a record is free, starts it,
    /// sets the model x rotation (<see cref="FieldActor.RotationX"/>) of actors 73 and 74 to 0 and clears
    /// <see cref="HingeWord"/>.
    /// </summary>
    public void StartHinge(FieldWorld world, int task)
    {
        var first = world.Actor(73); var second = world.Actor(74);
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        first.RotationX = 0;
        HingeWord = 0;
        second.RotationX = 0;
    }

    // ---- slot 92: the level task (0x44867a7de3351b20) ---------------------------------------------------------------

    /// <summary>
    /// Slot 92's level_task(task, mode) (6 sites, each passing only the task, 2, so the mode reads 0): stops the task when
    /// it runs. Otherwise, when a record is free, starts it with record halfwords +0x04 and +0x06 both 0 for mode 1 and
    /// both 255 otherwise, and +0x08 the mode.
    /// </summary>
    public void StartLevelPair(int task, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        short level = (short)(mode == 1 ? 0 : 255);
        RecordWords[record, 2] = level; RecordWords[record, 3] = level;
        RecordWords[record, 4] = (short)mode;
    }

    // ---- slots 32, 46, 47: the CLUT task with two words (0x2e73a42ad92c65e0) ----------------------------------------

    /// <summary>The overlay word after <see cref="ClutTaskWord"/> that this copy of the launcher also clears.</summary>
    public int ClutTaskWord4;

    /// <summary>
    /// vram_copy_task with two words (task, a, row) (slots 32, 46 and 47, 6 sites, row 4): <see cref="StartClutTask"/>,
    /// and when it starts the task also clears <see cref="ClutTaskWord4"/>. Its code is C0041's with a second cleared
    /// word; the caller marks the colour table the same way.
    /// </summary>
    public int StartClutTaskTwoWords(FieldWorld world, int task, int a, int row)
    {
        int record = StartClutTask(world, task, a, row);
        if (record >= 0) ClutTaskWord4 = 0;
        return record;
    }
}
