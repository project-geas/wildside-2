// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// A room's collision: the ground under a point, from the room's own mesh (<see cref="RoomMesh"/>). Rooms hold no
/// separate collision data: no section varies with the room the way collision must (T'Bok and its stable share sections
/// 2, 16 and 18 byte for byte; section 3 is the marker table, <see cref="RoomMarker"/>), and the executable's ground
/// query (service-table entry 0x58, 0x80057B24, read as the user's allowed last resort) walks the mesh section's cells.
/// </summary>
/// <remarks>
/// The query, as the executable does it (the code's structure is not followed; the rules are):
/// <list type="bullet">
/// <item>Cells: the 128-unit cell holding the point and its neighbours toward the point's nearer side, a 2 × 2 block
/// (the neighbour is the one before when the point lies in the first half of its cell, else the one after).</item>
/// <item>Primitives: those whose <see cref="RoomPrimitive.Attribute"/> lacks bit 0x40 (<see cref="RoomPrimitive.Collides"/>),
/// except those whose every corner lies more than the reach above the point (y smaller than y − reach; y grows
/// downward). The reach is the query's mode (8 for the slot routines' settling), 32 for the movement probes.</item>
/// <item>A quad's outline runs through its corners 0, 1, 3, 2 (the GPU's strip order); the point is inside when it lies
/// on the inner side of every edge in the x–z plane, the side the meshes' stored winding gives a face seen from above
/// (a back face, the second copy of a two-sided face, never contains the point). A vertical face (no y component in its
/// normal) never does.</item>
/// <item>The height is the face's plane at the point (integer division, toward zero); the answer is the highest (the
/// smallest y) of all, and none when no face lies under the point within reach.</item>
/// </list>
/// So a wall is where there is no ground within reach: the wall's top is too high and nothing lies under it. Field 7 at
/// y 0 so gives exactly the walkable floor of the footage (the entrance corridor at −16, the dais at −8 and −16).
/// </remarks>
public sealed class RoomCollision
{
    /// <summary>The reach the movement probes use: a face up to 32 units above the point still counts as ground.</summary>
    public const int MoveReach = 32;

    private readonly int _columns, _rows, _originColumn, _originRow;
    private readonly List<Face>[] _cells;

    /// <summary>One collidable face: its outline (3 or 4 corners) and its plane, a·x + b·y + c·z + d = 0.</summary>
    private sealed class Face
    {
        public required (int X, int Y, int Z)[] Corners;
        public long A, B, C, D;
        public int Top, Tilt;
        public ushort Attribute;
    }

    /// <param name="mesh">The room's mesh.</param>
    /// <param name="everyFace">Keep the faces with attribute bit 0x40 too: the world map's ground query (0x80059558)
    /// reads every face, the rooms' (0x80057B24) skips those.</param>
    public RoomCollision(RoomMesh mesh, bool everyFace = false)
    {
        _columns = mesh.Columns; _rows = mesh.Rows;
        _originColumn = mesh.OriginColumn; _originRow = mesh.OriginRow;
        _cells = new List<Face>[_columns * _rows];
        for (int i = 0; i < _cells.Length; i++) _cells[i] = new List<Face>();
        foreach (var primitive in mesh.Primitives)
        {
            if ((!primitive.Collides && !everyFace) || primitive.Cell >= _cells.Length) continue;
            int[] order = primitive.Quad ? [0, 1, 3, 2] : [0, 1, 2];
            var corners = new (int X, int Y, int Z)[order.Length];
            for (int k = 0; k < order.Length; k++)
            {
                var v = mesh.Vertices[primitive.Indices[order[k]]];
                corners[k] = (v.X, v.Y, v.Z);
            }
            long ex0 = corners[1].X - corners[0].X, ey0 = corners[1].Y - corners[0].Y, ez0 = corners[1].Z - corners[0].Z;
            long ex1 = corners[2].X - corners[1].X, ey1 = corners[2].Y - corners[1].Y, ez1 = corners[2].Z - corners[1].Z;
            var face = new Face
            {
                Corners = corners,
                A = ey1 * ez0 - ez1 * ey0, B = ez1 * ex0 - ex1 * ez0, C = ex1 * ey0 - ey1 * ex0,
                Top = int.MaxValue, Attribute = primitive.Attribute,
            };
            face.D = -(face.A * corners[0].X + face.B * corners[0].Y + face.C * corners[0].Z);
            foreach (var c in corners) face.Top = Math.Min(face.Top, c.Y);
            face.Tilt = (int)Math.Round(Math.Atan2(Math.Sqrt((double)face.A * face.A + (double)face.C * face.C), Math.Abs((double)face.B)) * 4096 / Math.Tau);
            if (face.B != 0) _cells[primitive.Cell].Add(face);
        }
    }

