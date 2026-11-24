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

    // ---- slots 76 and 70: a shell of points around an actor ----------------------------------------------------------

    /// <summary>One shell point (20 bytes; slot 76's 48 at 0x8014D9B8, slot 70's 192 at 0x80150288): state (+0), +2, the centre (+4..+8, script units) and a point on a sphere around it (+0x0C..+0x10).</summary>
    public sealed class ShellPoint
    {
        public short State, Word2, X, Y, Z, SphereX, SphereY, SphereZ;
    }

    /// <summary>The most points a shell launcher fills (slot 70's 192).</summary>
    public const int ShellPointCapacity = 192;
    public readonly ShellPoint[] ShellPoints = CreateShellPoints();
    /// <summary>The actor (slot 76's word 0x8014D9B0, slot 70's 0x80150280) and the offset from it (the halfwords after it: 0x8014DD78.., 0x80151188..) the launcher stores.</summary>
    public int ShellActor;
    public short ShellOffsetX, ShellOffsetY, ShellOffsetZ;

    private static ShellPoint[] CreateShellPoints()
    {
        var points = new ShellPoint[ShellPointCapacity];
        for (int i = 0; i < points.Length; i++) points[i] = new ShellPoint();
        return points;
    }

    /// <summary>
    /// The shell launchers: slot 76's 0x6cbbed6cc3192d7d (10 sites: task 8, actors 34..37, offsets (0, -24 or -16, 0); 48
    /// points of radius 16) and slot 70's 0x1e6192957eb94224 (1 site: task 17, actor 1, (0, -32, 0); 192 points of radius
    /// 64). Each looks the actor up and stops the task if it runs; otherwise, when a record is free, starts it, stores the
    /// actor and offset, and fills its points: state 1, +2 = 0, the centre = offset + the actor's position (whole script
    /// units, toward zero), and a sphere point from two draws a, b of the game's random generator modulo 4096 (not
    /// reproduced: <see cref="FieldWorld.NextRandom"/>): y - (R · sin a) / 4096 and, with r = (R · cos a) &gt;&gt; 12,
    /// x + (cos b · r) / 4096 and z - (sin b · r) / 4096, each as <c>((c &lt;&lt; 12) ± p) &gt;&gt; 12</c> (arithmetic
    /// shifts; R = 1 &lt;&lt; <paramref name="radiusShift"/>).
    /// </summary>
    public void ToggleShell(FieldWorld world, int task, int actor, int x, int y, int z, int count, int radiusShift)
    {
        var at = world.Actor(actor).Position;
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        ShellOffsetX = (short)x; ShellOffsetY = (short)y; ShellOffsetZ = (short)z; ShellActor = actor;
        for (int i = 0; i < count; i++)
        {
            var point = ShellPoints[i];
            point.State = 1; point.Word2 = 0;
            point.X = (short)(ShellOffsetX + at.X / 256); point.Y = (short)(ShellOffsetY + at.Y / 256); point.Z = (short)(ShellOffsetZ + at.Z / 256);
            int a = world.NextRandom(32768) % 4096;
            point.SphereY = (short)(((point.Y << 12) - (Sine(a) << radiusShift)) >> 12);
            int r = (Cosine(a) << radiusShift) >> 12;
            int b = world.NextRandom(32768) % 4096;
            point.SphereX = (short)(((point.X << 12) + Cosine(b) * r) >> 12);
            point.SphereZ = (short)(((point.Z << 12) - Sine(b) * r) >> 12);
        }
    }

    // ---- slot 17's task 20: flakes around the camera --------------------------------------------------------------------

    /// <summary>One of slot 17's 64 flakes (16 bytes at 0x80159EE8): position in script units (+0, +2, +4), in use (+6), and halfwords +8, +0x0A and +0x0C.</summary>
    public sealed class Flake
    {
        public short X, Y, Z, Active, Word8, WordA, WordC;
    }

    public const int FlakeCount = 64, FlakesStarted = 16;
    public readonly Flake[] Flakes = CreateFlakes();
    /// <summary>Slot 17's tables of sine and cosine of k × 512 for k = 0..8 (words 0x8015A2F8 and 0x8015A328), which the flake launcher fills.</summary>
    public readonly int[] FlakeSine = new int[9], FlakeCosine = new int[9];

    private static Flake[] CreateFlakes()
    {
        var flakes = new Flake[FlakeCount];
        for (int i = 0; i < flakes.Length; i++) flakes[i] = new Flake();
        return flakes;
    }

    /// <summary>
    /// Slot 17's launcher 0xabce37d021f3316e (21 sites, task 20): stops the task if it runs; otherwise, when a record is
    /// free, starts it, clears every flake's position and use, fills the sine and cosine tables and starts 16 flakes
    /// around a centre: the camera's focus target in map units (rounded toward zero) when <see cref="FieldWorld.FieldMode"/>
    /// has bit 2, otherwise the camera's <see cref="FieldCamera.Point14"/> (low halfwords). Each takes, from draws r of
    /// the game's random generator in this order (not reproduced: <see cref="FieldWorld.NextRandom"/>): x = cx - 256 +
    /// r % 512, z = cz - 256 + r % 512, y = cy - 64 - r % 128, +0x0A = r % 2 + 2, +8 = r % 4 + 2 and +0x0C = 0.
    /// </summary>
    public void ToggleFlakes(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        foreach (var flake in Flakes) { flake.X = 0; flake.Y = 0; flake.Z = 0; flake.Active = 0; }
        for (int k = 0; k < 9; k++) { FlakeSine[k] = Sine(k * 512); FlakeCosine[k] = Cosine(k * 512); }
        var camera = world.Camera;
        bool focus = (world.FieldMode & 2) != 0;
        int cx = focus ? camera.FocusTarget.X / 256 : (ushort)camera.Point14.X;
        int cy = focus ? camera.FocusTarget.Y / 256 : (ushort)camera.Point14.Y;
        int cz = focus ? camera.FocusTarget.Z / 256 : (ushort)camera.Point14.Z;
        for (int i = 0; i < FlakesStarted; i++)
        {
            var flake = Flakes[i];
            flake.Active = 1;
            flake.X = (short)(cx - 256 + world.NextRandom(32768) % 512);
            flake.Z = (short)(cz - 256 + world.NextRandom(32768) % 512);
            flake.Y = (short)(cy - 64 - world.NextRandom(32768) % 128);
            flake.WordA = (short)(world.NextRandom(32768) % 2 + 2);
            flake.Word8 = (short)(world.NextRandom(32768) % 4 + 2);
            flake.WordC = 0;
        }
    }

    // ---- slot 102's task 3 --------------------------------------------------------------------------------------------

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

    // ---- slot 2's task 8 ----------------------------------------------------------------------------------------------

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

    // ---- slot 4's task 1: screen points ------------------------------------------------------------------------------

    /// <summary>Slot 4's 64 screen points (4 bytes each at 0x80159558): x in 0..319 and y in 0..199.</summary>
    public readonly short[] Slot4PointX = new short[64], Slot4PointY = new short[64];
    /// <summary>Slot 4's 20 halfwords at 0x801591C0, which its task 1 launcher fills with constants (four groups of five).</summary>
    public readonly short[] Slot4Table = new short[20];

    private static readonly short[] Slot4TableValues =
        [2880, 0, -260, 208, 10, 2560, 0, -234, 156, 30, 2240, 0, -260, 156, 40, 1280, 0, -312, 234, 45];

    /// <summary>
    /// Slot 4's launcher 0x471bfca04a115275 (2 sites, task 1): when the task runs it stops it and puts the three
    /// service-0x9C halfwords (<see cref="FieldWorld.Level9C"/>, <see cref="FieldWorld.Block9C0A"/>,
    /// <see cref="FieldWorld.Block9C0E"/>) back to 128. Otherwise it starts it in the first free record with +4 = 0, draws
    /// the 64 screen points (x = r % 320, y = r % 200 from the game's random generator, not reproduced:
    /// <see cref="FieldWorld.NextRandom"/>), fills the table with its constants and clears the record's +4 and +6. With no
    /// record free retail writes those halfwords through a null pointer, which is not modelled.
    /// </summary>
    public void ToggleSlot4Points(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0)
        {
            Tasks[running] = 0;
            world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128;
            return;
        }
        int record = StartTask(task);
        if (record >= 0) RecordWords[record, 2] = 0;
        for (int i = 0; i < Slot4PointX.Length; i++)
        {
            Slot4PointX[i] = (short)(world.NextRandom(32768) % 320);
            Slot4PointY[i] = (short)(world.NextRandom(32768) % 200);
        }
        Slot4TableValues.CopyTo(Slot4Table, 0);
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; }
    }

    // ---- slot 27's task 10 -----------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 27's launcher 0xf05985965a6802f7 (2 sites, task 10): stops the task if it runs. Otherwise starts it in the
    /// first free record (none: no record) and sets actor 83 up from actor 116: its position is actor 116's less 4096
    /// (16 script units) along x and y, its scale 1536 on every axis and its <see cref="FieldActor.RotationY"/> 896.
    /// </summary>
    public void ToggleSlot27Task(FieldWorld world, int task)
    {
        var target = world.Actor(83);
        var source = world.Actor(116);
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        target.Position.Set(source.Position.X - 4096, source.Position.Y - 4096, source.Position.Z);
        target.ScaleX = target.ScaleY = target.ScaleZ = 1536;
        target.RotationY = 896;
    }

    // ---- slot 50's task 9 ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 50's launcher 0x64076992874eff1d (2 sites, task 9): a record running the task has its id negated (the
    /// handler's signal); otherwise the task starts in the first free record (none: nothing) with +4, +6 and +0x0A = 0 and
    /// +8 = actor 176's y in whole script units (toward zero).
    /// </summary>
    public void StartSlot50Task(FieldWorld world, int task)
    {
        var actor = world.Actor(176);
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = (short)-task; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0;
        RecordWords[record, 4] = (short)(actor.Position.Y / 256);
        RecordWords[record, 5] = 0;
    }

    // ---- slot 51's task 16 -----------------------------------------------------------------------------------------------

    /// <summary>Slot 51's halfwords for task 16: the actor (0x80151AA0) and a counter (0x80151DC2).</summary>
    public short Slot51ShadeActor, Slot51ShadeCounter;

    /// <summary>
    /// Slot 51's launcher 0x227e46e4ad5b85dc (2 sites: task 16 with actors 47 and 48): stops the task if it runs;
    /// otherwise starts it in the first free record (none: no record), clears the counter, stores the actor and sets
    /// the actor's shade colour (<see cref="FieldActor.ShadeRed"/>…) to black with <see cref="FieldActor.ShadeCode"/> 33.
    /// </summary>
    public void ToggleSlot51Shade(FieldWorld world, int task, int actor)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Slot51ShadeCounter = 0;
        Slot51ShadeActor = (short)actor;
        var body = world.Actor((short)actor);
        body.ShadeRed = 0; body.ShadeGreen = 0; body.ShadeBlue = 0; body.ShadeCode = 33;
    }

    /// <summary>
    /// The slot 51 task 16 handler (0x20c4452a7d378a8f): on its first frame (counter 0) it sets
    /// <see cref="FieldWorld.ServiceByte7C"/> to 31. Each frame the stored actor's shade becomes grey at the counter / 32
    /// (toward zero) with <see cref="FieldActor.ShadeCode"/> 33, and the counter grows by 256; once it reaches 4096 the
    /// task ends (retail writes 128 first, which the same frame's level overwrites). So the shade ramps 0, 8, … 120 over
    /// 16 frames.
    /// </summary>
    [FieldTaskHandler("slot51.shade_ramp", 0x20c4452a7d378a8ful)]
    internal bool Slot51ShadeHandler(FieldWorld world, int record)
    {
        var body = world.Actor(Slot51ShadeActor);
        if (Slot51ShadeCounter == 0) world.ServiceByte7C = 31;
        byte level = (byte)(Slot51ShadeCounter / 32);
        Slot51ShadeCounter = (short)(Slot51ShadeCounter + 256);
        bool ends = Slot51ShadeCounter >= 4096;
        if (ends) Tasks[record] = 0;
        body.ShadeRed = level; body.ShadeGreen = level; body.ShadeBlue = level; body.ShadeCode = 33;
        return !ends;
    }

    // ---- slot 24's task 22: 32 actors set adrift -------------------------------------------------------------------------

    /// <summary>One of slot 24's 32 entries (24 bytes at 0x801535D8): the actor (+0, a pointer to its table entry, here its id), words +4 and +8, and halfwords +0x10, +0x12 and +0x14.</summary>
    public sealed class DriftingActor
    {
        public int Actor, Word4, Word8;
        public short Word10, Word12, Word14;
    }

    public readonly DriftingActor[] DriftingActors = CreateDriftingActors();
    /// <summary>The word after the entries (0x801538D8), which the launcher clears.</summary>
    public int DriftingWord;

    private static DriftingActor[] CreateDriftingActors()
    {
        var entries = new DriftingActor[32];
        for (int i = 0; i < entries.Length; i++) entries[i] = new DriftingActor();
        return entries;
    }

    /// <summary>
    /// Slot 24's launcher 0x4c4136b03c694046 (4 sites, task 22): stops the task if it runs; otherwise, when a record is
    /// free, starts it and sets actor 85's scale to 2200 on every axis; entry i takes actor 86 + i (each scaled to 1024,
    /// rotation (0, 2048, 0), model offset 0) with +0x10 = r % 384 + 64, +0x12 = 16 - r % 128, +0x14 = 0, +4 = r % 128 and
    /// +8 = 0 (r fresh draws of the game's random generator in that order, not reproduced:
    /// <see cref="FieldWorld.NextRandom"/>); the word after the entries becomes 0. Returns whether it started the task: then it also makes colour-table row 4
    /// semi-transparent (every colour but 0; the caller presents the edit).
    /// </summary>
    public bool ToggleDriftingActors(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return false; }
        if (StartTask(task) < 0) return false;
        var big = world.Actor(85);
        big.ScaleX = big.ScaleY = big.ScaleZ = 2200;
        for (int i = 0; i < DriftingActors.Length; i++)
        {
            var entry = DriftingActors[i];
            var actor = world.Actor(86 + i);
            entry.Actor = 86 + i;
            entry.Word10 = (short)(world.NextRandom(32768) % 384 + 64);
            entry.Word12 = (short)(16 - world.NextRandom(32768) % 128);
            entry.Word14 = 0;
            actor.ScaleX = actor.ScaleY = actor.ScaleZ = 1024;
            actor.RotationX = 0; actor.RotationY = 2048; actor.RotationZ = 0;
            actor.ModelOffsetX = 0; actor.ModelOffsetY = 0; actor.ModelOffsetZ = 0;
            entry.Word4 = world.NextRandom(32768) % 128;
            entry.Word8 = 0;
        }
        DriftingWord = 0;
        return true;
    }

    // ---- slot 74's task 12: points from the script ----------------------------------------------------------------------

    /// <summary>Slot 74's count (0x80151A38), actor point (0x8014FDD0..) and its 28 entries of four halfwords (0x80151958).</summary>
    public short Slot74Count, Slot74ActorX, Slot74ActorY, Slot74ActorZ;
    public readonly short[,] Slot74Points = new short[28, 4];

    /// <summary>
    /// Slot 74's launcher 0x0ef66b23bf1147c2 (2 sites: task 12 and a script address): stops the task if it runs.
    /// Otherwise starts it in the first free record, sets the count to 28, stores actor 1's position in whole script
    /// units (toward zero), and copies 28 entries of four halfwords from the script address, each entry's fourth then
    /// becoming <c>((third &lt;&lt; 8) - focus z) / 256</c> (the camera's focus target, toward zero); the record's
    /// halfwords +4..+0x0E become 0. With no record free retail writes those through a null pointer, which is not
    /// modelled.
    /// </summary>
    public void ToggleSlot74Points(FieldWorld world, int task, ReadOnlySpan<short> points)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot74Count = 28;
        var at = world.Actor(1).Position;
        Slot74ActorX = (short)(at.X / 256); Slot74ActorY = (short)(at.Y / 256); Slot74ActorZ = (short)(at.Z / 256);
        for (int i = 0; i < Slot74Count; i++)
        {
            for (int k = 0; k < 4; k++) Slot74Points[i, k] = points[4 * i + k];
            Slot74Points[i, 3] = (short)(((Slot74Points[i, 2] << 8) - world.Camera.FocusTarget.Z) / 256);
        }
        if (record < 0) return;
        for (int word = 2; word <= 7; word++) RecordWords[record, word] = 0;
    }

    // ---- slot 45's task 11: an actor that bobs -----------------------------------------------------------------------

    /// <summary>The y (field units) slot 45's bob launcher saves from its actor (word 0x80154448).</summary>
    public int Slot45BobBase;

    /// <summary>
    /// Slot 45's launcher 0xd9bf7397885cd31b (1 site: task 11, actor 95, 4, 64): looks the actor up, stops the task if it
    /// runs; otherwise starts it in the first free record with +6 = amplitude &lt;&lt; 8, +4 = speed, +8 = 0 (the phase)
    /// and +0x0A = the actor, and saves the actor's y. With no record free retail writes past the table, which is not
    /// modelled; the y is saved anyway.
    /// </summary>
    public void ToggleSlot45Bob(FieldWorld world, int task, int actor, int amplitude, int speed)
    {
        var body = world.Actor((short)actor);
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0)
        {
            RecordWords[record, 3] = (short)(amplitude << 8); RecordWords[record, 2] = (short)speed;
            RecordWords[record, 4] = 0; RecordWords[record, 5] = (short)actor;
        }
        Slot45BobBase = body.Position.Y;
    }

    /// <summary>
    /// The slot 45 task 11 handler (0x80182f667ea989bb): the record's actor (+0x0A) stands at the saved y plus
    /// <c>(amplitude · sin(phase)) &gt;&gt; 12</c> (+6, +8), and the phase grows by the speed (+4) masked to 0..2047. It
    /// never ends its task.
    /// </summary>
    [FieldTaskHandler("slot45.bob", 0x80182f667ea989bbul)]
    internal bool Slot45BobHandler(FieldWorld world, int record)
    {
        var body = world.Actor(RecordWords[record, 5]);
        body.Position.Y = Slot45BobBase + (RecordWords[record, 3] * Sine(RecordWords[record, 4]) >> 12);
        RecordWords[record, 4] = (short)(RecordWords[record, 4] + (RecordWords[record, 2] & 0x7FF));
        return true;
    }

    // ---- slot 43's task 16, slot 7's task 30, slot 18's task 2 -------------------------------------------------------

    /// <summary>
    /// Slot 43's 20 entries of 18 bytes at 0x80156E88 (their first halfword), the one model for both launchers that free
    /// them: this one (task 16) and <see cref="ToggleSlot43"/> (task 12).
    /// </summary>
    public readonly short[] Slot43Entries = new short[20];

    /// <summary>
    /// Slot 43's launcher 0x795f540657b2b945 (1 site: 16, 93): stops the task if it runs; otherwise starts it in the
    /// first free record, frees the 20 entries and sets the record's +4 to the value and +6..+0x0E to 0. With no record
    /// free retail writes those through a null pointer, which is not modelled.
    /// </summary>
    public void ToggleSlot43Entries(int task, int value)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        Array.Clear(Slot43Entries);
        RecordWords[record, 2] = (short)value;
        for (int word = 3; word <= 7; word++) RecordWords[record, word] = 0;
    }

    /// <summary>Slot 7's five halfwords at 0x8015968C for task 30.</summary>
    public readonly short[] Slot7Values = new short[5];

    /// <summary>
    /// Slot 7's launcher 0x12cdc206929b0f4c (1 site: 30, 97, 0, 4096, 256): the first free record (no check that the
    /// task runs) takes the id and the halfwords take the four values and 0. No free record: nothing.
    /// </summary>
    public void StartSlot7Task(int task, int a, int b, int c, int d)
    {
        if (StartTask(task) < 0) return;
        Slot7Values[0] = (short)a; Slot7Values[1] = (short)b; Slot7Values[2] = (short)c; Slot7Values[3] = (short)d; Slot7Values[4] = 0;
    }

    /// <summary>Slot 18's six halfwords at 0x80150AB8 for task 2.</summary>
    public readonly short[] Slot18Values = new short[6];

    /// <summary>
    /// Slot 18's launcher 0x812ddf5e8eda82c7 (1 site, task 2): unless the task runs, starts it in the first free record
    /// (none: nothing) and sets the halfwords to (0, 0, 0, 1, 88, 32).
    /// </summary>
    public void StartSlot18Task(int task)
    {
        if (FindTask(task) >= 0 || StartTask(task) < 0) return;
        Slot18Values[0] = 0; Slot18Values[1] = 0; Slot18Values[2] = 0; Slot18Values[3] = 1; Slot18Values[4] = 88; Slot18Values[5] = 32;
    }

    // ---- slot 31's task 6 ------------------------------------------------------------------------------------------------

    /// <summary>Slot 31's 16 entries of 10 bytes at 0x801579E0 for task 6 (the four halfwords the launcher writes).</summary>
    public readonly short[,] Slot31Task6Entries = new short[16, 4];
    /// <summary>Slot 31's actor (word 0x80157A98, a pointer to its entry; here the id), halfwords 0x80157A80 and 0x80157A82 and byte 0x80157B12.</summary>
    public int Slot31Actor;
    public short Slot31Word80, Slot31Word82;
    public byte Slot31Byte12;

    /// <summary>
    /// Slot 31's launcher 0x1334565f697e7e01 (2 sites, task 6): stops the task if it runs. Otherwise starts it in the
    /// first free record and fills the 16 entries from draws r of the game's random generator (not reproduced:
    /// <see cref="FieldWorld.NextRandom"/>): entry i is (r % 1024 + 512, i · 256, r % 48 + 24, ±(r % 24 + 16)) with the
    /// sign + for even i; the record's +4 = 1280, +8 = 4 and +6, +0x0A..+0x0E = 0; then actor 122 is stored and the two
    /// halfwords and the byte cleared. With no record free retail writes the record halfwords past the table, which is
    /// not modelled.
    /// </summary>
    public void ToggleSlot31Task(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        for (int i = 0; i < 16; i++)
        {
            Slot31Task6Entries[i, 0] = (short)(world.NextRandom(32768) % 1024 + 512);
            Slot31Task6Entries[i, 1] = (short)(i << 8);
            Slot31Task6Entries[i, 2] = (short)(world.NextRandom(32768) % 48 + 24);
            Slot31Task6Entries[i, 3] = (short)(((i & 1) == 0 ? 1 : -1) * (world.NextRandom(32768) % 24 + 16));
        }
        if (record >= 0)
        {
            RecordWords[record, 2] = 1280; RecordWords[record, 3] = 0; RecordWords[record, 4] = 4;
            RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
        }
        Slot31Actor = 122;
        Slot31Byte12 = 0; Slot31Word82 = 0; Slot31Word80 = 0;
    }

    // ---- slots 62 and 77: a seeded block of 32 entries ---------------------------------------------------------------

    /// <summary>The block slot 62 keeps at 0x8014F5A0 (slot 77 its own): seven halfwords, then 32 entries of 8 bytes whose first halfword the launcher clears.</summary>
    public readonly short[] SeededBlock = new short[7];
    public readonly short[] SeededEntries = new short[32];

    /// <summary>
    /// The launcher 0x47c15cba49f02c5b (slot 62 with (7, 82, 208, -128, 176), slot 77 with (5, 27, 4128, 32767, 4096)):
    /// stops the task if it runs; otherwise, when a record is free, starts it and fills the block: (a, 0, 0, 0, b, c, d)
    /// and the 32 entries' first halfwords 0.
    /// </summary>
    public void ToggleSeededBlock(int task, int a, int b, int c, int d)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        SeededBlock[0] = (short)a; SeededBlock[1] = 0; SeededBlock[2] = 0; SeededBlock[3] = 0;
        SeededBlock[4] = (short)b; SeededBlock[5] = (short)c; SeededBlock[6] = (short)d;
        Array.Clear(SeededEntries);
    }

    // ---- slot 69's task 6: the actor that flies off --------------------------------------------------------------------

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
    /// <summary>Field state (G+0x818) halfword +0x02, written with +0x00 (<see cref="FieldState00"/>, <see cref="FieldState01"/>) by slot 76's leader restore. Meaning not established.</summary>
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

    /// <summary>
    /// Slot 36's routine 0x399559b147aaad4a (4 sites, no arguments): by the current scenario's second mark
    /// (<see cref="ScenarioMark.Second"/>, signed): 487 moves actors 55 and 56 by 8 along z and, while story flag 801 is
    /// clear, actor 53 by 64 along y; 489 moves actor 59 by 8 along z and, while flag 800 is clear, actor 57 by 64 along
    /// y (script units, shifted left by 8 onto the positions); any other mark does nothing.
    /// </summary>
    public void PlaceSlot36Actors()
    {
        switch ((short)ScenarioProgress[Scenario].Second)
        {
            case 487:
                Actor(55).Position.Z += 8 << 8;
                Actor(56).Position.Z += 8 << 8;
                if (Flags[801] == 0) Actor(53).Position.Y += 64 << 8;
                break;
            case 489:
                Actor(59).Position.Z += 8 << 8;
                if (Flags[800] == 0) Actor(57).Position.Y += 64 << 8;
                break;
        }
    }
}

