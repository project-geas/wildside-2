// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Battle;

/// <summary>A node of a battle unit's body: the model piece it shows (or -1), its parent node (0: none) and its first pose.</summary>
public sealed record BattleNode(int Id, int Piece, int Parent, (short X, short Y, short Z) Rotation, (short X, short Y, short Z) Scale, (short X, short Y, short Z) Translation);

/// <summary>
/// A battle unit's motion (parts 1 and 14–27 of its entry, <see cref="BattleUnit"/>): an 8-byte header (the key count,
/// then the first key block's offset less 2), the setup (key 0), then key blocks. A setup command is a node number, an op
/// byte and its operands, padded to 4 bytes: op 0x48 shows model piece (operand − <see cref="PieceBase"/>) at the node,
/// op 0x43 makes the operand node its parent, and an op whose low nibble is 1 sets the node's transform, a triple of
/// signed 16-bit values for each of its flag bits 0x20 (rotation, 4096ths of a turn), 0x40 (scale, 4096 = 1) and 0x80
/// (translation), in that order; low nibble 0xA refers back to such triples by their offsets. Only the setup is read
/// here: the key blocks (a byte size, a command count and a key number, then commands) are not decoded yet.
/// </summary>
/// <remarks>
/// Established by data inspection: every motion's setup ends exactly at its first key block; in the Kobold's (unit 18)
/// the 0x48 operands 5..19 name each of its 15 model pieces once, and its pieces
/// placed by the first transforms make one body. Its angles turn the other way from the right-handed rotations Pose
/// builds: with them negated the Kobold stands upright with its ears up as the footage shows it (longplay 536.5 s), and
/// leans on its face without. The order is not established (X·Y·Z and Z·Y·X look alike on the Kobold and Ashley); X·Y·Z
/// is used. In battle units stand about twice their model's size against the stage (<see cref="BattleScale"/>).
/// </remarks>
public sealed class BattleMotion
{
    public const int HeaderSize = 8, PieceBase = 5;

    /// <summary>
    /// How many times its model's size a unit stands on a battle stage, measured on the footage's first battle (longplay
    /// 536.5 s, stage 60 from its best-fitting camera): Ashley and the Kobold placed where the footage has them match its
    /// heights at 2 (1.5 is clearly short, 2.5 clearly tall). Not found in the data.
    /// </summary>
    public const double BattleScale = 2;

    /// <summary>The nodes in the order the stream first names them.</summary>
    public IReadOnlyList<BattleNode> Nodes { get; }

    private BattleMotion(List<BattleNode> nodes) => Nodes = nodes;

    /// <summary>
    /// Appends <paramref name="unit"/>'s pieces in this motion's first pose to a mesh: each node's piece through its
    /// transform and its parents', turned by <paramref name="yaw"/> (4096ths of a turn) and moved to
    /// (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>), the unit drawn <paramref name="scale"/> times
    /// its size.
    /// </summary>
    public void Pose(BattleUnit unit, int x, int y, int z, int yaw, List<Field.RoomVertex> vertices, List<Field.RoomPrimitive> primitives, double scale = 1)
    {
        var byId = new Dictionary<int, BattleNode>();
        foreach (var node in Nodes) byId[node.Id] = node;
        var world = new Dictionary<int, (double[] M, double[] T)>();
        (double[] M, double[] T) Place(BattleNode node, int depth)
        {
            if (world.TryGetValue(node.Id, out var placed)) return placed;
            // The stream's angles turn the other way from these matrices (see the remarks).
            var m = Multiply(Multiply(Rotate(0, -node.Rotation.X), Rotate(1, -node.Rotation.Y)), Rotate(2, -node.Rotation.Z));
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
        foreach (var node in Nodes)
        {
            if (node.Piece < 0) continue;
            if (node.Piece >= unit.Pieces.Count) throw new InvalidDataException($"A battle motion shows piece {node.Piece} of a unit with {unit.Pieces.Count}.");
            var (m, t) = Place(node, 0);
            var piece = unit.Pieces[node.Piece];
            int first = vertices.Count;
            foreach (var v in piece.Vertices)
            {
                var p = Apply(turn, Add(Apply(m, [v.X, v.Y, v.Z]), t));
                p = [p[0] * scale, p[1] * scale, p[2] * scale];
                vertices.Add(new Field.RoomVertex((short)Math.Round(p[0] + x), (short)Math.Round(p[1] + y), (short)Math.Round(p[2] + z), 0));
            }
            foreach (var primitive in piece.Primitives) primitives.Add(primitive.Shifted(first));
        }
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
        var poses = new Dictionary<int, (short, short, short)?[]>();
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
                if (!poses.TryGetValue(node, out var pose)) poses[node] = pose = new (short, short, short)?[3];
                int at = p + 2;
                for (int field = 0, bit = 0x20; bit <= 0x80; bit <<= 1, field++)
                {
                    if ((op & bit) == 0) continue;
                    pose[field] ??= (BitConverter.ToInt16(stream[at..]), BitConverter.ToInt16(stream[(at + 2)..]), BitConverter.ToInt16(stream[(at + 4)..]));
                    at += 6;
                }
                Name(node);
            }
            else if (op == 0x48) { pieces.TryAdd(node, stream[p + 2] - PieceBase); Name(node); }
            else if (op == 0x43) { parents.TryAdd(node, stream[p + 2]); Name(node); }
            p += size;
        }
        if (p != setupEnd) throw new InvalidDataException("A battle motion's setup does not end where its first key block starts.");
        var nodes = new List<BattleNode>();
        foreach (int id in order)
        {
            var pose = poses.GetValueOrDefault(id) ?? new (short, short, short)?[3];
            nodes.Add(new BattleNode(id, pieces.GetValueOrDefault(id, -1), parents.GetValueOrDefault(id),
                pose[0] ?? (0, 0, 0), pose[1] ?? (4096, 4096, 4096), pose[2] ?? (0, 0, 0)));
        }
        return new BattleMotion(nodes);

        void Name(int node) { if (!order.Contains(node)) order.Add(node); }
    }
}
