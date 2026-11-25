// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Sound;

/// <summary>One write to an SPU register at a sample frame: <c>Register</c> is the byte offset from 0x1F801C00.</summary>
public readonly record struct SpuWrite(long Frame, int Register, ushort Value);

/// <summary>
/// What the SPU must do to play one piece: the bank's samples to upload at <see cref="SampleAddress"/>, the register
/// writes in frame order, the frames to render, and the frames of the loop the rendered sound repeats (-1: none).
/// </summary>
public sealed record SpuScore(byte[] Samples, int SampleAddress, IReadOnlyList<SpuWrite> Writes, long Frames, long LoopBegin, long LoopEnd);

/// <summary>
/// Wild Arms 2's sound driver, as far as the data establishes it: it turns a sequence or a sound effect and its bank
/// into SPU voice register writes (<see cref="SpuScore"/>), which the shared engine's SPU renders. Only what the data
/// shows is played; see the remarks for the established and the assumed rules.
/// </summary>
/// <remarks>
/// <para><b>From the data</b>: notes pick their program's regions by key (all matching regions for a layered
/// program); a region's ADSR words are written to the voice as stored; its sample starts at the bank's SPU address plus
/// the region's address; pitch is 0x1000 (44.1 kHz) at the region's root key, a semitone per key, with pitch bend
/// (one byte, 0x40 centre) over the region's bend range; loops follow controller 99 (20 start, 30 end); tempo marks
/// change the beats per minute; effect pitch moves are in cents (retail values are ±100, ±10, 70 …).</para>
/// <para><b>Assumed</b> (not established): volume is the product of velocity, channel volume (controller 7), program,
/// region and sequence volume over 127 each; pan adds the channel, program and region pans around 64 and splits
/// linearly; a region's fine tune is 1/128 semitone; sound-effect ticks run at <see cref="SoundEffect.TicksPerSecond"/>.
/// Not played: modulation (controllers 1 and 2 with the bank's waves), effect controller 0x60, the region flags and
/// reverb (the hardware reverb settings the game uses are not in its data files).</para>
/// </remarks>
public sealed class SoundDriver
{
    public const int SampleRate = 44100, Voices = 24;

    /// <summary>
    /// How much longer the console takes over a sequence than its tempo marks say. Measured on the reference footage's
    /// sound (chroma self-similarity, 11.6 ms resolution, whose clock agrees with the disc's opening movie to 0.01%):
    /// the Withered Ruins theme loops every 60.709 s against 60.504 s by the marks, the truck theme (140 BPM, 96 beats)
    /// every 41.285 s against 41.143 s; both are 1.00345 times longer. Where the driver's clock loses the 0.345% is not
    /// established.
    /// </summary>
    public const double TempoClock = 1.00345;
    /// <summary>Where banks are uploaded: after the SPU's capture buffers (0x0000–0x0FFF).</summary>
    public const int SampleAddress = 0x1000;
    private const int MainVolumeLeft = 0x180, MainVolumeRight = 0x182, KeyOn = 0x188, KeyOff = 0x18C, NoiseOn = 0x194, Control = 0x1AA;
    /// <summary>Frames rendered after a piece that plays once, for its notes' release.</summary>
    private const int Tail = SampleRate * 2;

    private sealed class Voice
    {
        public int Channel = -1, Key = -1;
        public long Started = -1, Released = -1;
        public SoundRegion Region;
        public double Base;
        public int PanOffset;
        public bool Held => Started >= 0 && Released < 0;
    }

    private readonly List<SpuWrite> _writes = new();
    private readonly Voice[] _voices = new Voice[Voices];
    private long _frame;
    private int _noise;

    private SoundDriver()
    {
        for (int i = 0; i < Voices; i++) _voices[i] = new Voice();
        Write(Control, 0xC000);
        Write(MainVolumeLeft, 0x3FFF);
        Write(MainVolumeRight, 0x3FFF);
    }

