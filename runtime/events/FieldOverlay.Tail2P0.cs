// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// More partition-0 launcher state (see <c>FieldOverlay.TailP0.cs</c>). Each routine was read from its code (the
/// user's allowed last resort) and is written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // Task record halfwords are RecordWords[record, n] (FieldOverlay.TailP1.cs), the one owner.

    /// <summary>
    /// An inline toggle whose start sets one record halfword (slot 112: +4 = 384; slot 109: +4 = 0): a running task
    /// stops; otherwise the first free record starts it with halfword +2n = value (none free: the slot 109 copy writes
    /// past the task table, not modelled).
    /// </summary>
    public void ToggleWithRecordHalf(int task, int n, short value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) RecordWords[record, n] = value;
    }

    /// <summary>Slot 93's global word, stored by its toggle.</summary>
    public int Slot93Value;

    /// <summary>
    /// The slot 93 toggle(task, value), 2 sites: a running task stops; otherwise the first free record starts it with
    /// +4 = 0 and the value stored, and a value of 0 also sets var[18] = 180. None free: nothing.
    /// </summary>
    public void ToggleSlot93Task(FieldWorld world, int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        Slot93Value = value;
        RecordWords[record, 2] = 0;
        if (value == 0) world.Variables[18] = 180;
    }

    /// <summary>
    /// The slot 97 toggle(task, a, frames), 2 sites: a running task stops; otherwise the first free record starts it
    /// with +4 = a, +6 = 4096 / frames and +8..+14 cleared. Frames 0 divides by zero and is rejected; with no free
    /// record the retail code writes past the task table, not modelled.
    /// </summary>
    public void ToggleSlot97Task(int task, int a, int frames)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if ((short)frames == 0) throw new InvalidOperationException("the slot 97 toggle over 0 frames divides by zero");
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = (short)a; RecordWords[record, 3] = (short)(4096 / (short)frames);
        for (int n = 4; n < 8; n++) RecordWords[record, n] = 0;
    }

    /// <summary>Slot 39's three global words: two cleared and one set to -256 when its task starts.</summary>
    public int Slot39A, Slot39B, Slot39C;

    /// <summary>The slot 39 start(task): the first free record starts the task (none: nothing) and the globals become 0, 0, -256.</summary>
    public void StartSlot39Task(int task)
    {
        if (StartTask(task) < 0) return;
        Slot39A = 0; Slot39B = 0; Slot39C = -256;
    }

    /// <summary>
    /// The slot 51 start(task, value): the first free record starts the task with +4 = value and +6, +10, +12, +14
    /// cleared (none free: the retail code writes those halfwords at address 4, not modelled).
    /// </summary>
    public void StartSlot51Task(int task, int value)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = (short)value; RecordWords[record, 3] = 0;
        RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
    }

    /// <summary>Slot 88's three global words.</summary>
    public int Slot88A, Slot88B, Slot88C;

    /// <summary>The slot 88 toggle(task, a, b): a running task stops; otherwise, when a record is free, it starts with the words a, b, 0.</summary>
    public void ToggleSlot88Task(int task, int a, int b)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot88A = a; Slot88B = b; Slot88C = 0;
    }

    /// <summary>Slot 58's two global words that its area test reads (written by other slot 58 code; the values at load are not established).</summary>
    public int Slot58A, Slot58B;

    /// <summary>The slot 58 area test: 1 when <see cref="Slot58A"/> is in 544..640 and <see cref="Slot58B"/> in 368..464 (unsigned range checks), otherwise 0.</summary>
    public int InSlot58Area() => (uint)(Slot58A - 544) < 97 && (uint)(Slot58B - 368) < 97 ? 1 : 0;

    /// <summary>Slot 57's second global word, cleared by its stop routine.</summary>
    public int Slot57Word2;

    /// <summary>The slot 57 stop(task): the first record running the task is freed and <see cref="Slot57Word2"/> cleared; none: nothing.</summary>
    public void StopSlot57Task(int task)
    {
        int record = FindTask((short)task);
        if (record < 0) return;
        Tasks[record] = 0;
        Slot57Word2 = 0;
    }

    /// <summary>The slot 43 routine: every running record is freed.</summary>
    public void StopAllTasks() => Array.Clear(Tasks);

    /// <summary>Slot 24's global word, stored by its start routine.</summary>
    public int Slot24Value;

    /// <summary>The slot 24 start(task, value): the first free record starts the task and the value is stored; no free record: neither.</summary>
    public void StartSlot24Task(int task, int value)
    {
        if (StartTask(task) >= 0) Slot24Value = value;
    }

    /// <summary>
    /// The globals of the common flag-1017 task (17 slots, handler fingerprint 0x5d5b1e1019f17ccf in 76 table entries):
    /// the value (8 bytes before the block), and the block's six halfwords +0..+10.
    /// </summary>
    public short Flag1017Value;
    public readonly short[] Flag1017Block = new short[6];

    /// <summary>
    /// The flag-1017 launcher(task, value), one site in each of 17 slots: unless story flag 1017 is set or the task
    /// runs, the first free record starts it (none: nothing), the block becomes 0, 0, 0, 1, 88, 32 and the value is
    /// stored. The routine's 17 copies differ only in their link addresses.
    /// </summary>
    public void StartFlag1017Task(FieldWorld world, int task, int value)
    {
        if (world.Flags[1017] != 0 || FindTask(task) >= 0 || StartTask(task) < 0) return;
        Flag1017Block[0] = 0; Flag1017Block[1] = 0; Flag1017Block[2] = 0;
        Flag1017Block[3] = 1; Flag1017Block[4] = 88; Flag1017Block[5] = 32;
        Flag1017Value = (short)value;
    }

    /// <summary>Slot 46's globals: a word set to 24 and a byte cleared when its routine starts the task.</summary>
    public int Slot46Word;
    public byte Slot46Byte;

    /// <summary>Slot 47's global word and its 48 entries' first halfwords (16-byte entries), cleared when its toggle starts.</summary>
    public int Slot47Value;
    public readonly short[] Slot47Entries = new short[48];

    /// <summary>The slot 47 toggle(task, value), 2 sites: a running task stops; otherwise, when a record is free, it starts with +10 cleared, the value stored and the 48 entries cleared.</summary>
    public void ToggleSlot47Task(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 5] = 0;
        Slot47Value = value;
        Array.Clear(Slot47Entries);
    }

    /// <summary>
    /// The slot 51 toggle(task), 2 sites: a running task stops and the service block's three channels (see
    /// <see cref="FieldWorld.Level9C"/>, <see cref="FieldWorld.Block9C0A"/>, <see cref="FieldWorld.Block9C0E"/>) go back to 128; otherwise the first free record starts it with +4..+14
    /// cleared (none free: the retail code clears halfwords at address 4, not modelled).
    /// </summary>
    public void ToggleSlot51Shade(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0)
        {
            Tasks[running] = 0;
            world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128;
            return;
        }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0;
        RecordWords[record, 5] = 0; RecordWords[record, 6] = 0; RecordWords[record, 7] = 0;
    }

    /// <summary>
    /// Slot 32's global byte whose bit 0 blocks <c>slot32.actor_mark</c>. Its writer is another routine and its value
    /// at load is not established (taken as 0).
    /// </summary>
    public byte Slot32Lock;

    /// <summary>Slot 35's global byte that <c>slot35.stop</c> clears when it stops its task.</summary>
    public byte Slot35Byte;

    /// <summary>Slot 40's global halfword that <c>slot40.toggle</c> clears when it starts its task.</summary>
    public short Slot40Counter;

    /// <summary>
    /// The slot 31 timer(task, frames), 5 sites: unless story flag 1247 is set, starts the task in the first free
    /// record, sets var[6] = 1 and gives the record's +4 half the frames (rounded toward zero). With no free record the
    /// retail code writes the half past the task table; that write is not modelled.
    /// </summary>
    public void StartSlot31Timer(FieldWorld world, int task, int frames)
    {
        if (world.Flags[1247] != 0) return;
        int record = StartTask(task);
        world.Variables[6] = 1;
        if (record >= 0) RecordWords[record, 2] = (short)(frames / 2);
    }

    /// <summary>Slot 57's global word, cleared by its toggle.</summary>
    public int Slot57Word;

    /// <summary>
    /// The slot 57 toggle(task), 5 sites: a running task stops and the global word clears; otherwise the task starts
    /// in the first free record with +4, +6, +8 cleared and the word cleared (no free record: the retail code clears
    /// three halfwords at address 4, which this model leaves out).
    /// </summary>
    public void ToggleSlot57Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; Slot57Word = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        Slot57Word = 0;
        RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0;
    }

    /// <summary>
    /// A plain toggle with cleared parameters (slot 115, 5 sites): a running task stops; otherwise the first free
    /// record starts it with +4 and +6 cleared.
    /// </summary>
    public void ToggleClearedTask(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; }
    }

    /// <summary>Slot 17's two global words: a counter cleared on start and the value given.</summary>
    public int Slot17Counter, Slot17Value;

    /// <summary>
    /// The slot 17 toggle(task, value), 4 sites: looks actor 106 up (and discards it), then a running task stops;
    /// otherwise, when a record is free, it starts with the counter 0 and the value.
    /// </summary>
    public void ToggleSlot17Task(FieldWorld world, int task, int value)
    {
        world.Actor(EventActor.WithId(106));
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot17Counter = 0; Slot17Value = value;
    }

    /// <summary>Slot 19's six global bytes, cleared when its toggle starts.</summary>
    public readonly byte[] Slot19Bytes = new byte[6];

    /// <summary>The slot 19 toggle(task), 4 sites: a running task stops; otherwise it starts (no free record: no start) and the six bytes clear.</summary>
    public void ToggleSlot19Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        Array.Clear(Slot19Bytes);
    }

    /// <summary>
    /// A toggle with three cleared parameters (slot 31, 4 sites): a running task stops; otherwise the first free record
    /// starts it with +4, +6, +8 cleared (none free: the retail code clears halfwords past the task table, not modelled).
    /// </summary>
    public void ToggleThreeClearedTask(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; }
    }

    /// <summary>
    /// The slot 32 toggle(task), 4 sites: a running task stops; otherwise the first free record starts it (none:
    /// nothing), <see cref="Slot32Lock"/> clears and actors 60..67 get entry +0x49, +0x4A and +0x59 cleared.
    /// </summary>
    public void ToggleSlot32Task(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot32Lock = 0;
        for (int id = 60; id < 68; id++)
        {
            var body = world.Actor(EventActor.WithId(id));
            body.Byte49 = 0; body.Word4A = 0; body.Entry59 = 0;
        }
    }

    /// <summary>Slot 52's globals: a word, three halfwords and the word set to 4096 by a negative restart.</summary>
    public int Slot52Value, Slot52Scale;
    public short Slot52A, Slot52B, Slot52C;

    /// <summary>
    /// The slot 52 routine(task, value, a, b, c), 4 sites. It looks for a record running |task|: found with a negative
    /// task, the record's id becomes the negative task and the scale word 4096; found otherwise, the task stops. Not
    /// found, the first free record starts the task as given (none: nothing) and the globals take value, a, b, c.
    /// </summary>
    public void StartSlot52Task(int task, int value, int a, int b, int c)
    {
        int record = FindTask(Math.Abs(task));
        if (record >= 0)
        {
            if (task < 0) { Tasks[record] = (short)task; Slot52Scale = 4096; }
            else Tasks[record] = 0;
            return;
        }
        if (StartTask(task) < 0) return;
        Slot52Value = value; Slot52A = (short)a; Slot52B = (short)b; Slot52C = (short)c;
    }

    /// <summary>Slot 80's two global halfwords, which its stop routine clears.</summary>
    public short Slot80A, Slot80B;

    /// <summary>
    /// A toggle with two parameters (slot 113, 4 sites): a running task stops; otherwise the first free record starts
    /// it with +4 = 0 and +6 = 256.
    /// </summary>
    public void ToggleSlot113Task(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 256; }
    }

    /// <summary>Slot 40's three 36-byte entries, as far as its release routine reads them: a key word (+32) and a state word (+24).</summary>
    public readonly (int State, int Key)[] Slot40Entries = new (int, int)[3];

    /// <summary>
    /// Slot 36's effect globals: the actor (+0), two angles (+4, +6: 0 and 2048), two words (+8, +16: 0 and 1 &lt;&lt; 27)
    /// with a cleared halfword after each (+12, +20), a scale per axis (+24..+32: 4096), a cleared word (+40) and 20 (+46).
    /// </summary>
    public int Slot36Actor, Slot36Word40;
    public readonly short[] Slot36Angles = new short[2], Slot36Halves = new short[2];
    public readonly int[] Slot36Words = new int[2];
    public int Slot36ScaleX, Slot36ScaleY, Slot36ScaleZ;
    public short Slot36Delay;

    /// <summary>
    /// The slot 36 effect launcher(task, actor), reached through the slot 36 routine: a running task stops; otherwise,
    /// when a record is free and the actor is found in the table at an index above 0, the task starts and the globals
    /// are set as listed on <see cref="Slot36Actor"/>.
    /// </summary>
    public void StartSlot36Effect(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (FindTask(0) < 0) return;
        int index = 0;
        for (int i = world.Actors.Count - 1; i > 0; i--)
            if (world.Actors[i].Id == actor) { index = i; break; }
        if (index == 0) return;
        StartTask(task);
        Slot36Actor = actor;
        Slot36ScaleX = Slot36ScaleY = Slot36ScaleZ = 4096;
        Slot36Word40 = 0; Slot36Delay = 20;
        for (int i = 0; i < 2; i++) { Slot36Words[i] = i << 27; Slot36Halves[i] = 0; Slot36Angles[i] = (short)(i << 11); }
    }

    /// <summary>Slot 19's started flag (a global halfword), a flag byte and the parameters +4..+10 its routine fills.</summary>
    public short Slot19Started, Slot19Angle, Slot19Speed, Slot19Scale, Slot19Counter, Slot19Phase;
    public byte Slot19Flag;

    /// <summary>
    /// The slot 19 routine(task, angle), 2 sites: the first call starts the task in the first free record (setting the
    /// started flag; no free record: neither). Every call sets the flag byte, +4 = angle × 2048 (16 bits), +6 = 80,
    /// +8 = 16384, +10 = 0 and +2 = 0, and returns 1 when the leader's z is below actor 83's, otherwise 0.
    /// </summary>
    public int StartSlot19Task(FieldWorld world, int task, int angle)
    {
        if (Slot19Started == 0 && StartTask(task) >= 0) Slot19Started = 1;
        Slot19Flag = 1;
        Slot19Angle = (short)(angle << 11); Slot19Speed = 80; Slot19Counter = 0; Slot19Scale = 16384; Slot19Phase = 0;
        return world.Leader.Position.Z < world.Actor(EventActor.WithId(83)).Position.Z ? 1 : 0;
    }

    /// <summary>Slot 25's four global bytes, which its routine clears.</summary>
    public readonly byte[] Slot25Bytes = new byte[4];

    /// <summary>Slot 81's global halfword, which its toggle clears when it starts the task.</summary>
    public short Slot81Counter;

    // ---- slot 56: saving and restoring the camera (C 0xccdc5edb1cded005, 0xc7af57c9ccb21c17) --------------------------

    /// <summary>The camera targets slot 56 saved: pitch, yaw, distance and the focus in map units.</summary>
    public short SavedCameraPitch, SavedCameraYaw, SavedCameraDistance, SavedFocusX, SavedFocusY, SavedFocusZ;

    /// <summary>cam_save(), 4 sites: the pitch, yaw and distance targets and the focus target in map units (rounded toward zero).</summary>
    public void SaveCamera(FieldCamera camera)
    {
        SavedCameraPitch = camera.PitchTarget; SavedCameraYaw = camera.YawTarget; SavedCameraDistance = camera.DistanceTarget;
        SavedFocusX = (short)(camera.FocusTarget.X / 256); SavedFocusY = (short)(camera.FocusTarget.Y / 256); SavedFocusZ = (short)(camera.FocusTarget.Z / 256);
    }

    /// <summary>cam_restore(), 4 sites: the saved pitch, yaw and distance become both target and applied; the saved focus becomes the focus target only.</summary>
    public void RestoreCamera(FieldCamera camera)
    {
        camera.PitchTarget = camera.PitchApplied = SavedCameraPitch;
        camera.YawTarget = camera.YawApplied = SavedCameraYaw;
        camera.DistanceTarget = camera.DistanceApplied = SavedCameraDistance;
        camera.FocusTarget.Set(SavedFocusX << 8, SavedFocusY << 8, SavedFocusZ << 8);
    }

    /// <summary>Slot 1's two global words: a counter cleared on start and the value given.</summary>
    public int Slot1Counter, Slot1Value;

    /// <summary>The slot 1 toggle(task, value), 4 sites: a running task stops; otherwise, when a record is free, it starts with the counter 0 and the value.</summary>
    public void ToggleSlot1Task(int task, int value)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot1Counter = 0; Slot1Value = value;
    }

    // ---- slot 54 (C 0x09fbf3d2a5d5acb1)-------------------------------------------------------------------------------

    /// <summary>Slot 54's task globals: a word set from the call, 1024, 128 and a script address.</summary>
    public int Slot54Value, Slot54Word4, Slot54Word8, Slot54Data;

    /// <summary>
    /// The slot 54 routine(task, value, data), 10 sites. When the task runs, its record's +4 becomes 1 and nothing else
    /// changes. Otherwise it starts in the first free record with +4, +6, +8 cleared (no free record: the retail code
    /// clears three halfwords of address 0, which this model leaves out) and the globals take value, 1024, 128 and
    /// data.
    /// </summary>
    public void StartSlot54Task(int task, int value, int data)
    {
        if (FindTask(task) is var running and >= 0) { RecordWords[running, 2] = 1; return; }
        int record = StartTask(task);
        if (record >= 0) { RecordWords[record, 2] = 0; RecordWords[record, 3] = 0; RecordWords[record, 4] = 0; }
        Slot54Value = value; Slot54Word4 = 1024; Slot54Word8 = 128; Slot54Data = data;
    }

    // ---- slot 62 (C 0x61fcc5b3d6c7fceb) -------------------------------------------------------------------------------

    /// <summary>The actor slot 62's toggle stores (a global word).</summary>
    public int Slot62Actor;

    /// <summary>
    /// The slot 62 toggle(task, actor), 8 sites: stops the task when it runs; otherwise, when a record is free, starts
    /// it, stores the actor and clears the actor's entry +0x49 (byte) and +0x4A (halfword).
    /// </summary>
    public void ToggleSlot62Task(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot62Actor = actor;
        var body = world.Actor(EventActor.WithId(actor));
        body.Byte49 = 0; body.Word4A = 0;
    }

    // ---- slot 59: a jump toward a point (C 0x10bc7b11e57af3bb) --------------------------------------------------------

    /// <summary>
    /// Slot 59's jump globals: the actor (+0), +2, the frames 192 (+4), +6, +8, 8 (+10), the speed -2048 (+12), the
    /// step 4096 / (4096 / 192) = 195 (+16), +20, the start in map units (+24..+28) and the end (+32..+36).
    /// </summary>
    public short PointJumpActor, PointJump2, PointJumpFrames, PointJump6, PointJump8, PointJump10;
    public int PointJumpSpeed, PointJumpStep, PointJump20;
    public short PointJumpFromX, PointJumpFromY, PointJumpFromZ, PointJumpToX, PointJumpToY, PointJumpToZ;

    /// <summary>
    /// The slot 59 jump(task, actor, x, y, z), 15 sites: stops the task when it runs; otherwise, when a record is free,
    /// starts it and fills the globals (the routine also takes the square root of the horizontal distance and then
    /// discards it). The actor's flags +0x50 get bit 0x200 when they have bit 0x4000.
    /// </summary>
    public void StartPointJump(FieldWorld world, int task, int actor, int x, int y, int z)
    {
        var body = world.Actor(EventActor.WithId(actor));
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        PointJumpActor = (short)actor; PointJump6 = 0; PointJump8 = 0; PointJump20 = 0; PointJump2 = 0;
        PointJump10 = 8; PointJumpFrames = 192; PointJumpSpeed = -2048; PointJumpStep = 4096 / (4096 / 192);
        PointJumpFromX = (short)(body.Position.X / 256); PointJumpFromY = (short)(body.Position.Y / 256); PointJumpFromZ = (short)(body.Position.Z / 256);
        PointJumpToX = (short)x; PointJumpToY = (short)y; PointJumpToZ = (short)z;
        if ((body.Flags50 & 0x4000) != 0) body.Flags50 |= 0x200;
    }

    // ---- slot 51 (C 0x09aa2411bf2fb4f5) -------------------------------------------------------------------------------

    /// <summary>Slot 51's globals: an actor's position in map units and a cleared halfword (+8).</summary>
    public short Slot51X, Slot51Y, Slot51Z, Slot51Counter;

    /// <summary>
    /// The slot 51 toggle(task, actor), 9 sites: stops the task when it runs; otherwise starts it (no free record: no
    /// start) and saves the actor's position in map units, rounded toward zero, with the counter cleared.
    /// </summary>
    public void ToggleSlot51Task(FieldWorld world, int task, int actor)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        StartTask(task);
        var body = world.Actor(EventActor.WithId((short)actor));
        Slot51X = (short)(body.Position.X / 256); Slot51Y = (short)(body.Position.Y / 256); Slot51Z = (short)(body.Position.Z / 256);
        Slot51Counter = 0;
    }

    // ---- slot 26: two groups (C 0x64ae41d116014019) -------------------------------------------------------------------

    /// <summary>One of slot 26's two 116-byte groups: a counter (+0), a value (+2; -1 when unset) and seven cleared bytes (+4 + 16k).</summary>
    public sealed class Slot26Group
    {
        public short Counter, Value;
        public readonly byte[] Marks = new byte[7];
    }

    /// <summary>The number of groups in use (a global byte) and the two groups.</summary>
    public byte Slot26Count;
    public readonly Slot26Group[] Slot26Groups = [new(), new()];

    /// <summary>
    /// The slot 26 routine(task, value), 7 sites. With no group in use it starts the task in the first free record (none:
    /// no start) and resets both groups (value -1, marks cleared). Then, while fewer than two are in use, the next takes
    /// the value with its counter 0.
    /// </summary>
    public void AddSlot26Group(int task, int value)
    {
        if (Slot26Count == 0)
        {
            StartTask(task);
            foreach (var group in Slot26Groups) { group.Value = -1; Array.Clear(group.Marks); }
        }
        if (Slot26Count >= 2) return;
        var next = Slot26Groups[Slot26Count];
        next.Value = (short)value; next.Counter = 0;
        Slot26Count++;
    }
}
