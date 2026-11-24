// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The state an STGEVT slot keeps in its own image while it is loaded: each slot is an overlay with its own copy of
/// these variables, initialised by the slot's data when it is loaded. Loading a slot replaces
/// <see cref="FieldWorld.Overlay"/> with a new instance.
/// </summary>
/// <remarks>
/// Established from the native routines' code (the user's allowed last resort). The initial values (11 and 3) are the
/// slot data's own: the same in every slot that has the routine (117 and 28 slots).
/// </remarks>
public sealed partial class FieldOverlay
{
    // ---- var_push / var_pop -------------------------------------------------------------------------------------------

    /// <summary>The free count of the value stack: 11 when empty, 0 when full.</summary>
    public short ValueStackFree = ValueStackDepth;
    /// <summary>The value stack; entries 1..11 are used, the top at <see cref="ValueStackFree"/> + 1.</summary>
    public readonly short[] ValueStack = new short[ValueStackDepth + 1];
    public const short ValueStackDepth = 11;

    /// <summary>var_push(i): unless the stack is full, stores the low 16 bits of <paramref name="value"/> (var[i]) on it.</summary>
    public void Push(int value)
    {
        if (ValueStackFree == 0) return;
        ValueStack[ValueStackFree] = (short)value;
        ValueStackFree--;
    }

    /// <summary>
    /// var_pop(): the top value, sign-extended from 16 bits. On an empty stack the routine returns its free count, 11,
    /// and changes nothing.
    /// </summary>
    public int Pop()
    {
        if (ValueStackFree == ValueStackDepth) return ValueStackDepth;
        ValueStackFree++;
        return ValueStack[ValueStackFree];
    }

    // ---- cam_push_angles / cam_pop_angles -----------------------------------------------------------------------------

    /// <summary>The free count of the camera angle stack: 3 when empty, 0 when full.</summary>
    public short AngleStackFree = AngleStackDepth;
    public const short AngleStackDepth = 3;
    /// <summary>Saved pitch, yaw (rounded to an eighth of a turn) and distance targets; entries 1..3 are used.</summary>
    public readonly short[] SavedPitch = new short[AngleStackDepth + 1], SavedYaw = new short[AngleStackDepth + 1], SavedDistance = new short[AngleStackDepth + 1];

    /// <summary>
    /// cam_push_angles(): unless the stack is full, saves the camera's pitch target, its yaw target rounded toward zero
    /// to an eighth of a turn, and its distance target.
    /// </summary>
    public void PushAngles(FieldCamera camera)
    {
        if (AngleStackFree == 0) return;
        SavedPitch[AngleStackFree] = camera.PitchTarget;
        SavedYaw[AngleStackFree] = (short)FieldCamera.EighthTurn(camera.YawTarget);
        SavedDistance[AngleStackFree] = camera.DistanceTarget;
        AngleStackFree--;
    }

    /// <summary>
    /// cam_pop_angles(flags): unless the stack is empty, restores the saved pitch, yaw and distance as the camera's
    /// targets, and as its applied values too unless <paramref name="flags"/> has <see cref="FieldCamera.TargetOnly"/>.
    /// </summary>
    public void PopAngles(FieldCamera camera, int flags)
    {
        if (AngleStackFree == AngleStackDepth) return;
        AngleStackFree++;
        camera.PitchTarget = SavedPitch[AngleStackFree];
        camera.YawTarget = SavedYaw[AngleStackFree];
        camera.DistanceTarget = SavedDistance[AngleStackFree];
        if ((flags & FieldCamera.TargetOnly) != 0) return;
        camera.PitchApplied = SavedPitch[AngleStackFree];
        camera.YawApplied = SavedYaw[AngleStackFree];
        camera.DistanceApplied = SavedDistance[AngleStackFree];
    }

    // ---- overlay bits -------------------------------------------------------------------------------------------------

    /// <summary>
    /// A 32-bit word of completion bits. Scripts wait on bits 0 and 1 (slot 2 +0x0112F: <c>while !bit(0) wait</c>), and
    /// camera task routines set them (cam_rotate_speed uses the setter helper). The value at load is not established:
    /// the word lies past the slot's valid data, so it is taken as 0.
    /// </summary>
    public uint Bits;

    /// <summary>overlay_bit_test(n): 1 when bit n (mod 32) of <see cref="Bits"/> is set, otherwise 0.</summary>
    public int Bit(int index) => (Bits & (1u << (index & 31))) != 0 ? 1 : 0;

