// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-0 launcher state (fingerprints ≡ 0 mod 5): slot-specific launchers and the overlay globals they fill for
/// their handlers. Each was established by reading the launcher's code (the user's allowed last resort) and is written
/// independently; addresses are the overlay's own, for cross-reference. Where a launcher's handler belongs to another
/// partition, the state is documented with the address the handler reads.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 81: the latched task's record -----------------------------------------------------------------------------

    /// <summary>
    /// Slot 81's pointer to the record <see cref="StartLatchedClear"/> started (word 0x8014C728), here the record index;
    /// -1 when that launcher found no free record (retail stores a null pointer). It is kept while the latch is set.
    /// </summary>
    public int Slot81Record = -1;

    /// <summary>
    /// Slot 81's routine 0x7b42d9cd57d5d3d0 (8 sites, no arguments): through <see cref="Slot81Record"/>, the record's
    /// +0x0A becomes var[9] / 16 (toward zero) and its +0x04 becomes 2. A null pointer (no record) writes low memory in
    /// retail, which is not modelled.
    /// </summary>
    public void SetSlot81Record(FieldWorld world)
    {
        if (Slot81Record < 0) return;
        RecordWords[Slot81Record, 5] = (short)(world.Variables[9] / 16);
        RecordWords[Slot81Record, 2] = 2;
    }

    // ---- the light object's progress (slots 56, 57, 58, 59, 65) ------------------------------------------------------

    /// <summary>
    /// The overlay word slot 56 keeps at 0x801520E4 (slot 57 at 0x801530D0, and one each in slots 58, 59 and 65): an
    /// object step routine of the slot raises it by 128 a frame, held to 0..4096, and slot 56's task 9 writes it (with
    /// bit 28 set) into its object. The clear routine (0x6cf7d3d420a74437, 5 sites, no arguments) sets it to 0.
    /// </summary>
    public int ObjectProgress;

    // ---- slot 3's task 18 -----------------------------------------------------------------------------------------------

    /// <summary>Slot 3's four words 0x80157594..0x801575A0, which the task 18 launcher clears.</summary>
    public readonly int[] Slot3Words = new int[4];
    /// <summary>Slot 3's halfwords 0x80157520..0x80157526, which the task 18 launcher sets to 0, 500, 1500 and 1000.</summary>
    public readonly short[] Slot3Halves = new short[4];

    /// <summary>
    /// Slot 3's launcher 0x43c08f200c819218 (2 sites, task 18): stops the task if it runs; otherwise starts it in the
    /// first free record, clears <see cref="Slot3Words"/>, sets <see cref="Slot3Halves"/> to 0, 500, 1500, 1000 and the
    /// record's +0x0C to 0. With no record free retail writes that last halfword past the table, which is not modelled.
    /// </summary>
    public void ToggleSlot3Task(int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Array.Clear(Slot3Words);
        Slot3Halves[0] = 0; Slot3Halves[1] = 500; Slot3Halves[2] = 1500; Slot3Halves[3] = 1000;
        if (record >= 0) RecordWords[record, 6] = 0;
    }

    // ---- slot 76's task 8: a shell of points around an actor ----------------------------------------------------------

    /// <summary>One of slot 76's 48 points (20 bytes at 0x8014D9B8): state (+0), +2, the centre (+4..+8, script units) and a point on a sphere of radius 16 around it (+0x0C..+0x10).</summary>
    public sealed class ShellPoint
    {
        public short State, Word2, X, Y, Z, SphereX, SphereY, SphereZ;
    }

    public const int ShellPointCount = 48;
    public readonly ShellPoint[] ShellPoints = CreateShellPoints();
    /// <summary>The actor (word 0x8014D9B0) and the offset from it (halfwords 0x8014DD78..0x8014DD7C) slot 76's launcher stores.</summary>
    public int ShellActor;
    public short ShellOffsetX, ShellOffsetY, ShellOffsetZ;

    private static ShellPoint[] CreateShellPoints()
    {
        var points = new ShellPoint[ShellPointCount];
        for (int i = 0; i < points.Length; i++) points[i] = new ShellPoint();
        return points;
    }

    /// <summary>
    /// Slot 76's launcher 0x6cbbed6cc3192d7d (10 sites: task 8, actors 34..37, offsets (0, -24 or -16, 0)): stops the task
    /// if it runs; otherwise, when a record is free, starts it, stores the actor and offset, and fills the 48 points:
    /// state 1, +2 = 0, the centre = offset + the actor's position (whole script units, toward zero), and a sphere point
    /// from two draws a, b of the game's random generator modulo 4096 (not reproduced: <see cref="FieldWorld.NextRandom"/>):
    /// y - (16 · sin a) / 4096 and, with r = (16 · cos a) &gt;&gt; 12, x + (cos b · r) / 4096 and z - (sin b · r) / 4096,
    /// each as <c>((c &lt;&lt; 12) ± p) &gt;&gt; 12</c> (arithmetic shifts).
    /// </summary>
    public void ToggleShell(FieldWorld world, int task, int actor, int x, int y, int z)
    {
        var at = world.Actor(actor).Position;
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        ShellOffsetX = (short)x; ShellOffsetY = (short)y; ShellOffsetZ = (short)z; ShellActor = actor;
        foreach (var point in ShellPoints)
        {
            point.State = 1; point.Word2 = 0;
            point.X = (short)(ShellOffsetX + at.X / 256); point.Y = (short)(ShellOffsetY + at.Y / 256); point.Z = (short)(ShellOffsetZ + at.Z / 256);
            int a = world.NextRandom(32768) % 4096;
            point.SphereY = (short)(((point.Y << 12) - (Sine(a) << 4)) >> 12);
            int r = (Cosine(a) << 4) >> 12;
            int b = world.NextRandom(32768) % 4096;
            point.SphereX = (short)(((point.X << 12) + Cosine(b) * r) >> 12);
            point.SphereZ = (short)(((point.Z << 12) - Sine(b) * r) >> 12);
        }
    }

    // ---- slot 102's task 3---------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 102's block at 0x8014C308: four bytes copied from a script address twice (+0, +4), then halfwords +8, +0x0A
    /// (2360), +0x0C (0), +0x0E and +0x10 (0).
    /// </summary>
    public readonly byte[] Slot102Bytes = new byte[8];
    public short Slot102Word8, Slot102WordA, Slot102WordC, Slot102WordE, Slot102Word10;

    /// <summary>
    /// Slot 102's launcher 0x02e47888706eb4e3 (2 sites: task 3 with the script address 0x63B4, 4, 340, 40): stops the
    /// task if it runs; otherwise starts it in the first free record (none: no record) and fills the block: the four
    /// bytes at the script address into +0 and +4, +8 = the third argument, +0x0A = 2360, +0x0C = 0, +0x0E = the fifth
    /// argument and +0x10 = 0. The fourth argument is not read.
    /// </summary>
    public void ToggleSlot102Task(int task, ReadOnlySpan<byte> source, int third, int fifth)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        source[..4].CopyTo(Slot102Bytes);
        source[..4].CopyTo(Slot102Bytes.AsSpan(4));
        Slot102Word8 = (short)third; Slot102WordA = 2360; Slot102WordC = 0; Slot102WordE = (short)fifth; Slot102Word10 = 0;
    }

    // ---- slot 2's task 8-----------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 2's globals for task 8: 0x80153544 (<see cref="Slot2Value"/>), the script addresses 0x8015353C
    /// (<see cref="Slot2Address353C"/>) and 0x80153538 (<see cref="Slot2Address3538"/>), 0x80154168 (<see cref="Slot2Period"/>), 0x80153748 (<see cref="Slot2Scale"/>, the sixth argument
    /// shifted left by 8), 0x8015415C (<see cref="Slot2Step"/>) and the cleared words 0x80154164, 0x801541C4 and
    /// 0x80153540.
    /// </summary>
    public int Slot2Value, Slot2Address353C, Slot2Address3538, Slot2Period, Slot2Scale, Slot2Step, Slot2Word4164, Slot2Word41C4, Slot2Word3540;

    /// <summary>
    /// Slot 2's launcher 0x166845c98c73f513 (1 site: 8, 32, two script addresses, 192, 4): the first free record (no
    /// check that the task runs) takes the id, and the globals take the value, the two script addresses, the period, the scale <c>sixth &lt;&lt; 8</c>, the step <c>scale / (2048 / period)</c> (C
    /// divisions) and three zeros. No free record: nothing.
    /// </summary>
    public void StartSlot2Task(int task, int value, int addressA, int addressB, int period, int sixth)
    {
        if (StartTask(task) < 0) return;
        int scale = sixth << 8;
        Slot2Value = value; Slot2Address353C = addressA; Slot2Address3538 = addressB; Slot2Period = period; Slot2Scale = scale;
        Slot2Step = scale / (2048 / period);
        Slot2Word4164 = 0; Slot2Word41C4 = 0; Slot2Word3540 = 0;
    }

    // ---- slot 4's task 14 ----------------------------------------------------------------------------------------------

    /// <summary>Slot 4's block at 0x80159428 for task 14: the record index (+0), two words (+4, +8) and a halfword (+0x0C).</summary>
    public short Slot4Record;
    public int Slot4Word4, Slot4Word8;
    public short Slot4WordC;

    /// <summary>
    /// Slot 4's launcher 0x0bc68a1986836a11 (1 site: 14, 1, 60, 10): stops the task if it runs. Otherwise starts it in the
    /// first free record and stores the record's index in <see cref="Slot4Record"/>; the block's +4 becomes 0x1FE00 when
    /// <paramref name="flag"/> is 0 and 0 otherwise, +8 becomes <c>0x1FE00 / total</c> (16-bit total); with a 16-bit
    /// <paramref name="split"/> of -1, +0x0C = total and the record's +4 = 0, otherwise +0x0C = split and +4 =
    /// total - split; the record's +6 = total and +8 = flag. With no record free, retail writes those record halfwords
    /// over the block itself, which is not modelled.
    /// </summary>
    public void ToggleSlot4Task(int task, int flag, int total, int split)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) Slot4Record = (short)record;
        Slot4Word4 = flag == 0 ? 0x1FE00 : 0;
        Slot4Word8 = 0x1FE00 / (short)total;
        Slot4WordC = (short)((short)split == -1 ? total : split);
        if (record < 0) return;
        RecordWords[record, 2] = (short)((short)split == -1 ? 0 : total - split);
        RecordWords[record, 3] = (short)total;
        RecordWords[record, 4] = (short)flag;
    }

    // ---- slot 69's task 6: the actor that flies off ---------------------------------------------------------------------

    /// <summary>
    /// Slot 69's halfwords for task 6: the z and y speeds (0x8014DCFA, 0x8014DCF8), their accelerations (0x8014DE06,
    /// 0x8014DE04) and the frames before each accelerates (0x8014DC72, 0x8014DC70).
    /// </summary>
    public short Slot69SpeedZ, Slot69SpeedY, Slot69AccelerationZ, Slot69AccelerationY, Slot69DelayZ, Slot69DelayY;

    /// <summary>
    /// Slot 69's launcher 0xf3ce41566ea570ee (1 site, task 6): stops the task if it runs; otherwise starts it in the first
    /// free record with +4 = 5120, +6 = 5120 / 40 = 128 and +8 = 40, and (record or not) sets the z and y speeds to 128 and
    /// 64, the accelerations to 64 and 48 and both delays to 20.
    /// </summary>
    public void ToggleSlot69Task(int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot69SpeedZ = 128; Slot69SpeedY = 64; Slot69AccelerationZ = 64; Slot69AccelerationY = 48; Slot69DelayZ = 20; Slot69DelayY = 20;
        if (record < 0) return;
        RecordWords[record, 2] = 5120; RecordWords[record, 3] = 5120 / 40; RecordWords[record, 4] = 40;
    }

    /// <summary>
    /// The slot 69 task 6 handler (0xa9374e4ca3da7379): while the record's count (+8) is positive, actor 15 shrinks (each
    /// <see cref="FieldActor.ScaleX"/>, Y, Z less the record's +6), its position's z and y fall by the z and y speeds
    /// (field units, so they move it away and up), its <see cref="FieldActor.RotationX"/> grows by 8 and
    /// <see cref="FieldActor.RotationZ"/> falls by 2. The z delay counts down to -1; from then on each frame also turns x
    /// by 12 more and z by 4 more and adds the z acceleration to the z speed; the y delay likewise brings in the y
    /// acceleration. Then the count goes down. The task never ends itself.
    /// </summary>
    [FieldTaskHandler("slot69.fly_off", 0xa9374e4ca3da7379ul)]
    internal bool Slot69FlyOffHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(15);
        if (RecordWords[record, 4] <= 0) return true;
        short shrink = RecordWords[record, 3];
        actor.ScaleX -= shrink; actor.ScaleY -= shrink; actor.ScaleZ -= shrink;
        actor.Position.Z -= Slot69SpeedZ;
        actor.Position.Y -= Slot69SpeedY;
        actor.RotationX += 8;
        actor.RotationZ -= 2;
        if (Slot69DelayZ < 0)
        {
            actor.RotationX += 12;
            Slot69SpeedZ += Slot69AccelerationZ;
            actor.RotationZ -= 4;
        }
        else Slot69DelayZ--;
        if (Slot69DelayY < 0) Slot69SpeedY += Slot69AccelerationY;
        else Slot69DelayY--;
        RecordWords[record, 4]--;
        return true;
    }

    // ---- slot 76: the saved leader -------------------------------------------------------------------------------------

    /// <summary>
    /// The leader's byte +0x15 saved with the overlay's leader point (<see cref="LeaderMarkX"/>…), as a sign-extended
    /// halfword: slot 76 keeps both at 0x8014D748 (x, y, z, this).
    /// </summary>
    public short LeaderMarkByte;

    /// <summary>
    /// Slot 76's restore 0x4bde9ee66b9706ec (1 site): the leader's position becomes the saved point shifted left by 8, its
    /// byte +0x15 (<see cref="FieldWorld.LeaderByte15"/>) the saved byte, and the field state's halfwords +0 and +2 (see
    /// <see cref="FieldWorld.FieldState00"/>) both the saved halfword.
    /// </summary>
    public void RestoreSlot76Leader(FieldWorld world)
    {
        world.Leader.Position.Set(LeaderMarkX << 8, LeaderMarkY << 8, LeaderMarkZ << 8);
        world.LeaderByte15 = (sbyte)LeaderMarkByte;
        world.FieldState00 = (byte)LeaderMarkByte; world.FieldState01 = (byte)(LeaderMarkByte >> 8);
        world.FieldState02 = LeaderMarkByte;
    }
}

