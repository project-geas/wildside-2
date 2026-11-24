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

    /// <summary>Record halfwords +0x04, +0x06 and +0x08 of the CLUT task: its two arguments and a counter set to 0.</summary>
    public readonly short[] ClutTaskA = new short[TaskCount], ClutTaskRow = new short[TaskCount], ClutTaskCounter = new short[TaskCount];

    /// <summary>An overlay word the CLUT launcher clears when it starts its task (its handler's own; meaning not established).</summary>
    public int ClutTaskWord;

    /// <summary>
    /// vram_copy_task(task, a, row) (C0041, 66 sites): stops the task when it runs and returns -1. Otherwise starts it in
    /// a free record (none: -1), sets var[0] to 0, stores the arguments and a counter of 0 in the record, clears
    /// <see cref="ClutTaskWord"/> and returns the record; the caller then marks the colour table at VRAM row 480 + row
    /// semi-transparent (<see cref="ClutSemiTransparency"/>).
    /// </summary>
    public int StartClutTask(FieldWorld world, int task, int a, int row)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return -1; }
        int record = StartTask(task);
        if (record < 0) return -1;
        world.Variables[0] = 0;
        ClutTaskA[record] = (short)a; ClutTaskRow[record] = (short)row; ClutTaskCounter[record] = 0;
        ClutTaskWord = 0;
        return record;
    }

    // ---- slot 57: value task (C0070) -----------------------------------------------------------------------------------

    /// <summary>The overlay halfword C0070 stores its value in, and record halfwords +0x04 and +0x06 it clears.</summary>
    public short ValueTaskValue;
    public readonly short[] ValueTaskWord4 = new short[TaskCount], ValueTaskWord6 = new short[TaskCount];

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
        ValueTaskWord4[record] = 0; ValueTaskWord6[record] = 0;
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
    public short TurnActor, TurnWord2, TurnStep, TurnFromX, TurnFromY, TurnFromZ, TurnToX, TurnToY, TurnToZ;

    /// <summary>
    /// C0098(task, actor, x, y, z, step) (slot 21, 21 sites, for example (5, 27, 0, 2048, 0, 128)): stops the task when
    /// it runs. Otherwise, when a record is free, starts it and stores the actor, the looked-up actor's current rotation
    /// (<see cref="FieldActor.RotationX"/>…) and the rotation (x, y, z) and step given.
    /// </summary>
    public void StartTurn(FieldWorld world, int task, int actor, int x, int y, int z, int step)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        var body = world.Actor(actor);
        TurnActor = (short)actor; TurnWord2 = 0; TurnStep = (short)step;
        TurnFromX = body.RotationX; TurnFromY = body.RotationY; TurnFromZ = body.RotationZ;
        TurnToX = (short)x; TurnToY = (short)y; TurnToZ = (short)z;
    }

    // ---- slot 38: horizontal shake (C0101) -----------------------------------------------------------------------------

    /// <summary>Record halfword +0x0A of C0101's task: its amplitude.</summary>
    public readonly short[] ShakeAmplitude = new short[TaskCount];

    /// <summary>
    /// C0101(task, amplitude) (slot 38, 20 sites, amplitudes 1..4): when the task runs, stops it and puts the display's x
    /// offset (<see cref="FieldWorld.DisplayX"/>) back to 0. Otherwise starts it in the first free record and stores the
    /// amplitude there (with no free record the retail routine writes past the table; that is rejected here).
    /// </summary>
    public void StartHorizontalShake(FieldWorld world, int task, int amplitude)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; world.DisplayX = 0; return; }
        int record = StartTask(task);
        if (record < 0) throw new InvalidOperationException("C0101 found no free task record; the retail routine writes past the table");
        ShakeAmplitude[record] = (short)amplitude;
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
    /// <summary>Record halfword +0x0A of C0158's task, cleared when it starts.</summary>
    public readonly short[] MarkerTaskWord = new short[TaskCount];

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
            MarkerTaskWord[record] = 0;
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
}
