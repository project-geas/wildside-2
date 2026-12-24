// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// A room's mesh (section 19, decompressed). Layout, in 16-bit little-endian values:
/// <list type="bullet">
/// <item>+0x00: the grid size, columns in the low byte and rows in the high byte; the room is cut into cells of
/// <see cref="CellSize"/> field units (columns = ceil(width / 128), rows = ceil(depth / 128) in every room).</item>
/// <item>+0x02, +0x04: the room's width (x) and depth (z); +0x06: its lowest height (y, negative is up).</item>
/// <item>+0x08: the vertex table's offset less 0x10, and +0x0C the vertex count (both 16 bits: in meshes over 64 KiB
/// the offsets wrap, and the vertex table is the last <c>8 * count</c> bytes).</item>
/// <item>+0x10: per cell, (offset less 0x10, a size): offsets wrap at 64 KiB too, and only ever rise. A cell's
/// primitives run from its offset to the next cell's (the last to the vertex table); an empty cell repeats the next
/// offset. The second value is roughly half the cell's bytes; its use is not established.</item>
/// <item>Vertices: (x, y, z, w) as signed 16-bit values; y is negative upward. w is 0 in most vertices and otherwise a
/// negative multiple of 16; its meaning is not established.</item>
/// <item>Primitives: four vertex indices (a triangle's fourth is 0 and unused; a quad may use vertex 0), then the
/// GPU command word (r, g, b, code) with one more colour word per further vertex for gouraud codes, then one
/// (u, v, word) per vertex for textured codes, the first word being the colour table (CLUT) and the second the
/// texture page. The code is a GPU polygon command (0x20 to 0x3E): bit 1 semi-transparent, bit 2 textured, bit 3
/// quad, bit 4 gouraud; bit 0 (raw texture) is never set, so textures are always modulated by the colour.</item>
/// </list>
/// Every room's cells end exactly where the next one starts and every index is in range (all 1,176 meshes).
/// The layout is confirmed byte for byte (22 December 2026): field 13's first primitive of cell 0 is
/// <c>58 00 5c 00 59 00 5d 00 | 54 40 2c | 2c 88 d0 82 78 a6 d0 07 00 88 ee 80 00 a6 ee 00 00</c> --
/// the four vertex indices, the colour (84, 64, 44), the code 0x2C (a quad, textured, not gouraud) and the
/// sixteen bytes of the texture block: the four uv pairs two bytes apart (136, 208), (166, 208), (136, 238),
/// (166, 238), with the colour table 0x7882 at +2, the texture page 0x0007 at +6 and the attribute 0x0080 at +10.
/// The cell table's cells are eight bytes each: the offset less 0x10 (a 16-bit value, the high halfword of the
/// 32-bit entry being the cell's size) and that size, which is zero for the empty cells.
/// </summary>
public sealed class RoomMesh
{
    public const int CellSize = 128;

    /// <summary>The cells that hold no primitives: their start is the next cell's (a reading aid).</summary>
    public IReadOnlyList<int> EmptyCells { get; }

    public int Columns { get; }
    public int Rows { get; }
    public int Width { get; }
    public int Depth { get; }
    public int LowestY { get; }
    public IReadOnlyList<RoomVertex> Vertices { get; }
    public IReadOnlyList<RoomPrimitive> Primitives { get; }
    /// <summary>The grid's first cell in the world's cells: the world map's grid reaches past the world's edge, where
    /// the tiles that wrap round are drawn (<see cref="WorldMap.Around"/>).</summary>
    public int OriginColumn { get; }
    public int OriginRow { get; }

    private RoomMesh(int columns, int rows, int width, int depth, int lowest, RoomVertex[] vertices, List<RoomPrimitive> primitives,
        List<int> emptyCells, int originColumn = 0, int originRow = 0)
    {
        Columns = columns; Rows = rows; Width = width; Depth = depth; LowestY = lowest;
        Vertices = vertices; Primitives = primitives; EmptyCells = emptyCells;
        OriginColumn = originColumn; OriginRow = originRow;
    }

