// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 slot-specific scene routines (fingerprints that are 1 mod 5) and the overlay state they fill. Each was
/// established by reading the routine's code in the installed slot (the user's allowed last resort) and is written
/// independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 30 -------------------------------------------------------------------------------------------------------

    /// <summary>One of slot 30's eight 12-byte ray entries (overlay globals) its task 12 launcher sets: +0, +2, +4, +6, +8.</summary>
    public sealed class Slot30Ray
    {
        public short Length, Angle, Word4, Word6, Word8;
    }

    public readonly Slot30Ray[] Slot30Rays = [new(), new(), new(), new(), new(), new(), new(), new()];

    /// <summary>
    /// Slot 30 rays_toggle(task) (0x10710952aa20995b): stops the task when it runs. Otherwise it starts the task in the
    /// first free record with the halfwords at +0x04, +0x06 and +0x08 cleared and +0x0E = random(128) + 15, and sets
    /// every ray: length random(64) + 20, angle 512·i, then 128, 64 and 186. The retail routine writes past the records
    /// when none is free; here no record is written then, but the rays are.
    /// </summary>
    public void ToggleSlot30Rays(FieldWorld world, int task)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record >= 0)
        {
            RecordWords[record, 2] = RecordWords[record, 3] = RecordWords[record, 4] = 0;
            RecordWords[record, 7] = (short)(world.NextRandom(128) + 15);
        }
        for (int i = 0; i < Slot30Rays.Length; i++)
        {
            var ray = Slot30Rays[i];
            ray.Length = (short)(world.NextRandom(64) + 20);
            ray.Angle = (short)(i << 9);
            ray.Word4 = 128; ray.Word6 = 64; ray.Word8 = 186;
        }
    }

    /// <summary>
    /// Slot 30 scene_step(n) (0x22304dba48a7b803), 18 sites: a switch on n (1..18; others do nothing).
    /// <list type="bullet">
    /// <item>1 and 9: actor.ring_task(17, 50) (<see cref="StartRing"/>);</item>
    /// <item>3: unless flag 190 is set, <see cref="ToggleSlot30Rays"/>(12); actor 72's y becomes -55296 when flag 89 is
    /// set, -32768 otherwise; then when flag 92 is clear actor 76's entry +0x1E is cleared, and when it is set and flag 94
    /// too, actor 76 is placed at (32768, -36864, 202752) and turned to (128, 0, 128)
    /// (<see cref="FieldActor.SetRotation"/>);</item>
    /// <item>5: when flag 92 is set, actor 77's entry +0x1E is cleared;</item>
    /// <item>18: when flag 99 is set, actor 84's y becomes -8192, its x falls by 8192 and its z rises by 16384, and actor
    /// 85's z rises by 40960;</item>
    /// <item>4, 6 and 9 also test flags 93, 90 and 91 and look actors 68 to 71 up, which changes nothing. The other
    /// values have no case.</item>
    /// </list>
    /// </summary>
    public void Slot30SceneStep(FieldWorld world, int step)
    {
        switch (step)
        {
            case 1: case 9:
                StartRing(world, 17, 50);
                break;
            case 3:
                if (world.Flags[190] == 0) ToggleSlot30Rays(world, 12);
                world.Actor(72).Position.Y = world.Flags[89] != 0 ? -55296 : -32768;
                if (world.Flags[92] == 0) world.Actor(76).Word1E = 0;
                else if (world.Flags[94] != 0)
                {
                    var actor = world.Actor(76);
                    actor.Position.Set(0x8000, -36864, 0x31800);
                    actor.SetRotation(128, 0, 128);
                }
                break;
            case 5:
                if (world.Flags[92] != 0) world.Actor(77).Word1E = 0;
                break;
            case 18:
                if (world.Flags[99] != 0)
                {
                    var first = world.Actor(84);
                    first.Position.Y = -8192; first.Position.X -= 8192; first.Position.Z += 16384;
                    world.Actor(85).Position.Z += 0xA000;
                }
                break;
        }
    }
}
