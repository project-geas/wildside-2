// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Battle;

/// <summary>One piece of a battle unit's model: its vertices and primitives in the piece's own space.</summary>
public sealed record BattleUnitPiece(IReadOnlyList<RoomVertex> Vertices, IReadOnlyList<RoomPrimitive> Primitives)
{
    /// <summary>The object's normals (4096 long).</summary>
    public IReadOnlyList<(short X, short Y, short Z)> Normals { get; init; } = [];
    /// <summary>Per primitive, a lit triangle's normal for each corner (kind 0: one normal three times) and whether it is
    /// smooth (kind 1); null for a prelit one.</summary>
    public IReadOnlyList<(int[] Normals, bool Smooth)?> Lighting { get; init; } = [];
}

/// <summary>
/// A battle unit (a playable character or an enemy): its texture and colour table uploads and its model, a list of
/// pieces a motion (<see cref="BattleMotion"/>) places.
/// </summary>
/// <remarks>
/// <para>Unit u is two entries of <see cref="BattleArchive"/>: 313 + 2u holds its textures (as a stage's: pairs of a
/// video memory rectangle and an LZSS page), 314 + 2u its motions (parts 1 and 14–27), its model (part
/// <see cref="ModelPart"/>), its record (part 34) and its colour tables (parts 37–42, as a stage's).</para>
/// <para>The model is the stage mesh's layout (<see cref="BattleStage"/>) with lit pieces: per object the vertices' offset,
/// the normals' offset (unit vectors, 4096 long) and the primitives' offset, and the same six runs of primitive kinds.
/// Units use kinds 0 to 3: 0 a flat lit textured triangle (20 bytes: three (u, v, word) corners, the GPU command in the
/// third word's high byte, then one normal and three vertex indices), 1 a smooth lit textured triangle (24: the corners,
/// then three (normal, vertex) pairs), 2 and 3 the stage's prelit triangles. Established by data inspection: every
/// object of every unit ends where the next begins with those sizes, and with the normal first no index of any unit
/// leaves its object's vertices or normals.</para>
/// <para>Every unit's data is loaded to the same rectangles (texture page (320, 0), colour table row 480) and its
/// primitives read them there, so units in one battle need their own places (<see cref="InSlot"/>; the game's slot rule
/// is not established). Some of Ashley's primitives read page x 960 and row 490, data not in her entry.
/// Unit triangles are wound clockwise when viewed from outside (matching PS1 NCLIP &gt; 0 and Godot's cull_back).</para>
/// <para>Lit primitives keep their normals (<see cref="BattleUnitPiece.Lighting"/>); <see cref="BattleLighting"/> colours
/// them as the model is posed.</para>
/// </remarks>
public sealed class BattleUnit
{
    public const int ModelPart = 32, RecordPart = 34, FirstClutPart = 37, LastClutPart = 42;
    /// <summary>The kinds' sizes, the stage's for 2 to 5 (<see cref="BattleStage"/>); units use 0 to 3.</summary>
    private static readonly int[] KindSizes = [20, 24, 24, 32, 28, 40];

    public int Index { get; }
    /// <summary>The unit record's (part <see cref="RecordPart"/>) hit points, +0x0C and +0x10, and name, +0x110 (24
    /// bytes ASCII). For enemies they agree with the Monster Card list (<see cref="EnemyNames"/>).</summary>
    public int Hp { get; private init; }
    public int MaxHp { get; private init; }
    public string Name { get; private init; } = "";
    /// <summary>The record's rewards for beating the unit: EXP at +0x30 and Gella at +0x34 (the Kobold's 4 and 16 are
    /// the footage's "Got 4 EXP" and "Acquired 16 Gella", longplay 558 s; the party's are 0).</summary>
    public int Exp { get; private init; }
    public int Gella { get; private init; }
    /// <summary>The unit's item drops (record +0x40..+0x45 item ids, +0x46..+0x48 rates).</summary>
    public IReadOnlyList<(int Item, int Rate)> Drops { get; private init; } = [];
    /// <summary>The record's status word (+0x04), level (+0x2F, a byte) and nine stats (+0x16 + 2k, s16): what an enemy
    /// fights with (<see cref="Field.FieldCharacter.FromUnit"/>). The Kobold's are 0, 0, 1, 8, 11, 20, 1, 0, 2.</summary>
    public int Status { get; private init; }
    public int Level { get; private init; }
    /// <summary>Record +0x10D: the percent chance the enemy counters a physical attack that leaves it standing
    /// (0x800AA308).</summary>
    public int CounterRate { get; private init; }

