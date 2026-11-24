// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R4 task launchers, the overlay state they fill and the handlers that read it. Each was established by
/// reading the routine's code (the user's allowed last resort) and is written independently; overlay globals are named
/// by meaning where their handler shows it and otherwise by their address in the slot, for cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 65: room-model effect (C0073) ----------------------------------------------------------------------------

    /// <summary>One of the 352 grains of slot 65's room-model effect (6 bytes at 0x80156CF8): two values and a third halfword.</summary>
    public sealed class ModelGrain
    {
        public short A, B, C;
    }

    /// <summary>
    /// The parameters of slot 65's room-model effect, which its handler (fingerprint 0x76d0554ff7187070) draws: the
    /// actor (0x80157538), the room model (resource 217 entry, 0x80157548), the origin (0x8015754C..0x80157554: the
    /// actor's position plus its box offset, field units), the model's vertical extent (0x80157568: its highest y less
    /// 32, its lowest y, and the difference, from the model's vertices), a point read from the script
    /// (0x80156CC8..0x80156CCC), 352 grains, a halfword the handler sets to 1 on its first frame (0x801568BC, when it
    /// copies the actor's rotation) and a word cleared at start (0x80156AB0).
    /// </summary>
    public sealed class ModelEffect
    {
        public short Actor, Started;
        public int Model, OriginX, OriginY, OriginZ, Word6AB0;
        public short Top, Bottom, Height, PointX, PointY, PointZ;
        public readonly ModelGrain[] Grains = MakeGrains();

        private static ModelGrain[] MakeGrains()
        {
            var grains = new ModelGrain[ModelGrainCount];
            for (int i = 0; i < grains.Length; i++) grains[i] = new ModelGrain();
            return grains;
        }
    }

    public const int ModelGrainCount = 352;
    public readonly ModelEffect Slot65Model = new();

    /// <summary>
    /// C0073(task, actor, model, point) (slot 65, 31 sites, every one (16, var[1], 31, a script address)): starts the
    /// task in a free record without checking whether it runs (none free: no record, the rest still happens). It
    /// clears <see cref="ModelEffect.Started"/>, stores the actor and the model of <see cref="FieldWorld.RoomModels"/>,
    /// sets the origin to the actor's position plus its box offset (<see cref="FieldActor.BoxOffsetX"/>…, shifted left by
    /// 8), takes the model's vertical extent (the y of its first vertex compared with each later one: top = highest
    /// less 32, bottom = lowest, height = their difference; y negative is up, so "highest" is the least y), reads three
    /// halfwords at the script address, and gives each of the 352 grains <c>rand % 80 + 16</c>,
    /// <c>rand % 32 + 12</c> and 0 (the game's generator, which is not reproduced: <see cref="FieldWorld.NextRandom"/>
    /// stands in). The word at 0x80156AB0 is cleared last.
    /// </summary>
    public void StartModelEffect(FieldWorld world, int task, int actor, int model, short pointX, short pointY, short pointZ)
    {
        var models = world.RoomModels ?? throw new InvalidOperationException("C0073 reads resource 217 (the room's models), but no room is loaded");
        var body = world.Actor(actor);
        StartTask(task);
        var effect = Slot65Model;
        effect.Started = 0;
        effect.Actor = (short)actor;
        var vertices = models.Vertices(model);
        if (vertices.Length == 0) throw new InvalidOperationException($"C0073: room model {model} has no vertices");
        effect.Model = model;
        effect.OriginX = body.Position.X + (body.BoxOffsetX << 8);
        effect.OriginY = body.Position.Y + (body.BoxOffsetY << 8);
        effect.OriginZ = body.Position.Z + (body.BoxOffsetZ << 8);
        short lowest = vertices[0].Y, highest = vertices[0].Y;
        for (int i = 1; i < vertices.Length; i++)
        {
            if (lowest < vertices[i].Y) lowest = vertices[i].Y;
            if (vertices[i].Y < highest) highest = vertices[i].Y;
        }
        effect.Top = (short)(highest - 32); effect.Bottom = lowest; effect.Height = (short)(lowest - highest);
        effect.PointX = pointX; effect.PointY = pointY; effect.PointZ = pointZ;
        foreach (var grain in effect.Grains)
        {
            grain.A = (short)(world.NextRandom(32768) % 80 + 16);
            grain.B = (short)(world.NextRandom(32768) % 32 + 12);
            grain.C = 0;
        }
        effect.Word6AB0 = 0;
    }

    // ---- slot 35: scenario room setup (C0081) and its light task ------------------------------------------------------

    /// <summary>
    /// The two points (8 halfwords: x, y, z, pad twice, map units) slot 35's light task draws between (0x80153B08), and
    /// two words its launcher sets to -1 (0x80153B18, 0x80153B1C). Its handler is
    /// <see cref="Slot35LightHandler"/>.
    /// </summary>
    public readonly short[] Slot35LightPoints = new short[8];
    public int Slot35LightWord10, Slot35LightWord14;

    /// <summary>
    /// The launcher of slot 35's light task (fingerprint 0x5e0283ac0af0b84a, which scripts also call): stops the task
    /// when it runs. Otherwise starts it in a free record with its halfword +0x04 cleared and, whether or not a record
    /// was free, copies 16 bytes of points into <see cref="Slot35LightPoints"/> and sets both words to -1.
    /// </summary>
    public void StartSlot35Light(int task, ReadOnlySpan<short> points)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) RecordWords[record, 2] = 0;
        points[..8].CopyTo(Slot35LightPoints);
        Slot35LightWord10 = Slot35LightWord14 = -1;
    }

    // ---- slot 28: burst (C0177) ----------------------------------------------------------------------------------------

    /// <summary>
    /// Slot 28's burst: 24 particles of the same layout as slot 35's (<see cref="BurstParticle"/>, here one group of
    /// 60-byte particles at 0x80151FE0), its started halfword (0x80151B64) and four shake halfwords (0x80152A30..).
    /// </summary>
    public readonly BurstParticle[] Slot28Burst = MakeSlot28Burst();
    public short Slot28BurstStarted;
    public readonly short[] Slot28BurstShake = new short[4];

    private static BurstParticle[] MakeSlot28Burst()
    {
        var particles = new BurstParticle[BurstParticles];
        for (int i = 0; i < particles.Length; i++) particles[i] = new BurstParticle();
        return particles;
    }

    /// <summary>
    /// C0177(task, actor) (slot 28, 9 sites: task 5, actors 41..49): unless started, starts the task in a free record
    /// and marks it started, clearing the record's halfwords +0x04, +0x06 and +0x08 (no free record: nothing started).
    /// Then, whatever happened, the 24 particles restart at the actor's position (whole script units, in 1/64ths) with
    /// colour 128, radius 0, a radius step of <c>128 + rand % 256</c> and a climb of <c>-(64 + rand % 128)</c> (the
    /// game's generator is not reproduced; <see cref="FieldWorld.NextRandom"/> stands in); each is an instance of object
    /// resource 501 (<see cref="Slot35BurstResource"/>, service-table entry 0x50). The shake halfwords become -2, 2, -2,
    /// 2. Slot 35's <see cref="StartBurst"/> differs: three groups, and its particles start 16 units higher. When the
    /// burst was already started the retail routine clears three halfwords through a stale register; that write is not
    /// modelled.
    /// </summary>
    public void StartSlot28Burst(FieldWorld world, int task, int actor)
    {
        var at = world.Actor((short)actor).Position;
        if (Slot28BurstStarted == 0 && StartTask(task) is var record and >= 0)
        {
            Slot28BurstStarted = 1;
            RecordWords[record, 2] = RecordWords[record, 3] = RecordWords[record, 4] = 0;
        }
        foreach (var particle in Slot28Burst)
        {
            particle.Red = particle.Green = particle.Blue = 128;
            particle.X = at.X / 256 << 6; particle.Y = at.Y / 256 << 6; particle.Z = at.Z / 256 << 6;
            particle.RadiusStep = (short)(world.NextRandom(32768) % 256 + 128);
            particle.Climb = (short)-(world.NextRandom(32768) % 128 + 64);
            particle.Radius = 0;
        }
        Slot28BurstShake[0] = -2; Slot28BurstShake[1] = 2; Slot28BurstShake[2] = -2; Slot28BurstShake[3] = 2;
    }

    // ---- slot 52: actor turn (C0362) -----------------------------------------------------------------------------------

    /// <summary>The actor and direction slot 52's turn task reads (0x80150BB0, 0x80150BB4).</summary>
    public int Slot52TurnActor, Slot52TurnDirection;

    /// <summary>
    /// C0362(task, actor, direction) (slot 52, 3 sites: (2, 47, 0), (2, 66, 0), (2, 68, 1)): starts the task in a free
    /// record without checking whether it runs; when one was free, stores the actor and direction and clears the
    /// record's frame count (+0x0A). None free: nothing.
    /// </summary>
    public void StartSlot52Turn(int task, int actor, int direction)
    {
        int record = StartTask(task);
        if (record < 0) return;
        Slot52TurnActor = actor; Slot52TurnDirection = direction;
        RecordWords[record, 5] = 0;
    }

    /// <summary>
    /// Its handler: for 8 frames the actor's <see cref="FieldActor.RotationX"/> gains 64 when the direction is non-zero,
    /// otherwise loses 64 (an eighth of a turn in all), counting frames in the record (+0x0A); on the ninth frame the
    /// task ends and var[0] becomes 0.
    /// </summary>
    [FieldTaskHandler("slot52.turn", 0xf583879697e9038dul)]
    internal bool Slot52TurnHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(Slot52TurnActor);
        if (RecordWords[record, 5] < 8)
        {
            actor.RotationX = (short)(actor.RotationX + (Slot52TurnDirection != 0 ? 64 : -64));
            RecordWords[record, 5]++;
            return true;
        }
        Tasks[record] = 0;
        world.Variables[0] = 0;
        return false;
    }

    // ---- slot 19: entry reset (C0571), slot 24: start (C0556) --------------------------------------------------------

    /// <summary>The first halfwords of slot 19's twenty 12-byte entries (0x80153E18), which C0571 frees; read by its task's handler (0x2ac46c97844f6cd6).</summary>
    public readonly short[] Slot19Entries12 = new short[20];

    /// <summary>
    /// C0571(task) (slot 19, 2 sites, task 15): stops the task when it runs. Otherwise starts it in a free record, frees
    /// the twenty entries and clears the record's halfwords +0x04..+0x0E. With no free record the entries are still
    /// freed (the retail routine then writes the record's halfwords through a null pointer, which is not modelled).
    /// </summary>
    public void StartSlot19Entries(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Array.Clear(Slot19Entries12);
        if (record < 0) return;
        for (int word = 2; word < 8; word++) RecordWords[record, word] = 0;
    }

    /// <summary>
    /// C0556(task) (slot 24, 2 sites, task 18): starts the task in a free record without checking whether it runs,
    /// with its halfword +0x02 set to 1 and +0x0A cleared. None free: nothing.
    /// </summary>
    public void StartSlot24Task(int task)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 1] = 1; RecordWords[record, 5] = 0;
    }

    // ---- small launchers and resets -------------------------------------------------------------------------------------

    /// <summary>
    /// C0552 (slot 31, 2 sites, task 16): stops the task when it runs and recentres the display's x
    /// offset (<see cref="FieldWorld.DisplayX"/>, display block +0x06); otherwise starts it in a free record (none:
    /// nothing).
    /// </summary>
    public void ToggleSlot31Shake(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; world.DisplayX = 0; return; }
        StartTask(task);
    }

    /// <summary>Actor 42's box size (<see cref="FieldActor.BoxSizeX"/>…) as slot 33 saves it (0x80151500..0x80151502).</summary>
    public byte Slot33SavedBoxX, Slot33SavedBoxY, Slot33SavedBoxZ;

    /// <summary>C0526 (slot 33, 2 sites): saves actor 42's box size and clears it.</summary>
    public void SaveSlot33Box(FieldWorld world)
    {
        var actor = world.Actor(42);
        Slot33SavedBoxX = actor.BoxSizeX; Slot33SavedBoxY = actor.BoxSizeY; Slot33SavedBoxZ = actor.BoxSizeZ;
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0;
    }

    /// <summary>C0495 (slot 33, 2 sites): gives actor 42 back the box size <see cref="SaveSlot33Box"/> saved.</summary>
    public void RestoreSlot33Box(FieldWorld world)
    {
        var actor = world.Actor(42);
        actor.BoxSizeX = Slot33SavedBoxX; actor.BoxSizeY = Slot33SavedBoxY; actor.BoxSizeZ = Slot33SavedBoxZ;
    }

    /// <summary>
    /// Slot 46's three nine-entry arrays (words at 0x80154778, bytes at 0x801547A8, signed bytes at 0x801547B8; the
    /// last has a tenth byte the reset clears). Their meaning is not established.
    /// </summary>
    public readonly int[] Slot46Words = new int[9];
    public readonly byte[] Slot46Bytes = new byte[9];
    public readonly sbyte[] Slot46Marks = new sbyte[10];

    /// <summary>C0564 (slot 46, 2 sites): clears the words and bytes, sets the nine marks to -1 and clears the tenth.</summary>
    public void ResetSlot46()
    {
        Array.Clear(Slot46Words); Array.Clear(Slot46Bytes);
        Array.Fill(Slot46Marks, (sbyte)-1, 0, 9);
        Slot46Marks[9] = 0;
    }

    /// <summary>The first bytes of slot 69's two arrays of four 14-byte entries (0x8014DA38 and 0x8014DA00).</summary>
    public readonly byte[] Slot69EntriesA = new byte[4], Slot69EntriesB = new byte[4];

    /// <summary>
    /// C0444(task) (slot 69, 2 sites, task 8): stops the task when it runs. Otherwise starts it in a free record,
    /// frees both arrays' entries and seeds the record's +0x04..+0x0E with (392, -456, 516, 392, -456, 444). With no
    /// record free the entries are still freed (the retail seed then goes past the table, which is not modelled).
    /// </summary>
    public void StartSlot69Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Array.Clear(Slot69EntriesA); Array.Clear(Slot69EntriesB);
        if (record < 0) return;
        RecordWords[record, 2] = 392; RecordWords[record, 3] = -456; RecordWords[record, 4] = 516;
        RecordWords[record, 5] = 392; RecordWords[record, 6] = -456; RecordWords[record, 7] = 444;
    }

    /// <summary>The first bytes of slot 97's hundred 12-byte entries (0x80152720), a halfword (0x80152090) and four halfwords (0x80151920).</summary>
    public readonly byte[] Slot97Entries = new byte[100];
    public short Slot97Word2090;
    public readonly short[] Slot97Words1920 = new short[4];

    /// <summary>
    /// C0472(task) (slot 97, 2 sites, task 10): stops the task when it runs. Otherwise, when a record is free,
    /// starts it, frees the hundred entries, sets the halfword to 480 and clears the four halfwords. None free: nothing.
    /// </summary>
    public void StartSlot97Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot97Entries);
        Slot97Word2090 = 480;
        Array.Clear(Slot97Words1920);
    }

    /// <summary>One of slot 57's three 36-byte entries (0x80152F94): halfword +0x02, words +0x04 and +0x08, halfwords +0x1C and +0x1E.</summary>
    public sealed class Slot57Entry
    {
        public short Word2, Word1C, Word1E;
        public int Word4, Word8;
    }

    public readonly Slot57Entry[] Slot57Entries = [new(), new(), new()];
    /// <summary>Slot 57's state word (0x80152F88: 1 after the first C0756, 2 after later ones; slot 57's toggle clears it too) and two words (0x80152F8C, 0x80152F90).</summary>
    public int Slot57State, Slot57Word8C, Slot57Word90;

    /// <summary>
    /// C0756() (slot 57, 1 site): the first time (state 0) the three entries get +0x1C = 4096, +0x1E = 1024 and the rest
    /// 0, and the state becomes 1; later calls set the state to 2. Then the two words become 160 and 0. Their meaning
    /// is not established.
    /// </summary>
    public void StartSlot57()
    {
        if (Slot57State == 0)
        {
            foreach (var entry in Slot57Entries) { entry.Word1C = 4096; entry.Word1E = 1024; entry.Word2 = 0; entry.Word4 = 0; entry.Word8 = 0; }
            Slot57State = 1;
        }
        else Slot57State = 2;
        Slot57Word8C = 160; Slot57Word90 = 0;
    }

    /// <summary>The word slot 97's second toggle (C0587) sets when it starts its task (0x80152520).</summary>
    public int Slot97Word2520;

    /// <summary>
    /// C0587(task) (slot 97, 1 site, task 19): stops the task when it runs. Otherwise starts it in a free record with
    /// its halfword +0x04 cleared, and sets <see cref="Slot97Word2520"/> to 0xFF00 whether or not a record was free (the
    /// retail routine then clears +0x04 past the table, which is not modelled).
    /// </summary>
    public void StartSlot97Fade(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot97Word2520 = 0xFF00;
        if (record >= 0) RecordWords[record, 2] = 0;
    }

    /// <summary>
    /// Slot 30's glide parameters (0x80156B80): an id (+0x00), a start point in field units (+0x04..+0x0C, the first
    /// point shifted left by 8), the current z (+0x1C), a frame count (+0x24: the points' distance along z in map units
    /// divided by the speed's whole part), +0x28 (0), the speed (+0x2C, at least 256: 1/256 map units per frame) and
    /// +0x30 (6144). Which handler reads them is not established.
    /// </summary>
    public int Slot30GlideId, Slot30GlideX, Slot30GlideY, Slot30GlideZ, Slot30GlideCurrentZ, Slot30GlideFrames, Slot30Glide28, Slot30GlideSpeed, Slot30Glide30;

    /// <summary>
    /// C0704(id, from, to, unused, speed) (slot 30, 1 site: (76, two script addresses of three 32-bit map coordinates,
    /// 15, a computed speed)): fills the glide parameters; the fourth argument is not read. Established from the
    /// routine's code (the user's allowed last resort).
    /// </summary>
    public void SetSlot30Glide(int id, int fromX, int fromY, int fromZ, int toZ, int speed)
    {
        Slot30GlideId = id;
        Slot30GlideX = fromX << 8; Slot30GlideY = fromY << 8; Slot30GlideZ = fromZ << 8;
        Slot30GlideSpeed = speed < 257 ? 256 : speed;
        Slot30Glide30 = 6144; Slot30Glide28 = 0;
        Slot30GlideFrames = Math.Abs(toZ - fromZ) / (Slot30GlideSpeed >> 8);
        Slot30GlideCurrentZ = Slot30GlideZ;
    }

    /// <summary>
    /// Slot 104's object descriptor (0x8014C8F8): an active byte, a count, three addresses of the slot's data, two words,
    /// a 16.16 scale-like word and a colour. Filled by C0723 through the slot's descriptor helper; which handler draws it
    /// is not established.
    /// </summary>
    public byte Slot104Active, Slot104Byte4A;
    public short Slot104Count;
    public uint Slot104Data4, Slot104Data8, Slot104DataC;
    public int Slot104Word10, Slot104Word14, Slot104Word18;
    public ScreenColor Slot104Colour;

    /// <summary>
    /// C0723() (slot 104, 1 site): var[17] = 0 and var[18] = 32, then the descriptor becomes active with count 20, the
    /// three data addresses the routine builds (0x8014C808, 0x8014CB20 and 0x8014C300 in the retail slot), words 0, 0
    /// and 0x40000, colour (128, 128, 128) and +0x4A cleared. Established from the routine's code.
    /// </summary>
    public void SetSlot104Object(FieldWorld world, uint data4, uint data8, uint dataC)
    {
        world.Variables[17] = 0; world.Variables[18] = 32;
        Slot104Active = 1; Slot104Count = 20; Slot104Data4 = data4; Slot104Byte4A = 0;
        Slot104Data8 = data8; Slot104DataC = dataC; Slot104Word10 = 0; Slot104Word14 = 0; Slot104Word18 = 0x40000;
        Slot104Colour = new ScreenColor(128, 128, 128);
    }

    /// <summary>
    /// A particle field's launcher state, the same routine linked into two slots with different pool sizes, and C0084's
    /// (<see cref="ParticleTaskField"/>, which stops a running task like slot 61's): the first halfword of each pool
    /// entry, a word and three halfwords. Slot 61 (C0508): 192
    /// 16-byte entries at 0x801556F8, the word at 0x801556F0 and the halfwords at 0x801564F8. Slot 39
    /// (C0611): 48 12-byte entries at 0x801578A0, 0x80157898 and 0x80157AE8.
    /// </summary>
    public sealed class ParticleField(int entries)
    {
        public readonly short[] Entries = new short[entries];
        public int Word;
        public short A, B, C;
    }

    public readonly ParticleField Slot61Field = new(192), Slot39Field = new(48);

    /// <summary>
    /// The particle field launcher(task, word, a, b, c): when the task runs, slot 61's copy stops it, while slot 39's
    /// writes the negated id into its record (the handler still runs, with a negative id; how it winds down is its
    /// own). Otherwise, when a record is free, starts the task, frees the pool's entries and stores the word and the
    /// three halfwords. None free: nothing. Slot 61: (23, 20, 0, 0, 0) twice; slot 39: (9, 86, 0, 0, 0).
    /// </summary>
    public void StartParticleField(ParticleField field, bool negateRunning, int task, int word, int a, int b, int c)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = negateRunning ? (short)-task : (short)0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(field.Entries);
        field.Word = word; field.A = (short)a; field.B = (short)b; field.C = (short)c;
    }

    /// <summary>Slot 45's eight bytes copied from the script (0x80154478..) and the four halfwords after them (+0x10: 12544, then 0).</summary>
    public readonly byte[] Slot45Data = new byte[8];
    public readonly short[] Slot45Words = new short[4];

    /// <summary>
    /// C0632(task, data) (slot 45, 1 site: task 17 and a script address): stops the task when it runs. Otherwise
    /// starts it in a free record with +0x04 = 32 and +0x06..+0x0E cleared and, whether or not a record was free, copies
    /// eight bytes from the script address into <see cref="Slot45Data"/> and sets the halfwords to 12544, 0, 0, 0.
    /// </summary>
    public void StartSlot45Task(int task, ReadOnlySpan<byte> data)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        data[..8].CopyTo(Slot45Data);
        Slot45Words[0] = 12544; Slot45Words[1] = Slot45Words[2] = Slot45Words[3] = 0;
        if (record < 0) return;
        RecordWords[record, 2] = 32;
        for (int word = 3; word < 8; word++) RecordWords[record, word] = 0;
    }

    /// <summary>
    /// The handler of slot 35's light task (task 11, started by <see cref="StartSlot35Light"/>). Every frame it draws,
    /// between the two points P0 and P1 of <see cref="Slot35LightPoints"/>: a white line (255, 255, 255 at both ends),
    /// then a glow of four quads, two on each side (x + 4s and x + 8s for s = +1, then -1, map units): the inner quad
    /// (P0 + 4s, P1 + 4s, P0, P1) fades from colour <c>a</c> on its outer edge to <c>b</c> on the line, the outer quad
    /// (P0 + 8s, P1 + 8s, P0 + 4s, P1 + 4s) from black to <c>a</c>. With <c>t</c> the sine of the record's phase
    /// (+0x04, 4096ths), <c>a</c> and <c>b</c> blend two pairs of colours of the slot's data by the GTE's interpolation
    /// (<c>((4096 - t)·c₀ &gt;&gt; 12) + (t·c₁ &gt;&gt; 12)</c> per channel); then the phase advances by 64 modulo 2048, so
    /// the glow pulses every 32 frames. The task runs until it is stopped.
    /// </summary>
    /// <remarks>Read from the handler's code (the user's allowed last resort). Each quad is a semi-transparent gouraud
    /// quad preceded by a draw-mode primitive selecting additive blending (tpage 0x220); the line is a semi-transparent
    /// gouraud line with no draw mode of its own, so it takes the mode in force when it is drawn, which the neighbouring
    /// quads set: additive is assumed, which is not established. The four colours are read from the running slot at the
    /// addresses the handler builds with lui/addiu pairs (offsets +0x150, +0x180, +0x1CC and +0x1FC of its code).</remarks>
    [FieldTaskHandler("slot35.light", 0xb6bf127fdced82b3ul)]
    internal bool Slot35LightHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the slot 35 light handler runs outside RunTasks");
        uint handler = slot.TaskHandler(Tasks[record]) ?? throw new InvalidOperationException("the slot 35 light handler has no address");
        int t = Sine(RecordWords[record, 2]);
        ScreenColor a = Blend(Colour(0x150), Colour(0x180)), b = Blend(Colour(0x1CC), Colour(0x1FC));
        var points = Slot35LightPoints;
        var white = new ScreenColor(255, 255, 255);
        Draws.Add(new FieldPolygon([new(points[0], points[1], points[2], white), new(points[4], points[5], points[6], white)], ScreenBlend.Add));
        RecordWords[record, 2] = (short)((RecordWords[record, 2] + 64) & 0x7FF);
        var black = new ScreenColor(0, 0, 0);
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            short near0 = points[0], near1 = points[4];
            for (int ring = 0; ring < 2; ring++)
            {
                short far0 = (short)(near0 + 4 * side), far1 = (short)(near1 + 4 * side);
                ScreenColor outer = ring == 0 ? a : black, inner = ring == 0 ? b : a;
                Draws.Add(new FieldPolygon([new(far0, points[1], points[2], outer), new(far1, points[5], points[6], outer),
                    new(near0, points[1], points[2], inner), new(near1, points[5], points[6], inner)], ScreenBlend.Add));
                near0 = far0; near1 = far1;
            }
        }
        return true;

        ScreenColor Blend(ScreenColor from, ScreenColor to) => new(Mix(from.Red, to.Red), Mix(from.Green, to.Green), Mix(from.Blue, to.Blue));

        byte Mix(byte from, byte to) => (byte)(((4096 - t) * from >> 12) + (t * to >> 12));

        ScreenColor Colour(int at)
        {
            var image = slot.Image.Span;
            int offset = slot.BuiltAddress(handler + (uint)at, handler + (uint)at + 4, 3);
            return new ScreenColor(image[offset], image[offset + 1], image[offset + 2]);
        }
    }
}

/// <summary>
/// One vertex of a <see cref="FieldPolygon"/>: a point in map units, in the frame the field camera's GTE transform
/// projects, and its colour.
/// </summary>
public readonly record struct FieldVertex(short X, short Y, short Z, ScreenColor Colour);

/// <summary>
/// A gouraud-shaded line (two vertices) or quad (four, in the PS1's order: the second and third share the diagonal) a
/// task handler builds in map units; the field scene projects it with its camera (the retail handlers use the GTE's
/// perspective transform with the field's matrix, and place a quad in the ordering table by the average depth of its
/// four vertices) and draws it semi-transparent with <paramref name="Blend"/> (null: opaque).
/// </summary>
public sealed record FieldPolygon(FieldVertex[] Vertices, ScreenBlend? Blend) : TaskDraw;
