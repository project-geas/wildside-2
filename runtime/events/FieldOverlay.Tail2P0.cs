// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// More partition-0 launcher state (see <c>FieldOverlay.TailP0.cs</c>). Each routine was read from its code (the
/// user's allowed last resort) and is written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>Task record halfwords +4, +6 and +8, which some launchers fill for their handler (one value per record).</summary>
    public readonly short[] RecordHalf4 = new short[TaskCount], RecordHalf6 = new short[TaskCount], RecordHalf8 = new short[TaskCount];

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
        if (record >= 0) RecordHalf4[record] = (short)(frames / 2);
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
        RecordHalf4[record] = 0; RecordHalf6[record] = 0; RecordHalf8[record] = 0;
    }

    /// <summary>
    /// A plain toggle with cleared parameters (slot 115, 5 sites): a running task stops; otherwise the first free
    /// record starts it with +4 and +6 cleared.
    /// </summary>
    public void ToggleClearedTask(int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0) { RecordHalf4[record] = 0; RecordHalf6[record] = 0; }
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
        if (record >= 0) { RecordHalf4[record] = 0; RecordHalf6[record] = 0; RecordHalf8[record] = 0; }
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
            body.Entry49 = 0; body.Entry4A = 0; body.Entry59 = 0;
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
        if (FindTask(task) is var running and >= 0) { RecordHalf4[running] = 1; return; }
        int record = StartTask(task);
        if (record >= 0) { RecordHalf4[record] = 0; RecordHalf6[record] = 0; RecordHalf8[record] = 0; }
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
        body.Entry49 = 0; body.Entry4A = 0;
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
