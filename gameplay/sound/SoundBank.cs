// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Sound;

/// <summary>
/// One sample region of a program: the keys it answers, the key its sample sounds at unchanged, and the SPU voice
/// settings its notes start with.
/// </summary>
/// <param name="Fine">Signed tuning of the root key; observed −8…3. Its unit is not established (taken as 1/128 semitone).</param>
/// <param name="Address">The sample's start in the bank's sample data, in bytes (stored in 8-byte SPU units).</param>
/// <param name="Adsr1">The SPU voice's first envelope register, stored as the hardware takes it.</param>
/// <param name="Adsr2">The SPU voice's second envelope register.</param>
/// <param name="BendRange">Semitones of a full pitch bend: 12 in all but three retail regions.</param>
/// <param name="Byte14">0 or 127 in retail banks; its meaning is not established.</param>
/// <param name="Flags">Bits 0x80, 0x20, 0x02 and 0x01 occur. 0x02 is taken as the SPU noise generator (<see cref="Noise"/>);
/// the others' meaning is not established.</param>
public readonly record struct SoundRegion(int LowKey, int HighKey, int RootKey, int Fine, int Address, ushort Adsr1, ushort Adsr2,
    int Volume, int Pan, int BendRange, int Byte14, int Flags)
{
    /// <summary>
    /// A noise region: flag 0x02, found only in sound-effect banks, and exactly those whose sample address is the end
    /// of the bank's samples, so they have no sample: the SPU's noise generator sounds instead.
    /// </summary>
    public bool Noise => (Flags & 0x02) != 0;
}

/// <summary>
/// A program (instrument). Music programs hold regions chosen by key range; a layered program sounds every region whose
/// range holds the key. Sound-effect programs are keyed: region <c>key − FirstKey</c> is the sample of that key.
/// </summary>
public sealed record SoundProgram(int Number, int Volume, int Pan, bool Layered, bool Keyed, int FirstKey, int LastKey, IReadOnlyList<SoundRegion> Regions)
{
    /// <summary>The regions a note of <paramref name="key"/> sounds.</summary>
    public IEnumerable<SoundRegion> RegionsFor(int key)
    {
        if (Keyed)
        {
            if (key >= FirstKey && key <= LastKey && key - FirstKey < Regions.Count) yield return Regions[key - FirstKey];
            yield break;
        }
        foreach (var region in Regions)
        {
            if (key < region.LowKey || key > region.HighKey) continue;
            yield return region;
            if (!Layered) yield break;
        }
    }
}

/// <summary>
/// A sound bank: an <c>SShd</c> header block and the sample data (PS-ADPCM, as the SPU plays it) that follows it in the
/// sound image. Established from the data alone:
/// <list type="bullet">
/// <item>The header block starts with u32 header length (the block's, less its alignment), u32 sample-data length, u32 0,
/// <c>SShd</c>, then eight u32 section offsets from the block's start (−1: absent).</item>
/// <item>Section 0 (music banks): u16 last program number, then that many plus one u16 offsets from the section
/// (0xFFFF: no program). A program is 8 bytes — regions less one (bit 0x80: layered), volume, pan, 0, 12, 127, 0, 0 —
/// then 16 bytes per region: low key, high key, root key, signed fine tune, u16 sample address / 8, u16 ADSR1, u16
/// ADSR2, 0, volume, pan, bend range, a byte of 0 or 127, flags.</item>
/// <item>Section 1: u16, then 128 bytes that are 0…127 in every retail bank (not used here).</item>
/// <item>Section 2: u16 last number, then u16 offsets from the section to 64-byte waves (sine, triangle and square
/// shapes around 0x80): the modulation waves.</item>
/// <item>Section 3 (sound-effect banks): u16 0, u16 4, u16 last effect number, then u16 offsets from the section to
/// each effect's script (<see cref="SoundEffect"/>); every script ends exactly where the next begins.</item>
/// <item>Section 4 (sound-effect banks): a 12-byte header and 4 zero bytes, 24 channel records of 16 bytes (one per
/// SPU voice), then a program table like section 0 whose programs are keyed: the 8-byte program is 0xFF, volume, pan,
/// 0, 12, 127, first key, last key, followed by one region per key.</item>
/// </list>
/// </summary>
public sealed class SoundBank
{
    public const int AdpcmBlock = 16;

