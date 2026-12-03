// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// A battle stage, the scenery a battle is fought in (<see cref="Count"/> of them; the Withered Ruins' encounters use
/// stage 60): its textures and colour tables for video memory, and its mesh, decoded into the field's own vertices and
/// primitives (<see cref="RoomVertex"/>, <see cref="RoomPrimitive"/>) so the field's PlayStation drawing draws it.
/// </summary>
/// <remarks>
/// <para>Stage s is two entries of <see cref="BattleArchive"/>. Entry 3 + 2s holds the textures: parts in pairs, a video
/// memory rectangle (x, y, width in halfwords, height; 8 bytes) then an LZSS page (<see cref="Lzss"/>) to upload there.
/// Entry 4 + 2s holds the mesh as part <see cref="MeshPart"/> and the colour tables in parts 37 to 42, again pairs of a
/// rectangle and the halfwords to upload.</para>
/// <para>The mesh: a 32-bit object count, then per object three 32-bit words (its vertices' offset, 0, its primitives'
/// offset); an object's vertices, (x, y, z, 0) as signed 16-bit values with y negative upward, run up to its primitives.
/// Its primitives are six runs, each a 32-bit count and that many primitives of one kind: kinds 0 and 1 never occur in a
/// stage (their layout is not established); 2 flat textured triangles (24 bytes), 3 gouraud textured triangles (32), 4
/// flat textured quads (28), 5 gouraud textured quads (40). A primitive is its corners' (u, v, word) (the first word the
/// colour table, the second the texture page), its colour or corners' colours (the first colour's fourth byte the GPU
/// command), then its 16-bit vertex indices, padded to 4 bytes. Established by data inspection: with these sizes every
/// object of all 143 stages ends exactly where the next begins, and every command is the kind's own.</para>
/// <para>Drawn as the field draws a room (the field's projection distance 512), stage 60 shows the footage's first
/// battle's arena (longplay 536.5 s: the brick wall with its ledge and window slots behind a stone floor) from pitch
/// 128, yaw 1536 and distance 2000 about (0, 0, 0), the best of 650 cameras by blurred brightness (correlation 0.88).
/// The battle camera itself (its moves, its distance to the units) is not established.</para>
/// </remarks>
public sealed class BattleStage
{
    public const int Count = 143, MeshPart = 32, FirstClutPart = 37, LastClutPart = 42;

    /// <summary>The primitive kinds' sizes in bytes, by kind (0 and 1 do not occur; see the remarks).</summary>
    private static readonly int[] KindSizes = [0, 0, 24, 32, 28, 40];
    /// <summary>The GPU command of each kind, less its semi-transparent bit.</summary>
    private static readonly byte[] KindCodes = [0, 0, 0x24, 0x34, 0x2C, 0x3C];

    public int Index { get; }
    /// <summary>Video memory uploads: the textures, then the colour tables.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, byte[] Pixels)> Uploads { get; }
    public IReadOnlyList<RoomVertex> Vertices { get; }
    public IReadOnlyList<RoomPrimitive> Primitives { get; }

    private BattleStage(int index, List<(int, int, int, int, byte[])> uploads, List<RoomVertex> vertices, List<RoomPrimitive> primitives)
    {
        Index = index; Uploads = uploads; Vertices = vertices; Primitives = primitives;
    }

    /// <summary>The stage's video memory: its textures and colour tables uploaded.</summary>
    public FieldVram Vram()
    {
        var vram = new FieldVram();
        foreach (var (x, y, width, height, pixels) in Uploads) vram.Upload(x, y, width, height, pixels);
        return vram;
    }

    /// <summary>The stage's lighting section (its scenery entry's part 0x22; 4 bytes: the default; see
    /// <see cref="BattleLighting.ForStage"/>).</summary>
    public static ReadOnlySpan<byte> LightingOf(BattleArchive archive, int stage)
    {
        if ((uint)stage >= Count) throw new InvalidDataException($"There is no battle stage {stage}.");
        int scenery = 4 + 2 * stage;
        return archive.Parts(scenery) > 0x22 ? archive.Part(scenery, 0x22) : [];
    }

    /// <summary>
    /// The stage's three-band sky gradient from scenery part 0x22 (bytes +0x04..+0x0F, 0x800BFD34): top, horizon and
    /// bottom RGB triplets when any band flag (+0x07, +0x0B, +0x0F) is set; null when the stage has no gradient sky.
    /// </summary>
    public static ((byte R, byte G, byte B) Top, (byte R, byte G, byte B) Mid, (byte R, byte G, byte B) Bottom)? SkyOf(BattleArchive archive, int stage)
    {
        var section = LightingOf(archive, stage);
        if (section.Length < 16 || (section[7] == 0 && section[11] == 0 && section[15] == 0)) return null;
        return ((section[4], section[5], section[6]), (section[8], section[9], section[10]), (section[12], section[13], section[14]));
    }

    public static BattleStage Decode(BattleArchive archive, int stage)
    {
        if ((uint)stage >= Count) throw new InvalidDataException($"There is no battle stage {stage}.");
        var uploads = new List<(int, int, int, int, byte[])>();
        int textures = 3 + 2 * stage, scenery = 4 + 2 * stage;
        for (int part = 0; part + 1 < archive.Parts(textures); part += 2)
        {
            var rect = archive.Part(textures, part);
            if (rect.Length != 8) continue;
            uploads.Add(Upload(rect, Lzss.Decode(archive.Part(textures, part + 1), 0), stage));
        }
        for (int part = FirstClutPart; part < LastClutPart && part + 1 < archive.Parts(scenery); part += 2)
        {
            var rect = archive.Part(scenery, part);
            if (rect.Length != 8) continue;
            uploads.Add(Upload(rect, archive.Part(scenery, part + 1).ToArray(), stage));
        }
        var vertices = new List<RoomVertex>();
        var primitives = new List<RoomPrimitive>();
        ReadMesh(archive.Part(scenery, MeshPart), stage, vertices, primitives);
        return new BattleStage(stage, uploads, vertices, primitives);
    }

