// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Events;

/// <summary>Partition R4: the room resources the slot routines read, and slot 65's order-puzzle reset.</summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// The loaded room's models, game resource 217 (STGMAP room section 17, <see cref="Formats.RoomModels"/>). The
    /// field scene sets it when it loads a room; a routine that reads it while it is null faults.
    /// </summary>
    public RoomModels? RoomModels;

    /// <summary>
    /// C0396() (slot 65, 3 sites, before the order puzzle starts): clears <see cref="OrderMask"/> and
    /// <see cref="OrderCount"/>, and byte 7 of <see cref="Order"/> seven times over. The routine's loop counts to seven
    /// but never advances its pointer, so bytes 0..6 keep the previous attempt; <see cref="RecordOrder"/> overwrites them
    /// in order. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void ResetOrder()
    {
        Order[7] = 0;
        OrderMask = 0;
        OrderCount = 0;
    }

    /// <summary>
    /// Field state (G+0x818) byte +0x01, the high byte of the halfword at +0x00 whose low byte is
    /// <see cref="FieldState00"/>; C0482 reads the two as one signed halfword. Meaning not established.
    /// </summary>
    public byte FieldState01;

    /// <summary>
    /// C0482() (slot 33, 2 sites): when no hit request is pending (<see cref="HitRequest"/>), makes one with
    /// <see cref="HitByte1"/> = the field state's halfword +0x00 clamped to 0..8 and <see cref="HitAmount"/> = 10.
    /// Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void RequestFieldHit()
    {
        short level = (short)(FieldState00 | FieldState01 << 8);
        if (HitRequest != 0) return;
        HitRequest = 1; HitByte1 = (sbyte)Math.Clamp((int)level, 0, 8); HitAmount = 10;
    }

    /// <summary>
    /// C0431() (slot 44, 2 sites): when the leader stands at x 208..232 or 592..608 in whole map units (x / 256 toward
    /// zero, compared as 16 bits), moves it 8 map units (2048) towards -x. Established from the routine's code.
    /// </summary>
    public void ShiftLeaderX()
    {
        var position = Leader.Position;
        int x = position.X / 256;
        if ((ushort)(x - 208) < 25 || (ushort)(x - 592) < 17) position.X -= 2048;
    }

    /// <summary>
    /// Game-state byte G+0x96C. Slot 0's C0588 sets it to 99 and C0657 to 4 (one site each); its meaning is not
    /// established.
    /// </summary>
    public byte GameByte96C;
}