    /// <summary>Music programs by number (section 0); empty in a sound-effect bank.</summary>
    public IReadOnlyDictionary<int, SoundProgram> Programs { get; }

    /// <summary>Sound-effect programs by number (section 4); empty in a music bank.</summary>
    public IReadOnlyDictionary<int, SoundProgram> EffectPrograms { get; }

    /// <summary>The effects' scripts by effect number (section 3).</summary>
    public IReadOnlyList<SoundEffect> Effects { get; }

    /// <summary>Modulation waves by number (section 2): 64 unsigned samples around 0x80.</summary>
    public IReadOnlyDictionary<int, byte[]> Waves { get; }

    /// <summary>The PS-ADPCM sample data, uploaded whole to SPU memory; region addresses are offsets into it.</summary>
    public byte[] Samples { get; }

    /// <summary>The header block as stored (with its alignment), which the sound driver reads in place while it plays.</summary>
    public byte[] Header { get; }

    private SoundBank(Dictionary<int, SoundProgram> programs, Dictionary<int, SoundProgram> effectPrograms, List<SoundEffect> effects,
        Dictionary<int, byte[]> waves, byte[] samples, byte[] header)
    {
        Programs = programs; EffectPrograms = effectPrograms; Effects = effects; Waves = waves; Samples = samples; Header = header;
    }

    /// <summary>True when the block is a bank header (<c>SShd</c> after its 12-byte head).</summary>
    public static bool IsHeader(ReadOnlySpan<byte> block) => block.Length >= 0x30 && block[12] == 'S' && block[13] == 'S' && block[14] == 'h' && block[15] == 'd';

    /// <summary>Decodes a bank from its header block and the sample block after it.</summary>
    public static SoundBank Decode(ReadOnlySpan<byte> header, ReadOnlySpan<byte> samples)
    {
        if (!IsHeader(header)) throw new InvalidDataException("A sound bank has no SShd header.");
        byte[] block = header.ToArray();
        int headerLength = I32(header, 0), sampleLength = I32(header, 4);
        if (headerLength < 0x30 || headerLength > header.Length) throw new InvalidDataException("A sound bank's header is cut short.");
        if (sampleLength <= 0 || sampleLength > samples.Length) throw new InvalidDataException("A sound bank's samples are cut short.");
        header = header[..headerLength];
        var sections = new int[8];
        for (int i = 0; i < 8; i++) sections[i] = I32(header, 0x10 + i * 4);

        var programs = new Dictionary<int, SoundProgram>();
        if (sections[0] >= 0) ReadPrograms(header, sections[0], keyed: false, programs);
        var effectPrograms = new Dictionary<int, SoundProgram>();
        var effects = new List<SoundEffect>();
        if (sections[3] >= 0)
        {
            if (sections[4] < 0) throw new InvalidDataException("A sound-effect bank has no programs.");
            int table = sections[3], last = U16(header, table + 4);
            if (U16(header, table) != 0 || U16(header, table + 2) != 4) throw new InvalidDataException("A sound-effect table has an unknown head.");
            for (int number = 0; number <= last; number++)
            {
                int start = table + U16(header, table + 6 + number * 2);
                int end = number < last ? table + U16(header, table + 8 + number * 2) : header.Length;
                var effect = SoundEffect.Decode(header, start, out int stop);
                if (number < last && stop != end) throw new InvalidDataException($"Sound effect {number} does not end where the next begins.");
                effects.Add(effect);
            }
            ReadPrograms(header, sections[4] + 16 + 24 * 16, keyed: true, effectPrograms);
        }
        var waves = new Dictionary<int, byte[]>();
        if (sections[2] >= 0)
        {
            int table = sections[2], last = U16(header, table);
            for (int number = 0; number <= last; number++)
            {
                int offset = U16(header, table + 2 + number * 2);
                if (offset == 0xFFFF) continue;
                if (table + offset + 64 > header.Length) throw new InvalidDataException($"Wave {number} lies outside its bank.");
                waves[number] = header.Slice(table + offset, 64).ToArray();
            }
        }
        var bank = new SoundBank(programs, effectPrograms, effects, waves, samples[..sampleLength].ToArray(), block);
        foreach (var program in programs.Values) foreach (var region in program.Regions) if (!region.Noise) bank.SampleBlocks(region.Address);
        foreach (var program in effectPrograms.Values) foreach (var region in program.Regions) if (!region.Noise) bank.SampleBlocks(region.Address);
        return bank;
    }

