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
    /// C0470(x, y, z) (slot 112, 2 sites, (0, -300, 700)): as <see cref="PlaceRenderPoints"/> sets
    /// <see cref="Render15136"/> to 2 and clears <see cref="Render17D"/> and <see cref="Render17E"/>, then point A becomes
    /// (x, y, z); an x of -1 instead takes render anchor 0's x and its z less 200, with y. Returns the routine's value:
    /// -1 for a given point, the anchor's z (read as an unsigned halfword) less 200 for -1. Established from the
    /// routine's code (the user's allowed last resort).
    /// </summary>
    public int PlaceRenderPointA(int x, int y, int z)
    {
        Render15136 = 2; Render17D = 0; Render17E = 0;
        if (x != -1)
        {
            RenderPointAX = (short)x; RenderPointAY = (short)y; RenderPointAZ = (short)z;
            return -1;
        }
        int anchorZ = (ushort)RenderAnchorZ[0] - 200;
        RenderPointAY = (short)y; RenderPointAX = (short)RenderAnchorX[0]; RenderPointAZ = (short)anchorZ;
        return anchorZ;
    }

    /// <summary>
    /// Game-state byte G+0x96C. Slot 0's C0588 sets it to 99 and C0657 to 4 (one site each); its meaning is not
    /// established.
    /// </summary>
    public byte GameByte96C;

    /// <summary>
    /// Field state (G+0x818) halfwords +0x54, +0x56, +0x58 and +0x5A, which C0514 fills once. Their meaning is not
    /// established (a mode, a step, a speed-like -3072 and a height are what the values look like).
    /// </summary>
    public short FieldState54, FieldState56, FieldState58, FieldState5A;

    /// <summary>
    /// C0514() (slot 35, 2 sites): when <see cref="FieldState54"/> is 0, sets it to 1, <see cref="FieldState56"/> to 8,
    /// <see cref="FieldState5A"/> to the leader's height in whole map units (y / 256 toward zero) and
    /// <see cref="FieldState58"/> to -3072. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void StartFieldState54()
    {
        if (FieldState54 != 0) return;
        FieldState54 = 1; FieldState56 = 8; FieldState5A = (short)(Leader.Position.Y / 256); FieldState58 = -3072;
    }
}
