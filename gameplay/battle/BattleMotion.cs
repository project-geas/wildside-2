// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Battle;

/// <summary>A node of a battle unit's body: the model piece it shows (or -1), its parent node (0: none) and its first pose.</summary>
public sealed record BattleNode(int Id, int Piece, int Parent, (short X, short Y, short Z) Rotation, (short X, short Y, short Z) Scale, (short X, short Y, short Z) Translation);

/// <summary>
/// A battle unit's motion (parts 1 and 14–27 of its entry, <see cref="BattleUnit"/>): an 8-byte header (the key count,
/// then the first key block's offset less 2), the setup (key 0), then key blocks. A command is a node number, an op byte
/// and its operands, padded to 4 bytes. By the op's low nibble: 8 (0x48) gives the node a model piece, the next one in
/// command order; 3 (0x43) makes the operand node its parent; 1 sets the node's transform, a triple of signed 16-bit
/// values for each of its flag bits 0x20 (rotation, 4096ths of a turn), 0x40 (scale, 4096 = 1) and 0x80 (translation), in
/// that order; 0xA does the same with one 16-bit stream offset per flag bit, each naming a triple. With op bit 0x10 a
/// transform is relative: rotations and translations are added to what the node holds and scales multiplied in (× value
/// / 4096); without it they are set. Key blocks follow, one per key after the setup: a byte size, a command count and the
/// key's number, then commands as in the setup; each key's commands apply in turn to the pose the earlier ones left.
/// The player's step (0x800BB234) applies the setup, then one key a call (or one every other frame), and at the end
/// counts a loop and starts again from the setup.
/// </summary>
/// <remarks>
/// Established from the executable's code (the user's allowed last resort): the motion player's command loop 0x800BAD34 (its op table at
/// 0x800293FC; transforms 0x800BA7A4, references 0x800BAA20, pieces 0x800BAE4C) and the bone matrices 0x800BB7FC: each
/// node's matrix is RotMatrix (0x800DD290, Rx·Ry·Rz with the stream's angles), its translation, then ScaleMatrix on the
/// columns, and 0x800BB5D8 joins it to its parent's (parent × child, the parent's matrix on the child's translation plus
/// the parent's translation). Footage: so posed, Ashley stands holding her ARM and the Kobold upright with its ears up
/// (longplay 536.5 s). Every one of the 2,922 motions reads to its end. In battle units stand about twice their model's
/// size against the stage (<see cref="BattleScale"/>).
/// </remarks>
public sealed class BattleMotion
{
    public const int HeaderSize = 8;

    /// <summary>
    /// Unit model scale on the battle stage: unit models are 1:1 with stage coordinates and their record's Height/Radius
    /// when drawn with the battle's own projection distance (H = 256, 0x8002E3A8).
    /// </summary>
    public const double BattleScale = 1;

    /// <summary>The nodes in the order the stream first names them.</summary>
    public IReadOnlyList<BattleNode> Nodes { get; }

    /// <summary>One transform a command applies: a node's rotation (field 0), scale (1) or translation (2), set or, when
    /// <paramref name="Relative"/>, added to (a rotation or translation) or multiplied into (a scale, × value / 4096) what
    /// the node holds.</summary>
    private readonly record struct Change(int Node, int Field, (short X, short Y, short Z) Value, bool Relative);

    /// <summary>The key blocks: for each key 1.. the changes it applies, in order.</summary>
    private readonly List<List<Change>> _keys;

    private BattleMotion(List<BattleNode> nodes, List<List<Change>> keys) { Nodes = nodes; _keys = keys; }

    /// <summary>The keys, the setup (key 0) included.</summary>
    public int Keys => _keys.Count + 1;