    /// <summary>
    /// The enemy's AI (0x800D09B4): eight abilities (skill numbers, -1 for none) at record +0x50, and eight rules of
    /// <see cref="RuleSize"/> bytes at +0xC4: a condition (0x800ED410's routines), then for each ability slot a byte
    /// whose top three bits choose its chance (0x800ED4B0: 0, 5, 10, 25, 50, 70, 90, 100 %) and whose low five bits
    /// choose how its target is picked (0x800ED498).
    /// </summary>
    public IReadOnlyList<int> Abilities { get; private init; } = [];
    public IReadOnlyList<byte> Rules { get; private init; } = [];
    public const int AbilitySlots = 8, RuleSize = 9;
    /// <summary>Record +0x09: the unit's kind bits; 4 marks the undead, whom a drain heals in reverse (0x800A6380).</summary>
    public int Kind { get; private init; }
    public IReadOnlyList<int> Stats { get; private init; } = [];
    public IReadOnlyList<(int X, int Y, int Width, int Height, byte[] Pixels)> Uploads { get; }
    /// <summary>The unit's elemental affinities, record +0x2B..+0x2E (<see cref="BattleElements"/>).</summary>
    public BattleElements Elements { get; private init; }
    public IReadOnlyList<BattleUnitPiece> Pieces { get; }
    /// <summary>
    /// The unit's linked parts (a boss's arms, legs, belly …): the records of parts <see cref="FirstLinkedPart"/> and
    /// <see cref="FirstLinkedPart"/> + 1 when they hold one (the battle makes a part for each longer than 16 bytes,
    /// 0x800ABA2C). A part is a fighter of its own, with no model or abilities of its own; it is drawn and placed with
    /// its body (0x800A0E00). Kalivos's are its Right Claw and Left Claw.
    /// </summary>
    public IReadOnlyList<BattleUnit> Parts { get; private init; } = [];
    /// <summary>The camera's measures of the unit: +0x02 its scale (4096ths), +0x60 its radius, +0x76 its height (each
    /// taken × the scale, 0x8009E0F8), +0x78 eight model points (object numbers, 255 none; point 6 is what the close-up
    /// camera looks at, 0x800A2358) and +0xB6 an enemy's action camera row (0x800B388C).</summary>
    public int Scale { get; private init; } = 4096;
    public int Radius { get; private init; }
    public int Height { get; private init; }
    public IReadOnlyList<byte> Points { get; private init; } = [];
    public int CameraRow { get; private init; }
    /// <summary>The unit's own camera angle (its record at +0x3E, in 4096ths): the battle camera's sweep takes it
    /// (0x800C3B68), and it is zero for the units that have none.</summary>
    public int CameraYaw { get; private init; }
    /// <summary>Record +0x73: how far the unit runs a frame; +0x62: how near it runs to strike (its first reach).</summary>
    public int Speed { get; private init; }
    public int Reach { get; private init; }