public sealed partial class FieldOverlay
{
    // ---- the 80-byte effect records of slots 92, 115 and 116 -------------------------------------------------------------

    /// <summary>
    /// The rest of each of the five 80-byte effect records whose first byte is <see cref="EffectRecordState"/>: a count
    /// (+2), three slot data addresses (+4, +8, +0x0C), three words (+0x10..+0x18), a colour (+0x47..+0x49) and byte
    /// +0x4A. The slot 115 and 116 routines below fill them; their handlers read the data the addresses point to.
    /// </summary>
    public readonly short[] EffectRecordCount = new short[5];
    public readonly uint[,] EffectRecordData = new uint[5, 3];
    public readonly int[,] EffectRecordWords = new int[5, 3];
    public readonly ScreenColor[] EffectRecordColour = new ScreenColor[5];
    public readonly byte[] EffectRecordByte4A = new byte[5];

    /// <summary>
    /// The record setter both slots link (each slot's own copy): record <paramref name="index"/> takes the state byte,
    /// the count, the three addresses, byte +0x4A = 0, the three words and the colour.
    /// </summary>
    public void SetEffectRecord(int index, byte state, short count, uint data0, uint data1, uint data2, int word0, int word1, int word2, ScreenColor colour)
    {
        EffectRecordState[index] = state; EffectRecordCount[index] = count;
        EffectRecordData[index, 0] = data0; EffectRecordData[index, 1] = data1; EffectRecordData[index, 2] = data2;
        EffectRecordByte4A[index] = 0;
        EffectRecordWords[index, 0] = word0; EffectRecordWords[index, 1] = word1; EffectRecordWords[index, 2] = word2;
        EffectRecordColour[index] = colour;
    }

