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

    // Expression tags 0x22, 0x26, 0x28 and 0x2A are not cell banks: they are the scripts' views of the party
    // (FieldWorld.Party.cs: PartyCell, GroupCell), the items (Carries) and the tools (HasTool), and their writes are
    // commands (EventCompiler.Cells.cs).

    /// <summary>
    /// Expression leaf 0x11: the result register. Native calls with opcode 0x12 leave their result here, a message
    /// choice is tested in it (<c>if R == 0</c> after a <c>0x18</c> menu text, slot 6 +0x20F6), and subroutines return
    /// a value in it (<c>R = 1</c> / <c>R = 0</c> before <c>0x00</c>, slot 2 +0x0A5F, tested by the caller). Every
    /// assignment (0x08) also leaves its store's answer here (see EventCompiler.Variables.cs).
    /// </summary>
    public int Result;

    /// <summary>
    /// Expression leaf 0x21: the party's money (Gella). Evidence: slot 1 +0x3BC8 tests <c>R2 &lt; var[2]</c> and then
    /// shows "You don't seem to have enough money", otherwise sets <c>R2 = R2 - var[2]</c>; other scripts add to it.
    /// It is G+0x7FC; the retail store (executable 0x80079DCC, read as the user's allowed last resort) caps it at
    /// <see cref="MaximumGella"/>.
    /// </summary>
    public int Gella;

    public const int MaximumGella = 9_999_999;

    /// <summary>
    /// <c>money = n</c>: stores n, capped at <see cref="MaximumGella"/> (there is no lower bound). Returns 1 when the
    /// value was capped, otherwise 0; assignment leaves that in the result register.
    /// </summary>
    public int StoreGella(int value)
    {
        Gella = Math.Min(value, MaximumGella);
        return value > MaximumGella ? 1 : 0;
    }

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
    /// <remarks>
    /// The retail's generator was read in the executable, as the user's allowed last resort: it is inlined at the sixteen
    /// places that draw a number, and each of them multiplies the seed by 0x88888889 (the constant is in the code
    /// sixteen times) and takes the high half of the product; the seed is a word of the game's globals (the field's
    /// encounter routine keeps it at $gp + 332 and adds one to it). Reproducing the retail's sequence would need every
    /// draw of it to be made in the same order, which the longplay's own play does not allow: the first battle's
    /// formation, an action's camera and the damage's variance are all draws, and the footage's first battle has one
    /// Kobold where this game's numbers draw two.
    /// </remarks>
    public int NextRandom(int bound)
    {
        if (bound <= 0) throw new ArgumentOutOfRangeException(nameof(bound), $"random({bound}) has no values.");
        RandomState = unchecked(RandomState * 1103515245u + 12345u);
        return (int)((RandomState >> 16) & 0x7FFF) % bound;
    }
}
