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

    // ---- slot 65: the once task (0xa3b71a501b137413) ----------------------------------------------------------------

    /// <summary>Slot 65's started halfword and the record it keeps for its handler (-1 for the null record pointer).</summary>
    public short Slot65Started;
    public int Slot65Record = -1;

    /// <summary>
    /// Slot 65's once_task(task) (5 sites, task 21): nothing while <see cref="Slot65Started"/> is set. Otherwise starts
    /// the task in a free record and sets the halfword (none free: neither); then, either way, keeps the record (-1 for
    /// none), sets var[9] to 0 and clears the record's halfwords +0x04..+0x0A (written through the null pointer when no
    /// record was free, which is not modelled).
    /// </summary>
    public void StartSlot65Once(FieldWorld world, int task)
    {
        if (Slot65Started != 0) return;
        int record = StartTask(task);
        if (record >= 0) Slot65Started = 1;
        Slot65Record = record;
        world.Variables[9] = 0;
        if (record >= 0) for (int word = 2; word < 6; word++) RecordWords[record, word] = 0;
    }

    // ---- slot 17: the value task (0xbc0762cc17718b4c) ---------------------------------------------------------------

    /// <summary>Slot 17's value task globals (a block apart from <see cref="Slot17Value"/>'s): the value (+0x00) and two words cleared on start (+0x04, +0x08).</summary>
    public int Slot17TaskValue, Slot17TaskWord4, Slot17TaskWord8;

    /// <summary>
    /// Slot 17's value_task(task, value) (4 sites, (5, 98)): a running task's record takes the id -task (its handler
    /// runs on with |id|, and sees the sign). Otherwise, with a free record, starts the task, stores the value (32 bits)
    /// and clears the two words.
    /// </summary>
    public void StartSlot17Value(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = (short)-task; return; }
        if (StartTask(task) < 0) return;
        Slot17TaskValue = value; Slot17TaskWord4 = 0; Slot17TaskWord8 = 0;
    }

    // ---- slot 47: the actor entries task (0x93eca425699f4f2e) -------------------------------------------------------

    /// <summary>
    /// Slot 47's actor_entry(task, actor, a, b) (4 sites, task 10, actors 35..38), a second launcher over partition 4's
    /// <see cref="Slot47Entries"/> (C0297's, the same overlay block): unless the task runs, starts it in a free record,
    /// freeing the fifteen entries and clearing <see cref="Slot47Word"/> (none free: nothing). Then, either way, the
    /// first free entry takes the actor, a as its value, a fixed level of -20, b at +0x08, +0x0E = 1, the word at +0x10
    /// cleared (<see cref="Slot47Entry.Word16"/>, which C0297 leaves) and the rest 0, and the looked-up
    /// actor's <see cref="FieldActor.Word4A"/> becomes 5 and <see cref="FieldActor.Byte49"/> 0. No free entry: nothing more.
    /// </summary>
    public void AddSlot47Entry(FieldWorld world, int task, int actor, int a, int b)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
        {
            foreach (var free in Slot47Entries) free.Actor = 0;
            Slot47Word = 0;
        }
        var entry = Array.Find(Slot47Entries, candidate => candidate.Actor == 0);
        if (entry is null) return;
        entry.Actor = (short)actor; entry.Level = -20; entry.Value = (short)a; entry.Word4 = 0; entry.Word8 = (short)b;
        entry.Word10 = 0; entry.Word12 = 0; entry.Word14 = 1; entry.Word16 = 0;
        var body = world.Actor((short)actor);
        body.Word4A = 5; body.Byte49 = 0;
    }

    // ---- slot 51: the record task (0x2322636d07e097a9) --------------------------------------------------------------

    /// <summary>
    /// Slot 51's record_task(task, a, b) (4 sites, (21, 121..124, -96)): starts the task in a free record without a
    /// running test and fills the record: +0x04 = a, +0x08 = b, +0x06 and +0x0A..+0x0E cleared (written through the null
    /// pointer when none is free, which is not modelled).
    /// </summary>
    public void StartSlot51Record(int task, int a, int b)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = (short)a; RecordWords[record, 3] = 0; RecordWords[record, 4] = (short)b;
        RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
    }

    // ---- slot 72: the four-word task (0xcef2d85497091de7) -----------------------------------------------------------

    /// <summary>Slot 72's four overlay words for its handler (the first apart, the other three in a row).</summary>
    public int Slot72A, Slot72B, Slot72C, Slot72D;

    /// <summary>
    /// Slot 72's word_task(task, a, b, c, d) (4 sites, for example (5, 6, 96, -32, 0)): stops the task when it runs;
    /// otherwise, with a free record, starts it and stores the four words (32 bits each).
    /// </summary>
    public void StartSlot72Words(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot72A = a; Slot72B = b; Slot72C = c; Slot72D = d;
    }

    // ---- slot 84: the restart (0x087f2f12fc7c55c5) ------------------------------------------------------------------

    /// <summary>Slot 84's globals that the restart resets: +0x00 = 0, +0x02 = 64, +0x04 = 0, and a halfword at +0x58.</summary>
    public short Slot84Word0, Slot84Word2, Slot84Word4, Slot84Word58;

    /// <summary>Where slot 84's task records lie in its image; the restart returns a record's address.</summary>
    public const int Slot84Records = unchecked((int)0x8014DC80);

    /// <summary>
    /// Slot 84's restart(task) (4 sites, task 7): when the task runs, clears its record's halfwords +0x04..+0x0E and sets
    /// the globals to 0, 64, 0 and 0. Returns the running record's address, or 0 when it does not run (the routine's v0,
    /// which goes to the result register).
    /// </summary>
    public int RestartSlot84(int task)
    {
        int record = FindTask(task);
        if (record < 0) return 0;
        for (int word = 2; word < 8; word++) RecordWords[record, word] = 0;
        Slot84Word0 = 0; Slot84Word2 = 64; Slot84Word4 = 0; Slot84Word58 = 0;
        return Slot84Records + 16 * record;
    }

    // ---- slots 47 and 60: toggle with a value and its counter (0xae1d38cdb7641532) ----------------------------------

    /// <summary>
    /// task_toggle_value_counted(id, value) (slots 47 and 60, 3 sites, (8, 20) and (7, 27)): stops the id if it runs;
    /// otherwise, when a record is free, starts it and sets partition 1's per-id value word to the value and its counter
    /// word to 0 (<see cref="TaskValue"/>, <see cref="TaskCount2"/>: the two overlay words after each other in retail).
    /// </summary>
    public void ToggleWithValueCounted(int id, int value)
    {
        if (FindTask(id) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(id) < 0) return;
        TaskValue[IdIndex(id)] = value;
        TaskCount2[IdIndex(id)] = 0;
    }

    // ---- slot 52: the four-value task (0x4c10b2db3098217e) ----------------------------------------------------------

    /// <summary>Slot 52's second task block (0x80150B40.., apart from <see cref="Slot52Value"/>'s): a word and three halfwords for its handler.</summary>
    public int Slot52ValueA;
    public short Slot52ValueB, Slot52ValueC, Slot52ValueD;

    /// <summary>
    /// Slot 52's value_task(task, a, b, c, d) (3 sites, for example (17, 55, 0, -32, 16)): stops the task when it runs;
    /// otherwise, with a free record, starts it and stores a (32 bits) and b, c, d (16 bits).
    /// </summary>
    public void StartSlot52Values(int task, int a, int b, int c, int d)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot52ValueA = a; Slot52ValueB = (short)b; Slot52ValueC = (short)c; Slot52ValueD = (short)d;
    }

    // ---- slot 97: the camera snapshot task (0xd640743a81e73f3f) -----------------------------------------------------

    /// <summary>Slot 97's task value and the camera values it keeps, each times 16: the auxiliary target's z, the pitch target and the distance target.</summary>
    public int Slot97Value, Slot97AuxiliaryZ, Slot97Pitch, Slot97Distance;

    /// <summary>
    /// Slot 97's camera_task(task, value) (3 sites, (11, 4) and (11, 6)): stops the task when it runs. Otherwise, with a
    /// free record, starts it with record +0x04..+0x0C cleared, stores the value and keeps 16 × the camera's
    /// <see cref="FieldCamera.AuxiliaryTarget"/> z (+0x8C), <see cref="FieldCamera.PitchTarget"/> (+0xA4) and
    /// <see cref="FieldCamera.DistanceTarget"/> (+0x04).
    /// </summary>
    public void StartSlot97Camera(FieldWorld world, int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        for (int word = 2; word <= 6; word++) RecordWords[record, word] = 0;
        var camera = world.Camera;
        Slot97AuxiliaryZ = camera.AuxiliaryTarget.Z << 4;
        Slot97Value = value;
        Slot97Pitch = camera.PitchTarget << 4;
        Slot97Distance = camera.DistanceTarget << 4;
    }

    // ---- handlers ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// The focus slide handler (fingerprint 0xd9804ae97eff7666; slots 93, 94 and 97, ids 3, 4 and 5): every frame the
    /// camera's focus x, target and applied (<see cref="FieldCamera.FocusTarget"/>, <see cref="FieldCamera.FocusApplied"/>,
    /// field units), grows by 4096 (16 map units); when the target passes 0x6FFFF both go back to 0x10000. It never ends
    /// its task and reads no record.
    /// </summary>
    [FieldTaskHandler("camera.focus_slide", 0xd9804ae97eff7666ul)]
    internal bool FocusSlideHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        camera.FocusTarget.X += 4096;
        camera.FocusApplied.X += 4096;
        if (camera.FocusTarget.X > 0x6FFFF) { camera.FocusTarget.X = 0x10000; camera.FocusApplied.X = 0x10000; }
        return true;
    }

    /// <summary>
    /// The red screen handler (fingerprint 0x653f99c245c75c75; slots 96, 99 and 104, ids 4 and 5): every frame an opaque
    /// flat quadrilateral (GP0 0x28) of colour (255, 0, 0) covering the field picture, (0, 0) to (320, 224), linked into
    /// ordering-table entry 600. It never ends its task.
    /// </summary>
    [FieldTaskHandler("display.red_screen", 0x653f99c245c75c75ul)]
    internal bool RedScreenHandler(FieldWorld world, int record)
    {
        Draws.Add(new TaskPrimitive(TaskPrimitiveKind.Rectangle, 0, 0, 320, 224, new ScreenColor(255, 0, 0), null));
        return true;
    }
}