    /// <summary>
    /// The scale the unit's model is drawn at: the retail draws each model so that the model's own art stands
    /// the unit's record height (<see cref="Height"/>) tall, so the factor is the record's height over the model's
    /// own extent (the pieces' vertices placed by the stance's setup). The factors differ from unit to unit
    /// (Ashley 0.9434, Lilka 0.9259, the Kobold 0.9091, the Kalivos 0.6769), so one constant cannot express it.
    /// </summary>
    /// <remarks>
    /// The retail's own drawing scales the model's vertices by the unit's scale (its record's +0x02 over 4096) and the
    /// bone's own scale (the motion's node scale, 0x800BB4DC), and the model's art is made for the unit's record:
    /// the Kalivos's art spans 325 units against his record's height of 220, so the art is drawn at 0.6769 of its own
    /// size. The footage agrees: the Kalivos stands 135.6 lines high in the footage and 187.6 in ours (the ratio
    /// 0.7228, the stance's own pose making up the rest) and Ashley 134.1 against 147.0 (0.9126).
    /// </remarks>
    public double ModelScale { get; internal set; } = 1;
    public const int FirstLinkedPart = 35, LinkedParts = 2;

    private BattleUnit(int index, List<(int, int, int, int, byte[])> uploads, List<BattleUnitPiece> pieces) { Index = index; Uploads = uploads; Pieces = pieces; }

    /// <summary>
    /// This unit in battle slot <paramref name="slot"/>: its uploads and the primitives that read them moved
    /// <paramref name="slot"/> texture pages right and <paramref name="slot"/> colour table rows down, so units loaded
    /// together do not overwrite each other (each unit's data is loaded to the same rectangles). Primitives that read
    /// other places (Ashley's read page x 960 and row 490, outside her uploads) are left as they are.
    /// </summary>
    public BattleUnit InSlot(int slot)
    {
        if (slot == 0 || Uploads.Count == 0) return this;
        var pages = Uploads.Where(u => u.Height > 1).ToList();
        var clutRows = new HashSet<int>(Uploads.Where(u => u.Height == 1).Select(u => u.Y));
        bool Own(RoomPrimitive p) => pages.Any(u => p.PageX >= u.X && p.PageX < u.X + u.Width && p.PageY >= u.Y && p.PageY < u.Y + u.Height) && clutRows.Contains(p.ClutY);
        var uploads = new List<(int, int, int, int, byte[])>();
        foreach (var u in Uploads) uploads.Add(u.Height == 1 ? (u.X, u.Y + slot, u.Width, u.Height, u.Pixels) : (u.X + 64 * slot, u.Y, u.Width, u.Height, u.Pixels));
        var pieces = new List<BattleUnitPiece>();
        foreach (var piece in Pieces)
            pieces.Add(new BattleUnitPiece(piece.Vertices, piece.Primitives.Select(p => Own(p) ? p.Moved(slot, slot) : p).ToList()) { Normals = piece.Normals, Lighting = piece.Lighting });
        return new BattleUnit(Index, uploads, pieces) { Hp = Hp, MaxHp = MaxHp, Name = Name, Exp = Exp, Gella = Gella, Drops = Drops, Status = Status, Level = Level, Stats = Stats, CounterRate = CounterRate, Abilities = Abilities, Rules = Rules, Kind = Kind, Elements = Elements, Parts = Parts, Scale = Scale, Radius = Radius, Height = Height, Points = Points, CameraRow = CameraRow, CameraYaw = CameraYaw, Speed = Speed, Reach = Reach, ModelScale = ModelScale };
    }

