// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// The defeat screen's pictures: BATL entry 2, which the executable's defeat (0x800D39A8) loads and shows through its
/// battle sprite bank 1 (read as the user's allowed last resort). Part 0 is a sprite set (<see cref="SpriteSet"/>, the
/// field's format): sequence 0 the heading, 152 by 24 texels drawn turned a quarter (its corners run down the texture's
/// width), sequences 1 and 2 the two choices (64 and 48 by 24), sequence 3 an eight-key animation of a 32 by 32
/// picture beside the heading. Part 1 is the 256-colour table (row 488) and part 2 the LZSS 8-bit page the parts
/// address (<see cref="Width"/> by <see cref="Height"/> texels, texture page 0x8D at x 832).
/// </summary>
public sealed class BattleDefeatArt
{
    public const int Entry = 2, SetPart = 0, ClutPart = 1, PagePart = 2, Width = 128, Height = 256;
    /// <summary>The sprite set's sequences: the heading, the two choices, the animated picture.</summary>
    public const int Heading = 0, ContinueChoice = 1, EndChoice = 2, Animation = 3;

    private readonly byte[] _page;

    /// <summary>The page's 256 colours (PlayStation 15-bit words).</summary>
    public ushort[] Colours { get; }

    public SpriteSet Set { get; }

    private BattleDefeatArt(SpriteSet set, byte[] page, ushort[] colours) { Set = set; _page = page; Colours = colours; }

    public static BattleDefeatArt Decode(BattleArchive archive)
    {
        var set = archive.Part(Entry, SetPart);
        var page = Lzss.Decode(archive.Part(Entry, PagePart), 0);
        if (page.Length < Width * Height) throw new InvalidDataException("The defeat screen's page is short.");
        var table = archive.Part(Entry, ClutPart);
        if (table.Length < 512) throw new InvalidDataException("The defeat screen's colours are short.");
        var colours = new ushort[256];
        for (int i = 0; i < 256; i++) colours[i] = BitConverter.ToUInt16(table[(2 * i)..]);
        return new BattleDefeatArt(SpriteSet.Decode(set, 0, set.Length), page, colours);
    }

    /// <summary>The 8-bit colour index at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public int Index(int x, int y) => _page[y * Width + x];
}