public sealed partial class FieldWorld
{
    /// <summary>Field state (G+0x818) byte +0x01 and halfword +0x02, written with +0x00 by slot 76's leader restore. Meaning not established.</summary>
    public byte FieldState01;
    /// <inheritdoc cref="FieldState01"/>
    public short FieldState02;

    /// <summary>
    /// Slot 112's routine 0x0c8cde645015eec5 (2 sites, (0, -300, -200)): sets <see cref="Render15136"/> to 2 and clears
    /// <see cref="Render17D"/> and <see cref="Render17E"/>; then point B (<see cref="RenderPointBX"/>…) becomes
    /// (x, y, z), or with x = -1 model 0's anchor x, y and the anchor z (each as 16 bits). Returns -1, or the anchor z as
    /// an unsigned halfword in the -1 case (the routine's v0).
    /// </summary>
    public int PlaceRenderPointB(int x, int y, int z)
    {
        Render15136 = 2; Render17E = 0; Render17D = 0;
        if (x != -1)
        {
            RenderPointBX = (short)x; RenderPointBY = (short)y; RenderPointBZ = (short)z;
            return -1;
        }
        RenderPointBY = (short)y; RenderPointBX = (short)RenderAnchorX[0]; RenderPointBZ = (short)RenderAnchorZ[0];
        return (ushort)RenderAnchorZ[0];
    }

    /// <summary>
    /// Slot 53's routine 0xc59db175222c6215 (1 site): var[0] = 0 unless the leader stands (whole field units, toward
    /// zero) with x in 129..159 and z in 385..415; there var[0] = 2 for x up to 144 and 1 beyond.
    /// </summary>
    public void LeaderInSlot53Zone()
    {
        int x = Leader.Position.X / 256, z = Leader.Position.Z / 256;
        bool inside = Math.Abs(x - 144) < 16 && Math.Abs(z - 400) < 16;
        Variables[0] = !inside ? 0 : x < 145 ? 2 : 1;
    }

    /// <summary>
    /// Slot 35's routine 0xdbcf198538a733bb (1 site, passing 36, which it does not read): every actor in the table with
    /// id 36 gets <see cref="FieldActor.Word1E"/> = 0. Its value is 0.
    /// </summary>
    public int ClearActor36Word1E()
    {
        foreach (var actor in Actors)
            if (actor.Id == 36) actor.Word1E = 0;
        return 0;
    }
}