    /// <summary>
    /// This unit without the primitives that read art outside its own uploads (such as Ashley's 48 triangles on the
    /// common battle page at x 960 and colour table row 490, <see cref="BattleArchive.CommonUnitPages"/>).
    /// </summary>
    public BattleUnit OwnArtOnly()
    {
        if (Uploads.Count == 0) return this;
        var pages = Uploads.Where(u => u.Height > 1).ToList();
        bool Own(RoomPrimitive p) => !p.Textured || pages.Any(u => p.PageX >= u.X && p.PageX < u.X + u.Width && p.PageY >= u.Y && p.PageY < u.Y + u.Height);
        var pieces = new List<BattleUnitPiece>();
        foreach (var piece in Pieces)
        {
            var kept = new List<RoomPrimitive>();
            var lighting = new List<(int[], bool)?>();
            for (int i = 0; i < piece.Primitives.Count; i++)
            {
                if (!Own(piece.Primitives[i])) continue;
                kept.Add(piece.Primitives[i]);
                if (i < piece.Lighting.Count) lighting.Add(piece.Lighting[i]);
            }
            pieces.Add(new BattleUnitPiece(piece.Vertices, kept) { Normals = piece.Normals, Lighting = lighting });
        }
        return new BattleUnit(Index, new List<(int, int, int, int, byte[])>(Uploads), pieces) { Hp = Hp, MaxHp = MaxHp, Name = Name, Exp = Exp, Gella = Gella, Drops = Drops, Status = Status, Level = Level, Stats = Stats, CounterRate = CounterRate, Abilities = Abilities, Rules = Rules, Kind = Kind, Elements = Elements, Parts = Parts, Scale = Scale, Radius = Radius, Height = Height, Points = Points, CameraRow = CameraRow, CameraYaw = CameraYaw, Speed = Speed, Reach = Reach, ModelScale = ModelScale };
    }

    /// <summary>
    /// Appends this unit's retail floor shadow (0x800BF3C0): an 8-triangle subtractive Gouraud fan (<c>POLY_G3</c>,
    /// code <c>0x32</c>, blend mode 2) of radius <c>3/2 × Radius × Scale / 4096</c>, centre colour (128, 128, 128)
    /// fading to (0, 0, 0) at the rim.
    /// </summary>
    public void AddShadow(int x, int z, int yaw, List<RoomVertex> vertices, List<RoomPrimitive> primitives)
    {
        int scale = Scale == 0 ? 4096 : Scale;
        int r = Radius * scale / 4096 * 3 / 2;
        if (r <= 0) return;
        int first = vertices.Count;
        vertices.Add(new RoomVertex((short)x, -1, (short)z, 0));
        for (int k = 0; k < 8; k++)
        {
            double a = (yaw + k * 512) * Math.Tau / 4096;
            vertices.Add(new RoomVertex((short)Math.Round(x + Math.Sin(a) * r), -1, (short)Math.Round(z + Math.Cos(a) * r), 0));
        }
        (byte, byte, byte)[] colours = [(128, 128, 128), (0, 0, 0), (0, 0, 0)];
        (byte, byte)[] uvs = [(0, 0), (0, 0), (0, 0)];
        for (int k = 0; k < 8; k++)
        {
            ushort[] indices = [(ushort)first, (ushort)(first + 1 + k), (ushort)(first + 1 + ((k + 1) & 7)), 0];
            primitives.Add(new RoomPrimitive(0x32, 0, indices, colours, uvs, 0, 2 << 5, RoomPrimitive.UntexturedAttribute));
        }
    }

    /// <summary>The archive entry that holds unit <paramref name="unit"/>'s motions, model and record.</summary>
    public static int Entry(int unit) => 314 + 2 * unit;

