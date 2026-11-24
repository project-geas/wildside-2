// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The task launchers many slots share (by fingerprint) and the per-task-id words they pass to their handlers, with the
/// small launchers and resets that fill only task records. Every behaviour was established by reading the routine's
/// code (the user's allowed last resort; local disassembly of the installed slots) and is written independently.
/// Fingerprints are those of <see cref="EventSlot.NativeFingerprint"/>.
/// </summary>
/// <remarks>
/// <para><b>Per-task words.</b> Many slots pair a small launcher with the handler of the task it starts and pass one
/// or two overlay words between them. Each pair links its own words, so a launcher fingerprint shared by several pairs
/// writes different memory in each; the task id is what selects the pair, so those words are kept per task id here
/// (<see cref="TaskValue"/>, <see cref="TaskCount2"/>, <see cref="TaskLatch"/>). Where two launchers of one slot share
/// a word (slot 17's tasks 18 and 19 both write one value word), keeping it per id differs from retail only while both
/// tasks run at once. These words have no other owner: the slot-specific launchers that latch a task the shared
/// task_stop_unlatch clears (slot 19's angle routine, slot 40's C0236, both called with the unlatching id) use
/// <see cref="TaskLatch"/> too, and a word a slot-specific routine shares with one launcher of another id (slot 81's
/// counter) is that slot's named word instead.</para>
/// </remarks>
public sealed partial class FieldOverlay
{
    // ---- the light object's progress (slots 56, 57, 58, 59, 65) ------------------------------------------------------

    /// <summary>
    /// The overlay word slot 56 keeps at 0x801520E4 (slot 57 at 0x801530D0, and one each in slots 58, 59 and 65): an
    /// object step routine of the slot raises it by 128 a frame, held to 0..4096, and slot 56's task 9 writes it (with
    /// bit 28 set) into its object. The clear routine (0x6cf7d3d420a74437, 5 sites, no arguments) sets it to 0.
    /// </summary>
    public int ObjectProgress;

    // ---- slots 47 and 60: toggle with a value and its counter (0xae1d38cdb7641532) ----------------------------------

    /// <summary>
    /// task_toggle_value_counted(id, value) (slots 47 and 60, 3 sites, (8, 20) and (7, 27)): stops the id if it runs;
    /// otherwise, when a record is free, starts it and sets per-id value word to the value and its counter
    /// word to 0 (<see cref="TaskValue"/>, <see cref="TaskCount2"/>: the two overlay words after each other in retail).
    /// </summary>
    public void ToggleWithValueCounted(int id, int value)
    {
        if (FindTask(id) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(id) < 0) return;
        TaskValue[IdIndex(id)] = value;
        TaskCount2[IdIndex(id)] = 0;
    }

    // ---- slot 7 and eight more: a list of three values (C 0x178b255ed025c0b4) -----------------------------------------

    /// <summary>Three 4-byte entries (value, a cleared halfword); -1 marks a free entry.</summary>
    public readonly (short Value, short Count)[] ValueList = new (short, short)[3];

