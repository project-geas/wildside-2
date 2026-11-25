// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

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

    /// <summary>
    /// Restarts the sequence <paramref name="frames"/> game frames in, as the motion player's offset routine does
    /// (actor_motion_offset; read as the user's allowed last resort): see <see cref="OffsetIn"/>.
    /// </summary>
    public void Offset(int frames)
    {
        var sequence = Set.Sequences[Sequence];
        var ticks = new int[sequence.KeyCount];
        for (int k = 0; k < ticks.Length; k++) ticks[k] = Set.Keys[sequence.FirstKey + k].Ticks;
        var (key, left) = OffsetIn(ticks, frames, _left);
        Key = sequence.FirstKey + key;
        _left = left;
        Ended = Set.Keys[Key].Holds;
        Loops = 0;
    }

    /// <summary>
    /// The key and its frames left <paramref name="frames"/> frames into keys of lengths <paramref name="ticks"/>: no
    /// offset is key 0 with <paramref name="left"/> kept; otherwise the first key whose end lies at or after the offset,
    /// with the frames from the offset to that end. The routine has no bound and reads past the motion's keys when the
    /// offset is longer than the motion (slot 24 gives an 18-frame offset to idle motions of one key); what it then
    /// reads is not reproducible, so the offset wraps round the motion here, as the motion itself loops.
    /// </summary>
    public static (int Key, int Left) OffsetIn(IReadOnlyList<int> ticks, int frames, int left)
    {
        int length = 0;
        foreach (int tick in ticks) length += tick;
        if (length > 0 && frames > length) frames = (frames - 1) % length + 1;
        int key = 0;
        while (frames > 0)
        {
            if (key >= ticks.Count) throw new InvalidOperationException($"an offset runs past the {ticks.Count} keys of the motion.");
            left = ticks[key] - frames;
            if (ticks[key] >= frames) break;
            frames -= ticks[key];
            key++;
        }
        return (key, left);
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