    public static BattleUnit Decode(BattleArchive archive, int unit)
    {
        int textures = Entry(unit) - 1, body = Entry(unit);
        var pages = new List<(int X, int Y, int W, int H, byte[] P)>();
        var cluts = new List<(int X, int Y, int W, int H, byte[] P)>();
        for (int part = 0; part + 1 < archive.Parts(textures); part += 2)
        {
            var rect = archive.Part(textures, part);
            if (rect.Length == 8) pages.Add(BattleStage.Upload(rect, Lzss.Decode(archive.Part(textures, part + 1), 0), unit));
        }
        for (int part = FirstClutPart; part < LastClutPart && part + 1 < archive.Parts(body); part += 2)
        {
            var rect = archive.Part(body, part);
            if (rect.Length == 8) cluts.Add(BattleStage.Upload(rect, archive.Part(body, part + 1).ToArray(), unit));
        }
        var pieces = ReadModel(archive.Part(body, ModelPart), unit);
        var uploads = new List<(int, int, int, int, byte[])>();
        foreach (var u in pages) uploads.Add((u.X, u.Y, u.W, u.H, u.P));
        // A colour table block is one row of 256 colours whatever its rectangle's shape: the Kobold's is 16 by 16, and
        // its primitives read tables at x 0 to 64 of one row.
        foreach (var u in cluts) uploads.Add((u.X, u.Y, u.W * u.H, 1, u.P));
        var record = archive.Part(body, RecordPart);
        if (record.Length < 0x110 + 24) throw new InvalidDataException($"Battle unit {unit}'s record is short.");
        var parts = new List<BattleUnit>();
        for (int k = 0; k < LinkedParts && FirstLinkedPart + k < archive.Parts(body); k++)
        {
            var linked = archive.Part(body, FirstLinkedPart + k);
            if (linked.Length <= 16) continue;
            if (linked.Length < 0x110 + 24) throw new InvalidDataException($"Battle unit {unit}'s part {k} record is short.");
            parts.Add(Read(unit, linked, [], [], []));
        }
        var read = Read(unit, record, uploads, pieces, parts);
        // The model's own scale: the record's height over the model's own extent (see ModelScale).
        var stance = BattleMotion.Decode(archive.Part(body, 1));
        read.ModelScale = ModelScaleOf(record, pieces, stance);
        return read;
    }

    /// <summary>
    /// The scale a unit's model is drawn at: the record's height over the model's own extent, the extent being the
    /// pieces' vertices placed by the motion's setup (the model's own first pose). One when the model has no extent.
    /// </summary>
    private static double ModelScaleOf(ReadOnlySpan<byte> record, List<BattleUnitPiece> pieces, BattleMotion stance)
    {
        int height = BitConverter.ToUInt16(record[0x76..]);
        if (height <= 0) return 1;
        var nodes = stance.Nodes;
        var byId = new Dictionary<int, (int Piece, int Parent, (short X, short Y, short Z) Translation)>();
        foreach (var node in nodes) byId[node.Id] = (node.Piece, node.Parent, node.Translation);
        (int X, int Y, int Z) World(int id, int depth = 0)
        {
            var (piece, parent, translation) = byId[id];
            if (parent == 0 || parent == id || depth > 32 || !byId.TryGetValue(parent, out var up)) return (translation.X, translation.Y, translation.Z);
            var world = World(parent, depth + 1);
            return (translation.X + world.X, translation.Y + world.Y, translation.Z + world.Z);
        }
        int low = int.MaxValue, high = int.MinValue;
        foreach (var node in nodes)
        {
            if (node.Piece < 0 || node.Piece >= pieces.Count) continue;
            var world = World(node.Id);
            foreach (var vertex in pieces[node.Piece].Vertices)
            {
                int y = vertex.Y + world.Y;
                if (y < low) low = y;
                if (y > high) high = y;
            }
        }
        if (high <= low) return 1;
        return (double)height / (high - low);
    }