    // ---- tasks --------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The ids of the slot's 32 task records (16 bytes each, id at +0x00; 0 is free). Every frame each running record
    /// runs the slot's task handler its id selects (<see cref="RunTasks"/>).
    /// </summary>
    public readonly short[] Tasks = new short[TaskCount];
    public const int TaskCount = 32;

    /// <summary>
    /// The rest of each 16-byte record, the one owner of its contents after the id: <c>RecordWords[record, n]</c> is the
    /// halfword at +2·n (n = 1..7; index 0 is unused because the id lives in <see cref="Tasks"/>). Launchers fill them
    /// for handlers that read their own record; every handler reads its parameters here (the shake's steps at +0x04 and
    /// +0x06, cam_move_frames' frame counter at +0x04, cam_rotate_frames' at +0x0C, …), and none keeps a copy.
    /// </summary>
    public readonly short[,] RecordWords = new short[TaskCount, 8];

    /// <summary>The first record whose id equals <paramref name="id"/> (compared as 32-bit after sign extension), or -1.</summary>
    public int FindTask(int id) => Array.FindIndex(Tasks, task => task == id);

    /// <summary>task_stop(id): frees the record running <paramref name="id"/>, if any. A 0 id finds and "frees" a free record.</summary>
    public void StopTask(int id)
    {
        int record = FindTask(id);
        if (record >= 0) Tasks[record] = 0;
    }

    /// <summary>
    /// task_toggle(id): stops the record running <paramref name="id"/> if there is one; otherwise starts it in the first
    /// free record (none free: nothing). Returns the record started, or -1.
    /// </summary>
    public int ToggleTask(int id)
    {
        int record = FindTask(id);
        if (record >= 0) { Tasks[record] = 0; return -1; }
        record = FindTask(0);
        if (record >= 0) Tasks[record] = (short)id;
        return record;
    }

    /// <summary>
    /// The start most launchers code with a seed for the task's own record: starts <paramref name="id"/> in the first
    /// free record (no check that it already runs) and, when one was free, writes <paramref name="seed"/> into its
    /// halfwords from +0x04 on, in order (<see cref="RecordWords"/>). Returns the record, or -1 when none was free;
    /// some retail copies then still write the seed through a null record pointer, which is not modelled.
    /// </summary>
    /// <remarks>Each launcher that is this routine with its own constants or arguments (read in its code, the user's
    /// allowed last resort) is bound to it with its seed; the binding's doc names the launcher.</remarks>
    public int StartSeeded(int id, params ReadOnlySpan<short> seed)
    {
        int record = StartTask(id);
        if (record >= 0) Seed(record, seed);
        return record;
    }

    /// <summary>
    /// <see cref="ToggleTask"/> with a seed: stops the record running <paramref name="id"/> if there is one; otherwise
    /// starts it in the first free record and writes <paramref name="seed"/> into its halfwords from +0x04 on. Returns
    /// the record started, or -1.
    /// </summary>
    public int ToggleSeeded(int id, params ReadOnlySpan<short> seed)
    {
        int record = ToggleTask(id);
        if (record >= 0) Seed(record, seed);
        return record;
    }

    private void Seed(int record, ReadOnlySpan<short> seed)
    {
        for (int i = 0; i < seed.Length; i++) RecordWords[record, 2 + i] = seed[i];
    }

    // ---- cam_track_actor ----------------------------------------------------------------------------------------------

    /// <summary>The actor and offsets (script units, 16 bits each) cam_track_actor stores for its task.</summary>
    public short TrackActor, TrackX, TrackY, TrackZ;

    /// <summary>
    /// cam_track_actor(task, actor, dx, dy, dz): toggles the task; when it starts, stores the actor and offsets the
    /// task's handler follows. Stopping leaves them.
    /// </summary>
    public void TrackCamera(int task, int actor, int x, int y, int z)
    {
        if (ToggleTask(task) < 0) return;
        TrackActor = (short)actor; TrackX = (short)x; TrackY = (short)y; TrackZ = (short)z;
    }

    /// <summary>
    /// One frame of the cam_track_actor task's handler (read from its code): cam_focus_actor on the stored actor and
    /// offsets with <see cref="FieldCamera.TargetOnly"/>, so the camera eases after the actor.
    /// </summary>
    public void TrackStep(FieldWorld world) => world.FocusCamera(TrackActor, FieldCamera.TargetOnly, TrackX, TrackY, TrackZ);
}

public sealed partial class FieldWorld
{
    /// <summary>The loaded slot's own state. Loading a slot replaces it with a new instance.</summary>
    public FieldOverlay Overlay = new();
}