    /// <summary>
    /// Slot 115's routine 0x7fe2c234426e3665 (4 sites, choices 0..3): record 0 becomes state 1 with colour 128, 128, 128
    /// and, by choice, (count, second and third addresses, words): 0 (3, 0x8014AD20, 0x8014ABC4, 0, 0, 0); 1 (4,
    /// 0x8014AD48, 0x8014ABE7, 0xA000, 0x7000, 0); 2 (4, 0x8014AD68, 0x8014AC03, 0, 0xE000, 0); 3 (2, 0x8014AD38,
    /// 0x8014ABD9, 0, 0, 0); the first address is 0x8014AC20 in every case. Any other choice does nothing.
    /// </summary>
    public void SetSlot115Record(int choice)
    {
        var grey = new ScreenColor(128, 128, 128);
        switch (choice)
        {
            case 0: SetEffectRecord(0, 1, 3, 0x8014AC20, 0x8014AD20, 0x8014ABC4, 0, 0, 0, grey); break;
            case 1: SetEffectRecord(0, 1, 4, 0x8014AC20, 0x8014AD48, 0x8014ABE7, 0xA000, 0x7000, 0, grey); break;
            case 2: SetEffectRecord(0, 1, 4, 0x8014AC20, 0x8014AD68, 0x8014AC03, 0, 0xE000, 0, grey); break;
            case 3: SetEffectRecord(0, 1, 2, 0x8014AC20, 0x8014AD38, 0x8014ABD9, 0, 0, 0, grey); break;
        }
    }