    /// <summary>A unit record (part <see cref="RecordPart"/>, or a linked part's) read.</summary>
    private static BattleUnit Read(int unit, ReadOnlySpan<byte> record, List<(int, int, int, int, byte[])> uploads, List<BattleUnitPiece> pieces, List<BattleUnit> parts)
    {
        var stats = new int[Field.FieldCharacter.StatCount];
        for (int k = 0; k < stats.Length; k++) stats[k] = BitConverter.ToInt16(record[(0x16 + 2 * k)..]);
        var abilities = new int[AbilitySlots];
        for (int i = 0; i < AbilitySlots; i++) abilities[i] = BitConverter.ToInt16(record[(0x50 + 2 * i)..]);
        var name = record.Slice(0x110, 24);
        int end = name.IndexOf((byte)0);
        return new BattleUnit(unit, uploads, pieces)
        {
            Hp = BitConverter.ToInt32(record[0x0C..]), MaxHp = BitConverter.ToInt32(record[0x10..]),
            Exp = BitConverter.ToInt32(record[0x30..]), Gella = BitConverter.ToInt32(record[0x34..]),
            Drops = ReadDrops(record),
            Status = BitConverter.ToInt32(record[0x04..]), Level = record[0x2F],
            Stats = stats,
            Name = System.Text.Encoding.ASCII.GetString(end < 0 ? name : name[..end]).TrimEnd(),
            Elements = new BattleElements(record[0x2B], record[0x2C], record[0x2D], record[0x2E]),
            CounterRate = record[0x10D],
            Abilities = abilities,
            Rules = record.Slice(0xC4, AbilitySlots * RuleSize).ToArray(),
            // Retail 0x800ABC00–0x800ABC20: unit record +0x08 bit 0 (boss flag) sets bit 0x10 in Kind (+0x09) at battle init.
            Kind = record[0x09] | ((record[0x08] & 1) != 0 ? 0x10 : 0),
            Parts = parts,
            Scale = BitConverter.ToUInt16(record[0x02..]), Radius = BitConverter.ToUInt16(record[0x60..]),
            CameraYaw = BitConverter.ToInt16(record[0x3E..]),
            Height = BitConverter.ToUInt16(record[0x76..]), Points = record.Slice(0x78, 8).ToArray(), CameraRow = record[0xB6],
            Speed = record[0x73], Reach = BitConverter.ToUInt16(record[0x62..]),
        };
    }

    private static List<(int Item, int Rate)> ReadDrops(ReadOnlySpan<byte> record)
    {
        var drops = new List<(int, int)>();
        if (record.Length < 0x4C) return drops;
        for (int i = 0; i < 3; i++)
        {
            int item = BitConverter.ToInt16(record[(0x40 + 2 * i)..]);
            int rate = record[0x46 + i];
            if (item >= 0 && item < ItemNames.Count && rate > 0) drops.Add((item, rate));
        }
        return drops;
    }

