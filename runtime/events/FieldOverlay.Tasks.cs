// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Reflection;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Marks the one <see cref="FieldOverlay"/> method that runs one frame of a task handler: an instance method
/// <c>bool X(FieldWorld world, int record)</c> that returns false when the handler ended its own task. The handler is
/// identified like a native routine, by the <see cref="EventSlot.NativeFingerprint"/> of the code a task id selects
/// (<see cref="EventSlot.TaskHandler"/>); a fingerprint bound twice is rejected.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class FieldTaskHandlerAttribute(string name, params ulong[] fingerprints) : Attribute
{
    public string Name { get; } = name;
    public ulong[] Fingerprints { get; } = fingerprints;
}

/// <summary>
/// The per-frame task runner over <see cref="Tasks"/>.
/// </summary>
/// <remarks>
/// <para>Established from the overlay's entry dispatcher and the launchers (read as the user's allowed last resort; see
/// <see cref="EventSlot.TaskHandlers"/>): every frame each record whose id is not 0 runs the handler
/// <c>handler[|id| - 1]</c> of the slot's table with the record, in record order. A handler ends its task by writing 0
/// into the record's id. A handler's parameters are the rest of its record and the overlay globals its launcher fills;
/// here they are typed members of this class next to the handler that reads them.</para>
/// <para>A running id whose handler has no behaviour yet, or that selects no handler, is a fault naming the slot, the
/// record, the id and the handler's fingerprint.</para>
/// </remarks>
public sealed partial class FieldOverlay
{
    private delegate bool TaskStep(FieldOverlay overlay, FieldWorld world, int record);

