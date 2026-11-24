// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The one authoritative, mutable state compiled event programs read and write, updated in place on the game thread.
/// Every value is an explicit typed member; families add their own members in their own partial files.
/// </summary>
/// <remarks>
/// <para>Bank ranges come from the indices the retail scripts use (a constant index, or a small sum such as
/// <c>var[arg + 25]</c>); the real sizes in the game's memory are not established, so each bank is sized with headroom
/// and an index outside it faults the program.</para>
/// <para>Values are 32-bit: scripts compute and store values above 16 bits, for example
/// <c>var[14] = 0 | 256 * 1024</c> (slot 1 +0x6BFD and ten other places), which packs a number with bit 18.</para>
/// </remarks>
public sealed partial class FieldWorld
{
    /// <summary>Expression tag 0x13, <c>var[e]</c>. The scripts use 0..82 with constant indices.</summary>
    public readonly EventCellBank Variables = new("var", 0, 256);

    /// <summary>
    /// Expression tag 0x14, <c>flag[e]</c>. The scripts use -3..2117; they write only 0, 1 and boolean expressions, so
    /// a flag stores 0 or 1. Indices -3..-1 are special flags whose meaning is not established (for example a script
    /// ends early when <c>flag[-2] | flag[-1]</c> is set: slot 2 +0x0D69).
    /// </summary>
    public readonly EventCellBank Flags = new("flag", -3, 4099, boolean: true);

    /// <summary>
    /// Expression tag 0x22. Meaning not established. Evidence: cells 0..5 are tested against -1 one after the other in
    /// groups of six (slot 1 +0x3A42 and five other slots), which suggests six character slots; cell -3 is compared with
    /// 0..5 1,349 times and written by slot 2 +0x1A35; cells 97 and 98 are added into variables (slot 1 +0x4F65) and
    /// cell 99 is set to 0 or 1. Writes to -4..-1 behave as commands (see <see cref="EventCompiler"/>).
    /// </summary>
    public readonly EventCellBank Cells22 = new("cell22", -4, 260);

    /// <summary>
    /// Expression tag 0x26. Meaning not established. Positive cells (41, 45, 355, 356, 372..374) are only ever read as
    /// truth values; -2 and -1 are only written, and a write to -1 is followed by a test of the result register against
    /// -1 (slot 0 +0x0AFA, slot 16 +0x0BA2C), so those writes behave as commands.
    /// </summary>
    public readonly EventCellBank Cells26 = new("cell26", -2, 1026);

    /// <summary>Expression tag 0x28. Meaning not established: only cell 1 is used, written with 1..7 (slot 2 +0x58AC and six more).</summary>
    public readonly EventCellBank Cells28 = new("cell28", 0, 16);

    /// <summary>Expression tag 0x2A. Meaning not established: only cell -1 is used, and only written (40 times), which behaves as a command.</summary>
    public readonly EventCellBank Cells2A = new("cell2A", -1, 17);

    /// <summary>
    /// Expression leaf 0x11: the result register. Native calls with opcode 0x12 leave their result here, a message
    /// choice is tested in it (<c>if R == 0</c> after a <c>0x18</c> menu text, slot 6 +0x20F6), and subroutines return
    /// a value in it (<c>R = 1</c> / <c>R = 0</c> before <c>0x00</c>, slot 2 +0x0A5F, tested by the caller).
    /// </summary>
    public int Result;

    /// <summary>
    /// Expression leaf 0x21: the party's money (Gella). Evidence: slot 1 +0x3BC8 tests <c>R2 &lt; var[2]</c> and then
    /// shows "You don't seem to have enough money", otherwise sets <c>R2 = R2 - var[2]</c>; other scripts add to it.
    /// </summary>
    public int Gella;

    /// <summary>
    /// The arguments of open subroutine frames (opcodes 0x10, 0x0F, 0x11; expression leaf 0x16). The compiler assigns
    /// every frame a fixed base, so the frame stack itself is static; only the values live here.
    /// </summary>
    public readonly int[] Arguments = new int[EventCompiler.ArgumentCapacity];

    /// <summary>State of the expression operator 0x12 (random). See <see cref="NextRandom"/>.</summary>
    public uint RandomState = 1;

    /// <summary>
    /// A uniformly distributed integer in 0..<paramref name="bound"/>-1, from a linear congruential generator over
    /// <see cref="RandomState"/>. The retail generator and its sequence are not reproduced.
    /// </summary>
    public int NextRandom(int bound)
    {
        if (bound <= 0) throw new ArgumentOutOfRangeException(nameof(bound), $"random({bound}) has no values.");
        RandomState = unchecked(RandomState * 1103515245u + 12345u);
        return (int)((RandomState >> 16) & 0x7FFF) % bound;
    }
}
