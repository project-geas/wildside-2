// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Games.Wild2.Installation;

namespace Wol.Games.Wild2.Sound;

/// <summary>
/// BTL/BATLSND.BIN, the battles' sound images (read from the executable as the user's allowed last resort). The game
/// reads image n by its sectors (0x8002FDBC: from the halfword table at <see cref="SectorTable"/>, image n from sector
/// table[n] to table[n + 1], to 0x8015B000) and installs it as 0x8002FE34 does a field entry: kind 0 as the effects
/// bank (header to 0x80136100, the field effects' place), kind 1 as the music bank and sequence set (the field music's
/// place). A battle loads image G+0x0E as its effects (0 at a new game and at every random encounter) and, when
/// G+0x0C is 0 or more, image G+0x0C as its music (the battle start's states 0x1F5–0x202 of the main loop,
/// 0x8002B0B4). Image 0 is one bank of 37 effects; images 1–13 a music bank with one or two sequences; image 14
/// (sector 857, made for 0x801C3010) is loaded elsewhere.
/// </summary>
public sealed class BattleSoundArchive
{
    public const string File = "BTL/BATLSND.BIN";
    public const uint SectorTable = 0x80027858;
    public const int Images = 15;

    private readonly byte[] _file;
    private readonly int[] _sectors;

    private BattleSoundArchive(byte[] file, int[] sectors) { _file = file; _sectors = sectors; }

    public static BattleSoundArchive Read(ReadOnlySpan<byte> executable, byte[] file)
    {
        var table = GameExecutable.At(executable, SectorTable, 2 * (Images + 1));
        var sectors = new int[Images + 1];
        for (int i = 0; i <= Images; i++) sectors[i] = BitConverter.ToUInt16(table[(2 * i)..]);
        for (int i = 0; i < Images; i++)
            if (sectors[i + 1] <= sectors[i] || sectors[i + 1] * 0x800L > file.Length) throw new InvalidDataException($"BATLSND.BIN image {i} lies outside the file.");
        return new BattleSoundArchive(file, sectors);
    }

    /// <summary>Image <paramref name="n"/>, decoded.</summary>
    public SoundImage Image(int n)
    {
        if ((uint)n >= Images) throw new ArgumentOutOfRangeException(nameof(n), $"BATLSND.BIN has {Images} images.");
        return SoundImage.Decode(_file.AsSpan(_sectors[n] * 0x800, (_sectors[n + 1] - _sectors[n]) * 0x800));
    }
}
