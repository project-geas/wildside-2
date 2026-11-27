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

    /// <summary>Writes the cells (a saved game).</summary>
    public void Write(System.IO.BinaryWriter writer)
    {
        writer.Write(_cells.Length);
        foreach (int cell in _cells) writer.Write(cell);
    }

    /// <summary>Reads what <see cref="Write"/> wrote; a bank of another size is refused.</summary>
    public void Read(System.IO.BinaryReader reader)
    {
        if (reader.ReadInt32() != _cells.Length) throw new System.IO.InvalidDataException($"The saved {Name} bank has another size.");
        for (int i = 0; i < _cells.Length; i++) _cells[i] = reader.ReadInt32();
    }

    private int Slot(int index) => index >= Lowest && index <= Highest ? index - Lowest
        : throw new IndexOutOfRangeException($"{Name}[{index}] is outside {Lowest}..{Highest}.");
}
