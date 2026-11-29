// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// The enemies' names, from the Monster Card list of SYS/MENU.OVR: <see cref="Count"/> records of
/// <see cref="RecordSize"/> bytes at <see cref="TableOffset"/>, record i for battle unit 12 + i
/// (<see cref="EnemyFormation.FirstEnemyId"/>). A record starts with the name (ASCII, ended by a 0 and padded with
/// spaces to 24 bytes); the rest (the unit's Gella, HP and flags, by comparison with the battle units' records) is not
/// read here.
/// </summary>
/// <remarks>
/// Established by data inspection: each of the 459 names equals the name at +0x110 of the unit record (sub-entry 34)
/// of BTL/BATL.BIN's entry 314 + 2 × unit, whose +0x14 is the unit id; the record after the last is blank. The footage's
/// first battles' target windows name their enemy "Kobold" (longplay 536 s), formation 50's unit here. UTIL.OVR holds a
/// copy; MENU.OVR is the menu's own.
/// </remarks>
public sealed class EnemyNames
{
    public const string File = "SYS/MENU.OVR";
    public const int TableOffset = 0xB004, RecordSize = 0x28, NameSize = 24, Count = 459;

    /// <summary>The Album's order (MENU.OVR's Album screen, file +0xA184, run at 0x80192584): <see cref="AlbumEntries"/>
    /// battle units, one a card (the card is the unit − 12); the screen shows a held card's name and "???" for one not
    /// held (0x80190EE0, the placeholder at 0x80190400).</summary>
    public const int AlbumOffset = 0xA184, AlbumEntries = 386;
    public const string NotHeld = "???";
    public IReadOnlyList<int> AlbumOrder { get; private init; } = [];

    private readonly string[] _names;

    private EnemyNames(string[] names) => _names = names;

    /// <summary>The name of battle unit <paramref name="unit"/>, or null when the unit is not an enemy of the list.</summary>
    public string? this[int unit] => unit >= EnemyFormation.FirstEnemyId && unit < EnemyFormation.FirstEnemyId + Count
        ? _names[unit - EnemyFormation.FirstEnemyId] : null;

    /// <summary>Reads the list from the installed MENU.OVR.</summary>
    public static EnemyNames Decode(ReadOnlySpan<byte> overlay)
    {
        if (overlay.Length < TableOffset + Count * RecordSize) throw new InvalidDataException("MENU.OVR is too short for the Monster Card list.");
        var names = new string[Count];
        for (int i = 0; i < Count; i++)
        {
            var field = overlay.Slice(TableOffset + i * RecordSize, NameSize);
            int end = field.IndexOf((byte)0);
            if (end <= 0) throw new InvalidDataException($"MENU.OVR's Monster Card {i} has no name.");
            foreach (byte b in field[..end])
                if (b < 0x20 || b >= 0x7F) throw new InvalidDataException($"MENU.OVR's Monster Card {i} is not a name.");
            names[i] = Encoding.ASCII.GetString(field[..end]);
        }
        var album = new int[AlbumEntries];
        for (int i = 0; i < AlbumEntries; i++) album[i] = BitConverter.ToInt16(overlay[(AlbumOffset + 2 * i)..]);
        return new EnemyNames(names) { AlbumOrder = album };
    }
}