    /// <summary>
    /// The number of 16-byte PS-ADPCM blocks of the sample at <paramref name="address"/>, up to and including the
    /// block whose flags end it (flag bit 0). Checks each block's head: a shift of at most 12 and a filter of at most
    /// 4. Throws when the sample runs past the bank. No sound is decoded here: the SPU decodes it.
    /// </summary>
    public int SampleBlocks(int address)
    {
        if (address < 0 || address % AdpcmBlock != 0) throw new InvalidDataException($"A sample address {address:X} is not a block start.");
        for (int block = address; block + AdpcmBlock <= Samples.Length; block += AdpcmBlock)
        {
            int head = Samples[block], flags = Samples[block + 1];
            if ((head & 0x0F) > 12 || (head >> 4 & 7) > 4) throw new InvalidDataException($"The sample at {address:X} has a bad block head at {block:X}.");
            if ((flags & 1) != 0) return (block - address) / AdpcmBlock + 1;
        }
        throw new InvalidDataException($"The sample at {address:X} runs past its bank.");
    }

    private static void ReadPrograms(ReadOnlySpan<byte> header, int table, bool keyed, Dictionary<int, SoundProgram> into)
    {
        int last = U16(header, table);
        for (int number = 0; number <= last; number++)
        {
            int offset = U16(header, table + 2 + number * 2);
            if (offset == 0xFFFF) continue;
            int at = table + offset;
            if (at + 8 > header.Length) throw new InvalidDataException($"Program {number} lies outside its bank.");
            int head = header[at], firstKey = header[at + 6], lastKey = header[at + 7];
            if (keyed && (head != 0xFF || lastKey < firstKey)) throw new InvalidDataException($"Sound-effect program {number} is not keyed.");
            int count = keyed ? lastKey - firstKey + 1 : (head & 0x7F) + 1;
            if (at + 8 + count * 16 > header.Length) throw new InvalidDataException($"Program {number}'s regions lie outside its bank.");
            var regions = new SoundRegion[count];
            for (int r = 0; r < count; r++)
            {
                var region = header.Slice(at + 8 + r * 16, 16);
                regions[r] = new SoundRegion(region[0], region[1], region[2], (sbyte)region[3], U16(region, 4) * 8, (ushort)U16(region, 6),
                    (ushort)U16(region, 8), region[11], region[12], region[13], region[14], region[15]);
            }
            into[number] = new SoundProgram(number, header[at + 1], header[at + 2], !keyed && (head & 0x80) != 0, keyed,
                keyed ? firstKey : 0, keyed ? lastKey : 127, regions);
        }
    }

    internal static int U16(ReadOnlySpan<byte> data, int offset)
    {
        if (offset < 0 || offset + 2 > data.Length) throw new InvalidDataException("A sound table points outside its data.");
        return data[offset] | data[offset + 1] << 8;
    }

    internal static int I32(ReadOnlySpan<byte> data, int offset)
    {
        if (offset < 0 || offset + 4 > data.Length) throw new InvalidDataException("A sound table points outside its data.");
        return data[offset] | data[offset + 1] << 8 | data[offset + 2] << 16 | data[offset + 3] << 24;
    }
}
