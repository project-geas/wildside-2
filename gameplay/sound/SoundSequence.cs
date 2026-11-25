// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Sound;

/// <summary>What a sequence event does.</summary>
public enum SequenceEventKind : byte
{
    NoteOff,
    /// <summary>A note; velocity 0 is a note off.</summary>
    NoteOn,
    Controller,
    Program,
    /// <summary>Pitch bend, one byte: 0x40 is the centre.</summary>
    PitchBend,
    /// <summary>Tempo in beats per minute (<c>A</c>).</summary>
    Tempo,
    End,
}

/// <summary>One event of a sequence at <paramref name="Tick"/>; A and B are its operands (key and velocity, controller
/// and value, program, bend, tempo).</summary>
public readonly record struct SequenceEvent(int Tick, SequenceEventKind Kind, int Channel, int A, int B);

/// <summary>A sequence channel's starting state from the channel table.</summary>
public readonly record struct SequenceChannel(int Program, int Volume, int Pan);

/// <summary>
/// A music sequence (<c>SSsq</c>). Established from the data alone; every one of the 276 compressed and the one plain
/// retail sequence decodes to its end with these rules:
/// <list type="bullet">
/// <item>Head: u16 volume (100), u16 ticks per beat (480), u16 tempo in beats per minute, six zero bytes, <c>SSsq</c>,
/// then 16 channel records of 16 bytes: 0, channel, program (0xFF: unused), volume, pan, …</item>
/// <item>Then a single MIDI-like stream from offset 0x110: an event, then a variable-length delay to the next. Status
/// bytes 8n (note off), 9n (note on), Bn (controller), Cn (program) and running status are MIDI's; En (pitch bend)
/// has ONE operand byte. <c>FF 51 tt 00</c> sets the tempo to <c>tt</c> beats per minute (it slows the title theme's
/// ending from 95 to 46); <c>FF 2F</c> ends the stream.</item>
/// <item>Controller 99 value 20 marks the loop start, controller 6 value 127 follows it (taken as "loop for ever"), and
/// controller 99 value 30 the loop end: 248 sequences loop, 28 play once (the jingles). Controllers 7 (volume), 10
/// (pan), 1 and 2 are the others used.</item>
/// </list>
/// <see cref="Seconds"/> follows the tempo marks. Footage plays every piece 0.345% slower: the Withered Ruins theme
/// (STGMAP entry 9, sequence 0) loops every 60.50 s by the marks and every 60.71 s in footage, the truck theme (entry
/// 251, sequence 0) every 41.14 s and 41.29 s. The retail driver, which plays the sequences
/// (<c>runtime/sound/SoundDriver.cs</c>), counts its tempo in 60 Hz ticks and is ticked on the console's slower
/// vertical blank.
/// </summary>
public sealed class SoundSequence
{
    public int Volume { get; }
    public int TicksPerBeat { get; }
    public int Tempo { get; }
    public IReadOnlyList<SequenceChannel> Channels { get; }
    public IReadOnlyList<SequenceEvent> Events { get; }

    /// <summary>The index of the first event after the loop start mark, or -1 for a sequence that plays once.</summary>
    public int LoopEvent { get; }

    /// <summary>The loop start's tick, or -1.</summary>
    public int LoopStart { get; }

    /// <summary>The tick of the loop end mark, or of the end of a sequence that plays once.</summary>
    public int LoopEnd { get; }

    public bool Loops => LoopEvent >= 0;

    /// <summary>The sequence as stored (decompressed), which the sound driver reads in place while it plays.</summary>
    public byte[] Data { get; }

    private SoundSequence(int volume, int ticksPerBeat, int tempo, SequenceChannel[] channels, List<SequenceEvent> events, int loopEvent, int loopStart, int loopEnd, byte[] data)
    {
        Volume = volume; TicksPerBeat = ticksPerBeat; Tempo = tempo; Channels = channels; Events = events;
        LoopEvent = loopEvent; LoopStart = loopStart; LoopEnd = loopEnd; Data = data;
    }

    public static bool IsSequence(ReadOnlySpan<byte> data) => data.Length >= 0x110 && data[12] == 'S' && data[13] == 'S' && data[14] == 's' && data[15] == 'q';