    /// <summary>
    /// Slot 116's routine 0xce9ace43a8fcab88 (4 sites, choices 0..3), the same with its own data (first address
    /// 0x8014A29C, words 0, colour 128): 0 sets record 0 (4, 0x8014A3FC, 0x8014A21C); 1 sets record 1 (3, 0x8014A41C,
    /// 0x8014A238) and then record 0 (4, 0x8014A434, 0x8014A24D); 2 sets record 0 (5, 0x8014A454, 0x8014A269); 3 sets
    /// record 0 (2, 0x8014A47C, 0x8014A28C). Any other choice does nothing.
    /// </summary>
    public void SetSlot116Record(int choice)
    {
        var grey = new ScreenColor(128, 128, 128);
        switch (choice)
        {
            case 0: SetEffectRecord(0, 1, 4, 0x8014A29C, 0x8014A3FC, 0x8014A21C, 0, 0, 0, grey); break;
            case 1:
                SetEffectRecord(1, 1, 3, 0x8014A29C, 0x8014A41C, 0x8014A238, 0, 0, 0, grey);
                SetEffectRecord(0, 1, 4, 0x8014A29C, 0x8014A434, 0x8014A24D, 0, 0, 0, grey);
                break;
            case 2: SetEffectRecord(0, 1, 5, 0x8014A29C, 0x8014A454, 0x8014A269, 0, 0, 0, grey); break;
            case 3: SetEffectRecord(0, 1, 2, 0x8014A29C, 0x8014A47C, 0x8014A28C, 0, 0, 0, grey); break;
        }
    }