    /// <summary>A model in the units' format (an object count, then each object's vertex, normal and primitive offsets): a
    /// unit's, or an effect's data section (BATLOVR.BIN; 0x800C5C2C draws one).</summary>
    public static List<BattleUnitPiece> ReadModel(ReadOnlySpan<byte> model, int unit)
    {
        if (model.Length < 4) throw new InvalidDataException($"Battle unit {unit} has no model.");
        int objects = (int)BitConverter.ToUInt32(model);
        if (objects <= 0 || 4 + 12 * objects > model.Length) throw new InvalidDataException($"Battle unit {unit}'s model has {objects} objects.");
        var pieces = new List<BattleUnitPiece>();
        for (int obj = 0; obj < objects; obj++)
        {
            int vertexStart = (int)BitConverter.ToUInt32(model[(4 + 12 * obj)..]), normalStart = (int)BitConverter.ToUInt32(model[(8 + 12 * obj)..]);
            int primitiveStart = (int)BitConverter.ToUInt32(model[(12 + 12 * obj)..]);
            int end = obj + 1 < objects ? (int)BitConverter.ToUInt32(model[(4 + 12 * (obj + 1))..]) : model.Length;
            if (vertexStart < 4 + 12 * objects || normalStart < vertexStart || primitiveStart < normalStart || end < primitiveStart || end > model.Length
                || (normalStart - vertexStart) % 8 != 0)
                throw new InvalidDataException($"Battle unit {unit}'s object {obj} does not hold together.");
            int count = (normalStart - vertexStart) / 8, normals = (primitiveStart - normalStart) / 8;
            var vertices = new RoomVertex[count];
            for (int i = 0; i < count; i++)
            {
                int at = vertexStart + 8 * i;
                vertices[i] = new RoomVertex(BitConverter.ToInt16(model[at..]), BitConverter.ToInt16(model[(at + 2)..]), BitConverter.ToInt16(model[(at + 4)..]), 0);
            }
            var normalList = new (short, short, short)[normals];
            for (int i = 0; i < normals; i++)
            {
                int at = normalStart + 8 * i;
                normalList[i] = (BitConverter.ToInt16(model[at..]), BitConverter.ToInt16(model[(at + 2)..]), BitConverter.ToInt16(model[(at + 4)..]));
            }
            var primitives = new List<RoomPrimitive>();
            var lighting = new List<(int[], bool)?>();
            int p = primitiveStart;
            for (int kind = 0; kind < KindSizes.Length; kind++)
            {
                if (p + 4 > end) throw new InvalidDataException($"Battle unit {unit}'s object {obj} ends before its primitive kind {kind}.");
                int n = (int)BitConverter.ToUInt32(model[p..]);
                p += 4;
                if (n == 0) continue;
                // Kinds 4 and 5 (textured quads, flat and shaded) are the stage's; no unit uses them, but effect models do.
                if (kind > 5) throw new InvalidDataException($"Battle unit {unit}'s object {obj} has primitives of kind {kind}.");
                if (p + n * KindSizes[kind] > end) throw new InvalidDataException($"Battle unit {unit}'s object {obj} runs past its end in kind {kind}.");
                for (int i = 0; i < n; i++, p += KindSizes[kind])
                {
                    var data = model.Slice(p, KindSizes[kind]);
                    primitives.Add(kind < 2 ? Lit(data, kind, obj, count, normals, unit) : BattleStage.Primitive(data, kind, obj, 0, count, unit));
                    if (kind >= 2) { lighting.Add(null); continue; }
                    int[] corners = new int[3];
                    for (int k = 0; k < 3; k++) corners[k] = BitConverter.ToUInt16(data[(kind == 0 ? 12 : 12 + 4 * k)..]);
                    lighting.Add(([corners[0], corners[1], corners[2]], kind == 1));
                }
            }
            if (p != end) throw new InvalidDataException($"Battle unit {unit}'s object {obj} ends at 0x{p:X}, not 0x{end:X}.");
            pieces.Add(new BattleUnitPiece(vertices, primitives) { Normals = normalList, Lighting = lighting });
        }
        return pieces;
    }

    /// <summary>A lit triangle (kinds 0 and 1), at the neutral colour until lit (see the remarks).</summary>
    private static RoomPrimitive Lit(ReadOnlySpan<byte> data, int kind, int obj, int count, int normals, int unit)
    {
        var texCoords = new (byte, byte)[3];
        for (int k = 0; k < 3; k++) texCoords[k] = (data[4 * k], data[4 * k + 1]);
        byte code = data[11];
        if ((code & ~0x02) != (kind == 0 ? 0x24 : 0x34)) throw new InvalidDataException($"Battle unit {unit}'s lit primitive of kind {kind} has command {code:X2}.");
        var indices = new ushort[4];
        for (int k = 0; k < 3; k++)
        {
            int normal = BitConverter.ToUInt16(data[(kind == 0 ? 12 : 12 + 4 * k)..]);
            int vertex = BitConverter.ToUInt16(data[(kind == 0 ? 14 + 2 * k : 14 + 4 * k)..]);
            if (vertex >= count || normal >= normals) throw new InvalidDataException($"Battle unit {unit}'s object {obj} names vertex {vertex} of {count} or normal {normal} of {normals}.");
            indices[k] = (ushort)vertex;
        }
        var neutral = ((byte)128, (byte)128, (byte)128);
        return new RoomPrimitive(code, obj, indices, [neutral, neutral, neutral], texCoords, BitConverter.ToUInt16(data[2..]), BitConverter.ToUInt16(data[6..]), RoomPrimitive.UntexturedAttribute);
    }
}