    public static SoundSequence Decode(ReadOnlySpan<byte> data)
    {
        if (!IsSequence(data)) throw new InvalidDataException("A sequence has no SSsq header.");
        int volume = SoundBank.U16(data, 0), resolution = SoundBank.U16(data, 2), tempo = SoundBank.U16(data, 4);
        if (resolution == 0 || tempo == 0) throw new InvalidDataException("A sequence has no tempo.");
        var channels = new SequenceChannel[16];
        for (int i = 0; i < 16; i++)
        {
            var record = data.Slice(16 + i * 16, 16);
            if (record[1] != i) throw new InvalidDataException($"A sequence's channel record {i} is out of order.");
            channels[i] = new SequenceChannel(record[2], record[3], record[4]);
        }
        var events = new List<SequenceEvent>();
        int at = 0x110, tick = 0, status = -1, loopEvent = -1, loopStart = -1, loopEnd = -1;
        bool first = true;
        while (true)
        {
            if (!first)
            {
                int delay = 0, read;
                do
                {
                    if (at >= data.Length) goto Ended;
                    read = data[at++];
                    delay = delay << 7 | read & 0x7F;
                } while ((read & 0x80) != 0);
                tick += delay;
            }
            first = false;
            if (at >= data.Length) goto Ended;
            if ((data[at] & 0x80) != 0) status = data[at++];
            if (status < 0) throw new InvalidDataException("A sequence starts without a status.");
            if (status == 0xFF)
            {
                int meta = Byte(data, at++);
                if (meta == 0x2F) { events.Add(new SequenceEvent(tick, SequenceEventKind.End, 0, 0, 0)); break; }
                if (meta != 0x51) throw new InvalidDataException($"A sequence has an unknown mark FF {meta:X2} at {at - 2:X}.");
                events.Add(new SequenceEvent(tick, SequenceEventKind.Tempo, 0, Byte(data, at) | Byte(data, at + 1) << 8, 0));
                at += 2;
                status = -1;
                continue;
            }
            int channel = status & 0x0F;
            switch (status & 0xF0)
            {
                case 0x80: events.Add(new SequenceEvent(tick, SequenceEventKind.NoteOff, channel, Byte(data, at), Byte(data, at + 1))); at += 2; break;
                case 0x90: events.Add(new SequenceEvent(tick, SequenceEventKind.NoteOn, channel, Byte(data, at), Byte(data, at + 1))); at += 2; break;
                case 0xB0:
                    int controller = Byte(data, at), value = Byte(data, at + 1);
                    at += 2;
                    events.Add(new SequenceEvent(tick, SequenceEventKind.Controller, channel, controller, value));
                    if (controller == 99 && value == 20 && loopEvent < 0) { loopEvent = events.Count; loopStart = tick; }
                    if (controller == 99 && value == 30) loopEnd = tick;
                    break;
                case 0xC0: events.Add(new SequenceEvent(tick, SequenceEventKind.Program, channel, Byte(data, at), 0)); at += 1; break;
                case 0xE0: events.Add(new SequenceEvent(tick, SequenceEventKind.PitchBend, channel, Byte(data, at), 0)); at += 1; break;
                default: throw new InvalidDataException($"A sequence has an unknown event {status:X2} at {at:X}.");
            }
            if (loopEnd >= 0) break;
        }
        Ended:
        if (loopEnd >= 0 && loopEvent < 0) { loopEvent = 0; loopStart = 0; }
        if (loopEnd < 0) loopEnd = tick;
        if (events.Count == 0) throw new InvalidDataException("A sequence has no events.");
        return new SoundSequence(volume, resolution, tempo, channels, events, loopEvent, loopStart, loopEnd, data.ToArray());
    }

    /// <summary>Seconds from the start to <paramref name="tick"/>, following the tempo marks before it.</summary>
    public double Seconds(int tick)
    {
        double seconds = 0;
        int at = 0, tempo = Tempo;
        foreach (var e in Events)
        {
            if (e.Tick >= tick) break;
            if (e.Kind != SequenceEventKind.Tempo) continue;
            seconds += (e.Tick - at) * 60.0 / (tempo * TicksPerBeat);
            at = e.Tick;
            tempo = e.A;
        }
        return seconds + (tick - at) * 60.0 / (tempo * TicksPerBeat);
    }

    private static int Byte(ReadOnlySpan<byte> data, int at)
    {
        if ((uint)at >= (uint)data.Length) throw new InvalidDataException("A sequence runs past its data.");
        return data[at];
    }
}
