// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One fixed range of 32-bit script cells addressed by a signed index (<see cref="Lowest"/> to <see cref="Highest"/>).
/// An index outside the range is a fault naming the bank, never a silent wrap or a growing store.
/// </summary>
public sealed class EventCellBank
{
    private readonly int[] _cells;
    public string Name { get; }
    public int Lowest { get; }
    public int Highest => Lowest + _cells.Length - 1;
    /// <summary>When set, every write stores 1 for a non-zero value and 0 otherwise.</summary>
    public bool Boolean { get; }

    public EventCellBank(string name, int lowest, int count, bool boolean = false)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
        Name = name; Lowest = lowest; _cells = new int[count]; Boolean = boolean;
    }

    public int this[int index]
    {
        get => _cells[Slot(index)];
        set => _cells[Slot(index)] = Boolean ? (value != 0 ? 1 : 0) : value;
    }

    private int Slot(int index) => index >= Lowest && index <= Highest ? index - Lowest
        : throw new IndexOutOfRangeException($"{Name}[{index}] is outside {Lowest}..{Highest}.");
}
