// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Text;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// A shop's lines as its slot's script hands them to the screen (var[1] of system screen 1, 2 or 4): a table of
/// absolute pointers into the slot image, each to a zero-ended line. A line's first <c>@</c> is the message window's
/// code; 0x02 stands for a number (a price or a total).
/// </summary>
public sealed class ShopLines
{
    private readonly string[] _text;

    private ShopLines(string[] text) => _text = text;

    public int Count => _text.Length;

    /// <summary>Reads <paramref name="count"/> lines through the table at <paramref name="tableOffset"/> of
    /// <paramref name="slot"/>'s image (loaded at <paramref name="slotBase"/>).</summary>
    public static ShopLines Read(ReadOnlySpan<byte> slot, uint slotBase, int tableOffset, int count)
    {
        var text = new string[count];
        for (int i = 0; i < count; i++)
        {
            int at = (int)(BinaryPrimitives.ReadUInt32LittleEndian(slot[(tableOffset + 4 * i)..]) - slotBase);
            if (at < 0 || at >= slot.Length) throw new System.IO.InvalidDataException($"Shop line {i} points outside the slot.");
            int end = slot[at..].IndexOf((byte)0);
            text[i] = Encoding.Latin1.GetString(slot.Slice(at, end < 0 ? 0 : end));
        }
        return new ShopLines(text);
    }

    /// <summary>Line <paramref name="line"/> as written, codes included.</summary>
    public string Raw(int line) => _text[line];

    /// <summary>A line with its number code filled with <paramref name="number"/> and the window's code removed.</summary>
    public string Line(int line, int number = 0)
    {
        var text = new StringBuilder();
        foreach (char c in _text[line])
        {
            if (c == '\x02') text.Append(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            else if (c >= ' ' && !(text.Length == 0 && c == '@')) text.Append(c);
        }
        return text.ToString();
    }
}