    /// <summary>
    /// The nodes at key <paramref name="key"/>: the setup's nodes with the changes of keys 1 to <paramref name="key"/>
    /// applied in turn (see <see cref="Change"/>), as the executable's motion player does each key.
    /// </summary>
    public IReadOnlyList<BattleNode> NodesAt(int key)
    {
        if (key < 0 || key >= Keys) throw new ArgumentOutOfRangeException(nameof(key), $"A motion of {Keys} keys has no key {key}.");
        var byId = new Dictionary<int, int>();
        var nodes = new List<BattleNode>(Nodes);
        for (int i = 0; i < nodes.Count; i++) byId[nodes[i].Id] = i;
        for (int k = 0; k < key; k++)
            foreach (var change in _keys[k])
                if (byId.TryGetValue(change.Node, out int at)) nodes[at] = Apply(nodes[at], change);
        return nodes;
    }

    /// <summary>A node after <paramref name="change"/>.</summary>
    private static BattleNode Apply(BattleNode node, Change change)
    {
        var v = change.Value;
        return change.Field switch
        {
            0 => node with { Rotation = change.Relative ? Sum(node.Rotation, v) : v },
            1 => node with { Scale = change.Relative ? ((short)(node.Scale.X * v.X / 4096), (short)(node.Scale.Y * v.Y / 4096), (short)(node.Scale.Z * v.Z / 4096)) : v },
            _ => node with { Translation = change.Relative ? Sum(node.Translation, v) : v },
        };

        static (short, short, short) Sum((short X, short Y, short Z) a, (short X, short Y, short Z) b) =>
            ((short)(a.X + b.X), (short)(a.Y + b.Y), (short)(a.Z + b.Z));
    }

    /// <summary>
    /// Appends <paramref name="unit"/>'s pieces in this motion's first pose to a mesh: each node's piece through its
    /// transform and its parents', turned by <paramref name="yaw"/> (4096ths of a turn) and moved to
    /// (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>), the unit drawn <paramref name="scale"/> times
    /// its size.
    /// </summary>
    public void Pose(BattleUnit unit, int x, int y, int z, int yaw, List<Field.RoomVertex> vertices, List<Field.RoomPrimitive> primitives, double scale = 1, int key = 0,
        BattleLighting? light = null, Func<double, double, double, double>? depth = null) =>
        Pose(unit.Pieces, x, y, z, yaw, vertices, primitives, scale, key, light, depth);

