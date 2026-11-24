// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One puff of a dust trail a task handler draws this frame: centred on the field point (X, Y, Z) in whole field units
/// (before projection), with <see cref="Life"/> 0..4096. The retail handler projects the point with the camera's
/// transform and draws a semi-transparent textured quad (primitive 0x2E, texture page 47, colour table 0x7A83, texture
/// rectangle (0, 72)–(32, 104)) of width and height 0xC000 / depth plus 0 or 1 at random, centred on the projected point,
/// with the colour (red 3v / 128, green and blue v / 64) for v = 4096 - <see cref="Life"/>. The field scene owns the
/// projection and the texture page, so it draws this from the point.
/// </summary>
public sealed record TaskDustPuff(int X, int Y, int Z, int Life) : TaskDraw;

/// <summary>
/// Slot 70's dust trail behind the truck in the opening (the truck's exterior drive, footage 182.8–203.6 s). Established
/// by reading the launcher (0x8014A814, fingerprint f83fa9e431b7e472) and its handler (0x8014A894, fingerprint
/// 2fccfbb00c87c213) as the user's allowed last resort, because no data or footage can give a particle system's rules;
/// written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>The trail's puffs (256 entries of 12 bytes in the overlay).</summary>
    public const int DustPuffs = 256;
    /// <summary>The six emitters' table in slot 70's image (offset of absolute 0x8014F074): x, y, z and a side, s16 each.</summary>
    public const int DustEmitterTable = 0xA074;
    public const int DustEmitters = 6;

    /// <summary>The actor the trail follows (an overlay global the launcher stores).</summary>
    public int DustActor;
    /// <summary>Per puff: its emitter's side (0 when the entry is free), life 0..4096 and offset from the actor in whole units.</summary>
    public readonly short[] DustSide = new short[DustPuffs], DustLife = new short[DustPuffs],
        DustX = new short[DustPuffs], DustY = new short[DustPuffs], DustZ = new short[DustPuffs];

    /// <summary>
    /// effect.dust_trail(task, actor): toggles the task; starting it stores the actor and frees every puff. Slot 70
    /// starts it as the truck drives off (+0x017F1, task 18, actor 17) and toggles it off before the interior (+0x01845).
    /// </summary>
    public void ToggleDustTrail(int task, int actor)
    {
        if (ToggleTask(task) < 0) return;
        DustActor = actor;
        Array.Clear(DustSide);
    }

    /// <summary>
    /// The trail's handler, every frame: each emitter, with a chance of 69 in 100 (a random number modulo 100 of 31 or
    /// more), starts a puff in the first free entry at its own offset with life 0 and its side. Then every puff in use
    /// is drawn (<see cref="TaskDustPuff"/>) at the actor's position (whole units, rounded toward zero) plus its offset,
    /// and is freed once its life has reached 4096 (life clamped to 0..4096 first); its life then grows by 128, its x
    /// falls by 8 and its z moves by -3 plus a random 0..6. The retail random generator is not reproduced
    /// (<see cref="FieldWorld.NextRandom"/>).
    /// </summary>
    [FieldTaskHandler("effect.dust_trail", 0x2fccfbb00c87c213ul)]
    internal bool DustTrailHandler(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the dust trail runs outside RunTasks");
        var actor = world.Actor(DustActor);
        var table = slot.Image.Span[DustEmitterTable..];
        for (int emitter = 0; emitter < DustEmitters; emitter++)
        {
            if (world.NextRandom(100) < 31) continue;
            int free = Array.IndexOf(DustSide, (short)0);
            if (free < 0) continue;
            var entry = table[(emitter * 8)..];
            DustSide[free] = BinaryPrimitives.ReadInt16LittleEndian(entry[6..]);
            DustLife[free] = 0;
            DustX[free] = BinaryPrimitives.ReadInt16LittleEndian(entry);
            DustY[free] = BinaryPrimitives.ReadInt16LittleEndian(entry[2..]);
            DustZ[free] = BinaryPrimitives.ReadInt16LittleEndian(entry[4..]);
        }
        for (int puff = 0; puff < DustPuffs; puff++)
        {
            if (DustSide[puff] == 0) continue;
            short life = Math.Clamp(DustLife[puff], (short)0, (short)4096);
            DustLife[puff] = life;
            if (life == 4096) DustSide[puff] = 0;
            Draws.Add(new TaskDustPuff((short)(DustX[puff] + actor.Position.X / 256), (short)(DustY[puff] + actor.Position.Y / 256),
                (short)(DustZ[puff] + actor.Position.Z / 256), life));
            DustLife[puff] = (short)(life + 128);
            DustX[puff] -= 8;
            DustZ[puff] = (short)(DustZ[puff] - 3 + world.NextRandom(7));
        }
        return true;
    }
}
