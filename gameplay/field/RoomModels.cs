// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>One vertex of a room model: three coordinates in map units (y negative is up) and a fourth halfword.</summary>
public readonly record struct RoomModelVertex(short X, short Y, short Z, short W);

/// <summary>
/// The models of an STGMAP room (section 17 of the room, <see cref="FieldRoom.Models"/>, which the game's resource
/// lookup serves as resource 217): a table of 32-bit offsets from the section's start, one per model, whose first entry also gives the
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
/// <para>The object header is four 32-bit words: the vertices' offset and count, then the primitives' offset (16) and
/// count, all from the header. The primitives are the room mesh's records (<see cref="RoomPrimitive"/>: four vertex
/// indices, colours, texture coordinates). Vertices are in the model's own space (a few dozen units around its foot
/// point at y 0): crates, switches, doors and the like that scripts place; where the models stand is not in the room
/// data as far as it is established, so the room view does not draw them. Over all 1,179 rooms there are 13,008
/// models; most have one object. Those counting n objects (23 to 48) start with n such headers, and are read for
/// their first object only. The eight models counting 65 (model 0 of fields 1203–1231) have another layout and their
/// primitives do not decode as these records; every other first object decodes and names only its own vertices.</para>
/// </remarks>
public sealed class RoomModels
{
    /// <summary>The room section that holds the models, and the resource id it is served as.</summary>
    public const int Section = 17, Resource = 200 + Section;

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

    /// <summary>The number of models.</summary>
    public int Count => _offsets.Length;

    /// <summary>The number of objects model <paramref name="model"/> counts (its first word).</summary>
    public int Objects(int model) => BinaryPrimitives.ReadInt32LittleEndian(_data.Span[_offsets[model]..]);

    /// <summary>The primitives of model <paramref name="model"/>'s first object, indexing <see cref="Vertices"/>.</summary>
    public RoomPrimitive[] Primitives(int model)
    {
        if ((uint)model >= (uint)_offsets.Length) throw new ArgumentOutOfRangeException(nameof(model), $"room model {model} is not one of {_offsets.Length}");
        var span = _data.Span;
        int header = _offsets[model] + 4;
        if (header + 16 > span.Length) throw new InvalidDataException($"Room model {model}'s header lies outside its section.");
        long at = header + (long)BinaryPrimitives.ReadUInt32LittleEndian(span[(header + 8)..]);
        long count = BinaryPrimitives.ReadUInt32LittleEndian(span[(header + 12)..]);
        if (at > span.Length || count > span.Length / 12) throw new InvalidDataException($"Room model {model}'s primitives lie outside its section.");
        var primitives = new RoomPrimitive[count];
        int position = (int)at;
        for (int i = 0; i < primitives.Length; i++) primitives[i] = RoomPrimitive.Read(span, ref position, 0);
        return primitives;
    }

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
