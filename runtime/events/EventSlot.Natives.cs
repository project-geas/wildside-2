// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The fingerprint of a native routine in this slot's image: the identity the compiler binds behaviour to.
/// </summary>
/// <remarks>
/// <para><b>Why a fingerprint.</b> Every slot is a separately linked overlay with its own copy of the same routines at
/// different addresses (cam_set_angles sits in 113 slots at 113 addresses), so a binding keyed by (slot, address)
/// would need a table of 3,871 pairs. Instead the routine is recognised from the installed slot's own bytes, at load
/// time: the same code links to the same fingerprint in every slot, and a binding lists the fingerprints of the
/// code it implements. Only these 64-bit hashes are committed, never code.</para>
/// <para><b>Definition.</b> The routine's code is the set of instruction words reached from its entry: straight-line
/// flow, both sides of every conditional branch, <c>j</c> targets, the cases of a <c>jr</c> through a jump table in
/// the slot (its bound is the nearest preceding <c>sltiu</c>) and every delay slot; <c>jr ra</c> and the
/// unconditional <c>b</c> end a path. A path that leaves the slot's valid image, or a jump table that cannot be
/// resolved, gives no fingerprint (the routine stays unresolved). The words are hashed in address order with the
/// slot's link addresses normalised away, so only position-independent content counts:</para>
/// <list type="bullet">
/// <item><c>lui</c> of a slot half (0x8014–0x8016) keeps only its opcode and registers, and the register is marked;
/// an immediate-form instruction based on a marked register keeps only its opcode and registers (an <c>addiu</c> or
/// <c>ori</c> keeps the mark on its result, an <c>addu</c> with a marked operand marks its result, any other write
/// clears the mark).</item>
/// <item>A <c>jal</c> into the slot contributes the callee's own fingerprint (recursively; a call back into a routine
/// still being fingerprinted contributes its depth instead), a <c>jal</c> out of the slot (into the executable) is
/// kept as is.</item>
/// <item>A <c>j</c>, and each jump-table case, contributes its target relative to the routine's entry.</item>
/// </list>
/// <para>The fingerprint is the first 8 bytes, big-endian, of SHA-256 over the tokens <c>'W' word</c> (kept),
/// <c>'M' word &amp; 0xFFFF0000</c> (normalised), <c>'C' callee</c>, <c>'R' depth</c>, <c>'J' offset</c> and
/// <c>'T' word offset…</c> (jump table), with words and offsets little-endian.</para>
/// <para><b>How it was checked.</b> Over all 3,871 (slot, address) targets of opcodes 0x12/0x13 in the retail
/// STGEVT.BIN this gives 841 fingerprints, every target has one, and no fingerprint spans two clusters of the native
/// survey (which clustered by its own normalised instruction tokens) except where the survey separated identical code:
/// 21 survey clusters of one task launcher whose code is word-for-word the same apart from slot addresses, and two
/// others. The survey's 74 overlay_picture_task members split into 74 fingerprints because they differ in constants.</para>
/// </remarks>
public sealed partial class EventSlot
{
    private const uint SlotHalfFirst = 0x8014, SlotHalfLast = 0x8016;
    /// <summary>A routine larger than this many reached words is rejected; the retail ones are far smaller.</summary>
    private const int MaximumRoutineWords = 0x4000;

    private readonly Dictionary<uint, ulong?> _fingerprints = new();

    /// <summary>
    /// The fingerprint of the native routine at absolute <paramref name="address"/> in this slot, or null when its code
    /// cannot be followed inside the valid image.
    /// </summary>
    public ulong? NativeFingerprint(uint address) => Fingerprint(address, new List<uint>())?.Value;

    private uint? Word(uint address)
    {
        long offset = (long)address - Base;
        if (offset < ScriptStart || offset + 4 > ValidLength || (address & 3) != 0) return null;
        return BinaryPrimitives.ReadUInt32LittleEndian(Image.Span[(int)offset..]);
    }

    private bool InImage(uint address) => address >= Base + ScriptStart && address < Base + (uint)ValidLength;

    private static bool IsSlotHalf(uint word) => (word & 0xFFFF) is >= SlotHalfFirst and <= SlotHalfLast;