    /// <summary>
    /// Slot 109's routine 0x84f9452d57a4720a (2 sites, choices 0 and 1): record 0 becomes (state 1, count 4, 0x80149AE4,
    /// 0x80149B2C, 0x80149AC8, words 0, w, 0, colour 128) with w = -0x7000 for choice 0 and -0x17000 for choice 1. Any
    /// other choice does nothing.
    /// </summary>
    public void SetSlot109Record(int choice)
    {
        if (choice is not (0 or 1)) return;
        SetEffectRecord(0, 1, 4, 0x80149AE4, 0x80149B2C, 0x80149AC8, 0, choice == 0 ? -0x7000 : -0x17000, 0, new ScreenColor(128, 128, 128));
    }

    /// <summary>
    /// The leader's x and z in whole script units (toward zero) that slot 59's task 22 (0x2fd1f8d191d21e56) samples
    /// every frame into words 0x80154320 and 0x80154324; slot 59's square test reads them.
    /// </summary>
    public int LeaderSampleX, LeaderSampleZ;

    /// <summary>
    /// Slot 98's routine 0x013ce75c5785ff33 (1 site, no arguments): record 0 becomes (state 1, count 2, 0x801494A0,
    /// 0x801494D0, 0x801494E0, words 0) with colour (96, 96, 128).
    /// </summary>
    public void SetSlot98Record() => SetEffectRecord(0, 1, 2, 0x801494A0, 0x801494D0, 0x801494E0, 0, 0, 0, new ScreenColor(96, 96, 128));

