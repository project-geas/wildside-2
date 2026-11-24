// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The actor tasks: jumps along arcs. Established by reading the launcher and the handler (the user's allowed last
/// resort) and written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>One of the four 36-byte jump entries (overlay globals): actor 0 is free. Positions in script units.</summary>
    public sealed class Jump
    {
        public short Actor, Step, Position;
        public bool Falling;
        public int Speed, Change, Height;
        public short FromX, FromY, FromZ, ToX, ToY, ToZ;
    }

    public const int JumpCount = 4;
    public readonly Jump[] Jumps = [new(), new(), new(), new()];

    /// <summary>Actor flag word +0x50 bits: the arc mark is set during a jump, only on actors with the guard bit.</summary>
    private const ushort ArcGuard = 0x4000, ArcMark = 0x200;

    /// <summary>
    /// actor_arc_move(task, actor, step, height, from, to), 75 reached sites: starts the task unless it runs (clearing
    /// the four jumps), then puts the actor into the first free jump (none free: no jump). <paramref name="from"/> and
    /// <paramref name="to"/> are script addresses (expression 0x15) of three halfwords in <paramref name="slot"/>.
    /// </summary>
    /// <remarks>A from x of -1 or -2 means the actor's x; a from y or z of -1, or a from x of -2, means the actor's y or
    /// z; where a from component is -1 the to component is an offset from the actor. The vertical speed starts at
    /// height * 256 and changes by (height * 256) / (2048 / step) per frame. A step above 2048 or of 0 divides by zero
    /// in retail and is rejected. The actor's arc mark (flags +0x50 bit 0x200) is set when it has bit 0x4000.</remarks>
    public void ArcMove(FieldWorld world, EventSlot slot, int task, int actor, int step, int height, int from, int to)
    {
        if ((short)step == 0 || 2048 / (short)step == 0) throw new InvalidOperationException($"actor_arc_move step {step} divides by zero");
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Jumps) entry.Actor = 0;
        var jump = Array.Find(Jumps, entry => entry.Actor == 0);
        if (jump is null) return;
        var (fx, fy, fz) = Point(slot, from);
        var (tx, ty, tz) = Point(slot, to);
        var body = world.Actor(actor);
        short ax = (short)(body.Position.X / 256), ay = (short)(body.Position.Y / 256), az = (short)(body.Position.Z / 256);
        jump.Actor = (short)actor; jump.Step = (short)step; jump.Position = 0; jump.Falling = false;
        jump.Speed = height << 8; jump.Change = (height << 8) / (2048 / jump.Step); jump.Height = 0;
        jump.FromX = fx is -1 or -2 ? ax : fx;
        jump.FromY = fy == -1 || fx == -2 ? ay : fy;
        jump.FromZ = fz == -1 || fx == -2 ? az : fz;
        jump.ToX = fx == -1 ? (short)(tx + ax) : tx;
        jump.ToY = fy == -1 ? (short)(ty + ay) : ty;
        jump.ToZ = fz == -1 ? (short)(tz + az) : tz;
        if ((body.Flags50 & ArcGuard) != 0) body.Flags50 |= ArcMark;
    }

    private static (short X, short Y, short Z) Point(EventSlot slot, int address)
    {
        int offset = EventSlot.OffsetOf((ushort)address);
        if (offset < EventSlot.ScriptStart || offset + 6 > slot.ValidLength)
            throw new InvalidOperationException($"point {address:X4} lies outside slot {slot.Index}'s valid image");
        var bytes = slot.Image.Span[offset..];
        return (System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes), System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]),
            System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(bytes[4..]));
    }

    /// <summary>
    /// The actor_arc_move handler. For each jump: the actor is put at ((4096 - t) * from + t * to) / 4096 script units,
    /// plus on y the accumulated height, which first takes the speed (up, negative y; down once falling) while the speed
    /// takes the change; then t grows by the step. At t = 2048 the jump turns to falling with speed 0; past 4096 the
    /// actor's arc mark clears and the jump is free. The task ends, with var[0] = 0, on the first frame that starts
    /// with no jump.
    /// </summary>
    [FieldTaskHandler("actor.arc_move", 0x7bdb4afb0398ec58ul)]
    internal bool ArcHandler(FieldWorld world, int record)
    {
        int active = 0;
        foreach (var jump in Jumps)
        {
            if (jump.Actor == 0) continue;
            active++;
            var body = world.Actor(jump.Actor);
            int t = jump.Position, rest = 4096 - t;
            jump.Height = jump.Falling ? jump.Height + jump.Speed : jump.Height - jump.Speed;
            jump.Speed = jump.Falling ? jump.Speed + jump.Change : jump.Speed - jump.Change;
            body.Position.Set((rest * jump.FromX + t * jump.ToX) / 4096 << 8, ((rest * jump.FromY + t * jump.ToY) / 4096 << 8) + jump.Height,
                (rest * jump.FromZ + t * jump.ToZ) / 4096 << 8);
            jump.Position = (short)(jump.Position + jump.Step);
            if (jump.Position >= 2048 && !jump.Falling) { jump.Position = 2048; jump.Speed = 0; jump.Falling = true; }
            if (jump.Position > 4096)
            {
                if ((body.Flags50 & ArcGuard) != 0) body.Flags50 = (ushort)(body.Flags50 & ~ArcMark);
                jump.Actor = 0;
            }
        }
        if (active > 0) return true;
        world.Variables[0] = 0;
        return false;
    }
}