    /// <summary>
    /// The score of a music sequence on its bank. A looping sequence plays its introduction and its loop twice; the
    /// second time round is the loop to repeat, so notes sounding over the loop point are heard as they are on the
    /// console. One that plays once ends two seconds after its last event.
    /// </summary>
    public static SpuScore Sequence(SoundSequence sequence, SoundBank bank)
    {
        var driver = new SoundDriver();
        var channels = new (int Program, int Volume, int Pan, int Bend)[16];
        for (int i = 0; i < 16; i++) channels[i] = (sequence.Channels[i].Program, sequence.Channels[i].Volume, sequence.Channels[i].Pan, 0x40);
        double seconds = 0;
        int tempo = sequence.Tempo, loopTempo = tempo, tick = 0, passes = 0;
        long loopBegin = -1, loopEnd = -1;
        for (int index = 0; index < sequence.Events.Count; index++)
        {
            var e = sequence.Events[index];
            seconds += (e.Tick - tick) * 60.0 * TempoClock / (tempo * sequence.TicksPerBeat);
            tick = e.Tick;
            driver._frame = (long)Math.Round(seconds * SampleRate);
            if (sequence.Loops && index == sequence.LoopEvent) loopTempo = tempo;
            ref var channel = ref channels[e.Channel];
            switch (e.Kind)
            {
                case SequenceEventKind.Tempo: tempo = e.A; break;
                case SequenceEventKind.Program: channel.Program = e.A; break;
                case SequenceEventKind.NoteOff: driver.Release(e.Channel, e.A); break;
                case SequenceEventKind.NoteOn:
                    if (e.B == 0) { driver.Release(e.Channel, e.A); break; }
                    if (!bank.Programs.TryGetValue(channel.Program, out var program)) break;
                    foreach (var region in program.RegionsFor(e.A))
                    {
                        double level = e.B / 127.0 * (program.Volume / 127.0) * (sequence.Volume / 127.0);
                        driver.Start(e.Channel, e.A, region, level, channel.Volume, channel.Pan, program.Pan - 64, (channel.Bend - 0x40) / 64.0 * region.BendRange * 100);
                    }
                    break;
                case SequenceEventKind.PitchBend:
                    channel.Bend = e.A;
                    foreach (var voice in driver.Sounding(e.Channel)) driver.Tune(voice, (e.A - 0x40) / 64.0 * voice.Region.BendRange * 100);
                    break;
                case SequenceEventKind.Controller when e.A == 7:
                    channel.Volume = e.B;
                    foreach (var voice in driver.Sounding(e.Channel)) driver.Level(voice, channel.Volume, channel.Pan);
                    break;
                case SequenceEventKind.Controller when e.A == 10:
                    channel.Pan = e.B;
                    foreach (var voice in driver.Sounding(e.Channel)) driver.Level(voice, channel.Volume, channel.Pan);
                    break;
                case SequenceEventKind.Controller when e.A == 99 && e.B == 30 && sequence.Loops:
                    passes++;
                    if (passes == 1) loopBegin = driver._frame;
                    if (passes == 2) { loopEnd = driver._frame; index = sequence.Events.Count; break; }
                    index = sequence.LoopEvent - 1;
                    tick = sequence.LoopStart;
                    tempo = loopTempo;
                    break;
            }
        }
        long frames = loopEnd >= 0 ? loopEnd : driver._frame + Tail;
        return new SpuScore(bank.Samples, SampleAddress, driver._writes, frames, loopBegin, loopEnd);
    }

    /// <summary>The score of one sound effect on its bank, ending two seconds after its last event.</summary>
    public static SpuScore Effect(SoundEffect effect, SoundBank bank)
    {
        var driver = new SoundDriver();
        // A note's moving controllers: volume and pan (0–127) and pitch in cents, each a ramp from a start frame.
        var ramps = new Dictionary<(int Key, int Controller), (double From, double To, long Start, long Length)>();
        var levels = new Dictionary<int, (double Volume, double Pan, double Cents)>();
        long last = 0;
        void Apply(long until)
        {
            // Step the ramps every effect tick up to the frame, as the driver steps them on its timer.
            long step = (long)(SampleRate / SoundEffect.TicksPerSecond);
            for (long frame = driver._frame; frame <= until && ramps.Count > 0; frame += step)
            {
                driver._frame = frame;
                foreach (var ((key, controller), ramp) in ramps)
                {
                    double t = ramp.Length <= 0 ? 1 : Math.Clamp((frame - ramp.Start) / (double)ramp.Length, 0, 1);
                    double value = ramp.From + (ramp.To - ramp.From) * t;
                    var level = levels.GetValueOrDefault(key, (127, 64, 0));
                    level = controller switch { 7 => (value, level.Pan, level.Cents), 10 => (level.Volume, value, level.Cents), _ => (level.Volume, level.Pan, value) };
                    levels[key] = level;
                    foreach (var voice in driver.Sounding(-1))
                    {
                        if (voice.Key != key) continue;
                        if (controller == 0x41) driver.Tune(voice, level.Cents);
                        else driver.Level(voice, (int)Math.Round(level.Volume), (int)Math.Round(level.Pan));
                    }
                }
                foreach (var done in new List<(int, int)>(ramps.Keys)) if (frame >= ramps[done].Start + ramps[done].Length) ramps.Remove(done);
            }
            driver._frame = until;
        }
        foreach (var e in effect.Events)
        {
            long frame = (long)Math.Round(e.Tick / SoundEffect.TicksPerSecond * SampleRate);
            Apply(frame);
            last = frame;
            if (e.Kind == EffectEventKind.Note)
            {
                if (e.Value == 0) { driver.Release(-1, e.Key); continue; }
                if (!bank.EffectPrograms.TryGetValue(e.Program, out var program)) continue;
                levels[e.Key] = (127, 64, 0);
                foreach (var region in program.RegionsFor(e.Key))
                    driver.Start(-1, e.Key, region, e.Value / 127.0 * (program.Volume / 127.0), 127, 64, program.Pan - 64, 0);
                continue;
            }
            if (e.Controller is not (7 or 10 or 0x41)) continue;
            var current = levels.GetValueOrDefault(e.Key, (127, 64, 0));
            double from = e.Controller switch { 7 => current.Volume, 10 => current.Pan, _ => current.Cents };
            double to = e.Controller == 0x41 ? (sbyte)e.Value : e.Value;
            ramps[(e.Key, e.Controller)] = (from, to, frame, (long)Math.Round(e.Duration / SoundEffect.TicksPerSecond * SampleRate));
        }
        long end = last;
        foreach (var ramp in ramps.Values) end = Math.Max(end, ramp.Start + ramp.Length);
        Apply(end);
        return new SpuScore(bank.Samples, SampleAddress, driver._writes, end + Tail, -1, -1);
    }