    /// <summary>An upload of <paramref name="pixels"/> to <paramref name="rect"/>, as many whole rows as the pixels fill.</summary>
    internal static (int, int, int, int, byte[]) Upload(ReadOnlySpan<byte> rect, byte[] pixels, int stage)
    {
        int x = BitConverter.ToUInt16(rect), y = BitConverter.ToUInt16(rect[2..]), width = BitConverter.ToUInt16(rect[4..]), height = BitConverter.ToUInt16(rect[6..]);
        if (width == 0) throw new InvalidDataException($"Battle stage {stage} uploads an empty rectangle.");
        return (x, y, width, Math.Min(height, pixels.Length / (2 * width)), pixels);
    }

    private static void ReadMesh(ReadOnlySpan<byte> mesh, int stage, List<RoomVertex> vertices, List<RoomPrimitive> primitives)
    {
        if (mesh.Length < 4) throw new InvalidDataException($"Battle stage {stage} has no mesh.");
        int objects = (int)BitConverter.ToUInt32(mesh);
        if (objects <= 0 || 4 + 12 * objects > mesh.Length) throw new InvalidDataException($"Battle stage {stage}'s mesh has {objects} objects.");
        for (int obj = 0; obj < objects; obj++)
        {
            int vertexStart = (int)BitConverter.ToUInt32(mesh[(4 + 12 * obj)..]), primitiveStart = (int)BitConverter.ToUInt32(mesh[(12 + 12 * obj)..]);
            int end = obj + 1 < objects ? (int)BitConverter.ToUInt32(mesh[(4 + 12 * (obj + 1))..]) : mesh.Length;
            if (vertexStart < 4 + 12 * objects || primitiveStart < vertexStart || (primitiveStart - vertexStart) % 8 != 0 || end > mesh.Length || end < primitiveStart)
                throw new InvalidDataException($"Battle stage {stage}'s object {obj} does not hold together.");
            int first = vertices.Count, count = (primitiveStart - vertexStart) / 8;
            for (int i = 0; i < count; i++)
            {
                int at = vertexStart + 8 * i;
                vertices.Add(new RoomVertex(BitConverter.ToInt16(mesh[at..]), BitConverter.ToInt16(mesh[(at + 2)..]), BitConverter.ToInt16(mesh[(at + 4)..]), BitConverter.ToInt16(mesh[(at + 6)..])));
            }
            int p = primitiveStart;
            for (int kind = 0; kind < KindSizes.Length; kind++)
            {
                if (p + 4 > end) throw new InvalidDataException($"Battle stage {stage}'s object {obj} ends before its primitive kind {kind}.");
                int n = (int)BitConverter.ToUInt32(mesh[p..]);
                p += 4;
                if (n == 0) continue;
                if (KindSizes[kind] == 0) throw new InvalidDataException($"Battle stage {stage}'s object {obj} has primitives of kind {kind}, whose layout is not established.");
                if (p + n * KindSizes[kind] > end) throw new InvalidDataException($"Battle stage {stage}'s object {obj} runs past its end in kind {kind}.");
                for (int i = 0; i < n; i++, p += KindSizes[kind]) primitives.Add(Primitive(mesh.Slice(p, KindSizes[kind]), kind, obj, first, count, stage));
            }
            if (p != end) throw new InvalidDataException($"Battle stage {stage}'s object {obj} ends at 0x{p:X}, not 0x{end:X}.");
        }
    }

    internal static RoomPrimitive Primitive(ReadOnlySpan<byte> data, int kind, int obj, int first, int count, int stage)
    {
        bool quad = kind is 4 or 5, gouraud = kind is 3 or 5;
        int corners = quad ? 4 : 3, at = 4 * corners;
        var texCoords = new (byte, byte)[corners];
        for (int k = 0; k < corners; k++) texCoords[k] = (data[4 * k], data[4 * k + 1]);
        ushort clut = BitConverter.ToUInt16(data[2..]), page = BitConverter.ToUInt16(data[6..]);
        byte code = data[at + 3];
        if ((code & ~0x02) != KindCodes[kind]) throw new InvalidDataException($"Battle stage {stage}'s primitive of kind {kind} has command {code:X2}.");
        var colours = new (byte, byte, byte)[corners];
        for (int k = 0; k < corners; k++)
        {
            int c = at + 4 * (gouraud ? k : 0);
            colours[k] = (data[c], data[c + 1], data[c + 2]);
        }
        at += 4 * (gouraud ? corners : 1);
        var indices = new ushort[4];
        for (int k = 0; k < corners; k++)
        {
            int index = BitConverter.ToUInt16(data[(at + 2 * k)..]);
            if (index >= count) throw new InvalidDataException($"Battle stage {stage}'s object {obj} names vertex {index} of {count}.");
            indices[k] = (ushort)(first + index);
        }
        return new RoomPrimitive(code, obj, indices, colours, texCoords, clut, page, RoomPrimitive.UntexturedAttribute);
    }
}
