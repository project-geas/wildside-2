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
    /// <summary>Entry +0x1E (u16). The slot 86 row launcher clears its bit 0 on an actor it uses, and zeroes it on one it leaves out.</summary>
    public ushort Entry1E;

    /// <summary>Entry +0x48 (u8). The slot 53 routine <c>actor.mark_69</c> writes 69 into it; its meaning is not established.</summary>
    public byte Entry48;

    /// <summary>Entry +0x49 (u8) and +0x4A (u16), which the slot 62 toggle clears.</summary>
    public byte Entry49;
    public ushort Entry4A;

    /// <summary>Entry +0x59 (u8): the slot 32 routine sets it to 1 unless it holds 2.</summary>
    public byte Entry59;

    /// <summary>Model +0x04..+0x07 (u8). The slot 86 row launcher clears the first three and sets bits 0x21 of the fourth.</summary>
    public byte Model04, Model05, Model06, Model07;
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
    /// Three halfwords (+0x06, +0x0A, +0x0E) of the engine block reached through service-table entry 0x9C. The slot 51
    /// toggle puts them back to 128 when it stops its task, which suggests three colour channels; not established.
    /// </summary>
    public readonly short[] ServiceBlock9C = [128, 128, 128];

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