    private static readonly (Dictionary<ulong, TaskStep> Steps, Dictionary<ulong, string> Names) Handlers = RegisterHandlers(
        typeof(FieldOverlay).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));

    /// <summary>Collects every <see cref="FieldTaskHandlerAttribute"/> method; a fingerprint bound twice or a wrong shape is rejected.</summary>
    private static (Dictionary<ulong, TaskStep> Steps, Dictionary<ulong, string> Names) RegisterHandlers(IEnumerable<MethodInfo> methods)
    {
        var steps = new Dictionary<ulong, TaskStep>();
        var names = new Dictionary<ulong, string>();
        var owners = new Dictionary<ulong, MethodInfo>();
        foreach (var method in methods)
        {
            if (method.GetCustomAttribute<FieldTaskHandlerAttribute>() is not { } handler) continue;
            var parameters = method.GetParameters();
            if (method.IsStatic || method.ReturnType != typeof(bool) || parameters.Length != 2
                || parameters[0].ParameterType != typeof(FieldWorld) || parameters[1].ParameterType != typeof(int))
                throw new InvalidOperationException($"Task handler {method.Name} must be an instance method bool (FieldWorld, int).");
            if (handler.Fingerprints.Length == 0) throw new InvalidOperationException($"Task handler {method.Name} lists no fingerprint.");
            var step = method.CreateDelegate<TaskStep>();
            foreach (ulong fingerprint in handler.Fingerprints)
            {
                if (owners.TryGetValue(fingerprint, out var previous))
                    throw new InvalidOperationException($"Task handler fingerprint {fingerprint:x16} is bound twice: {previous.Name} and {method.Name}.");
                owners.Add(fingerprint, method); steps.Add(fingerprint, step); names.Add(fingerprint, handler.Name);
            }
        }
        return (steps, names);
    }

    /// <summary>The task behaviour bound to a handler fingerprint, or null.</summary>
    public static string? TaskHandlerName(ulong fingerprint) => Handlers.Names.GetValueOrDefault(fingerprint);

    /// <summary>The handler fingerprint a task id selects in <paramref name="slot"/>, or null when it selects none.</summary>
    public static ulong? TaskHandlerFingerprint(EventSlot slot, int id) => slot.TaskHandler(id) is { } handler ? slot.NativeFingerprint(handler) : null;

    /// <summary>
    /// One frame of the slot's tasks: clears <see cref="Draws"/>, then each running record, in order, runs the handler
    /// its id selects in <paramref name="slot"/> (the slot this overlay belongs to). The field scene calls it once per
    /// frame, after the event programs and before it draws (the frame's order is documented with <see cref="Draws"/>).
    /// </summary>
    public void RunTasks(FieldWorld world, EventSlot slot)
    {
        Draws.Clear();
        RunningSlot = slot;
        for (int record = 0; record < TaskCount; record++)
        {
            short id = Tasks[record];
            if (id == 0) continue;
            ulong? fingerprint = TaskHandlerFingerprint(slot, id);
            if (fingerprint is not { } known || !Handlers.Steps.TryGetValue(known, out var step))
                throw new InvalidOperationException($"STGEVT slot {slot.Index} task record {record} (id {id}) runs handler " +
                    $"{(fingerprint is { } f ? f.ToString("x16") : "(none)")} at {slot.TaskHandler(id):X8}, which has no behaviour.");
            bool running = step(this, world, record);
            if (Tasks[record] == id)
            {
                // The handler ended the task: the record is freed and the bit its launcher set goes with it.
                if (!running) EndTask(record);
            }
            else if (Tasks[record] == 0)
            {
                // The task ended itself (its own handler cleared the record): its bit goes with it too.
                EndTask(record);
            }
        }
        RunObjects(world, slot);
    }

    /// <summary>
    /// The objects' handlers, after the tasks: every object of the actor table (an entry placed from a record of kind bit
    /// 7) that is active (<see cref="FieldActor.Word1E"/> not 0) and whose record's +0x08 has bit 0x40 runs the handler
    /// its low four bits select in the slot's handler table, the same table the task ids index, with the actor's table
    /// index in place of a task record (its return value is not used). Read from the handlers' code (the user's allowed
    /// last resort): slot 23's handler 5 serves exactly the actors 104, 106, 108 and 110, whose records hold +0x08 =
    /// 0x45, and takes the actor's entry; it ends by clearing the entry's +0x1E, after which retail no longer runs it (it
    /// would otherwise clear var[0] every frame). The executable's own loop over the objects was not read; that it runs
    /// after the tasks is an assumption.
    /// </summary>
    private void RunObjects(FieldWorld world, EventSlot slot)
    {
        for (int index = 0; index < world.Actors.Count; index++)
        {
            var actor = world.Actors[index];
            if (actor.Word1E == 0 || actor.Id >= slot.Records.Length || ReferenceEquals(actor, world.Leader)) continue;
            var record = slot.Records[actor.Id];
            if ((record.Kind & 0x80) == 0 || (record.Flags & 0x40) == 0) continue;
            int id = record.Flags & 0x0F;
            ulong? fingerprint = TaskHandlerFingerprint(slot, id);
            if (fingerprint is not { } known || !Handlers.Steps.TryGetValue(known, out var step))
                throw new InvalidOperationException($"STGEVT slot {slot.Index} object {actor.Id} (record +0x08 0x{record.Flags:x2}) runs handler " +
                    $"{(fingerprint is { } f ? f.ToString("x16") : "(none)")} at {slot.TaskHandler(id):X8}, which has no behaviour.");
            step(this, world, index);
        }
    }

    /// <summary>
    /// The completion bit each task record's launcher set (0 when it set none): the task's own ending clears it, as
    /// the retail's handlers do (the level task's bit 1 is cleared when the level arrives, and the scripts that wait
    /// for that bit - slot 7's caption waits for it to clear - go on then).
    /// </summary>
    public readonly byte[] TaskBits = new byte[TaskCount];

    /// <summary>Starts <paramref name="id"/> in the first free record, as every launcher's allocate scan does; -1 when none is free.</summary>
    public int StartTask(int id)
    {
        int record = FindTask(0);
        if (record >= 0) Tasks[record] = (short)id;
        return record;
    }

    /// <summary>Frees a task record and clears the completion bit its launcher set, as the retail's ending does.</summary>
    internal void EndTask(int record)
    {
        Tasks[record] = 0;
        if (TaskBits[record] == 0) return;
        ClearBit(TaskBits[record]);
        TaskBits[record] = 0;
    }

    /// <summary>Sets completion bit <paramref name="bit"/> of <see cref="Bits"/>, as the launchers' setter helper does.</summary>
    public void SetBit(int bit) => Bits |= 1u << (bit & 31);

    /// <summary>Clears completion bit <paramref name="bit"/>, as the handlers' clearing helper does.</summary>
    public void ClearBit(int bit) => Bits &= ~(1u << (bit & 31));

    // ---- camera.track_actor --------------------------------------------------------------------------------------------

    /// <summary>The cam_track_actor handler: <see cref="TrackStep"/> every frame; the task runs until it is stopped.</summary>
    [FieldTaskHandler("camera.track_actor", 0x29b2fb6e2ddcd027ul)]
    internal bool CameraTrackHandler(FieldWorld world, int record) { TrackStep(world); return true; }

    // ---- camera.track_actor_simple (C0042) -----------------------------------------------------------------------------

    /// <summary>The actor cam_track_actor_simple stores for its task (an overlay global of its own).</summary>
    public int SimpleTrackActor;

    /// <summary>
    /// cam_track_actor_simple(task, actor), 62 reached sites: toggles the task; starting stores the actor. Stopping
    /// leaves it.
    /// </summary>
    public void TrackCameraSimply(int task, int actor)
    {
        if (ToggleTask(task) >= 0) SimpleTrackActor = actor;
    }

    /// <summary>Its handler: cam_focus_actor on the stored actor with no offset and <see cref="FieldCamera.TargetOnly"/>.</summary>
    [FieldTaskHandler("camera.track_actor_simple", 0xb0e5c25d0f1ed0bdul)]
    internal bool CameraTrackSimpleHandler(FieldWorld world, int record)
    {
        world.FocusCamera(SimpleTrackActor, FieldCamera.TargetOnly, 0, 0, 0);
        return true;
    }
}
