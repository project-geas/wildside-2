// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// The battle's own picture of numbers and labels: BATL entry 0's part <see cref="PagePart"/>, an LZSS 4-bit page of 256
/// by 256, with its 256-colour table in part <see cref="ClutPart"/>. It holds the damage digits 0–9 on a 12-pixel grid
/// from (0, 0), "Miss!", status icons, and the small "HP" and "FP" labels at <see cref="HpLabel"/> and
/// <see cref="FpLabel"/> (14 by 7; the row under each is its box's edge, which the window draws itself), as the footage's battle window shows them (longplay 535.5 s).
/// </summary>
/// <remarks>Established by data inspection of the decoded page against the footage; where the game puts it in video
/// memory is not established.</remarks>
public sealed class BattleSystemArt
{
    public const int Entry = 0, ClutPart = 30, PagePart = 31, Size = 256;
    public static readonly (int X, int Y, int Width, int Height) HpLabel = (176, 0, 14, 7), FpLabel = (176, 8, 14, 7);

    private readonly byte[] _page;

    /// <summary>The page's 256 colours (PlayStation 15-bit words).</summary>
    public ushort[] Colours { get; }

    private BattleSystemArt(byte[] page, ushort[] colours) { _page = page; Colours = colours; }

    public static BattleSystemArt Decode(BattleArchive archive)
    {
        var page = Lzss.Decode(archive.Part(Entry, PagePart), 0);
        if (page.Length < Size * Size / 2) throw new InvalidDataException("The battle's number page is short.");
        var table = archive.Part(Entry, ClutPart);
        if (table.Length < 512) throw new InvalidDataException("The battle's number colours are short.");
        var colours = new ushort[256];
        for (int i = 0; i < 256; i++) colours[i] = BitConverter.ToUInt16(table[(2 * i)..]);
        return new BattleSystemArt(page, colours);
    }

    /// <summary>The 4-bit colour index at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public int Index(int x, int y) => _page[y * (Size / 2) + x / 2] >> 4 * (x & 1) & 0xF;
}