    private IEnumerable<Voice> Sounding(int channel)
    {
        foreach (var voice in _voices) if (voice.Held && (channel < 0 || voice.Channel == channel)) yield return voice;
    }

    private void Start(int channel, int key, SoundRegion region, double level, int volume, int pan, int panOffset, double cents)
    {
        // A free voice, else the one released longest ago, else the oldest note.
        Voice? chosen = null;
        foreach (var voice in _voices) if (voice.Started < 0) { chosen = voice; break; }
        if (chosen == null)
            foreach (var voice in _voices)
                if (voice.Released >= 0 && (chosen == null || voice.Released < chosen.Released)) chosen = voice;
        if (chosen == null)
            foreach (var voice in _voices)
                if (chosen == null || voice.Started < chosen.Started) chosen = voice;
        var target = chosen!;
        int number = Array.IndexOf(_voices, target), at = number * 0x10;
        target.Channel = channel; target.Key = key; target.Region = region; target.Started = _frame; target.Released = -1;
        target.Base = level * (region.Volume / 127.0);
        target.PanOffset = panOffset + region.Pan - 64;
        Write(KeyOff + (number >> 4) * 2, (ushort)(1 << (number & 15)));
        // A noise region sounds the SPU's noise generator; its clock (SPU control bits 8–13) is taken from the key,
        // which is an assumption. The voice's sample address is still written, as the hardware needs one.
        int noise = region.Noise ? _noise | 1 << number : _noise & ~(1 << number);
        if (noise != _noise)
        {
            _noise = noise;
            Write(NoiseOn, (ushort)noise);
            Write(NoiseOn + 2, (ushort)(noise >> 16));
        }
        if (region.Noise) Write(Control, (ushort)(0xC000 | (key & 0x3F) << 8));
        Write(at + 0x6, (ushort)((SampleAddress + region.Address) >> 3));
        Write(at + 0x8, region.Adsr1);
        Write(at + 0xA, region.Adsr2);
        Tune(target, cents);
        Level(target, volume, pan);
        Write(KeyOn + (number >> 4) * 2, (ushort)(1 << (number & 15)));
    }

    private void Release(int channel, int key)
    {
        for (int number = 0; number < Voices; number++)
        {
            var voice = _voices[number];
            if (!voice.Held || voice.Key != key || (channel >= 0 && voice.Channel != channel)) continue;
            voice.Released = _frame;
            Write(KeyOff + (number >> 4) * 2, (ushort)(1 << (number & 15)));
        }
    }

    private void Tune(Voice voice, double cents)
    {
        double semitones = voice.Key - voice.Region.RootKey + voice.Region.Fine / 128.0 + cents / 100.0;
        int pitch = (int)Math.Round(0x1000 * Math.Pow(2, semitones / 12));
        Write(Array.IndexOf(_voices, voice) * 0x10 + 0x4, (ushort)Math.Clamp(pitch, 0, 0x3FFF));
    }

    private void Level(Voice voice, int volume, int pan)
    {
        double level = voice.Base * (volume / 127.0) * 0x3FFF;
        double place = Math.Clamp(pan + voice.PanOffset, 0, 127) / 127.0;
        int at = Array.IndexOf(_voices, voice) * 0x10;
        Write(at + 0x0, (ushort)Math.Clamp((int)Math.Round(level * Math.Min(1, 2 * (1 - place))), 0, 0x3FFF));
        Write(at + 0x2, (ushort)Math.Clamp((int)Math.Round(level * Math.Min(1, 2 * place)), 0, 0x3FFF));
    }

    private void Write(int register, ushort value) => _writes.Add(new SpuWrite(_frame, register, value));
}
