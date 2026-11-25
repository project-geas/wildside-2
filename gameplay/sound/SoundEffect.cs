// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Sound;

/// <summary>What a sound-effect event does.</summary>
public enum EffectEventKind : byte
{
    /// <summary>Starts (velocity &gt; 0) or ends (velocity 0) the note <c>Key</c> of keyed program <c>Program</c>.</summary>
    Note,
    /// <summary>Moves controller <c>Controller</c> of the note <c>Key</c> to <c>Value</c> over <c>Duration</c> ticks.</summary>
    Controller,
}

/// <summary>One event of a sound-effect script, at <paramref name="Tick"/> ticks from the effect's start.</summary>
public readonly record struct EffectEvent(int Tick, EffectEventKind Kind, int Key, int Value, int Program, int Controller, int Duration);

/// <summary>
/// A sound effect: a short script of notes on the bank's keyed programs and per-note controller moves. Established
/// from the data alone (all 4,101 scripts of the retail sound-effect banks end exactly where the next one begins):
/// each event is a status byte, its operands, then a MIDI-style variable-length delay (always written with at least
/// two bytes, <c>80 xx</c>):
/// <list type="bullet">
/// <item><c>A0 key velocity program</c>: a note; velocity 0 ends the note.</item>
/// <item><c>B0 controller …</c>: controllers 7 (volume), 10 (pan) and 0x41 (pitch) take <c>duration value program
/// key</c>, a move over time; 1 and 2 (in pairs, like the modulation depth and speed of the music's controllers 1 and
/// 2) and 0x60 take <c>value program key</c>.</item>
/// <item><c>FF 2F 00</c>: the end.</item>
/// </list>
/// The tick rate is not stored; see <see cref="TicksPerSecond"/>.
/// </summary>
public sealed class SoundEffect
{
    /// <summary>
    /// The effects' tick rate. Not established: the effect channel header stores no tempo. 240 per second is assumed
    /// (volume moves of 8–60 ticks, notes of a few hundred ticks).
    /// </summary>
    public const double TicksPerSecond = 240;

    public IReadOnlyList<EffectEvent> Events { get; }

    private SoundEffect(List<EffectEvent> events) => Events = events;

    /// <summary>The tick of the last event.</summary>
    public int Length => Events.Count == 0 ? 0 : Events[^1].Tick;

    /// <summary>Decodes the script at <paramref name="offset"/>; <paramref name="end"/> is the offset after its end mark.</summary>
    public static SoundEffect Decode(ReadOnlySpan<byte> data, int offset, out int end)
    {
        var events = new List<EffectEvent>();
        int at = offset, tick = 0;
        while (true)
        {
            int status = Byte(data, at++);
            if (status == 0xFF)
            {
                if (Byte(data, at) != 0x2F) throw new InvalidDataException($"A sound effect has an unknown mark at {at:X}.");
                end = at + 2;
                return new SoundEffect(events);
            }
            if (status == 0xA0)
            {
                events.Add(new EffectEvent(tick, EffectEventKind.Note, Byte(data, at), Byte(data, at + 1), Byte(data, at + 2), 0, 0));
                at += 3;
            }
            else if (status == 0xB0)
            {
                int controller = Byte(data, at);
                if (controller is 7 or 10 or 0x41)
                {
                    events.Add(new EffectEvent(tick, EffectEventKind.Controller, Byte(data, at + 4), Byte(data, at + 2), Byte(data, at + 3), controller, Byte(data, at + 1)));
                    at += 5;
                }
                else
                {
                    events.Add(new EffectEvent(tick, EffectEventKind.Controller, Byte(data, at + 3), Byte(data, at + 1), Byte(data, at + 2), controller, 0));
                    at += 4;
                }
            }
            else throw new InvalidDataException($"A sound effect has an unknown event {status:X2} at {at - 1:X}.");
            int delay = 0, read;
            do
            {
                read = Byte(data, at++);
                delay = delay << 7 | read & 0x7F;
            } while ((read & 0x80) != 0);
            tick += delay;
        }
    }

    private static int Byte(ReadOnlySpan<byte> data, int at)
    {
        if ((uint)at >= (uint)data.Length) throw new InvalidDataException("A sound effect runs past its bank.");
        return data[at];
    }
}
