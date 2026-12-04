// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using System.Text;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The names of the game's items, from WILDARM2.EXE: a table at <see cref="TableOffset"/> of <see cref="Count"/>
/// addresses, one per item number, each of an entry that is one byte (the item's icon) and the name, ASCII ended by a
/// 0. The entries follow the table. Some numbers are unused: their entries are the icon 0xFF, or an icon with an empty
/// name.
/// </summary>
/// <remarks>
/// Established by data inspection: the table's <see cref="Count"/> addresses run in order, and the first addresses the
/// byte right after the table. Item 0 is the Heal Berry and item 0x1D
/// the Mini Carrot, the items field 14's and field 31's chests give in the footage (longplay 514.6 s and 365.5 s; their
/// records' +0x0C). The list goes on past the bag's items to the equipment and ends with "RisingNova".
/// </remarks>
public sealed class ItemNames
{
    /// <summary>The table's file offset.</summary>
    public const int TableOffset = 0x1AB0, DescriptionTableOffset = 0x2DE8, ToolTableOffset = 0x13824;
    public const int Count = 384, ToolCount = 18;
    /// <summary>The icon byte of an unused item number.</summary>
    public const byte Unused = 0xFF;

    private readonly string[] _names;
    private readonly string[] _descriptions;
    private readonly string[] _tools;
    private readonly byte[] _icons;

    private ItemNames(string[] names, string[] descriptions, string[] tools, byte[] icons) { _names = names; _descriptions = descriptions; _tools = tools; _icons = icons; }

    /// <summary>Item <paramref name="item"/>'s icon byte: its icon's palette, 32 + the byte of SY0's (the colour table
    /// column (byte + 17) × 16 on row 480, <see cref="SystemPictures.ItemIcon"/>); <see cref="Unused"/> for an unused
    /// number.</summary>
    public byte Icon(int item) => (uint)item < Count ? _icons[item] : Unused;

    /// <summary>The name of item <paramref name="item"/>: empty for an unused number, null outside the list.</summary>
    public string? this[int item] => (uint)item < Count ? _names[item] : null;

    /// <summary>The help description of item <paramref name="item"/> (from <see cref="DescriptionTableOffset"/>, 0x8001370C).</summary>
    public string Description(int item) => (uint)item < Count ? _descriptions[item] : "";

    /// <summary>The name of tool <paramref name="tool"/> (0..17, from <see cref="ToolTableOffset"/>, 0x80024148).</summary>
    public string Tool(int tool) => (uint)tool < ToolCount ? _tools[tool] : "";

    /// <summary>Reads the list from the installed executable (a PS-X EXE: 0x800 bytes of header, then its text loaded at
    /// the header's +0x18).</summary>
    public static ItemNames Decode(ReadOnlySpan<byte> executable)
    {
        const int Header = 0x800;
        if (executable.Length < Header || executable.Length < TableOffset + Count * 4) throw new InvalidDataException("WILDARM2.EXE is too short for the item names.");
        long load = BitConverter.ToUInt32(executable[0x18..]);
        int length = executable.Length;
        int Offset(long address)
        {
            long offset = address - load + Header;
            if (offset < Header || offset >= length) throw new InvalidDataException($"WILDARM2.EXE's item names address 0x{address:X8} outside the executable.");
            return (int)offset;
        }
        const int table = TableOffset;
        if (Offset(BitConverter.ToUInt32(executable[table..])) != table + Count * 4) throw new InvalidDataException("WILDARM2.EXE's item name table is not followed by its first entry.");
        var names = new string[Count];
        var descriptions = new string[Count];
        var icons = new byte[Count];
        for (int i = 0; i < Count; i++)
        {
            int entry = Offset(BitConverter.ToUInt32(executable[(table + i * 4)..]));
            icons[i] = executable[entry];
            if (executable[entry] == Unused) { names[i] = ""; descriptions[i] = ""; continue; }
            var rest = executable[(entry + 1)..];
            int end = rest.IndexOf((byte)0);
            if (end < 0 || end > 16) throw new InvalidDataException($"WILDARM2.EXE's item {i} has no name.");
            foreach (byte b in rest[..end])
                if (b < 0x20 || b >= 0x7F) throw new InvalidDataException($"WILDARM2.EXE's item {i} is not a name.");
            names[i] = Encoding.ASCII.GetString(rest[..end]);
            int descAt = Offset(BitConverter.ToUInt32(executable[(DescriptionTableOffset + i * 4)..]));
            var descRest = executable[descAt..];
            int descEnd = descRest.IndexOf((byte)0);
            descriptions[i] = descEnd > 0 ? CleanDescription(descRest[..descEnd]) : "";
        }
        var tools = new string[ToolCount];
        for (int i = 0; i < ToolCount; i++)
        {
            int toolAt = Offset(BitConverter.ToUInt32(executable[(ToolTableOffset + i * 4)..]));
            var toolRest = executable[toolAt..];
            int toolEnd = toolRest.IndexOf((byte)0);
            tools[i] = toolEnd > 0 ? Encoding.ASCII.GetString(toolRest[..toolEnd]) : "";
        }
        return new ItemNames(names, descriptions, tools, icons);
    }

    /// <summary>Strips retail inline status-icon escape codes (<c>0x12</c> + two digits, e.g. <c>\x1201</c>) from
    /// item descriptions so plain-text help strips render cleanly.</summary>
    private static string CleanDescription(ReadOnlySpan<byte> raw)
    {
        var sb = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            if (raw[i] == 0x12 && i + 2 < raw.Length && raw[i + 1] >= '0' && raw[i + 1] <= '9' && raw[i + 2] >= '0' && raw[i + 2] <= '9')
            {
                i += 2;
                if (i + 1 < raw.Length && raw[i + 1] == ' ') i++;
                continue;
            }
            if (raw[i] >= 0x20 && raw[i] < 0x7F) sb.Append((char)raw[i]);
        }
        return sb.ToString().Replace("'' & '' ", "", StringComparison.Ordinal).Trim();
    }
}