    /// <summary>Slot 94's 17 points (8 bytes each at 0x8014B4F0: x, y, z) and the first bytes of its 30 entries of 22 bytes (0x8014B610).</summary>
    public readonly short[,] Slot94Circle = new short[17, 3];
    public readonly byte[] Slot94Items = new byte[30];

    /// <summary>
    /// Slot 94's routine 0x96b4653afe213259 (1 site, no arguments): record 0 becomes (1, 2, 0x8014AEA0, 0x8014AF00,
    /// 0x8014AE84, -15360, 2048, 0) and record 1 (1, 2, 0x8014AED0, 0x8014AF00, 0x8014AE92, -47104, -32768, 0), both with
    /// colour 128; var[17] = -20 and var[18] = 24; point i (0..15) is (cos(i · 256), -sin(i · 256), 0) and point 16
    /// (cos 4096, 0, 0); the 30 entries' first bytes become 0.
    /// </summary>
    public void SetSlot94Effect(FieldWorld world)
    {
        var grey = new ScreenColor(128, 128, 128);
        SetEffectRecord(0, 1, 2, 0x8014AEA0, 0x8014AF00, 0x8014AE84, -15360, 2048, 0, grey);
        SetEffectRecord(1, 1, 2, 0x8014AED0, 0x8014AF00, 0x8014AE92, -47104, -32768, 0, grey);
        world.Variables[17] = -20;
        world.Variables[18] = 24;
        for (int i = 0; i < 16; i++)
        {
            Slot94Circle[i, 0] = (short)Cosine(i << 8); Slot94Circle[i, 1] = (short)-Sine(i << 8); Slot94Circle[i, 2] = 0;
        }
        Slot94Circle[16, 0] = (short)Cosine(16 << 8); Slot94Circle[16, 1] = 0; Slot94Circle[16, 2] = 0;
        Array.Clear(Slot94Items);
    }