    /// <summary>The same for a model's pieces of its own (an effect's model, BATLOVR.BIN).</summary>
    /// <remarks>With <paramref name="light"/>, the lit triangles are coloured (<see cref="BattleLighting"/>): their normals
    /// turned by the node's world rotation and the unit's turn, a smooth corner's depth cue by <paramref name="depth"/>
    /// (the screen depth of a placed vertex; none without it).</remarks>
    public void Pose(IReadOnlyList<BattleUnitPiece> pieces, int x, int y, int z, int yaw, List<Field.RoomVertex> vertices, List<Field.RoomPrimitive> primitives, double scale = 1, int key = 0,
        BattleLighting? light = null, Func<double, double, double, double>? depth = null)
    {
        var posed = NodesAt(key);
        var byId = new Dictionary<int, BattleNode>();
        foreach (var node in posed) byId[node.Id] = node;
        var world = new Dictionary<int, (double[] M, double[] T)>();
        (double[] M, double[] T) Place(BattleNode node, int depth)
        {
            if (world.TryGetValue(node.Id, out var placed)) return placed;
            // RotMatrix (0x800DD290): Rx·Ry·Rz with the stream's angles; then the scale on the columns (ScaleMatrix).
            var m = Multiply(Multiply(Rotate(0, node.Rotation.X), Rotate(1, node.Rotation.Y)), Rotate(2, node.Rotation.Z));
            m = Multiply(m, Scale(node.Scale.X / 4096.0, node.Scale.Y / 4096.0, node.Scale.Z / 4096.0));
            double[] t = [node.Translation.X, node.Translation.Y, node.Translation.Z];
            if (node.Parent != 0 && node.Parent != node.Id && depth < 64 && byId.TryGetValue(node.Parent, out var parent))
            {
                var (pm, pt) = Place(parent, depth + 1);
                m = Multiply(pm, m);
                t = Add(Apply(pm, t), pt);
            }
            return world[node.Id] = (m, t);
        }
        var turn = Rotate(1, yaw);
        foreach (var node in posed)
        {
            if (node.Piece < 0) continue;
            if (node.Piece >= pieces.Count) throw new InvalidDataException($"A battle motion shows piece {node.Piece} of a model with {pieces.Count}.");
            var (m, t) = Place(node, 0);
            var piece = pieces[node.Piece];
            int first = vertices.Count;
            foreach (var v in piece.Vertices)
            {
                // The retail's own drawing (0x800C7660): the model's own vertex is scaled by the unit's own scale
                // (the record's +0x02 over 4096) and the bone's own scale, and the node's own translation is part of
                // the model's own pose, so the model's own scale (the record's height over the model's own art)
                // takes the whole pose with it.
                var p = Apply(turn, Add(Apply(m, [v.X, v.Y, v.Z]), t));
                p = [p[0] * scale, p[1] * scale, p[2] * scale];
                vertices.Add(new Field.RoomVertex((short)Math.Round(p[0] + x), (short)Math.Round(p[1] + y), (short)Math.Round(p[2] + z), 0));
            }
            if (light == null || piece.Lighting.Count != piece.Primitives.Count)
            {
                foreach (var primitive in piece.Primitives) primitives.Add(primitive.Shifted(first));
                continue;
            }
            for (int i = 0; i < piece.Primitives.Count; i++)
            {
                var primitive = piece.Primitives[i].Shifted(first);
                if (piece.Lighting[i] is not { } lit) { primitives.Add(primitive); continue; }
                var colours = new (byte, byte, byte)[primitive.Colours.Length];
                for (int k = 0; k < colours.Length && k < 3; k++)
                {
                    var (nx, ny, nz) = piece.Normals[lit.Normals[k]];
                    var n = Apply(turn, Apply(m, [nx, ny, nz]));
                    double length = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]);
                    var unit = length > 0 ? (n[0] / length, n[1] / length, n[2] / length) : (0.0, 0.0, 0.0);
                    var v = vertices[primitive.Indices[k]];
                    colours[k] = lit.Smooth ? light.Smooth(unit, depth?.Invoke(v.X, v.Y, v.Z) ?? 0) : light.Flat(unit);
                }
                primitives.Add(primitive.Recoloured(colours));
            }
        }
    }

    /// <summary>
    /// Where model object <paramref name="node"/> (the node with that Id: the model's map at +0xAC is keyed by the
    /// stream's node Id, 0x800BAE00, and 0x800A2358 looks a point's node up in it) stands at key
    /// <paramref name="key"/> for a unit placed as <see cref="Pose"/> places it: its transform's translation, the way the
    /// camera's model points are found (0x800A2358 takes the object's world matrix). Null when there is no such node.
    /// </summary>
    public (double X, double Y, double Z)? PointOf(int node, int x, int y, int z, int yaw, double scale = 1, int key = 0)
    {
        var posed = NodesAt(key);
        var byId = new Dictionary<int, BattleNode>();
        foreach (var n in posed) byId[n.Id] = n;
        if (!byId.TryGetValue(node, out var current)) return null;
        double[] t = [0, 0, 0];
        for (int depth = 0; depth < 64; depth++)
        {
            var m = Multiply(Multiply(Rotate(0, current.Rotation.X), Rotate(1, current.Rotation.Y)), Rotate(2, current.Rotation.Z));
            m = Multiply(m, Scale(current.Scale.X / 4096.0, current.Scale.Y / 4096.0, current.Scale.Z / 4096.0));
            t = Add(Apply(m, t), [current.Translation.X, current.Translation.Y, current.Translation.Z]);
            if (current.Parent == 0 || current.Parent == current.Id || !byId.TryGetValue(current.Parent, out var parent)) break;
            current = parent;
        }
        var p = Apply(Rotate(1, yaw), t);
        return (p[0] * scale + x, p[1] * scale + y, p[2] * scale + z);
    }

    private static double[] Rotate(int axis, int angle)
    {
        double a = angle * Math.Tau / 4096, c = Math.Cos(a), s = Math.Sin(a);
        return axis switch
        {
            0 => [1, 0, 0, 0, c, -s, 0, s, c],
            1 => [c, 0, s, 0, 1, 0, -s, 0, c],
            _ => [c, -s, 0, s, c, 0, 0, 0, 1],
        };
    }

    private static double[] Scale(double x, double y, double z) => [x, 0, 0, 0, y, 0, 0, 0, z];

    private static double[] Multiply(double[] a, double[] b)
    {
        var r = new double[9];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                r[3 * i + j] = a[3 * i] * b[j] + a[3 * i + 1] * b[3 + j] + a[3 * i + 2] * b[6 + j];
        return r;
    }

    private static double[] Apply(double[] m, double[] v) =>
        [m[0] * v[0] + m[1] * v[1] + m[2] * v[2], m[3] * v[0] + m[4] * v[1] + m[5] * v[2], m[6] * v[0] + m[7] * v[1] + m[8] * v[2]];

    private static double[] Add(double[] a, double[] b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];

    public static BattleMotion Decode(ReadOnlySpan<byte> stream)
    {
        if (stream.Length < HeaderSize) throw new InvalidDataException("A battle motion is short.");
        var order = new List<int>();
        var pieces = new Dictionary<int, int>();
        var parents = new Dictionary<int, int>();
        var setup = new List<Change>();
        // The setup (key 0) runs from the header to the first key block, whose offset less 2 is the header's second word.
        int setupEnd = BitConverter.ToUInt16(stream[2..]) + 2;
        if (setupEnd > stream.Length) throw new InvalidDataException("A battle motion's setup runs past its end.");
        int p = HeaderSize;
        while (p < setupEnd)
        {
            if (p + 4 > setupEnd) throw new InvalidDataException($"A battle motion's command at 0x{p:X} runs past its setup.");
            int node = stream[p], op = stream[p + 1];
            int size = 4;
            if ((op & 0x0F) == 1)
            {
                int fields = 0;
                for (int bit = 0x20; bit <= 0x80; bit <<= 1) if ((op & bit) != 0) fields++;
                size = (2 + 6 * fields + 3) & ~3;
                if (p + size > setupEnd) throw new InvalidDataException($"A battle motion's transform at 0x{p:X} runs past its setup.");
                int at = p + 2;
                for (int field = 0, bit = 0x20; bit <= 0x80; bit <<= 1, field++)
                {
                    if ((op & bit) == 0) continue;
                    setup.Add(new Change(node, field, (BitConverter.ToInt16(stream[at..]), BitConverter.ToInt16(stream[(at + 2)..]), BitConverter.ToInt16(stream[(at + 4)..])), (op & 0x10) != 0));
                    at += 6;
                }
                Name(node);
            }
            else if ((op & 0x0F) == 0x0A)
            {
                // References: one 16-bit stream offset per flag bit, each naming a triple elsewhere in the stream (Lilka's
                // setup gives node 8 its scale and translation so, op 0xCA).
                int fields = 0;
                for (int bit = 0x20; bit <= 0x80; bit <<= 1) if ((op & bit) != 0) fields++;
                size = (2 + 2 * fields + 3) & ~3;
                if (p + size > setupEnd) throw new InvalidDataException($"A battle motion's reference at 0x{p:X} runs past its setup.");
                int at = p + 2;
                for (int field = 0, bit = 0x20; bit <= 0x80; bit <<= 1, field++)
                {
                    if ((op & bit) == 0) continue;
                    int to = BitConverter.ToUInt16(stream[at..]);
                    if (to + 6 > stream.Length) throw new InvalidDataException($"A battle motion's setup refers to 0x{to:X}, outside it.");
                    setup.Add(new Change(node, field, (BitConverter.ToInt16(stream[to..]), BitConverter.ToInt16(stream[(to + 2)..]), BitConverter.ToInt16(stream[(to + 4)..])), (op & 0x10) != 0));
                    at += 2;
                }
                Name(node);
            }
            // The player gives a node the next model record as its 0x48 command comes (0x800BAE74); its operand byte is not
            // read: the n-th 0x48 of the setup shows piece n.
            else if (op == 0x48) { if (!pieces.ContainsKey(node)) pieces[node] = pieces.Count; Name(node); }
            else if (op == 0x43) { parents.TryAdd(node, stream[p + 2]); Name(node); }
            p += size;
        }
        if (p != setupEnd) throw new InvalidDataException("A battle motion's setup does not end where its first key block starts.");
        var keys = new List<List<Change>>();
        static (short, short, short) Triple(ReadOnlySpan<byte> data, int at)
        {
            if (at < 0 || at + 6 > data.Length) throw new InvalidDataException($"A battle motion refers to 0x{at:X}, outside it.");
            return (BitConverter.ToInt16(data[at..]), BitConverter.ToInt16(data[(at + 2)..]), BitConverter.ToInt16(data[(at + 4)..]));
        }
        while (p < stream.Length)
        {
            // A part may end in 2 bytes that pad it to a multiple of 4.
            if (p + 6 > stream.Length) { if (stream.Length - p == 2 && stream.Length % 4 == 0) break; throw new InvalidDataException($"A battle motion's key block at 0x{p:X} runs past its end."); }
            int size = BitConverter.ToUInt16(stream[p..]), count = BitConverter.ToUInt16(stream[(p + 2)..]);
            var key = new List<Change>();
            int q = p + 6;
            for (int i = 0; i < count; i++)
            {
                if (q + 4 > stream.Length) throw new InvalidDataException($"A battle motion's key command at 0x{q:X} runs past its end.");
                int node = stream[q], op = stream[q + 1], low = op & 0x0F, fields = 0;
                for (int bit = 0x20; bit <= 0x80; bit <<= 1) if ((op & bit) != 0) fields++;
                int length = low == 1 ? (2 + 6 * fields + 3) & ~3 : low == 0x0A ? (2 + 2 * fields + 3) & ~3 : op is 0x48 or 0x43 ? 4
                    : throw new InvalidDataException($"A battle motion's key command at 0x{q:X} has op {op:X2}, which is not established.");
                if (q + length > stream.Length) throw new InvalidDataException($"A battle motion's key command at 0x{q:X} runs past its end.");
                if (low is 1 or 0x0A)
                {
                    int at = q + 2;
                    for (int field = 0, bit = 0x20; bit <= 0x80; bit <<= 1, field++)
                    {
                        if ((op & bit) == 0) continue;
                        key.Add(new Change(node, field, low == 1 ? Triple(stream, at) : Triple(stream, BitConverter.ToUInt16(stream[at..])), (op & 0x10) != 0));
                        at += low == 1 ? 6 : 2;
                    }
                }
                q += length;
            }
            if (q != p + size) throw new InvalidDataException($"A battle motion's key block at 0x{p:X} is {q - p} bytes, not {size}.");
            keys.Add(key);
            p = q;
        }
        if (keys.Count + 1 != BitConverter.ToUInt16(stream)) throw new InvalidDataException($"A battle motion has {keys.Count + 1} keys, not the {BitConverter.ToUInt16(stream)} its header says.");
        var nodes = new List<BattleNode>();
        foreach (int id in order)
        {
            var node = new BattleNode(id, pieces.GetValueOrDefault(id, -1), parents.GetValueOrDefault(id), (0, 0, 0), (4096, 4096, 4096), (0, 0, 0));
            foreach (var change in setup) if (change.Node == id) node = Apply(node, change);
            nodes.Add(node);
        }
        return new BattleMotion(nodes, keys);

        void Name(int node) { if (!order.Contains(node)) order.Add(node); }
    }
}