    /// <summary>
    /// Meshes put side by side: each part's vertices moved by its origin (whole field units), its primitives' cells
    /// placed on a grid of <paramref name="columns"/> × <paramref name="rows"/> cells of <see cref="CellSize"/> from (0, 0)
    /// (a part's cell c is its column c mod its columns, row c / its columns).
    /// </summary>
    public static RoomMesh Join(IReadOnlyList<(RoomMesh Mesh, int OriginX, int OriginZ)> parts, int columns, int rows,
        int originColumn = 0, int originRow = 0)
    {
        var vertices = new List<RoomVertex>();
        var primitives = new List<RoomPrimitive>();
        int lowest = 0;
        foreach (var (mesh, x, z) in parts)
        {
            int offset = vertices.Count;
            foreach (var v in mesh.Vertices) vertices.Add(new RoomVertex(checked((short)(v.X + x)), v.Y, checked((short)(v.Z + z)), v.W));
            int baseColumn = x / CellSize, baseRow = z / CellSize;
            foreach (var primitive in mesh.Primitives)
            {
                int cell = (baseRow + primitive.Cell / mesh.Columns - originRow) * columns + baseColumn + primitive.Cell % mesh.Columns - originColumn;
                primitives.Add(primitive.Shifted(offset).InCell(cell));
            }
            lowest = Math.Min(lowest, mesh.LowestY);
        }
        return new RoomMesh(columns, rows, columns * CellSize, rows * CellSize, lowest, vertices.ToArray(), primitives,
            [], originColumn, originRow);
    }

    /// <summary>Decodes a decompressed mesh section. Throws <see cref="InvalidDataException"/> when it does not hold together.</summary>
    public static RoomMesh Decode(byte[] mesh)
    {
        if (mesh.Length < 0x10) throw new InvalidDataException("A room mesh is short.");
        ushort U(int offset) => BitConverter.ToUInt16(mesh, offset);
        int columns = mesh[0], rows = mesh[1], cells = columns * rows, count = U(0x0C);
        int vertexStart = mesh.Length - 8 * count;
        if (cells == 0 || 0x10 + 4 * cells > vertexStart || ((vertexStart - 0x10) & 0xFFFF) != U(0x08))
            throw new InvalidDataException("A room mesh's vertex table is not where its header says.");
        var vertices = new RoomVertex[count];
        for (int i = 0; i < count; i++)
        {
            int at = vertexStart + 8 * i;
            vertices[i] = new RoomVertex(BitConverter.ToInt16(mesh, at), BitConverter.ToInt16(mesh, at + 2),
                BitConverter.ToInt16(mesh, at + 4), BitConverter.ToInt16(mesh, at + 6));
        }
        var starts = new int[cells + 1];
        int high = 0;
        for (int cell = 0; cell < cells; cell++)
        {
            int start = U(0x10 + 4 * cell) + 0x10 + high;
            if (cell > 0 && start < starts[cell - 1]) { high += 0x10000; start += 0x10000; }
            starts[cell] = start;
        }
        starts[cells] = vertexStart;
        // The cells that are empty: their start is the next cell's, so they hold no primitives.
        var empty = new List<int>();
        for (int cell = 0; cell < cells; cell++)
            if (starts[cell] == starts[cell + 1]) empty.Add(cell);
        var primitives = new List<RoomPrimitive>();
        for (int cell = 0; cell < cells; cell++)
        {
            int at = starts[cell];
            if (at < 0x10 + 4 * cells || starts[cell + 1] > vertexStart) throw new InvalidDataException($"Mesh cell {cell} lies outside the mesh.");
            while (at < starts[cell + 1])
            {
                var primitive = RoomPrimitive.Read(mesh, ref at, cell);
                for (int k = 0; k < primitive.Corners; k++)
                    if (primitive.Indices[k] >= count) throw new InvalidDataException($"Mesh cell {cell} names vertex {primitive.Indices[k]} of {count}.");
                primitives.Add(primitive);
            }
            if (at != starts[cell + 1]) throw new InvalidDataException($"Mesh cell {cell} does not end where the next begins.");
        }
        return new RoomMesh(columns, rows, U(2), U(4), BitConverter.ToInt16(mesh, 6), vertices, primitives, empty);
    }
}

/// <summary>A mesh vertex in field units (y negative upward); <see cref="W"/> is not established.</summary>
public readonly record struct RoomVertex(short X, short Y, short Z, short W);