    /// <summary>
    /// Slot 113's routine 0x790b7017d15334b3 (2 sites, choices 0 and 1): record 0 becomes (1, 4, 0x8014E534, 0x8014E59C,
    /// 0x8014E508) and record 1 (1, 1, 0x8014E534, 0x8014E5BC, 0x8014E524), colour 128, words 0 except the second, which
    /// is -29184 for choice 1. Any other choice does nothing.
    /// </summary>
    public void SetSlot113Records(int choice)
    {
        if (choice is not (0 or 1)) return;
        int word = choice == 0 ? 0 : -29184;
        var grey = new ScreenColor(128, 128, 128);
        SetEffectRecord(0, 1, 4, 0x8014E534, 0x8014E59C, 0x8014E508, 0, word, 0, grey);
        SetEffectRecord(1, 1, 1, 0x8014E534, 0x8014E5BC, 0x8014E524, 0, word, 0, grey);
    }

    /// <summary>Halfwords +0x30..+0x38 of each effect record, which slot 92's set-up fills.</summary>
    public readonly short[,] EffectRecordHalves = new short[5, 5];

    /// <summary>
    /// Slot 92's routine 0x771cb24fee106358 (1 site, choice 0): for choice 0, records 0 and 1 become (state 5, count 6,
    /// 0x8014BFD0, 0x8014C030, 0x8014BF98, words 0, 28672, 0), record 0 grey 64 and record 1 grey 128; their halfwords
    /// +0x30.. become (3, 7, 15, 512, 256) and (3, 7, 15, 512, 0); and record 0's byte +0x4A becomes 128. Any other
    /// choice does nothing.
    /// </summary>
    public void SetSlot92Records(int choice)
    {
        if (choice != 0) return;
        SetEffectRecord(0, 5, 6, 0x8014BFD0, 0x8014C030, 0x8014BF98, 0, 28672, 0, new ScreenColor(64, 64, 64));
        SetEffectRecord(1, 5, 6, 0x8014BFD0, 0x8014C030, 0x8014BF98, 0, 28672, 0, new ScreenColor(128, 128, 128));
        short[] first = [3, 7, 15, 512, 256], second = [3, 7, 15, 512, 0];
        for (int i = 0; i < 5; i++) { EffectRecordHalves[0, i] = first[i]; EffectRecordHalves[1, i] = second[i]; }
        EffectRecordByte4A[0] = 128;
    }

