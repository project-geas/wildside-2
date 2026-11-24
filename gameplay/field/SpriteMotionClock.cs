// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The playback of one sequence of a <see cref="SpriteSet"/>, one game frame (1/30 s) per <see cref="Advance"/>: each key
/// shows its frame for its ticks, then the next key follows; a holding key stops the sequence there
/// (<see cref="Ended"/>); after its last key a sequence without one starts again. Keys switch whole frames: the data has
/// no in-between positions, so nothing is interpolated.
/// </summary>
public sealed class SpriteMotionClock
{
    public SpriteSet Set { get; }
    public int Sequence { get; }
    /// <summary>The key shown, as an index into <see cref="SpriteSet.Keys"/>.</summary>
    public int Key { get; private set; }
    /// <summary>True once a holding key is reached.</summary>
    public bool Ended { get; private set; }
    /// <summary>True while paused (opcode 0x1A mode 0xFF toggles it).</summary>
    public bool Paused { get; set; }
    /// <summary>How many times the sequence has wrapped to its first key.</summary>
    public int Loops { get; private set; }

    private int _left;

    public SpriteMotionClock(SpriteSet set, int sequence)
    {
        if (sequence < 0 || sequence >= set.Sequences.Count) throw new ArgumentOutOfRangeException(nameof(sequence));
        Set = set; Sequence = sequence;
        Restart();
    }

    /// <summary>The frame shown, or null for a blank key.</summary>
    public SpriteFrame? Frame => Set.Keys[Key].Blank ? null : Set.Frames[Set.Keys[Key].Frame];

    /// <summary>Back to the first key (opcode 0x1A motion -3).</summary>
    public void Restart()
    {
        Key = Set.Sequences[Sequence].FirstKey;
        _left = Set.Keys[Key].Ticks;
        Ended = Set.Keys[Key].Holds;
        Loops = 0;
    }

    /// <summary>One game frame.</summary>
    public void Advance()
    {
        if (Paused || Ended || --_left > 0) return;
        var sequence = Set.Sequences[Sequence];
        Key++;
        if (Key >= sequence.FirstKey + sequence.KeyCount) { Key = sequence.FirstKey; Loops++; }
        _left = Set.Keys[Key].Ticks;
        Ended = Set.Keys[Key].Holds;
    }
}
