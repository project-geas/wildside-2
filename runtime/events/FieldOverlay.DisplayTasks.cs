// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The display tasks: the two screen shakes. Established by reading their launchers and handlers (the user's allowed
/// last resort) and written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- display.shake (C0011) -----------------------------------------------------------------------------------------

    /// <summary>The step each shake record adds next frame (record halfwords +0x04 and +0x06), in pixels.</summary>
    public readonly short[] ShakeX = new short[TaskCount], ShakeY = new short[TaskCount];

    /// <summary>
    /// screen_shake(task, x, y), 351 reached sites: toggles the task. Stopping puts the display offset back to 0, 0;
    /// starting stores the steps in the record.
    /// </summary>
    public void Shake(FieldWorld world, int task, int x, int y)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; world.DisplayX = 0; world.DisplayY = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        ShakeX[record] = (short)x; ShakeY[record] = (short)y;
    }

    /// <summary>
    /// The screen_shake handler: the low bytes of the record's steps are added to the display offset's bytes (wrapping)
    /// and both steps change sign, so the picture jumps between two positions until the task is stopped.
    /// </summary>
    [FieldTaskHandler("display.shake", 0x0b6250dc2fc49812ul)]
    internal bool ShakeHandler(FieldWorld world, int record)
    {
        world.DisplayX = (sbyte)(world.DisplayX + ShakeX[record]);
        world.DisplayY = (sbyte)(world.DisplayY + ShakeY[record]);
        ShakeX[record] = (short)-ShakeX[record];
        ShakeY[record] = (short)-ShakeY[record];
        return true;
    }

    // ---- display.shake_pattern (C0018) ---------------------------------------------------------------------------------

    /// <summary>One channel of the pattern shake: slot offsets of its sequence's start (0: off), cursor and loop mark.</summary>
    public sealed class ShakeChannel
    {
        public int Start, Cursor, Mark;
        public sbyte Counter;
    }

    /// <summary>The pattern shake's channels (overlay globals) and the slot image their sequences lie in.</summary>
    public readonly ShakeChannel PatternX = new(), PatternY = new();
    private ReadOnlyMemory<byte> _patternImage;

    private const int MaximumPatternControls = 0x10000;

    /// <summary>
    /// task_start_data(task, x, y), 179 survey sites: starts the task unless it runs, and points the channels at byte
    /// sequences given as script addresses (expression 0x15) in <paramref name="slot"/>: -1 leaves a channel as it is,
    /// 0 turns it off.
    /// </summary>
    public void ShakePattern(EventSlot slot, int task, int x, int y)
    {
        if (FindTask(task) < 0) StartTask(task);
        _patternImage = slot.Image[..slot.ValidLength];
        Point(PatternX, x);
        Point(PatternY, y);

        void Point(ShakeChannel channel, int address)
        {
            if (address == -1) return;
            int start = address == 0 ? 0 : EventSlot.OffsetOf((ushort)address);
            if (address != 0 && (start < EventSlot.ScriptStart || start >= slot.ValidLength))
                throw new InvalidOperationException($"a shake sequence at {address:X4} lies outside slot {slot.Index}'s valid image");
            channel.Start = channel.Cursor = channel.Mark = start;
            channel.Counter = 0;
        }
    }

    /// <summary>
    /// The task_start_data handler. Each frame each channel reads bytes from its cursor until one is an offset (any
    /// byte but 124..127), which becomes its half of the display offset. 124 goes back to the start and marks it; 125 n
    /// repeats from the mark until the channel's counter equals n, then clears the counter, steps over both bytes and
    /// marks the next; 126 ends the channel and sets var[0] = 0; 127 goes back to the start and counts. When both
    /// channels are off the task ends, var[0] = 0 and the offset goes back to 0, 0. A sequence that never reaches an
    /// offset would hang retail; here it faults after 65,536 control bytes. One fingerprint per slot.
    /// </summary>
    [FieldTaskHandler("display.shake_pattern", 
        0x014e5b9d1ac51581ul, 0x0cbe84568e261254ul, 0x1ef63859404a3c56ul, 0x30102ddb9c394e31ul,
        0x3afb60a41ba00f90ul, 0x4350e158ac9f1682ul, 0x4d11364e8368348ful, 0x4dabaeff063045f3ul,
        0x4db9958634dc43ddul, 0x4ee59e790abdab27ul, 0x55d849728de6a5e3ul, 0x655c3b3a5b4a4bccul,
        0x74ed8bd906ff0c52ul, 0x861334a7d93273c0ul, 0x8b6d25c771fa0f1ful, 0x8bcbd48667e4e7a2ul,
        0x8f4d79182ebb3054ul, 0x9036d35ce5113347ul, 0x98cb3d90344efbccul, 0x991ed806d3f82316ul,
        0xa958a2ea5975a0beul, 0xaa1e48ebe55fa15ful, 0xd59e6898b425f110ul, 0xda438435b2306b7aul,
        0xf29ffe2303c300bcul, 0xf45464638f022454ul)]
    internal bool ShakePatternHandler(FieldWorld world, int record)
    {
        if (Step(PatternX) is { } x) world.DisplayX = x;
        if (Step(PatternY) is { } y) world.DisplayY = y;
        if (PatternX.Start != 0 || PatternY.Start != 0) return true;
        world.Variables[0] = 0;
        world.DisplayX = 0; world.DisplayY = 0;
        return false;

        sbyte? Step(ShakeChannel channel)
        {
            var bytes = _patternImage.Span;
            for (int control = 0; control < MaximumPatternControls; control++)
            {
                if (channel.Start == 0) return null;
                sbyte value = (sbyte)bytes[channel.Cursor];
                switch (value)
                {
                    case 124: channel.Cursor = channel.Mark = channel.Start; continue;
                    case 125:
                        if ((sbyte)bytes[channel.Cursor + 1] == channel.Counter) { channel.Counter = 0; channel.Cursor += 2; channel.Mark = channel.Cursor; }
                        else { channel.Counter++; channel.Cursor = channel.Mark; }
                        continue;
                    case 126: channel.Start = 0; world.Variables[0] = 0; return null;
                    case 127: channel.Cursor = channel.Start; channel.Counter++; continue;
                    default: channel.Cursor++; return value;
                }
            }
            throw new InvalidOperationException($"the shake sequence at +0x{channel.Start:X5} reaches no offset");
        }
    }
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// The display offset in pixels, two signed bytes (display block +0x06 and +0x07). The shake tasks write it; the
    /// field scene shifts the picture by it.
    /// </summary>
    public sbyte DisplayX, DisplayY;
}