    // ---- slot 52's task 10, slot 90's task 1, slot 118's task 18 -----------------------------------------------------

    /// <summary>Slot 52's four entries of 12 bytes at 0x80150B80 (actor id, then four halfwords) and its word 0x80150A80.</summary>
    public readonly short[,] Slot52Entries = new short[4, 5];
    public int Slot52Word;

    /// <summary>
    /// Slot 52's launcher 0xe9a3fa3e7519c04e (1 site, task 10): stops the task if it runs; otherwise, when a record is
    /// free, starts it, clears the word and fills entry i with actor 60 + i and, from draws r of the game's random
    /// generator (not reproduced: <see cref="FieldWorld.NextRandom"/>), r % 32 + 32, r % 128, r % 32 and r % 128. The
    /// routine looks each actor up and drops the result.
    /// </summary>
    public void ToggleSlot52Entries(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot52Word = 0;
        for (int i = 0; i < 4; i++)
        {
            Slot52Entries[i, 0] = (short)(60 + i);
            Slot52Entries[i, 1] = (short)(world.NextRandom(32768) % 32 + 32);
            Slot52Entries[i, 2] = (short)(world.NextRandom(32768) % 128);
            Slot52Entries[i, 3] = (short)(world.NextRandom(32768) % 32);
            Slot52Entries[i, 4] = (short)(world.NextRandom(32768) % 128);
        }
    }

    /// <summary>Slot 90's point (words 0x80148A80, 0x80148A84, 0x80148A88) for task 1.</summary>
    public int Slot90X, Slot90Y, Slot90Z;

    /// <summary>
    /// Slot 90's launcher 0x86c6eea5ffaadb7e (1 site, task 1): stops the task if it runs; otherwise, when a record is
    /// free, starts it and, from actor 7's position (field units), stores x, 768 and z - 24576 and sets the record's +6
    /// to 480 and +4, +8 to the steps <c>(0x392000 - x) / 480</c> and <c>(0x2C0000 - (z - 24576)) / 480</c> (toward
    /// zero), which reach (0x392000, 0x2C0000) in 480 frames.
    /// </summary>
    public void ToggleSlot90Task(FieldWorld world, int task)
    {
        int running = FindTask(task);
        if (running >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        var at = world.Actor(7).Position;
        Slot90X = at.X; Slot90Y = 768; Slot90Z = at.Z - 24576;
        RecordWords[record, 3] = 480;
        RecordWords[record, 2] = (short)((0x392000 - at.X) / 480);
        RecordWords[record, 4] = (short)((0x2C0000 - Slot90Z) / 480);
    }

    /// <summary>Slot 118's three halfwords at 0x801514C0 for task 18.</summary>
    public short Slot118X, Slot118Y, Slot118Z;

    /// <summary>
    /// Slot 118's launcher 0xc69c3c9e42ee7f0c (1 site, task 18): the first free record (no check that the task runs)
    /// takes the id; actor 35's shade becomes white (255, 255, 255) with <see cref="FieldActor.ShadeCode"/> 1; the
    /// halfwords become (192, -80, 496); the record's +0x0C = 96, +0x0E = 21 and +4..+0x0A = 0. With no record free
    /// retail writes those through a null pointer, which is not modelled.
    /// </summary>
    public void StartSlot118Task(FieldWorld world, int task)
    {
        int record = StartTask(task);
        var actor = world.Actor(35);
        actor.ShadeRed = 255; actor.ShadeGreen = 255; actor.ShadeBlue = 255; actor.ShadeCode = 1;
        Slot118X = 192; Slot118Y = -80; Slot118Z = 496;
        if (record < 0) return;
        RecordWords[record, 6] = 96;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; RecordWords[record, 5] = 0;
        RecordWords[record, 7] = 21;
    }
}