    private static uint JumpTarget(uint at, uint word) => ((at + 4) & 0xF0000000) | ((word & 0x3FFFFFF) << 2);

    /// <summary>
    /// The fingerprint of the routine at <paramref name="entry"/>, with <paramref name="stack"/> the routines being
    /// fingerprinted around it (entry is not on it). <c>Lowest</c> is the lowest stack depth a recursive call reached;
    /// a result that depends on a routine below its own depth is not memoised, so every fingerprint is independent of
    /// the order of lookups.
    /// </summary>
    private (ulong Value, int Lowest)? Fingerprint(uint entry, List<uint> stack)
    {
        if (_fingerprints.TryGetValue(entry, out var known)) return known is { } value ? (value, stack.Count) : null;

        var reached = new SortedSet<uint>();
        var tables = new Dictionary<uint, uint[]>();
        if (!Reach(entry, reached, tables)) { _fingerprints[entry] = null; return null; }

        int lowest = stack.Count;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var token = new byte[9];
        void Put(char tag, uint value)
        {
            token[0] = (byte)tag;
            BinaryPrimitives.WriteUInt32LittleEndian(token.AsSpan(1), value);
            hash.AppendData(token.AsSpan(0, 5));
        }
        uint marked = 0;   // bit r: register r holds a slot link address
        stack.Add(entry);
        try
        {
            foreach (uint at in reached)
            {
                if (Word(at) is not { } word) { _fingerprints[entry] = null; return null; }
                int op = (int)(word >> 26), rs = (int)(word >> 21) & 31, rt = (int)(word >> 16) & 31, rd = (int)(word >> 11) & 31;
                int function = (int)(word & 63);
                if (op == 3)
                {
                    uint target = JumpTarget(at, word);
                    if (!InImage(target)) { Put('W', word); continue; }
                    token[0] = (byte)'C';
                    int depth = stack.IndexOf(target);
                    if (depth >= 0)
                    {
                        lowest = Math.Min(lowest, depth);
                        hash.AppendData(token.AsSpan(0, 1));
                        Put('R', (uint)(stack.Count - depth));
                        continue;
                    }
                    if (Fingerprint(target, stack) is not { } callee) { _fingerprints[entry] = null; return null; }
                    lowest = Math.Min(lowest, callee.Lowest);
                    BinaryPrimitives.WriteUInt64BigEndian(token.AsSpan(1), callee.Value);
                    hash.AppendData(token);
                    continue;
                }
                if (op == 2) { Put('J', JumpTarget(at, word) - entry); continue; }
                if (op == 15)
                {
                    if (IsSlotHalf(word)) { Put('M', word & 0xFFFF0000); marked |= 1u << rt; }
                    else { Put('W', word); marked &= ~(1u << rt); }
                    continue;
                }
                if (op == 0 && function == 8 && tables.TryGetValue(at, out var cases))
                {
                    Put('T', word);
                    foreach (uint target in cases)
                    {
                        BinaryPrimitives.WriteUInt32LittleEndian(token, target - entry);
                        hash.AppendData(token.AsSpan(0, 4));
                    }
                    continue;
                }
                if (op is >= 8 and <= 14 or >= 32 and <= 46 or 50 or 58)
                {
                    if ((marked & (1u << rs)) != 0)
                    {
                        Put('M', word & 0xFFFF0000);
                        if (op is 9 or 13) marked |= 1u << rt;
                        else if (op < 40) marked &= ~(1u << rt);
                        continue;
                    }
                    Put('W', word);
                    if (op < 40) marked &= ~(1u << rt);
                    continue;
                }
                if (op == 0)
                {
                    if (function == 33 && (marked & (1u << rs | 1u << rt)) != 0) marked |= 1u << rd;
                    else if (function is not (8 or 17 or 19 or 24 or 25 or 26 or 27)) marked &= ~(1u << rd);
                }
                else if (op is 16 or 18 && rs is 0 or 2) marked &= ~(1u << rt);
                Put('W', word);
            }
        }
        finally { stack.RemoveAt(stack.Count - 1); }

        var digest = hash.GetHashAndReset();
        ulong fingerprint = BinaryPrimitives.ReadUInt64BigEndian(digest);
        if (lowest >= stack.Count) _fingerprints[entry] = fingerprint;
        return (fingerprint, lowest);
    }