/// <summary>
/// One mesh primitive: a GPU polygon command with its vertex indices, colours (one, or one per corner when gouraud),
/// and for textured ones texture coordinates with the colour table and texture page words.
/// </summary>
public sealed class RoomPrimitive
{
    public byte Code { get; }
    /// <summary>The mesh cell the primitive belongs to (0 for a room model's).</summary>
    public int Cell { get; }
    public ushort[] Indices { get; }
    /// <summary>Per corner (r, g, b); a flat primitive repeats its one colour.</summary>
    public (byte R, byte G, byte B)[] Colours { get; }
    /// <summary>Per corner (u, v) inside the texture page; empty when untextured.</summary>
    public (byte U, byte V)[] TexCoords { get; }
    /// <summary>The colour table word: x = (value &amp; 63) * 16, y = value &gt;&gt; 6.</summary>
    public ushort Clut { get; }
    /// <summary>The texture page word: x = (value &amp; 15) * 64, y = (value &gt;&gt; 4 &amp; 1) * 256, semi-transparency (value &gt;&gt; 5 &amp; 3), depth (value &gt;&gt; 7 &amp; 3: 0 4-bit, 1 8-bit, 2 15-bit).</summary>
    public ushort TexturePage { get; }
    /// <summary>
    /// The primitive's collision attribute: the halfword after the third texture coordinate (the third (u, v, word)'s
    /// word, which the GPU does not read), and 0x4000 for an untextured primitive. Established from the executable's
    /// ground query (service-table entry 0x58, read as the user's allowed last resort): it reads the word there (the
    /// fixed 0x4000 for the untextured kinds), skips the primitive when bit 0x40 is set and keeps the word of the
    /// surface it finds. Field 7's mesh: 0xC0 and 0x40 on 781 wall faces, 0 and 0x80 on floors and the walls that
    /// stop the player. See <see cref="RoomCollision"/>.
    /// </summary>
    public ushort Attribute { get; }

    /// <summary>Bit 0x40 of <see cref="Attribute"/>: the ground query skips the primitive.</summary>
    public bool Collides => (Attribute & 0x40) == 0;

    /// <summary>The attribute the ground query gives every untextured primitive.</summary>
    public const ushort UntexturedAttribute = 0x4000;

    public bool Quad => (Code & 0x08) != 0;
    public bool Gouraud => (Code & 0x10) != 0;
    public bool Textured => (Code & 0x04) != 0;
    public bool SemiTransparent => (Code & 0x02) != 0;
    public int Corners => Quad ? 4 : 3;
    public int PageX => (TexturePage & 15) * 64;
    public int PageY => (TexturePage >> 4 & 1) * 256;
    public int Blend => TexturePage >> 5 & 3;
    public int Depth => TexturePage >> 7 & 3;
    public int ClutX => (Clut & 63) * 16;
    /// <summary>
    /// Bit 0 of the texture page word: the PlayStation's magnification (the GTE's texpage command 0xA0). The GPU
    /// then reads the four texels round the point and mixes them, and the field's ground is drawn that way: the
    /// footage's cobbles are a smooth gradient and not the flat two by two blocks a nearest fetch gives (the
    /// town of Meria's street at 5680.3 s of the longplay). The room's own pages have the bit set (the town of
    /// Meria's room 186: the page's word 0x56) and the models' pages carry it clear, but the footage shows those
    /// magnified as well, so every textured primitive of the field is drawn magnified.
    /// </summary>
    public bool Magnified => (TexturePage & 1) != 0;
    public int ClutY => Clut >> 6;

    internal RoomPrimitive(byte code, int cell, ushort[] indices, (byte, byte, byte)[] colours, (byte, byte)[] texCoords, ushort clut, ushort page, ushort attribute)
    {
        Code = code; Cell = cell; Indices = indices; Colours = colours; TexCoords = texCoords; Clut = clut; TexturePage = page;
        Attribute = attribute;
    }

    /// <summary>This textured primitive drawn from another texture window: <paramref name="corners"/> per corner (a
    /// triangle uses the first three), with colour table <paramref name="clut"/> and page <paramref name="page"/>.</summary>
    public RoomPrimitive Retextured(ushort clut, ushort page, (byte U, byte V)[] corners)
    {
        if (!Textured) return this;
        var uv = new (byte, byte)[Corners];
        for (int k = 0; k < Corners; k++) uv[k] = corners[k];
        return new RoomPrimitive(Code, Cell, Indices, Colours, uv, clut, page, Attribute);
    }