    /// <summary>
    /// list_add(task, value), 10 sites in 9 slots: when the task is not running and a record is free it starts and
    /// marks the three entries free; then (running or not) the first free entry takes the value with its count 0.
    /// </summary>
    public void AddToValueList(int task, int value)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            for (int i = 0; i < ValueList.Length; i++) ValueList[i].Value = -1;
        int free = Array.FindIndex(ValueList, entry => entry.Value == -1);
        if (free >= 0) ValueList[free] = ((short)value, 0);
    }

    /// <summary>The s16 at <paramref name="index"/> halfwords into the data a script address (expression 0x15) names in <paramref name="slot"/>.</summary>
    internal static short DataHalfOf(EventSlot slot, int address, int index)
    {
        int offset = EventSlot.OffsetOf((ushort)address) + 2 * index;
        if (offset < EventSlot.ScriptStart || offset + 2 > slot.ValidLength)
            throw new InvalidOperationException($"data at {address:X4}+{2 * index} lies outside slot {slot.Index}'s valid image");
        return BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[offset..]);
    }

    // ---- an empty routine and task handler (C 0x4be1343fa7a2ff4c) -----------------------------------------------------

    /// <summary>
    /// A routine whose code is a bare return (slot 26 and others). As a task handler it keeps its record running and
    /// does nothing each frame (11 handler table entries).
    /// </summary>
    [FieldTaskHandler("overlay.idle", 0x4be1343fa7a2ff4cul)]
    internal bool IdleHandler(FieldWorld world, int record) => true;

    /// <summary>The largest task id a handler table holds (the retail tables have at most 45 entries).</summary>
    public const int TaskIdLimit = 64;

    /// <summary>The value word a value launcher stores for the handler of task |id|.</summary>
    public readonly int[] TaskValue = new int[TaskIdLimit];
    /// <summary>A second value word a launcher stores for the handler of task |id|.</summary>
    public readonly int[] TaskValue2 = new int[TaskIdLimit];
    /// <summary>The frame counter word a value launcher clears for the handler of task |id|.</summary>
    public readonly int[] TaskCount2 = new int[TaskIdLimit];
    /// <summary>The "started" word a latching launcher sets for task |id| and the unlatching stop clears.</summary>
    public readonly short[] TaskLatch = new short[TaskIdLimit];

    private static int IdIndex(int id)
    {
        int index = Math.Abs(id);
        if (index >= TaskIdLimit) throw new InvalidOperationException($"task id {id} is outside the {TaskIdLimit} ids a handler table can hold.");
        return index;
    }

    /// <summary>
    /// The PlayStation sine service (service-table entry 0x04) in 4096ths, for an angle in 4096ths of a turn. The
    /// retail table's exact rounding is not reproduced: the sine is computed and rounded. It is the one sine of the event
    /// code: every handler, launcher and the camera's eased move use it (and <see cref="Cosine"/>).
    /// </summary>
    public static int Sine(int angle) => (int)Math.Round(Math.Sin((angle & 4095) * Math.PI / 2048) * 4096);
    /// <summary>The cosine service (entry 0x08); see <see cref="Sine"/>.</summary>
    public static int Cosine(int angle) => (int)Math.Round(Math.Cos((angle & 4095) * Math.PI / 2048) * 4096);

    // ---- generic launchers ---------------------------------------------------------------------------------------------

    /// <summary>
    /// task_start_value(id, value) (0xc1c67c30bfdd83f0): starts the id in the first free record (no check that it runs);
    /// when a record was free, the task's value word becomes <paramref name="value"/> and its counter 0.
    /// </summary>
    public void StartWithValue(int id, int value)
    {
        if (StartTask(id) < 0) return;
        TaskValue[IdIndex(id)] = value;
        TaskCount2[IdIndex(id)] = 0;
    }

    /// <summary>
    /// task_toggle_value(id, value) (0x05aae2d7fdb72d2c): stops the id if it runs; otherwise starts it in the first free
    /// record and, when one was free, stores the value word.
    /// </summary>
    public void ToggleWithValue(int id, int value)
    {
        int running = FindTask(id);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(id) >= 0) TaskValue[IdIndex(id)] = value;
    }

    /// <summary>
    /// task_stop_unlatch(id) (0xa7216d4111d6d693): when the id runs, frees its record and clears its latch word, which a
    /// sibling launcher sets when it starts the task (slot 19 +0x8014C7D0 starts task 7 only while the word is 0 and
    /// then sets it). A task that does not run is left alone.
    /// </summary>
    public void StopAndUnlatch(int id)
    {
        int running = FindTask(id);
        if (running < 0) return;
        Tasks[running] = 0;
        TaskLatch[IdIndex(id)] = 0;
    }

    // ---- more record and latch launchers -------------------------------------------------------------------------------

    /// <summary>
    /// task_start_latched(id, a, b, c) (0x8379ad9ae27fdfab, slots 26, 80, 83 and 118): only while the task's latch is
    /// clear: starts it in the first free record (and, if one was free, sets the latch); stores a and b (16 bits) as the
    /// task's value words and, in the record, c at +0x04 and 0 at +0x06. Script context: (2, 99, 100, 1), (2, 32, 33, 1).
    /// </summary>
    public void StartLatched(int id, int a, int b, int c)
    {
        int index = IdIndex(id);
        if (TaskLatch[index] != 0) return;
        int record = StartTask(id);
        if (record >= 0) TaskLatch[index] = 1;
        TaskValue[index] = (short)a; TaskValue2[index] = (short)b;
        if (record < 0) return;
        RecordWords[record, 2] = (short)c; RecordWords[record, 3] = 0;
    }

    /// <summary>
    /// task_start_latched_clear(id) (0xc4688c550ef369f4, slot 81, task 4): only while the task's latch is clear: starts
    /// it in the first free record (if one was free, sets the latch), clears <see cref="Slot81Counter"/> and var[9], and
    /// clears record halfwords +0x04..+0x0A. The routine also keeps a pointer to the record (<see cref="Slot81Record"/>). The
    /// counter is slot 81's halfword 0x8014C72C, which the slot 81 toggle (0x8fc157a63f788f05, called there with task 7)
    /// clears too, so it is that slot's word rather than one of the per-task words.
    /// </summary>
    public void StartLatchedClear(FieldWorld world, int id)
    {
        int index = IdIndex(id);
        if (TaskLatch[index] != 0) return;
        int record = StartTask(id);
        if (record >= 0) TaskLatch[index] = 1;
        Slot81Record = record;
        Slot81Counter = 0;
        world.Variables[9] = 0;
        if (record < 0) return;
        for (int word = 2; word <= 5; word++) RecordWords[record, word] = 0;
    }

    /// <summary>
    /// task_start_counted(id) (0x1d3326f2503e25b1, six launchers in slot 114 for tasks 2, 3, 8, 11, 12 and 14): starts
    /// the id in the first free record (no check that it runs) and, when one was free, clears the counter word. All six
    /// copies, slot 114's start (tasks 13 and 6) and its start_28672 (task 9) store the same word, 0x8014E610 (a
    /// store/load scan of the nine routines), so it is slot 114's one named word <see cref="Slot114WordB"/>, not a
    /// per-task word.
    /// </summary>
    public void StartCounted(int id)
    {
        if (StartTask(id) >= 0) Slot114WordB = 0;
    }

    /// <summary>
    /// task_toggle_values(id, a, b) (0xc39d567f03be85a0, slot 88, task 7): stops the id if it runs; otherwise starts it
    /// and, when a record was free, stores a and b as the task's value words. Script context: a is a script address
    /// (expression 0x15) and b is 0 or 1.
    /// </summary>
    public void ToggleWithValues(int id, int a, int b)
    {
        int running = FindTask(id);
        if (running >= 0) { Tasks[running] = 0; return; }
        if (StartTask(id) < 0) return;
        TaskValue[IdIndex(id)] = a; TaskValue2[IdIndex(id)] = b;
    }

    // ---- small overlay state --------------------------------------------------------------------------------------------

    /// <summary>
    /// The first byte of each of slot 28's three 12-byte entries and the second byte of each of slot 43's fourteen
    /// 22-byte entries, which the two clearing routines zero. What the entries are is not established.
    /// </summary>
    public readonly byte[] EntryBytes12 = new byte[3], EntryBytes22 = new byte[14];

    /// <summary>C0133(task) (15 sites in 5 slots): starts the task in the first free record unless it already runs.</summary>
    public void StartTaskOnce(int task)
    {
        if (FindTask(task) < 0) StartTask(task);
    }
}
