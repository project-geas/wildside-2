// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;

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
    public uint RandomState;

    /// <summary>How many numbers the game has drawn since the seed was set (for the checks).</summary>
    public int RandomDraws;

    /// <summary>
    /// A uniformly distributed integer in 0..<paramref name="bound"/>-1, from the retail's own generator over
    /// <see cref="RandomState"/>.
    /// </summary>
    /// <remarks>
    /// The retail's generator was read in the executable, as the user's allowed last resort: it is one routine
    /// (0x800D5BC0) that every draw in the game calls, and the constant is in the code once. It multiplies the
    /// seed by 0x41C64E6D, adds 0x3039, keeps the low half of the product as the new seed and returns the seed's
    /// bits 16..30 ("srl $v0, $v0, 0x10; andi $v0, $v0, 0x7fff"), so a draw is 0..32767. The seed is a word of
    /// the game's globals (0x80126B20), which the program's entry point (0x800D5494) zeroes with the rest of
    /// them, so a game starts from the seed 0.
    /// <para>The draw order is the retail's own: every draw the game makes advances the one seed, so a run's
    /// numbers depend on what the run drew before. The encounter rules draw in the retail's order (the check's
    /// chance, then the group, then the formation), and the encounter's own draws are the ones this game's
    /// field makes before them.</para>
    /// </remarks>
    public int NextRandom(int bound)
    {
        if (bound <= 0) throw new ArgumentOutOfRangeException(nameof(bound), $"random({bound}) has no values.");
        RandomState = unchecked(RandomState * 0x41C64E6Du + 0x3039u);
        RandomDraws++;
        return (int)((RandomState >> 16) & 0x7FFF) % bound;
    }
}
