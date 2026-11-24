// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-4 task launchers and the overlay state they fill. Each launcher was established by reading its routine's
/// code (the user's allowed last resort) and is written independently; the per-frame handler that reads the state is
/// named by fingerprint where it is known. Offsets are those of the overlay globals or of the 16-byte task record, for
/// cross-reference with the handler.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- actor.ring_task (C0016) ---------------------------------------------------------------------------------------

    /// <summary>
    /// The parameter block of the actor ring effect (overlay globals): the actor it circles, two spin angles (+0x04),
    /// two 32-bit phases whose high halves are angles (+0x08, +0x10), two heights (+0x0C, +0x14), a scale per axis
    /// (+0x18..+0x20, 4096 = 1.0), a radius (+0x28) and a halfword at +0x2E. Its handler (fingerprint 0x42b5bc002ce1d3e4)
    /// draws twelve points on a ring around the actor every frame: it adds 32 to each spin, takes 128 from each phase's
    /// angle and places the points from the sine and cosine of the spins times the radius.
    /// </summary>
    public sealed class ActorRing
    {
        public int Actor;
        public readonly short[] Spin = new short[2], Height = new short[2];
        public readonly int[] Phase = new int[2];
        public int ScaleX, ScaleY, ScaleZ, Radius;
        public short Word2E;
    }

    public readonly ActorRing Ring = new();

    /// <summary>
    /// actor_effect_task(task, actor) (C0016, 213 sites): stops the task when it runs. Otherwise, when a record is free
    /// and the actor is in the table (<see cref="FieldWorld.ActorIndex"/> not 0), starts it and resets
    /// <see cref="Ring"/>: spins 0 and 2048, phases 0 and 2048 &lt;&lt; 16, heights 0, scale 4096 on every axis,
    /// radius 0 and +0x2E = 20. A free record with no such actor stays free.
    /// </summary>
    public void StartRing(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = FindTask(0);
        if (record < 0 || world.ActorIndex(actor) == 0) return;
        Tasks[record] = (short)task;
        Ring.Actor = actor;
        Ring.ScaleX = Ring.ScaleY = Ring.ScaleZ = 4096;
        Ring.Radius = 0;
        Ring.Word2E = 20;
        for (int i = 0; i < 2; i++) { Ring.Phase[i] = i << 27; Ring.Height[i] = 0; Ring.Spin[i] = (short)(i << 11); }
    }

    // ---- display.clut_task (C0041) -------------------------------------------------------------------------------------


    /// <summary>An overlay word the CLUT launcher clears when it starts its task (its handler's own; meaning not established).</summary>
    public int ClutTaskWord;

    /// <summary>
    /// vram_copy_task(task, a, row) (C0041, 66 sites): stops the task when it runs and returns -1. Otherwise starts it in
    /// a free record (none: -1), sets var[0] to 0, stores the arguments and a counter of 0 in the record, clears
    /// <see cref="ClutTaskWord"/> and returns the record; the caller then marks the colour table at VRAM row 480 + row
    /// semi-transparent (<see cref="ClutEdit"/>).
    /// </summary>
    public int StartClutTask(FieldWorld world, int task, int a, int row)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return -1; }
        int record = StartTask(task);
        if (record < 0) return -1;
        world.Variables[0] = 0;
        RecordWords[record, 2] = (short)a; RecordWords[record, 3] = (short)row; RecordWords[record, 4] = 0;
        ClutTaskWord = 0;
        return record;
    }

    // ---- slot 57: value task (C0070) -----------------------------------------------------------------------------------

    /// <summary>The overlay halfword C0070 stores its value in, and record halfwords +0x04 and +0x06 it clears.</summary>
    public short ValueTaskValue;

    /// <summary>
    /// C0070(task, value) (slot 57, 32 sites): stops the task when it runs. Otherwise stores <paramref name="value"/>
    /// (16 bits) whether or not a record is free, and starts the task in a free record with its halfwords +0x04 and
    /// +0x06 cleared.
    /// </summary>
    public void StartValueTask(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        ValueTaskValue = (short)value;
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0;
    }

    // ---- slot 92: effect reset (C0063) ---------------------------------------------------------------------------------

    /// <summary>A 3x3 rotation (4096 = 1.0) and translation of slot 92's overlay, and the first bytes of its five 80-byte effect records.</summary>
    public readonly short[] EffectRotation = new short[9];
    public readonly int[] EffectTranslation = new int[3];
    public readonly byte[] EffectRecordState = new byte[5];

    /// <summary>C0063() (slot 92, 38 sites): the rotation becomes the identity, the translation 0, and the five effect records' first bytes 0.</summary>
    public void ResetEffects()
    {
        Array.Clear(EffectRotation); EffectRotation[0] = EffectRotation[4] = EffectRotation[8] = 4096;
        Array.Clear(EffectTranslation);
        Array.Clear(EffectRecordState);
    }

    // ---- slot 114: actor walk pool (C0074) -----------------------------------------------------------------------------

    /// <summary>
    /// One of the six 40-byte walk entries of C0074 (overlay globals): active (+0x00), actor (+0x02), a halfword cleared
    /// on start (+0x04), a speed-like value (+0x06), the start point (+0x08..+0x10) and the end point (+0x18..+0x20), in
    /// map units (field units / 256). Read by the task's handler (fingerprint 0xa8f863b6b48e97ad).
    /// </summary>
    public sealed class Walk
    {
        public short Active, Actor, Word4, Speed;
        public int FromX, FromY, FromZ, ToX, ToY, ToZ;
    }

    public readonly Walk[] Walks = [new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// C0074(task, actor, x, y, z, speed, absolute) (slot 114, 29 sites): starts the task unless it runs, clearing the six
    /// entries. A negative actor stops the active entry of actor -actor. Otherwise, unless the actor already has an
    /// active entry, the first inactive entry starts from the actor's position (map units, rounded towards zero) to
    /// (x, y, z) when <paramref name="absolute"/> is non-zero, else to the start plus (x, y, z). The actor is found with
    /// the actor lookup (index 0 when absent); none free: nothing.
    /// </summary>
    public void StartWalk(FieldWorld world, int task, int actor, int x, int y, int z, int speed, int absolute)
    {
        var body = world.Actor(actor);
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Walks) entry.Active = 0;
        if (actor < 0)
        {
            var stopping = Array.Find(Walks, entry => entry.Active != 0 && entry.Actor == -actor);
            if (stopping is not null) stopping.Active = 0;
            return;
        }
        if (Array.Exists(Walks, entry => entry.Active != 0 && entry.Actor == actor)) return;
        var walk = Array.Find(Walks, entry => entry.Active == 0);
        if (walk is null) return;
        walk.Active = 1; walk.Actor = (short)actor; walk.Word4 = 0; walk.Speed = (short)speed;
        walk.FromX = body.Position.X / 256; walk.FromY = body.Position.Y / 256; walk.FromZ = body.Position.Z / 256;
        if (absolute != 0) { walk.ToX = x; walk.ToY = y; walk.ToZ = z; }
        else { walk.ToX = walk.FromX + x; walk.ToY = walk.FromY + y; walk.ToZ = walk.FromZ + z; }
    }

    // ---- slot 29: particle task (C0084) --------------------------------------------------------------------------------

    /// <summary>The 48 entries of C0084 (12 bytes each; only the first halfword, 0 = free, is set by the launcher) and its parameters.</summary>
    public readonly short[] ParticleEntries = new short[48];
    public int ParticleSource;
    public short ParticleX, ParticleY, ParticleZ;

    /// <summary>
    /// C0084(task, source, x, y, z) (slot 29, 26 sites): stops the task when it runs. Otherwise, when a record is free,
    /// starts it, frees the 48 entries and stores the parameters.
    /// </summary>
    public void StartParticles(int task, int source, int x, int y, int z)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(ParticleEntries);
        ParticleSource = source; ParticleX = (short)x; ParticleY = (short)y; ParticleZ = (short)z;
    }

    // ---- slot 97: sprite pool (C0088) ----------------------------------------------------------------------------------

    /// <summary>One of the ten 20-byte sprite entries of C0088: in use, a byte cleared on start, the index of its 7-byte data record, three halfwords and two counters.</summary>
    public sealed class Sprite
    {
        public byte InUse, Byte14;
        public int Record;
        public short X, Y, Z, Word16, Word18;
    }

    public readonly Sprite[] Sprites = [new(), new(), new(), new(), new(), new(), new(), new(), new(), new()];
    /// <summary>The overlay word C0088 sets once it has started its task, and its count of started sprites.</summary>
    public int SpritesStarted, SpriteCount;

    /// <summary>
    /// C0088(task, record, x, y, z) (slot 97, 25 sites): unless <see cref="SpritesStarted"/> is set, starts the task in the
    /// first free record (none: no task) and frees the ten entries; then sets <see cref="SpritesStarted"/>. The first
    /// free entry takes the data record index and the three values, and the count goes up by one; none free: nothing.
    /// The routine does not look for a running record of the task.
    /// </summary>
    public void StartSprite(int task, int record, int x, int y, int z)
    {
        if (SpritesStarted == 0 && StartTask(task) >= 0)
            foreach (var entry in Sprites) entry.InUse = 0;
        SpritesStarted = 1;
        var sprite = Array.Find(Sprites, entry => entry.InUse == 0);
        if (sprite is null) return;
        sprite.InUse = 1; sprite.Byte14 = 0; sprite.Record = record;
        sprite.X = (short)x; sprite.Y = (short)y; sprite.Z = (short)z; sprite.Word16 = 0; sprite.Word18 = 0;
        SpriteCount++;
    }

    // ---- slot 58: flagged emitters (C0091) -----------------------------------------------------------------------------

    /// <summary>One of the four 12-byte emitter entries of C0091: its kind (0 = free) and four halfwords.</summary>
    public sealed class Emitter
    {
        public short Kind, A, B, C, D;
    }

    public readonly Emitter[] Emitters = [new(), new(), new(), new()];
    /// <summary>The 64 16-byte particle entries of C0091; the launcher clears their first words.</summary>
    public readonly int[] EmitterParticles = new int[64];

    /// <summary>
    /// C0091(task, kind, a, b, c, d) (slot 58, 24 sites): starts the task unless it runs, clearing the four emitters and
    /// the 64 particles. The first free emitter takes the arguments; then kinds 101..104 stay only while flag
    /// kind + 1284 is set, and kinds 117, 118, 119 and 120 only while flags 1391, 1389, 1390 and 1392 are (a clear flag
    /// frees the emitter again). Other kinds stay.
    /// </summary>
    public void StartEmitter(FieldWorld world, int task, int kind, int a, int b, int c, int d)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var entry in Emitters) entry.Kind = 0;
            Array.Clear(EmitterParticles);
        }
        var emitter = Array.Find(Emitters, entry => entry.Kind == 0);
        if (emitter is null) return;
        emitter.Kind = (short)kind; emitter.A = (short)a; emitter.B = (short)b; emitter.C = (short)c; emitter.D = (short)d;
        int flag = emitter.Kind switch
        {
            >= 101 and <= 104 => emitter.Kind + 1284,
            117 => 1391,
            118 => 1389,
            119 => 1390,
            120 => 1392,
            _ => 0,
        };
        if (flag != 0 && world.Flags[flag] == 0) emitter.Kind = 0;
    }
    // ---- slot 21: actor turn (C0098) -----------------------------------------------------------------------------------

    /// <summary>
    /// The parameters of C0098's task (overlay globals): the actor (+0x00), a halfword cleared on start (+0x02), a step
    /// (+0x04), the actor's rotation when it started (+0x08..+0x0C) and the rotation to reach (+0x10..+0x14).
    /// </summary>
    public short Slot21TurnActor, Slot21TurnWord2, Slot21TurnStep, Slot21TurnFromX, Slot21TurnFromY, Slot21TurnFromZ, Slot21TurnToX, Slot21TurnToY, Slot21TurnToZ;

    /// <summary>
    /// C0098(task, actor, x, y, z, step) (slot 21, 21 sites, for example (5, 27, 0, 2048, 0, 128)): stops the task when
    /// it runs. Otherwise, when a record is free, starts it and stores the actor, the looked-up actor's current rotation
    /// (<see cref="FieldActor.RotationX"/>…) and the rotation (x, y, z) and step given.
    /// </summary>
    public void StartSlot21Turn(FieldWorld world, int task, int actor, int x, int y, int z, int step)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var body = world.Actor(actor);
        Slot21TurnActor = (short)actor; Slot21TurnWord2 = 0; Slot21TurnStep = (short)step;
        Slot21TurnFromX = body.RotationX; Slot21TurnFromY = body.RotationY; Slot21TurnFromZ = body.RotationZ;
        Slot21TurnToX = (short)x; Slot21TurnToY = (short)y; Slot21TurnToZ = (short)z;
    }

    // ---- slot 38: horizontal shake (C0101) -----------------------------------------------------------------------------


    /// <summary>
    /// C0101(task, amplitude) (slot 38, 20 sites, amplitudes 1..4): when the task runs, stops it and puts the display's x
    /// offset (<see cref="FieldWorld.DisplayX"/>) back to 0. Otherwise starts it in the first free record and stores the
    /// amplitude there (with no free record the retail routine writes past the table; that is rejected here).
    /// </summary>
    public void StartHorizontalShake(FieldWorld world, int task, int amplitude)
    {
        int record = ToggleHorizontalShake(world, task);
        if (record < 0) return;
        RecordWords[record, 5] = (short)amplitude;
    }

    /// <summary>
    /// C0167(task) (slot 36, 10 sites), and the first half of C0101: when the task runs, stops it, puts
    /// <see cref="FieldWorld.DisplayX"/> back to 0 and returns -1; otherwise starts it in the first free record and
    /// returns it. With no free record C0167 does nothing, while C0101 writes past the table (rejected here).
    /// </summary>
    public int ToggleHorizontalShake(FieldWorld world, int task, bool rejectFull = true)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; world.DisplayX = 0; return -1; }
        int record = StartTask(task);
        if (record < 0 && rejectFull) throw new InvalidOperationException("C0101 found no free task record; the retail routine writes past the table");
        return record;
    }

    // ---- slot 26: model colour fades (C0114) ---------------------------------------------------------------------------

    /// <summary>
    /// One of the five 14-byte colour fades of C0114: the start colour (+0x00..+0x02, the actor's model colour when it
    /// started), a byte cleared on start (+0x03), the end colour (+0x04..+0x06), the actor (+0x08, -2 = free, -1 = the
    /// field colour), the step 4096 / frames (+0x0A) and a mode (+0x0C).
    /// </summary>
    public sealed class ColourFade
    {
        public byte FromRed, FromGreen, FromBlue, Byte3, ToRed, ToGreen, ToBlue;
        public short Actor = Free, Step, Mode;
        public const short Free = -2;
    }

    public readonly ColourFade[] ColourFades = [new(), new(), new(), new(), new()];
    /// <summary>The overlay halfword C0114 sets once it has started its task.</summary>
    public short ColourFadesStarted;

    /// <summary>
    /// C0114(task, actor, mode, red, green, blue, frames) (slot 26, 17 sites): unless <see cref="ColourFadesStarted"/> is
    /// set, starts the task in a free record, sets it and frees the five fades (no free record: neither). The first free
    /// fade takes the actor (16 bits), its current model colour as the start (the field colour for -1), the end colour,
    /// 4096 / frames and the mode; none free: nothing. Frames of 0 divide by zero in retail and are rejected.
    /// </summary>
    public void StartColourFade(FieldWorld world, int task, int actor, int mode, int red, int green, int blue, int frames)
    {
        if (ColourFadesStarted == 0 && StartTask(task) >= 0)
        {
            ColourFadesStarted = 1;
            foreach (var entry in ColourFades) entry.Actor = ColourFade.Free;
        }
        var fade = Array.Find(ColourFades, entry => entry.Actor == ColourFade.Free);
        if (fade is null) return;
        if ((short)frames == 0) throw new InvalidOperationException("C0114 divides 4096 by zero frames");
        fade.Actor = (short)actor;
        if (fade.Actor == -1) { fade.FromRed = world.FieldRed; fade.FromGreen = world.FieldGreen; fade.FromBlue = world.FieldBlue; }
        else { var body = world.Actor(fade.Actor); fade.FromRed = body.ModelRed; fade.FromGreen = body.ModelGreen; fade.FromBlue = body.ModelBlue; }
        fade.Byte3 = 0; fade.ToRed = (byte)red; fade.ToGreen = (byte)green; fade.ToBlue = (byte)blue;
        fade.Step = (short)(4096 / (short)frames); fade.Mode = (short)mode;
    }
    // ---- start once (C0133), slot 46 table (C0122), slot 59 flagged task (C0141) ---------------------------------------

    /// <summary>C0133(task) (15 sites in 5 slots): starts the task in the first free record unless it already runs.</summary>
    public void StartTaskOnce(int task)
    {
        if (FindTask(task) < 0) StartTask(task);
    }

    /// <summary>Slot 46's table of words that C0122 writes (its handlers' own; 8 entries with headroom, the scripts use 0..3).</summary>
    public readonly int[] Slot46Table = new int[8];

    /// <summary>The overlay words C0141 fills: its value and a counter cleared on start.</summary>
    public int FlaggedTaskValue, FlaggedTaskCounter;

    /// <summary>
    /// C0141(task, value) (slot 59, 13 sites): when a record is free and story flag 1401 is clear, stores the value,
    /// starts the task and clears the counter; otherwise nothing. The routine does not look for a running record.
    /// </summary>
    public void StartFlaggedTask(FieldWorld world, int task, int value)
    {
        int record = FindTask(0);
        if (record < 0 || world.Flags[1401] != 0) return;
        FlaggedTaskValue = value;
        Tasks[record] = (short)task;
        FlaggedTaskCounter = 0;
    }
    // ---- slot 1: banner strips (C0171) ---------------------------------------------------------------------------------

    /// <summary>
    /// One of the 29 12-byte strips of C0171: x (+0x00, 8 pixels apart), two halfwords cleared on start (+0x02, +0x06),
    /// a copy of x (+0x04) and two colour-table words (+0x08, +0x0A) of the form 0x120 | n.
    /// </summary>
    public sealed class Strip
    {
        public short X, Word2, X4, Word6, ClutA, ClutB;
    }

    public const int StripCount = 29;
    public readonly Strip[] Strips = CreateStrips();
    private static Strip[] CreateStrips() { var strips = new Strip[StripCount]; for (int i = 0; i < StripCount; i++) strips[i] = new(); return strips; }

    /// <summary>C0171's two keyframes of nine halfwords (+0x00 and +0x18 of its block), each with a present mark and a word cleared on load.</summary>
    public readonly short[] StripKeyA = new short[9], StripKeyB = new short[9];
    public short StripKeyAPresent, StripKeyBPresent;
    public int StripKeyAWord, StripKeyBWord;
    /// <summary>C0171's colour bytes (+0x30..+0x32) and its value (+0x34).</summary>
    public byte StripRed, StripGreen, StripBlue;
    public int StripValue;

    /// <summary>
    /// C0171(task, keyA, keyB, red, green, blue, value) (slot 1, 10 sites): stops the task when it runs. Otherwise, when
    /// a record is free, starts it and resets the 29 strips (x = 8i, colour tables 0x120 | ((value + 5) &amp; 15) and
    /// 0x120 | ((value + 9) &amp; 15)), stores the colour and value, and loads each keyframe from nine halfwords at the
    /// script address given (expression 0x15) in <paramref name="slot"/>, marking it present; an address of 0 marks it
    /// absent.
    /// </summary>
    public void StartStrips(EventSlot slot, int task, int keyA, int keyB, int red, int green, int blue, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        short clutA = (short)(((value + 5) & 15) | 0x120), clutB = (short)(((value + 9) & 15) | 0x120);
        for (int i = 0; i < StripCount; i++)
        {
            var strip = Strips[i];
            strip.X = strip.X4 = (short)(i * 8); strip.Word2 = strip.Word6 = 0; strip.ClutA = clutA; strip.ClutB = clutB;
        }
        StripRed = (byte)red; StripGreen = (byte)green; StripBlue = (byte)blue; StripValue = value;
        StripKeyAPresent = Load(StripKeyA, keyA); StripKeyAWord = 0;
        StripKeyBPresent = Load(StripKeyB, keyB); StripKeyBWord = 0;

        short Load(short[] key, int address)
        {
            if (address == 0) return 0;
            int offset = EventSlot.OffsetOf((ushort)address);
            if (offset < EventSlot.ScriptStart || offset + 18 > slot.ValidLength)
                throw new InvalidOperationException($"C0171 keyframe {address:X4} lies outside slot {slot.Index}'s valid image");
            for (int i = 0; i < key.Length; i++) key[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 2 * i)..]);
            return 1;
        }
    }

    // ---- slot 16: actor markers (C0158) --------------------------------------------------------------------------------

    /// <summary>One of the three 16-byte markers of C0158: active, actor and an offset in map units.</summary>
    public sealed class Marker
    {
        public int Active, Actor;
        public short X, Y, Z;
    }

    public readonly Marker[] Markers = [new(), new(), new()];

    /// <summary>
    /// C0158(task, actor, x, y, z) (slot 16, 10 sites, for example (25, 1, 0, -16, 0)): starts the task unless it runs,
    /// clearing its record's +0x0A and the three markers. A negative actor clears the active marker of actor -actor.
    /// Otherwise, unless the actor already has an active marker, the first inactive one takes the actor and offset; none
    /// free: nothing.
    /// </summary>
    public void StartMarker(int task, int actor, int x, int y, int z)
    {
        if (FindTask(task) < 0 && StartTask(task) is var record and >= 0)
        {
            RecordWords[record, 5] = 0;
            foreach (var entry in Markers) entry.Active = 0;
        }
        if (actor < 0)
        {
            var stopping = Array.Find(Markers, entry => entry.Active != 0 && entry.Actor == -actor);
            if (stopping is not null) stopping.Active = 0;
            return;
        }
        if (Array.Exists(Markers, entry => entry.Active != 0 && entry.Actor == actor)) return;
        var marker = Array.Find(Markers, entry => entry.Active == 0);
        if (marker is null) return;
        marker.Active = 1; marker.Actor = actor; marker.X = (short)x; marker.Y = (short)y; marker.Z = (short)z;
    }

    // ---- slot 21: actor object (C0164) ---------------------------------------------------------------------------------

    /// <summary>
    /// The parameters of C0164's task: the actor, its position when it started (map units, +0x28..+0x2C), a halfword
    /// cleared (+0x2E), three colour bytes set to 128 (+0x21..+0x23), and the resource the object at +0x04 is initialised
    /// from (service-table entry 0x50 with 505, 4, 0, 0, 0: <see cref="ObjectResource"/>, <see cref="ObjectVariant"/>).
    /// </summary>
    public int ObjectActor;
    public short ObjectX, ObjectY, ObjectZ, ObjectWord2E;
    public byte ObjectRed, ObjectGreen, ObjectBlue;
    public int ObjectResource, ObjectVariant;

    /// <summary>
    /// C0164(task, actor) (slot 21, 10 sites): stops the task when it runs. Otherwise, when a record is free, starts it,
    /// stores the actor and its position (rounded towards zero), sets the colour to 128, 128, 128 and initialises the
    /// task's object from resource 505, variant 4.
    /// </summary>
    public void StartActorObject(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var body = world.Actor(actor);
        ObjectActor = actor;
        ObjectX = (short)(body.Position.X / 256); ObjectY = (short)(body.Position.Y / 256); ObjectZ = (short)(body.Position.Z / 256);
        ObjectWord2E = 0;
        ObjectRed = ObjectGreen = ObjectBlue = 128;
        ObjectResource = 505; ObjectVariant = 4;
    }
    // ---- slot 72 (C0166), slot 24 (C0189), slot 39 (C0187), slot 53 (C0207), slot 66 (C0201) ---------------------------

    /// <summary>The overlay words C0166 fills (+0x00, +0x04, +0x08).</summary>
    public int Slot72Word0, Slot72Word4, Slot72Word8;

    /// <summary>
    /// C0166(task, a, b, c) (slot 72, 10 sites): stops the task when it runs; otherwise, when a record is free, starts it
    /// and stores a at +0x00, c at +0x04 and b at +0x08 (the scripts pass three or four arguments; a missing c is 0).
    /// </summary>
    public void StartSlot72Task(int task, int a, int b, int c)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot72Word0 = a; Slot72Word4 = c; Slot72Word8 = b;
    }

    /// <summary>The overlay halfwords C0189 writes: its value, a level reset to 128 and two counters cleared on start.</summary>
    public short Slot24Value, Slot24Level, Slot24Counter, Slot24Counter2;

    /// <summary>
    /// C0189(task, value) (slot 24, 8 sites, values 0 and 1): when the task runs, the level becomes 128 and the value is
    /// stored. Otherwise, when a record is free, starts it, clears the two counters, sets the level to 128 and stores the
    /// value; with no free record nothing changes.
    /// </summary>
    public void StartSlot24Task(int task, int value)
    {
        if (FindTask(task) < 0)
        {
            if (StartTask(task) < 0) return;
            Slot24Counter = 0; Slot24Counter2 = 0;
        }
        Slot24Level = 128;
        Slot24Value = (short)value;
    }

    /// <summary>One of the eight 12-byte entries of C0187: in use, a, b, c and two halfwords cleared on start.</summary>
    public sealed class Slot39Entry
    {
        public short InUse, A, Word4, B, Word8, C;
    }

    public readonly Slot39Entry[] Slot39Entries = [new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// C0187(task, a, b, c) (slot 39, 8 sites): starts the task unless it runs, freeing the eight entries; then the first
    /// free entry takes a, b and c (none free: nothing).
    /// </summary>
    public void StartSlot39Entry(int task, int a, int b, int c)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Slot39Entries) entry.InUse = 0;
        var free = Array.Find(Slot39Entries, entry => entry.InUse == 0);
        if (free is null) return;
        free.InUse = 1; free.A = (short)a; free.Word4 = 0; free.B = (short)b; free.Word8 = 0; free.C = (short)c;
    }


    /// <summary>C0207(task) (slot 53, 8 sites): stops the task when it runs; otherwise starts it in a free record with its +0x04 cleared.</summary>
    public void ToggleSlot53Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) is var record and >= 0) RecordWords[record, 2] = 0;
    }

    /// <summary>The second overlay word and the 512 8-byte entries (first halfwords) C0201 clears besides the CLUT task's state.</summary>
    public int ClutTaskWord2;
    public readonly short[] ClutTaskEntries = new short[512];

    /// <summary>
    /// C0201(task, a, row) (slot 66, 8 sites): <see cref="StartClutTask"/>, and when it starts the task also clears
    /// <see cref="ClutTaskWord2"/> and the 512 entries. Returns the record started or -1.
    /// </summary>
    public int StartClutPoolTask(FieldWorld world, int task, int a, int row)
    {
        int record = StartClutTask(world, task, a, row);
        if (record < 0) return -1;
        ClutTaskWord2 = 0;
        Array.Clear(ClutTaskEntries);
        return record;
    }
    // ---- slot 15 (C0249), slot 40 (C0236), slot 74 (C0235) ------------------------------------------------------------

    /// <summary>C0249's parameters (+0x00, +0x04, +0x06, +0x08), a halfword cleared on start (+0x02) and its 20 halfwords at +0x34..+0x5A, cleared on start.</summary>
    public short Slot15A, Slot15Word2, Slot15B, Slot15C, Slot15D;
    public readonly short[] Slot15Entries = new short[20];

    /// <summary>
    /// C0249(task, a, b, c, d) (slot 15, 6 sites, for example (32, 125, -16, -48, 0)): stops the task when it runs;
    /// otherwise, when a record is free, starts it, stores the parameters and clears the halfwords.
    /// </summary>
    public void StartSlot15Task(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot15A = (short)a; Slot15B = (short)b; Slot15C = (short)c; Slot15D = (short)d;
        Array.Clear(Slot15Entries);
        Slot15Word2 = 0;
    }

    /// <summary>
    /// Reads <paramref name="count"/> halfwords at a script address (expression 0x15) of <paramref name="slot"/>, as the
    /// routines that take a pointer to slot data do.
    /// </summary>
    private static short[] SlotHalfwords(EventSlot slot, int address, int count, string routine)
    {
        int offset = EventSlot.OffsetOf((ushort)address);
        if (offset < EventSlot.ScriptStart || offset + 2 * count > slot.ValidLength)
            throw new InvalidOperationException($"{routine}: data at {address:X4} lies outside slot {slot.Index}'s valid image");
        var values = new short[count];
        for (int i = 0; i < count; i++) values[i] = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 2 * i)..]);
        return values;
    }

    /// <summary>
    /// One of slot 40's three 36-byte entries (base 0x80154D30 in slot 40): two 4-halfword blocks copied from slot data,
    /// then 1, 12, the state (+24: 0 free, 1 in use, 2 released), 0x8000 and the key (+32). C0236 fills them and the
    /// release routine (<see cref="ReleaseSlot40"/>) marks them; both routines index the same table, read in each one's
    /// code (the user's allowed last resort).
    /// </summary>
    public sealed class Slot40Entry
    {
        public readonly short[] From = new short[4], To = new short[4];
        public int Word16, Word20, State, Word28, Key;
    }

    public readonly Slot40Entry[] Slot40Entries = [new(), new(), new()];

    /// <summary>
    /// C0236(task, key, from, to) (slot 40, 6 sites, task 11): unless the task's latch (<see cref="TaskLatch"/>, the
    /// slot 40 halfword task_stop_unlatch(11) clears) is set, starts the task in a free record (clearing its +0x04),
    /// sets the latch and frees the three entries. The first free entry copies four halfwords from each script address
    /// and takes 1, 12, state 1, 0x8000 and the key; none free: nothing. (When the task was already started the retail
    /// routine clears +0x04 of an uninitialised pointer; that write is not reproduced.)
    /// </summary>
    public void StartSlot40Entry(EventSlot slot, int task, int key, int from, int to)
    {
        int latch = IdIndex(task);
        if (TaskLatch[latch] == 0 && StartTask(task) is var record and >= 0)
        {
            TaskLatch[latch] = 1;
            foreach (var entry in Slot40Entries) entry.State = 0;
            RecordWords[record, 2] = 0;
        }
        var free = Array.Find(Slot40Entries, entry => entry.State == 0);
        if (free is null) return;
        SlotHalfwords(slot, from, 4, "C0236").CopyTo(free.From, 0);
        SlotHalfwords(slot, to, 4, "C0236").CopyTo(free.To, 0);
        free.Word16 = 1; free.Word20 = 12; free.State = 1; free.Word28 = 0x8000; free.Key = key;
    }

    /// <summary>The slot 40 release(key): every entry of <see cref="Slot40Entries"/> whose key equals <paramref name="key"/> gets state 2.</summary>
    public void ReleaseSlot40(int key)
    {
        foreach (var entry in Slot40Entries)
            if (entry.Key == key) entry.State = 2;
    }

    /// <summary>One of the three 44-byte entries of C0235: a point from slot data, in use, 4096, 3840, 256, two zero words, two grey colours (0x80808080) and a zero word.</summary>
    public sealed class Slot74Entry
    {
        public short X, Y, Z, Word20;
        public sbyte InUse;
        public int Word12, Word16, Word24, Word28, Word40;
        public uint ColourA, ColourB;
    }

    public readonly Slot74Entry[] Slot74Entries = [new(), new(), new()];
    /// <summary>The overlay halfword C0235 sets once it has started its task.</summary>
    public short Slot74Started;

    /// <summary>
    /// C0235(task, point) (slot 74, 6 sites): unless <see cref="Slot74Started"/> is set, starts the task in a free record,
    /// sets it and frees the three entries. The first free entry takes the three halfwords at the script address and
    /// its fixed start values; none free: nothing.
    /// </summary>
    public void StartSlot74Entry(EventSlot slot, int task, int point)
    {
        if (Slot74Started == 0 && StartTask(task) >= 0)
        {
            Slot74Started = 1;
            foreach (var entry in Slot74Entries) entry.InUse = 0;
        }
        var free = Array.Find(Slot74Entries, entry => entry.InUse == 0);
        if (free is null) return;
        var p = SlotHalfwords(slot, point, 3, "C0235");
        free.InUse = 1; free.X = p[0]; free.Y = p[1]; free.Z = p[2];
        free.Word12 = 4096; free.Word16 = 3840; free.Word20 = 256; free.Word24 = 0; free.Word28 = 0;
        free.ColourA = free.ColourB = 0x80808080; free.Word40 = 0;
    }
    // ---- slot 6 (C0279), slot 26 (C0260), slot 113 (C0266) ------------------------------------------------------------

    /// <summary>C0279's started word, its parameters (+0x00 b, +0x02 c, +0x04 d, +0x06 a) and the first halfwords of its 32 52-byte entries.</summary>
    public int Slot6Started;
    public short Slot6B, Slot6C, Slot6D, Slot6A;
    public readonly short[] Slot6Entries = new short[32];

    /// <summary>
    /// C0279(task, a, b, c, d) (slot 6, 5 sites, for example (21, 66, 0, -32, 32)): when the task runs, clears
    /// <see cref="Slot6Started"/> (the task keeps running). Otherwise, when a record is free, starts it, sets the word,
    /// stores the parameters and frees the 32 entries.
    /// </summary>
    public void StartSlot6Task(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) >= 0) { Slot6Started = 0; return; }
        if (StartTask(task) < 0) return;
        Slot6Started = 1;
        Slot6B = (short)b; Slot6C = (short)c; Slot6A = (short)a; Slot6D = (short)d;
        Array.Clear(Slot6Entries);
    }

    /// <summary>Slot 26's overlay bit byte that C0260 ORs bits into (its handlers' own).</summary>
    public byte Slot26Bits;


    /// <summary>
    /// C0266(task, value) (slot 113, 5 sites): starts the task in the first free record (none: nothing; the routine does
    /// not look for a running one) with +0x0C = rand % 2 + 1, +0x0A = -180, +0x04 = value, +0x06 = (rand % 32) &lt;&lt; 7
    /// and +0x08 = 0, drawing the two random numbers in that order (<see cref="FieldWorld.NextRandom"/>; the retail
    /// generator's sequence is not reproduced).
    /// </summary>
    public void StartSlot113Task(FieldWorld world, int task, int value)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 6] = (short)(world.NextRandom(2) + 1);
        RecordWords[record, 5] = -180;
        RecordWords[record, 2] = (short)value;
        RecordWords[record, 3] = (short)(world.NextRandom(32) << 7);
        RecordWords[record, 4] = 0;
    }
    // ---- slot 34 (C0330), slot 40 (C0331), slot 47 (C0297), slot 39 (C0341) ------------------------------------------

    /// <summary>The twelve 12-byte entries of C0330 (six halfwords each), cleared when it starts its task.</summary>
    public readonly short[,] Slot34Entries = new short[12, 6];

    /// <summary>C0330(task) (slot 34, 4 sites): stops the task when it runs; otherwise starts it in the first free record (none: nothing) and clears the twelve entries.</summary>
    public void ToggleSlot34Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Array.Clear(Slot34Entries);
    }


    /// <summary>C0331(task) (slot 40, 4 sites): stops the task when it runs; otherwise starts it in a free record with +0x04 = 30 and +0x06 = 2.</summary>
    public void ToggleSlot40Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) is var record and >= 0) { RecordWords[record, 2] = 30; RecordWords[record, 3] = 2; }
    }

    /// <summary>One of the fifteen 20-byte entries of C0297: the actor (0 = free), a value, a level from four story flags and fixed start values.</summary>
    public sealed class Slot47Entry
    {
        public short Actor, Value, Word4, Level, Word8, Word10, Word12, Word14;
    }

    public readonly Slot47Entry[] Slot47Entries = CreateSlot47Entries();
    private static Slot47Entry[] CreateSlot47Entries() { var entries = new Slot47Entry[15]; for (int i = 0; i < entries.Length; i++) entries[i] = new(); return entries; }
    /// <summary>The overlay word C0297 clears when it starts its task.</summary>
    public int Slot47Word;

    /// <summary>
    /// C0297(task, actor, value) (slot 47, 4 sites, actors 43..46): starts the task unless it runs, freeing the fifteen
    /// entries and clearing <see cref="Slot47Word"/>. The first free entry takes the actor and value, a level of -15
    /// when story flag 1693 is set (else -20) plus 5 for each of flags 1694, 1695 and 1696 that is set, and 0, 6, 0, 0,
    /// 1; then the looked-up actor's <see cref="FieldActor.Word4A"/> becomes 5 and <see cref="FieldActor.Byte49"/> 0.
    /// None free: nothing.
    /// </summary>
    public void StartSlot47Entry(FieldWorld world, int task, int actor, int value)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var entry in Slot47Entries) entry.Actor = 0;
            Slot47Word = 0;
        }
        var free = Array.Find(Slot47Entries, entry => entry.Actor == 0);
        if (free is null) return;
        free.Actor = (short)actor; free.Value = (short)value; free.Word4 = 0;
        int level = world.Flags[1693] != 0 ? -15 : -20;
        for (int flag = 1694; flag <= 1696; flag++) if (world.Flags[flag] != 0) level += 5;
        free.Level = (short)level; free.Word8 = 6; free.Word10 = 0; free.Word12 = 0; free.Word14 = 1;
        var body = world.Actor(actor);
        body.Word4A = 5; body.Byte49 = 0;
    }

    /// <summary>The overlay byte C0341 saves the character byte in.</summary>
    public byte SavedCharacterByte;
    // ---- overlay_picture_task (13 copies), C0124 (3 copies) ------------------------------------------------------------

    /// <summary>
    /// The picture task's parameters (overlay globals): the picture (a halfword 8 bytes before the block) and the block's
    /// six halfwords, 0, 0, 0, 1, 88 and 32 when it starts. Its handler draws the picture; what the constants are (88 and
    /// 32 fit a screen position) is not established.
    /// </summary>
    public short Picture, PictureWord0, PictureWord2, PictureWord4, PictureWord6, PictureWord8, PictureWord10;

    /// <summary>
    /// overlay_picture_task(task, picture) (13 copies, 15 sites, pictures 1..24): nothing while story flag 1017 is set or
    /// the task runs. Otherwise, when a record is free, starts it and resets the block with the picture.
    /// </summary>
    public void StartPicture(FieldWorld world, int task, int picture)
    {
        if (world.Flags[1017] != 0 || FindTask(task) >= 0) return;
        if (StartTask(task) < 0) return;
        PictureWord6 = 1; PictureWord4 = 0; PictureWord2 = 0; PictureWord0 = 0; PictureWord8 = 88; PictureWord10 = 32;
        Picture = (short)picture;
    }

    /// <summary>The block of C0124's task: two halfwords cleared on start and its two values.</summary>
    public short Slot124Word0, Slot124Word2, Slot124A, Slot124B;

    /// <summary>
    /// C0124(task, a, b) (3 copies, 6 sites, always (task, 320, 256)): stops the task when it runs. Otherwise, when a
    /// record is free, starts it, stores the values and clears story flag 1845.
    /// </summary>
    public void StartSlot124Task(FieldWorld world, int task, int a, int b)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot124Word0 = 0; Slot124Word2 = 0; Slot124A = (short)a; Slot124B = (short)b;
        world.Flags[1845] = 0;
    }

    // ---- slot 16 (C0352), slot 32 (C0386) ------------------------------------------------------------------------------

    /// <summary>The actor C0352 stores for its task.</summary>
    public int Slot16Actor;

    /// <summary>
    /// C0352(task, actor) (slot 16, 3 sites): when a record is free (the routine does not look for a running one), starts
    /// the task, stores the actor and sets the looked-up actor's model colour (<see cref="FieldActor.ModelRed"/>…) to 0.
    /// </summary>
    public void StartSlot16Task(FieldWorld world, int task, int actor)
    {
        var body = world.Actor(actor);
        if (StartTask(task) < 0) return;
        Slot16Actor = actor;
        body.ModelRed = body.ModelGreen = body.ModelBlue = 0;
    }

    /// <summary>
    /// C0386(task) (slot 32, 3 sites): stops the task when it runs and returns false. Otherwise starts it in the first
    /// free record (none free: no task, but the rest still happens), sets var[62] to 1 and returns true; the caller then
    /// marks the colour tables of VRAM line 488 semi-transparent. The routine edits the line as sixteen 16-colour pieces;
    /// the effect is that of one <see cref="ClutEdit"/> of row 8.
    /// </summary>
    public bool StartSlot32Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return false; }
        StartTask(task);
        world.Variables[62] = 1;
        return true;
    }
    // ---- toggles with a record value (C0407, C0391), slot 94 (C0377), slot 15 (C0484), slot 19 (C0513) ----------------

    /// <summary>
    /// The toggle the slot launchers C0309 (+0x04 = 159), C0407 (512) and C0391 (var[2]) write inline: stops the task
    /// when it runs; otherwise starts it in the first free record (none: nothing) with record +0x04 = <paramref name="word4"/>.
    /// </summary>
    public void ToggleTaskWithWord4(int task, int word4)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) is var record and >= 0) RecordWords[record, 2] = (short)word4;
    }

    /// <summary>One of the ten 14-byte entries C0377 resets in mode 1.</summary>
    public sealed class Slot94Entry
    {
        public byte Byte0, Byte1;
        public short Word2, Word4, Word6, Word8, Word10, Word12;
    }

    public readonly Slot94Entry[] Slot94Entries = CreateSlot94Entries();
    private static Slot94Entry[] CreateSlot94Entries() { var entries = new Slot94Entry[10]; for (int i = 0; i < entries.Length; i++) entries[i] = new(); return entries; }
    /// <summary>The mode C0377 stores.</summary>
    public int Slot94Mode;

    /// <summary>
    /// C0377(task, mode) (slot 94, 3 sites, modes 0..2): stops the task when it runs. Otherwise starts it in the first
    /// free record and stores the mode; record +0x04 and +0x06 become 0 and +0x08 becomes var[17] &lt;&lt; 8 (mode 0),
    /// 20 (mode 1, which also resets the ten entries: 0, 255, 112, 24, 0, rand % 2048, 10, 100) or var[18] (as 16 bits)
    /// &lt;&lt; 8 (mode 2). With no free record the retail routine writes past the table; that is rejected.
    /// </summary>
    public void StartSlot94Task(FieldWorld world, int task, int mode)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) throw new InvalidOperationException("C0377 found no free task record; the retail routine writes past the table");
        Slot94Mode = mode;
        if (mode is < 0 or > 2) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0;
        if (mode == 0) { RecordWords[record, 4] = (short)(world.Variables[17] << 8); return; }
        if (mode == 2) { RecordWords[record, 4] = (short)((ushort)world.Variables[18] << 8); return; }
        RecordWords[record, 4] = 20;
        foreach (var entry in Slot94Entries)
        {
            entry.Byte0 = 0; entry.Word4 = 24; entry.Word12 = 100; entry.Word2 = 112; entry.Word6 = 0; entry.Word10 = 10;
            entry.Word8 = (short)world.NextRandom(2048);
            entry.Byte1 = 255;
        }
    }

    /// <summary>C0484's parameters: a word cleared on start, the start point (map units), 0, 2048, eight phases and eight steps, and its last argument.</summary>
    public int Slot15Word, Slot15PhaseWord12, Slot15Scale, Slot15Value;
    public short Slot15X, Slot15Y, Slot15Z;
    public readonly int[] Slot15Phases = new int[8], Slot15Steps = new int[8];

    /// <summary>
    /// C0484(task, actor, dx, dy, dz, value) (slot 15, 2 sites): stops the task when it runs. Otherwise, when a record is
    /// free, starts it: the point is the looked-up actor's position in map units (rounded towards zero) plus the offset,
    /// +0x0C = 0, +0x10 = 2048, phase i = (rand % 4096) + 512·i from one random number, step i = 32 for even i and -32
    /// for odd i, and the value is stored.
    /// </summary>
    public void StartSlot15Effect(FieldWorld world, int task, int actor, int dx, int dy, int dz, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var body = world.Actor(actor);
        Slot15Word = 0;
        Slot15X = (short)(body.Position.X / 256 + dx); Slot15Y = (short)(body.Position.Y / 256 + dy); Slot15Z = (short)(body.Position.Z / 256 + dz);
        Slot15PhaseWord12 = 0; Slot15Scale = 2048;
        int phase = world.NextRandom(4096);
        for (int i = 0; i < 8; i++) { Slot15Phases[i] = phase + 512 * i; Slot15Steps[i] = (i & 1) != 0 ? -32 : 32; }
        Slot15Value = value;
    }

    /// <summary>One of the four 12-byte entries of C0513 (+0x02 + 12i): an actor and five values.</summary>
    public sealed class Slot19Entry
    {
        public short Actor, A, B, Index, C;
        public sbyte Mark;
    }

    public readonly Slot19Entry[] Slot19Entries = [new(), new(), new(), new()];
    /// <summary>The byte C0513 sets before its entries.</summary>
    public byte Slot19Active;

    /// <summary>
    /// C0513(task) (slot 19, 2 sites): stops the task when it runs. Otherwise starts it when a record is free (clearing
    /// record +0x06), and in either case sets up the four entries for actors 41..44 (480, 1, i + 1, 3008, mark -1; the
    /// last one 851 and no mark) and poses those actors: <see cref="FieldActor.RotationX"/> 4096, box offset y and z 32, and
    /// box size y and z swapped (<see cref="FieldActor.BoxSizeY"/>, <see cref="FieldActor.BoxSizeZ"/>).
    /// </summary>
    public void StartSlot19Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        Slot19Active = 1;
        for (int i = 0; i < 4; i++)
        {
            var entry = Slot19Entries[i];
            entry.Actor = (short)(41 + i); entry.A = (short)(i == 3 ? 851 : 480); entry.B = 1; entry.Index = (short)(i + 1); entry.C = 3008;
            if (i < 3) entry.Mark = -1;
        }
        foreach (var entry in Slot19Entries)
        {
            var actor = world.Actor(entry.Actor);
            actor.RotationX = 4096;
            actor.BoxOffsetY = actor.BoxOffsetZ = 32;
            (actor.BoxSizeY, actor.BoxSizeZ) = (actor.BoxSizeZ, actor.BoxSizeY);
        }
        if (record >= 0) RecordWords[record, 3] = 0;
    }
    // ---- handlers --------------------------------------------------------------------------------------------------

    /// <summary>
    /// The handler of C0101's task (slot 38): adds the record's amplitude (+0x0A) times -1 when
    /// <see cref="FieldWorld.HandlerPhase"/> is 0, or +1 when it is 1, to the display's x offset (a byte, wrapping); the
    /// task runs until C0101 stops it. Established from the handler's code (the user's allowed last resort): it indexes
    /// a two-entry table {-1, 1} on its stack with the dispatcher's third argument; any other value reads past the table
    /// and is rejected here.
    /// </summary>
    [FieldTaskHandler("display.shake_x", 0xa288b0321934044aul)]
    internal bool HorizontalShakeHandler(FieldWorld world, int record)
    {
        int sign = world.HandlerPhase switch
        {
            0 => -1,
            1 => 1,
            _ => throw new InvalidOperationException($"the slot 38 shake handler indexes {{-1, 1}} with {world.HandlerPhase}"),
        };
        world.DisplayX = (sbyte)(world.DisplayX + sign * RecordWords[record, 5]);
        return true;
    }

    /// <summary>
    /// The handler of C0166's task (slot 72): on each frame where the counter (+0x04, starting at C0166's c) is 0 the
    /// low byte of a (+0x00) is written to <see cref="FieldWorld.ServiceByte7C"/>; then the counter goes up by one and
    /// wraps to 0 when it reaches b (+0x08). So the byte is written every b frames. The task runs until it is stopped.
    /// </summary>
    [FieldTaskHandler("slot72.periodic_signal", 0xa74e6d338ad85b3bul)]
    internal bool Slot72Handler(FieldWorld world, int record)
    {
        if (Slot72Word4 == 0) world.ServiceByte7C = (byte)Slot72Word0;
        Slot72Word4++;
        if (Slot72Word8 == Slot72Word4) Slot72Word4 = 0;
        return true;
    }
    /// <summary>The slot whose tasks <see cref="RunTasks"/> is running: handlers that read the slot's data use its image.</summary>
    public EventSlot? RunningSlot { get; private set; }

    private const int MaximumSequenceControls = 0x10000;

    /// <summary>
    /// The handler of actor_sequence (fingerprint 0xbdf6350e425fd797, 13 slots), over partition 2's
    /// <see cref="Sequences"/>. For each entry in order: an entry with an actor runs its three channels, which move the
    /// actor's x, y and z. A channel with a start reads bytes of the slot's data from its cursor until one is a value
    /// (any byte but 124..127), which is added to the axis shifted left by 8 (map units); 124 sets cursor and mark to the
    /// start; 125 n repeats from the mark until the counter equals n, then clears the counter, steps over both bytes and
    /// marks the next; 126 ends the channel (start 0) and sets var[0] to 0; 127 goes back to the start and counts. An
    /// entry whose three channels have ended is freed. Whenever no entry with an actor has been seen yet in the walk, the
    /// task ends and var[0] becomes 0 (so a free first entry ends the task even when a later one still runs, as in
    /// retail). Established from the handler's code (the user's allowed last resort); the control bytes are those of the
    /// pattern shake (<see cref="ShakePatternHandler"/>). A sequence that never reaches a value faults after 65,536
    /// control bytes.
    /// </summary>
    [FieldTaskHandler("actor.sequence", 0xbdf6350e425fd797ul)]
    internal bool ActorSequenceHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the actor sequence handler runs outside RunTasks");
        var bytes = slot.Image.Span[..slot.ValidLength];
        int active = 0;
        foreach (var entry in Sequences)
        {
            if (entry.Actor != 0)
            {
                active++;
                var position = world.Actor(entry.Actor).Position;
                if (Step(entry.Channels[0], bytes) is { } dx) position.X += dx << 8;
                if (Step(entry.Channels[1], bytes) is { } dy) position.Y += dy << 8;
                if (Step(entry.Channels[2], bytes) is { } dz) position.Z += dz << 8;
                if (Array.TrueForAll(entry.Channels, channel => channel.Start == 0)) entry.Actor = 0;
            }
            if (active == 0) { Tasks[record] = 0; world.Variables[0] = 0; }
        }
        return Tasks[record] != 0;

        sbyte? Step(SequenceChannel channel, ReadOnlySpan<byte> data)
        {
            for (int control = 0; control < MaximumSequenceControls; control++)
            {
                if (channel.Start == 0) return null;
                sbyte value = (sbyte)data[Offset(channel.Cursor, data.Length)];
                switch (value)
                {
                    case 124: channel.Cursor = channel.Mark = channel.Start; continue;
                    case 125:
                        if ((sbyte)data[Offset(channel.Cursor, data.Length) + 1] == (sbyte)channel.Counter) { channel.Counter = 0; channel.Cursor += 2; channel.Mark = channel.Cursor; }
                        else { channel.Counter++; channel.Cursor = channel.Mark; }
                        continue;
                    case 126: channel.Start = 0; world.Variables[0] = 0; return null;
                    case 127: channel.Cursor = channel.Start; channel.Counter++; continue;
                    default: channel.Cursor++; return value;
                }
            }
            throw new InvalidOperationException($"the actor sequence at {channel.Start:X4} reaches no value");

            int Offset(int address, int length)
            {
                int offset = EventSlot.OffsetOf((ushort)address);
                if (offset < EventSlot.ScriptStart || offset >= length)
                    throw new InvalidOperationException($"an actor sequence byte at {address:X4} lies outside slot {slot.Index}'s valid image");
                return offset;
            }
        }
    }
}