    /// <summary>Collects every instruction address reached from <paramref name="entry"/>; false when a path leaves the image.</summary>
    private bool Reach(uint entry, SortedSet<uint> reached, Dictionary<uint, uint[]> tables)
    {
        var work = new Stack<uint>();
        work.Push(entry);
        while (work.Count > 0)
        {
            uint at = work.Pop();
            while (!reached.Contains(at))
            {
                if (Word(at) is not { } word || reached.Count > MaximumRoutineWords) return false;
                reached.Add(at);
                int op = (int)(word >> 26), rs = (int)(word >> 21) & 31, rt = (int)(word >> 16) & 31;
                if (op == 0 && (word & 63) == 8)
                {
                    reached.Add(at + 4);
                    if (rs != 31)
                    {
                        if (JumpTable(at) is not { } cases) return false;
                        tables[at] = cases;
                        foreach (uint target in cases) work.Push(target);
                    }
                    break;
                }
                if (op == 2) { reached.Add(at + 4); at = JumpTarget(at, word); continue; }
                if (op is 1 or >= 4 and <= 7)
                {
                    reached.Add(at + 4);
                    work.Push(unchecked(at + 4 + (uint)((int)(short)(word & 0xFFFF) << 2)));
                    if (op == 4 && rs == 0 && rt == 0) break;
                    at += 8;
                    continue;
                }
                if (op == 3) { reached.Add(at + 4); at += 8; continue; }
                at += 4;
            }
        }
        return true;
    }

    /// <summary>
    /// The case addresses of the jump table a <c>jr</c> at <paramref name="at"/> dispatches through: its register is
    /// loaded from a slot address built by <c>lui</c>/<c>addiu</c>/<c>addu</c> before it, and the case count is the
    /// immediate of the nearest preceding <c>sltiu</c>. Null when either cannot be found or a case leaves the image.
    /// </summary>
    private uint[]? JumpTable(uint at)
    {
        if (Word(at) is not { } jr || Held((int)(jr >> 21) & 31, at, 0) is not { Loaded: true } table) return null;
        int? bound = null;
        for (uint back = 1; back < 24 && bound is null; back++)
        {
            if (Word(at - 4 * back) is not { } word) break;
            if (word >> 26 == 11) bound = (int)(word & 0xFFFF);
        }
        if (bound is not { } count) return null;
        var cases = new uint[count];
        for (int i = 0; i < count; i++)
        {
            if (Word(table.Address + 4 * (uint)i) is not { } target || !InImage(target)) return null;
            cases[i] = target;
        }
        return cases;
    }

    /// <summary>
    /// The slot address register <paramref name="register"/> holds just before <paramref name="at"/>, found from the
    /// nearest earlier writes in address order (<c>lui</c> of a slot half, <c>addiu</c>, <c>addu</c>); <c>Loaded</c>
    /// when the register was then loaded from that address with <c>lw</c>.
    /// </summary>
    private (uint Address, bool Loaded)? Held(int register, uint at, int depth)
    {
        if (depth > 4 || register == 0) return null;
        for (uint back = 1; back < 64; back++)
        {
            uint where = at - 4 * back;
            if (Word(where) is not { } word) return null;
            int op = (int)(word >> 26), rs = (int)(word >> 21) & 31, rt = (int)(word >> 16) & 31;
            int written = op == 0 ? (int)(word >> 11) & 31 : op is >= 8 and <= 15 or >= 32 and <= 38 ? rt : -1;
            if (written != register) continue;
            if (op == 15) return IsSlotHalf(word) ? ((word & 0xFFFF) << 16, false) : null;
            if (op is 9 or 35)
            {
                if (Held(rs, where, depth + 1) is not { Loaded: false } basis) return null;
                return (unchecked(basis.Address + (uint)(int)(short)(word & 0xFFFF)), op == 35);
            }
            if (op == 0 && (word & 63) == 33)
            {
                foreach (int operand in new[] { rs, rt })
                    if (Held(operand, where, depth + 1) is { Loaded: false } basis) return basis;
            }
            return null;
        }
        return null;
    }
}
