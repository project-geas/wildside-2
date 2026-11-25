// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Sound;

/// <summary>
/// A sound image: a block the game copies whole into memory and plays from — SYS/TIT.BIN (the title), SYS/SYSSND.BIN
/// (the resident sounds) and the field's sound entries of STG/STGMAP.BIN (<see cref="Field.StageMap"/>). Established
/// from the data alone:
/// <list type="bullet">
/// <item>The image starts with u32 addresses of its blocks where it is loaded (0x80110000 for TIT.BIN, 0x801A8000 or
/// 0x80198000 for the others), ending with the address of its end and a 0; the first block follows the table
/// (0x20 bytes, 0x10 for one image of BATLSND.BIN).</item>
/// <item>A bank is a header block (<c>SShd</c>) and the sample block after it (<see cref="SoundBank"/>).</item>
/// <item>A sequence is a plain <c>SSsq</c> block (TIT.BIN) or a compressed set: four u32 addresses where the set is
/// loaded (0x80138080 or 0x80132000, plus 0x10 for the first), 0 for none, each the start of a u32 length and an
/// LZSS stream (<see cref="Lzss"/>) of one sequence.</item>
/// </list>
/// The field's entries come in pairs: a sound-effect bank (no sequences; opcode 0x22's second operand, the story
/// defaults 469–471 and 537, slot 23's 1 and slot 70's 8 and 262) and a music bank with one to four sequences (the
/// first operand: 2, 9, 38, 263, …).
/// </summary>
public sealed class SoundImage
{
    public IReadOnlyList<SoundBank> Banks { get; }
    public IReadOnlyList<SoundSequence> Sequences { get; }

    private SoundImage(List<SoundBank> banks, List<SoundSequence> sequences) { Banks = banks; Sequences = sequences; }

    /// <summary>The first music bank (one with programs), or null.</summary>
    public SoundBank? MusicBank => Banks.Count == 0 ? null : FindBank(true);

    /// <summary>The first sound-effect bank, or null.</summary>
    public SoundBank? EffectBank => Banks.Count == 0 ? null : FindBank(false);

    private SoundBank? FindBank(bool music)
    {
        foreach (var bank in Banks) if (music ? bank.Programs.Count > 0 : bank.Effects.Count > 0) return bank;
        return null;
    }

    public static SoundImage Decode(ReadOnlySpan<byte> image)
    {
        // The table ends with a 0 or where the first block begins (the BATLSND.BIN image with a 16-byte table).
        var addresses = new List<uint>();
        int table = SoundBank.I32(image, 0) & 0xFFF;
        for (int at = 0; at < table; at += 4)
        {
            uint address = (uint)SoundBank.I32(image, at);
            if (address == 0) break;
            addresses.Add(address);
        }
        if (addresses.Count < 2) throw new InvalidDataException("A sound image has no blocks.");
        uint load = addresses[0] & ~0xFFFu;
        var starts = new int[addresses.Count];
        for (int i = 0; i < starts.Length; i++)
        {
            long offset = (long)addresses[i] - load;
            if (offset < 0 || offset > image.Length || (i > 0 && offset < starts[i - 1])) throw new InvalidDataException("A sound image's block table is out of order.");
            starts[i] = (int)offset;
        }
        var banks = new List<SoundBank>();
        var sequences = new List<SoundSequence>();
        for (int i = 0; i + 1 < starts.Length; i++)
        {
            var block = image[starts[i]..starts[i + 1]];
            if (SoundBank.IsHeader(block))
            {
                if (i + 2 >= starts.Length) throw new InvalidDataException("A sound bank has no samples.");
                banks.Add(SoundBank.Decode(block, image[starts[i + 1]..starts[i + 2]]));
                i++;
            }
            else if (SoundSequence.IsSequence(block)) sequences.Add(SoundSequence.Decode(block));
            else
            {
                uint set = (uint)SoundBank.I32(block, 0) - 0x10;
                for (int k = 0; k < 4; k++)
                {
                    uint address = (uint)SoundBank.I32(block, k * 4);
                    if (address == 0) continue;
                    long offset = (long)address - set;
                    if (offset < 16 || offset >= block.Length) throw new InvalidDataException("A compressed sequence lies outside its set.");
                    sequences.Add(SoundSequence.Decode(Lzss.Decode(block, (int)offset)));
                }
            }
        }
        return new SoundImage(banks, sequences);
    }
}