    /// <summary>A solid box standing in the room (whole field units): an object the leader can stand on and walk into.
    /// It spans x − <paramref name="HalfX"/> to just under x + <paramref name="HalfX"/>, and likewise z, from its base <paramref name="Base"/> up to
    /// <paramref name="Top"/> (negative up).</summary>
    public readonly record struct Solid(int X, int Z, int HalfX, int HalfZ, int Base, int Top);

    private Solid[] _solids = [];

    /// <summary>The room's solid objects now (the field sets them each frame from its shown objects).</summary>
    public IReadOnlyList<Solid> Solids => _solids;

    /// <summary>Sets the room's solid objects (<see cref="Solids"/>).</summary>
    public void SetSolids(IEnumerable<Solid> solids) => _solids = solids.ToArray();

    /// <summary>
    /// The height (y, whole field units, negative up) of the highest collidable face under (x, z) that is not wholly more
    /// than <paramref name="reach"/> above <paramref name="y"/>, or null when there is none (a wall, or off the room).
    /// </summary>
    public int? Ground(int x, int y, int z, int reach) => Ground(x, y, z, reach, out _);

    /// <inheritdoc cref="Ground(int, int, int, int)"/>
    /// <param name="attribute">The <see cref="RoomPrimitive.Attribute"/> of the face found (0 when none).</param>
    public int? Ground(int x, int y, int z, int reach, out ushort attribute) => Ground(x, y, z, reach, out attribute, out _);

    /// <inheritdoc cref="Ground(int, int, int, int, out ushort)"/>
    /// <param name="tilt">
    /// The face's tilt from level in 4096ths of a turn (0 for a level face, 1024 for an upright one; 0 when none): the
    /// angle between its normal and the vertical, which the executable's ground query keeps for each probe point and the
    /// movement compares with 512 (45°, <see cref="LeaderMovement.SteepTilt"/>).
    /// </param>
    /// <param name="objects">Whether the room's <see cref="Solids"/> count: the leader stands on them; a wand shot's
    /// probe reads the room's faces alone and strikes objects by their boxes instead.</param>
    public int? Ground(int x, int y, int z, int reach, out ushort attribute, out int tilt, bool objects = true)
    {
        attribute = 0; tilt = 0;
        int? best = null;
        // A solid object: its top is ground when within reach; a body that rises out of reach where the point stands is a wall.
        foreach (var solid in objects ? _solids : [])
        {
            // Half-open spans, so blocks set side by side (slot 25's 55 and 61, 32 apart) meet without a gap.
            if (x < solid.X - solid.HalfX || x >= solid.X + solid.HalfX || z < solid.Z - solid.HalfZ || z >= solid.Z + solid.HalfZ) continue;
            if (solid.Top >= y - reach) { if (best is not int known || solid.Top < known) best = solid.Top; }
            else if (solid.Base > y - reach) return null;
        }
        int column = Cell(x) - _originColumn, row = Cell(z) - _originRow;
        int nextColumn = Near(x), nextRow = Near(z);
        for (int dr = 0; dr < 2; dr++)
        for (int dc = 0; dc < 2; dc++)
        {
            int c = column + dc * nextColumn, r = row + dr * nextRow;
            if (c < 0 || r < 0 || c >= _columns || r >= _rows) continue;
            foreach (var face in _cells[r * _columns + c])
            {
                bool reached = false;
                foreach (var corner in face.Corners) reached |= corner.Y >= y - reach;
                if (!reached || !Inside(face, x, z)) continue;
                int height = (int)(-(face.A * x + face.C * z + face.D) / face.B);
                if (best is int known && height >= known) continue;
                best = height; attribute = face.Attribute; tilt = face.Tilt;
            }
        }
        return best;
    }

    private static int Cell(int v) => (v < 0 ? v - (RoomMesh.CellSize - 1) : v) / RoomMesh.CellSize;

    /// <summary>The neighbour cell toward the point's nearer side: −1 in the first half of its cell, +1 in the second.</summary>
    private static int Near(int v) => (Math.Abs(v) % RoomMesh.CellSize) < RoomMesh.CellSize / 2 ? -1 : 1;

    private static bool Inside(Face face, int x, int z)
    {
        var corners = face.Corners;
        for (int i = 0; i < corners.Length; i++)
        {
            var a = corners[i];
            var b = corners[(i + 1) % corners.Length];
            if ((long)(z - a.Z) * (b.X - a.X) - (long)(x - a.X) * (b.Z - a.Z) > 0) return false;
        }
        return true;
    }
}
