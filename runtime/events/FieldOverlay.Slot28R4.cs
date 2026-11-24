// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R4: slot 28's particle emitter and the box contact test its block routine uses. Established from the
/// routines' code (the user's allowed last resort) and written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// One emitter pattern of slot 28's data (a 12-byte entry of the table at 0x80151844): how many particles it starts
    /// (+0x00) and, for each, a signed (x, y, z) offset in map units from the table of byte triplets at 0x801519E4 that
    /// its +0x08 indexes. The compiler reads the patterns from the installed slot.
    /// </summary>
    public sealed record EmitterPattern(short Count, sbyte[] Offsets);

    /// <summary>
    /// One of slot 28's three 12-byte emitter entries (0x80151F38). Its in-use byte (+0x00) is
    /// <see cref="EntryBytes12"/>, which C0123 also clears; here are +0x01 (a timer-like byte, 6 on start), the
    /// pattern (+0x02), the particle count (+0x04) and the first particle in <see cref="Slot28Particles"/> (+0x08, a
    /// pointer in retail).
    /// </summary>
    public sealed class Slot28Emitter
    {
        public byte Byte1, Pattern;
        public short Count;
        public int First;
    }

    /// <summary>One of the 50 particles of slot 28's pool (24 bytes from 0x80152580): a point in map units and the halfwords and bytes the emitter seeds.</summary>
    public sealed class Slot28Particle
    {
        public short X, Y, Z, Word6, Word8, WordC, WordE, Word10, Word12;
        public byte Byte14, Byte15, Byte16;
    }

    public const int Slot28PoolSize = 50;
    public readonly Slot28Emitter[] Slot28Emitters = [new(), new(), new()];
    public readonly Slot28Particle[] Slot28Particles = MakeSlot28Particles();
    /// <summary>The emitter's started word (0x80151B3C) and the number of pool particles handed out (0x80151B38).</summary>
    public int Slot28EmitterStarted, Slot28PoolUsed;

    private static Slot28Particle[] MakeSlot28Particles()
    {
        var particles = new Slot28Particle[Slot28PoolSize];
        for (int i = 0; i < particles.Length; i++) particles[i] = new Slot28Particle();
        return particles;
    }

    /// <summary>
    /// Slot 28's emitter (the routine C0172 calls at 0x801492A4): unless started, starts <paramref name="task"/> in a
    /// free record, frees the three entries, marks it started and empties the pool (no record free: none of this).
    /// Then, when the pool has room for the pattern (used + count &lt; 50) and an entry is free, the entry takes the
    /// pattern, its count and the next <c>count</c> pool particles; each particle starts at the actor's position
    /// (shifted right by 8, an arithmetic shift) plus its offset, with +0x06 = 5, +0x08 = 20, +0x10 = 128, +0x16 = 128
    /// and the rest 0.
    /// </summary>
    public void StartSlot28Emitter(FieldWorld world, int task, int actor, int pattern, EmitterPattern data)
    {
        if (Slot28EmitterStarted == 0 && StartTask(task) >= 0)
        {
            Array.Clear(EntryBytes12);
            Slot28EmitterStarted = 1;
            Slot28PoolUsed = 0;
        }
        if (Slot28PoolUsed + data.Count >= Slot28PoolSize) return;
        int entry = Array.IndexOf(EntryBytes12, (byte)0);
        if (entry < 0) return;
        var at = world.Actor(actor).Position;
        var emitter = Slot28Emitters[entry];
        EntryBytes12[entry] = 1; emitter.Byte1 = 6; emitter.Pattern = (byte)pattern; emitter.Count = data.Count; emitter.First = Slot28PoolUsed;
        Slot28PoolUsed += data.Count;
        for (int i = 0; i < data.Count; i++)
        {
            var particle = Slot28Particles[emitter.First + i];
            particle.X = (short)((at.X >> 8) + data.Offsets[3 * i]);
            particle.Y = (short)((at.Y >> 8) + data.Offsets[3 * i + 1]);
            particle.Z = (short)((at.Z >> 8) + data.Offsets[3 * i + 2]);
            particle.Word6 = 5; particle.Word8 = 20; particle.WordC = 0; particle.WordE = 0; particle.Word10 = 128; particle.Word12 = 0;
            particle.Byte14 = 0; particle.Byte15 = 0; particle.Byte16 = 128;
        }
    }
}

public sealed partial class FieldActor
{
    /// <summary>
    /// Whether two actors' boxes meet, as slot 28's contact test computes it: the distance between their positions
    /// along x and along z, in whole map units (the absolute difference shifted right by 8), is at most half the sum of
    /// their box sizes (<see cref="BoxSizeX"/>, <see cref="BoxSizeZ"/>) plus <paramref name="margin"/>. Height is not
    /// compared.
    /// </summary>
    public bool Touches(FieldActor other, int margin) =>
        Math.Abs(other.Position.X - Position.X) >> 8 <= (BoxSizeX + other.BoxSizeX + margin) >> 1
        && Math.Abs(other.Position.Z - Position.Z) >> 8 <= (BoxSizeZ + other.BoxSizeZ + margin) >> 1;
}
