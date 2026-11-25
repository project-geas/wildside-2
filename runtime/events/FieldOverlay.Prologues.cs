// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>The prologue slots' routines' own state: slot 1 (Lilka's), slot 24 (Brad's) and slot 70 (Ashley's).
/// Established by reading the routines' code (the user's allowed last resort) and written independently.</summary>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The globals slot 24's angle task routine (0xba41bdc7fecafeab) leaves for its task: the angle of render point B
    /// seen from point A in the y–z plane (slot +0xF164: atan2(-(B.y - A.y), B.z - A.z), 4096 a turn, 0..4095), two
    /// words it clears (+0xF168, +0xF16C) and the distance between the points in that plane (+0xF170).
    /// </summary>
    public int Slot24Angle, Slot24WordF168, Slot24WordF16C, Slot24Distance;

    /// <summary>
    /// Slot 24's angle task routine: starts <paramref name="task"/> in the first free record with its record word +0x02
    /// set to 1, and measures render point A to point B for it (<see cref="Slot24Angle"/>, <see cref="Slot24Distance"/>).
    /// With no free record it does nothing.
    /// </summary>
    public void StartSlot24AngleTask(FieldWorld world, int task)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 1] = 1;
        int dy = world.RenderPointBY - world.RenderPointAY, dz = world.RenderPointBZ - world.RenderPointAZ;
        Slot24Angle = (short)(FieldWorld.Atan2(-dy, dz) & 0xFFF);
        Slot24WordF168 = 0; Slot24WordF16C = 0;
        Slot24Distance = (int)Math.Sqrt((double)dy * dy + (double)dz * dz);
    }

    /// <summary>
    /// Slot 1's actor 85 toggle(task) (2 sites): stops the task if a record runs it. Otherwise it starts the task in the
    /// first free record with its record word +0x04 cleared, clears var[0], sets the model scale of actor 85 to 5120 on
    /// each axis (1.25) and clears its +0x4A. With no free record retail writes past its record table; here nothing
    /// happens then.
    /// </summary>
    public void ToggleSlot1Actor85(FieldWorld world, int task)
    {
        if (FindTask((short)task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0;
        world.Variables[0] = 0;
        var actor = world.Actor(85);
        actor.ScaleX = actor.ScaleY = actor.ScaleZ = 5120;
        actor.Word4A = 0;
    }

    /// <summary>Slot 70's 64 eight-byte entries at slot +0xB080 (four halfwords each) that its task start clears for the task.</summary>
    public readonly short[,] Slot70Entries = new short[64, 4];

    /// <summary>Slot 70's task start(task): starts the task in the first free record and, when one was free, clears
    /// <see cref="Slot70Entries"/>.</summary>
    public void StartSlot70Task(int task)
    {
        if (StartTask(task) < 0) return;
        Array.Clear(Slot70Entries);
    }
}
