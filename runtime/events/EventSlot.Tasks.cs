// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The slot's task handler table: which per-frame routine a task id selects.
/// </summary>
/// <remarks>
/// <para><b>What a task is.</b> Each slot keeps a table of 32 task records of 16 bytes at P1 (the pointer is the table's
/// address in every slot). A record whose first halfword (its id) is non-zero is running: every frame the overlay's entry
/// routine (the header's start address) runs the handler that the id selects, <c>handler[|id| - 1]</c>, with the record.
/// Native routines start, stop and toggle tasks by writing ids into the table; see <see cref="FieldOverlay.RunTasks"/>.</para>
/// <para><b>Where the table is.</b> The entry routine jumps (<c>j</c>/<c>jal</c>, within its first six words) to a
/// dispatcher whose first <c>lui</c>/<c>addiu</c> pair inside the slot builds the address of the handler table. The table
/// holds code addresses and null words (unused ids) and ends at the first word that is neither; trailing nulls are not
/// ids. Established by reading the dispatchers (the user's allowed last resort) and checked over all 120 retail slots:
/// the 117 that are not stubs have a table of 1 to 45 entries, 123 entries in all are null, and every table is followed
/// by the word 0x0000000B. A first survey stopped at the first null entry, which left 481 launcher call sites (ids 7 to
/// 28 in slots 4, 31, 34, 38, 45, 61, 88 and others) outside the table; reading across nulls resolves all but nine,
/// which belong to a routine of slot 28 that is not a launcher at all.</para>
/// </remarks>
public sealed partial class EventSlot
{
    /// <summary>The largest handler table accepted; the retail tables hold at most 45 entries.</summary>
    private const int MaximumTaskHandlers = 256;

    private uint[]? _taskHandlers;

    /// <summary>The slot offset of the 32-record task table (P1), or -1 when the slot has none.</summary>
    public int TaskTable => Pointers[1];

    /// <summary>
    /// The handler table in id order: entry <c>i</c> is the absolute address of the routine id <c>i + 1</c> (and
    /// <c>-(i + 1)</c>) selects, or 0 for an unused id. Empty for the three stub slots.
    /// </summary>
    public ReadOnlySpan<uint> TaskHandlers => _taskHandlers ??= ReadTaskHandlers();

    /// <summary>The handler a task id selects, or null when the id is 0, outside the table or an unused entry.</summary>
    public uint? TaskHandler(int id)
    {
        int index = Math.Abs(id) - 1;
        var handlers = TaskHandlers;
        return index >= 0 && index < handlers.Length && handlers[index] != 0 ? handlers[index] : null;
    }

    private uint[] ReadTaskHandlers()
    {
        uint start = BinaryPrimitives.ReadUInt32LittleEndian(Image.Span);
        uint? dispatcher = null;
        for (uint i = 0; i < 6 && dispatcher is null; i++)
            if (Word(start + 4 * i) is { } word && word >> 26 is 2 or 3) dispatcher = JumpTarget(start + 4 * i, word);
        if (dispatcher is not { } at) return [];
        var high = new uint?[32];
        for (uint i = 0; i < 30; i++)
        {
            if (Word(at + 4 * i) is not { } word) return [];
            int op = (int)(word >> 26), rs = (int)(word >> 21) & 31, rt = (int)(word >> 16) & 31;
            if (op == 15) { high[rt] = (word & 0xFFFF) << 16; continue; }
            if (op != 9 || rs == 29 || high[rs] is not { } upper) continue;
            uint table = unchecked(upper + (uint)(short)(word & 0xFFFF));
            if (!InImage(table)) continue;
            var handlers = new List<uint>();
            while (handlers.Count < MaximumTaskHandlers && Word(table + 4 * (uint)handlers.Count) is { } entry
                   && (entry == 0 || InImage(entry) && (entry & 3) == 0))
                handlers.Add(entry);
            while (handlers.Count > 0 && handlers[^1] == 0) handlers.RemoveAt(handlers.Count - 1);
            return handlers.ToArray();
        }
        return [];
    }
}