    /// <summary>This primitive with its corners' colours replaced (a battle model's lit triangle, as the GTE colours it).</summary>
    public RoomPrimitive Recoloured((byte R, byte G, byte B)[] colours)
    {
        if (colours.Length != Colours.Length) throw new ArgumentException($"A primitive has {Colours.Length} colours, not {colours.Length}.", nameof(colours));
        return new RoomPrimitive(Code, Cell, Indices, colours, TexCoords, Clut, TexturePage, Attribute);
    }

    /// <summary>This primitive with its vertex indices moved by <paramref name="offset"/>, for meshes put together.</summary>
    public RoomPrimitive Shifted(int offset)
    {
        var indices = new ushort[4];
        for (int k = 0; k < Corners; k++) indices[k] = checked((ushort)(Indices[k] + offset));
        return new RoomPrimitive(Code, Cell, indices, Colours, TexCoords, Clut, TexturePage, Attribute);
    }

    /// <summary>This primitive in mesh cell <paramref name="cell"/>, for meshes put together.</summary>
    internal RoomPrimitive InCell(int cell) => new(Code, cell, Indices, Colours, TexCoords, Clut, TexturePage, Attribute);

    /// <summary>This primitive reading its texture page and colour table at other places: the page <paramref name="pages"/>
    /// pages (64 halfwords each) to the right, the colour table <paramref name="rows"/> rows down.</summary>
    internal RoomPrimitive Moved(int pages, int rows) =>
        new(Code, Cell, Indices, Colours, TexCoords, (ushort)(Clut + (rows << 6)), (ushort)((TexturePage & ~0xF) | ((TexturePage & 0xF) + pages) & 0xF), Attribute);

    /// <summary>This primitive with its corners 1 and 2 swapped, which turns which side faces the camera (for a quad,
    /// drawn as the triangles 0-1-2 and 1-3-2, both halves turn).</summary>
    internal RoomPrimitive Reversed()
    {
        static T[] Swap<T>(T[] a) { var b = (T[])a.Clone(); if (b.Length >= 3) (b[1], b[2]) = (a[2], a[1]); return b; }
        return new RoomPrimitive(Code, Cell, Swap(Indices), Swap(Colours), Swap(TexCoords), Clut, TexturePage, Attribute);
    }

    internal static RoomPrimitive Read(ReadOnlySpan<byte> mesh, ref int at, int cell)
    {
        if (at + 12 > mesh.Length) throw new InvalidDataException("A mesh primitive runs past the mesh.");
        var indices = new ushort[4];
        for (int k = 0; k < 4; k++) indices[k] = BitConverter.ToUInt16(mesh.Slice(at + 2 * k, 2));
        byte code = mesh[at + 11];
        if (code < 0x20 || code > 0x3F || (code & 1) != 0) throw new InvalidDataException($"Mesh code {code:X2} at {at:X} is not a polygon.");
        at += 8;
        int corners = (code & 0x08) != 0 ? 4 : 3;
        bool gouraud = (code & 0x10) != 0, textured = (code & 0x04) != 0;
        int size = 4 * (gouraud ? corners : 1) + (textured ? 4 * corners : 0);
        if (at + size > mesh.Length) throw new InvalidDataException("A mesh primitive runs past the mesh.");
        var colours = new (byte, byte, byte)[corners];
        for (int k = 0; k < corners; k++)
        {
            int c = at + 4 * (gouraud ? k : 0);
            colours[k] = (mesh[c], mesh[c + 1], mesh[c + 2]);
        }
        at += 4 * (gouraud ? corners : 1);
        var texCoords = Array.Empty<(byte, byte)>();
        ushort clut = 0, page = 0, attribute = UntexturedAttribute;
        if (textured)
        {
            texCoords = new (byte, byte)[corners];
            for (int k = 0; k < corners; k++) texCoords[k] = (mesh[at + 4 * k], mesh[at + 4 * k + 1]);
            clut = BitConverter.ToUInt16(mesh.Slice(at + 2, 2));
            page = BitConverter.ToUInt16(mesh.Slice(at + 6, 2));
            attribute = BitConverter.ToUInt16(mesh.Slice(at + 10, 2));
            at += 4 * corners;
        }
        return new RoomPrimitive(code, cell, indices, colours, texCoords, clut, page, attribute);
    }
}
