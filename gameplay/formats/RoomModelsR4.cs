// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.IO;

namespace Wol.Games.Wild2.Formats;

/// <summary>One vertex of a room model: three coordinates in map units (y negative is up) and a fourth halfword.</summary>
public readonly record struct RoomModelVertex(short X, short Y, short Z, short W);

/// <summary>
/// The models of an STGMAP room (section 17 of the room's section table, which the game's resource lookup serves as
/// resource 217): a table of 32-bit offsets from the section's start, one per model, whose first entry also gives the
/// table's length; each model is a 32-bit object count followed by an object header whose offsets are relative to the
/// header (model +4): +0 the offset of the vertices and +4 their count, then the primitives. Vertices are 8 bytes:
/// x, y, z and a fourth halfword.
/// </summary>
/// <remarks>
/// <para>Established from the installed data: in every room of disc 1 that has a section 17 (1,159 rooms), the table
/// and all 12,708 models' vertex ranges lie inside the section, and 12,620 of the models count one object. That the
/// game serves section 17 as resource 217 was read in the executable's resource lookup (service-table entry 0x88, the
/// user's allowed last resort): ids 200..399 index the pointer table at 0x8015B000, which is where the room's section
/// table is loaded. The slot routine C0073 then takes model <c>n</c> as <c>resource + offset[n]</c>, its vertices from
/// model +4 + [model +4] and their count from [model +8].</para>
/// <para>Only the vertices are decoded; the primitives that follow the object header are not.</para>
/// </remarks>
public sealed class RoomModels
{
    /// <summary>The room section that holds the models, and the resource id it is served as.</summary>
    public const int Section = 17, Resource = 200 + Section;

    /// <summary>The address the room's section table is loaded at; its entries are absolute addresses.</summary>
    public const uint RoomBase = 0x8015B000;

    private readonly ReadOnlyMemory<byte> _data;
    private readonly int[] _offsets;

    /// <summary>Reads the model table of one section-17 image.</summary>
    public RoomModels(ReadOnlyMemory<byte> section)
    {
        var span = section.Span;
        if (span.Length < 4) throw new InvalidDataException("A room's model section is shorter than its table.");
        int first = BinaryPrimitives.ReadInt32LittleEndian(span);
        if (first <= 0 || first % 4 != 0 || first > span.Length) throw new InvalidDataException("A room's model table has an invalid length.");
        _offsets = new int[first / 4];
        for (int i = 0; i < _offsets.Length; i++)
        {
            int offset = BinaryPrimitives.ReadInt32LittleEndian(span[(4 * i)..]);
            if (offset < first || offset > span.Length - 12) throw new InvalidDataException($"Room model {i} lies outside its section.");
            _offsets[i] = offset;
        }
        _data = section;
    }

    /// <summary>
    /// The models of a room image as it is loaded at <see cref="RoomBase"/>: section <see cref="Section"/> runs from
    /// its table entry to the next one's.
    /// </summary>
    public static RoomModels FromRoom(ReadOnlyMemory<byte> room)
    {
        var span = room.Span;
        if (span.Length < 4 * (Section + 2)) throw new InvalidDataException("A room is shorter than its section table.");
        int start = SectionOffset(span, Section), end = SectionOffset(span, Section + 1);
        if (start <= 0 || end < start || end > span.Length) throw new InvalidDataException("A room's model section lies outside the room.");
        return new RoomModels(room[start..end]);
    }

    private static int SectionOffset(ReadOnlySpan<byte> room, int section)
    {
        uint address = BinaryPrimitives.ReadUInt32LittleEndian(room[(4 * section)..]);
        if (address < RoomBase) throw new InvalidDataException($"Room section {section} has no address.");
        return checked((int)(address - RoomBase));
    }

    /// <summary>The number of models.</summary>
    public int Count => _offsets.Length;

    /// <summary>The vertices of model <paramref name="model"/>, in order.</summary>
    public RoomModelVertex[] Vertices(int model)
    {
        if ((uint)model >= (uint)_offsets.Length) throw new ArgumentOutOfRangeException(nameof(model), $"room model {model} is not one of {_offsets.Length}");
        var span = _data.Span;
        int header = _offsets[model] + 4;
        long start = header + (long)BinaryPrimitives.ReadUInt32LittleEndian(span[header..]);
        long count = BinaryPrimitives.ReadUInt32LittleEndian(span[(header + 4)..]);
        if (start + 8 * count > span.Length) throw new InvalidDataException($"Room model {model}'s vertices lie outside its section.");
        var vertices = new RoomModelVertex[count];
        for (int i = 0; i < vertices.Length; i++)
        {
            var vertex = span[(int)(start + 8 * i)..];
            vertices[i] = new RoomModelVertex(BinaryPrimitives.ReadInt16LittleEndian(vertex), BinaryPrimitives.ReadInt16LittleEndian(vertex[2..]),
                BinaryPrimitives.ReadInt16LittleEndian(vertex[4..]), BinaryPrimitives.ReadInt16LittleEndian(vertex[6..]));
        }
        return vertices;
    }
}
