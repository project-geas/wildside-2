// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;

namespace Wol.Games.Wild2.Formats;

/// <summary>
/// The LZSS compression Wild Arms 2 stores its pictures and music sequences in: a 32-bit little-endian decoded size, then groups of a
/// flag byte and eight items, read from the flag's lowest bit. A set bit is one literal byte; a clear bit is a
/// two-byte reference into a 4096-byte window of the bytes already decoded (initially zero, written from 4078): the
/// first byte and the second's high nibble give the window position, the second's low nibble the length less 3.
/// </summary>
public static class Lzss
{
    private const int Window = 4096, Start = Window - 18;

    /// <summary>Decodes the stream that starts (with its size) at <paramref name="offset"/>.</summary>
    public static byte[] Decode(ReadOnlySpan<byte> data, int offset) => Decode(data, offset, out _);

    /// <summary>Decodes the stream at <paramref name="offset"/>; <paramref name="consumed"/> is its stored length, size
    /// word included.</summary>
    public static byte[] Decode(ReadOnlySpan<byte> data, int offset, out int consumed)
    {
        if (offset < 0 || offset + 4 > data.Length) throw new InvalidDataException("A compressed stream lies outside its file.");
        int size = BitConverter.ToInt32(data.Slice(offset, 4));
        if (size <= 0 || size > 1 << 24) throw new InvalidDataException("A compressed stream has an invalid size.");
        var output = new byte[size];
        Span<byte> window = stackalloc byte[Window];
        window.Clear();
        int written = 0, position = Start, input = offset + 4;
        while (written < size)
        {
            if (input >= data.Length) throw new InvalidDataException("A compressed stream ends early.");
            int flags = data[input++];
            for (int bit = 0; bit < 8 && written < size; bit++)
            {
                if ((flags >> bit & 1) != 0)
                {
                    if (input >= data.Length) throw new InvalidDataException("A compressed stream ends early.");
                    byte value = data[input++];
                    output[written++] = value;
                    window[position] = value;
                    position = (position + 1) & (Window - 1);
                    continue;
                }
                if (input + 1 >= data.Length) throw new InvalidDataException("A compressed stream ends early.");
                int source = data[input] | (data[input + 1] & 0xF0) << 4, length = (data[input + 1] & 0x0F) + 3;
                input += 2;
                for (int i = 0; i < length && written < size; i++)
                {
                    byte value = window[(source + i) & (Window - 1)];
                    output[written++] = value;
                    window[position] = value;
                    position = (position + 1) & (Window - 1);
                }
            }
        }
        consumed = input - offset;
        return output;
    }
}
