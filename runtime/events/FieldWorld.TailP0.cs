// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Actor members written by the partition-0 native routines (<c>natives/EventCompiler.TailP0.cs</c>). Each was found by
/// reading the routine that writes it (the user's allowed last resort); offsets are the 92-byte entry's own, or those
/// of the model block the entry points to at +0x08. Where only the write is known, the member is named by its offset
/// and its meaning is left open.
/// </summary>
public sealed partial class FieldActor
{
    // Entry +0x1E (Word1E), +0x49 (Byte49), +0x4A (Word4A) and model +0x04..+0x07 (Shade*) are owned by
    // FieldWorld.TailP1.cs; the partition-0 routines write them too (slot 86 row, slots 32, 43, 57, 62, 31, 38).

    /// <summary>Entry +0x48 (u8). The slot 53 routine <c>actor.mark_69</c> writes 69 into it; its meaning is not established.</summary>
    public byte Entry48;

    /// <summary>Entry +0x59 (u8): the slot 32 routine sets it to 1 unless it holds 2; slots 32 and 43 clear or set it too.</summary>
    public byte Entry59;
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// G+0x00 (32 bits): a word of the game-state block that the slot 36 routine <c>game.word0</c> sets. The scripts
    /// pass it products such as 60 * 60 * 5 (slot 36), which reads as a duration in frames; its use is not established.
    /// </summary>
    public int GameWord0;

    /// <summary>G+0x818 block +0x64 (s16), +0x66 (s16) and +0x6C (u8), which the slot 32 routine writes; their meaning is not established.</summary>
    public short FieldBlock64, FieldBlock66;
    public byte FieldBlock6C;

    /// <summary>
    /// G+0x818 block +0xCC (s16) and +0xCE (s16). The slot 0 routine writes a mode (1 or 2) and clears the second; the
    /// slot 1 routine writes 2 while it places the leader. Their meaning is not established.
    /// </summary>
    public short FieldBlockCC, FieldBlockCE;

    /// <summary>
    /// Halfwords +0x0A and +0x0E of the engine block reached through service-table entry 0x9C (+0x06 is Level9C). The slot 51
    /// toggle puts all three back to 128 when it stops its task, which suggests three channels; not established.
    /// </summary>
    public short Block9C0A = 128, Block9C0E = 128;

    /// <summary>Byte +119 of the engine block at service-table entry 0xAC, which the slot 77 routine clears; its meaning is not established.</summary>
    public byte BlockAC77;

    /// <summary>The engine block at service-table entry 0x98: byte +0 (an armed flag), byte +1 and halfword +2. Their meaning is not established.</summary>
    public byte Block98Armed, Block98Byte1;
    public short Block98Half2;

    /// <summary>The slot 39 routine: unless the 0x98 block is armed, it arms it, clears byte +1 and sets +2 to 10.</summary>
    public void ArmBlock98()
    {
        if (Block98Armed != 0) return;
        Block98Armed = 1; Block98Byte1 = 0; Block98Half2 = 10;
    }

    /// <summary>
    /// The halfword at +0x27D4 of the block the G+0x818 block points to at +0x78. The slot 36 routine copies whether it
    /// is non-zero into a variable; its meaning is not established.
    /// </summary>
    public short FieldSubBlock27D4;

    /// <summary>The leader record's byte +0x15 (the G+0x810 record), signed; the slot 32 routine copies it. Its meaning is not established.</summary>
    public sbyte LeaderRecord15;

    /// <summary>
    /// The slot 86 direction routine: var[3] and var[4] become the unit step of direction 0..3 along x and z (0: +z,
    /// 1: -z, 2: +x, 3: -x); any other direction leaves them.
    /// </summary>
    public void DirectionToVariables(int direction)
    {
        (int x, int z)? step = direction switch { 0 => (0, 1), 1 => (0, -1), 2 => (1, 0), 3 => (-1, 0), _ => null };
        if (step is not { } s) return;
        Variables[3] = s.x;
        Variables[4] = s.z;
    }
}
