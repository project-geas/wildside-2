// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// STG/OUTMAP.BIN, the world map's terrain (field 0 is its room: textures, sprites, models and markers), and its one
/// reader. The file is <see cref="Units"/> units of <see cref="UnitSize"/> bytes; unit n holds tile n, an uncompressed
/// room mesh (<see cref="RoomMesh"/>: 10 × 10 cells of 128 over 1,280 × 1,280 field units), followed by a copy of it
/// when it fits. The world is <see cref="Side"/> × <see cref="Side"/> tiles: the tile at column c (x / 1280) and row r
/// (z / 1280) is <c>16 c + r</c>, except four places a story flag changes (<see cref="TileAt"/>), and once flag
/// <see cref="LaterWorldFlag"/> is set every tile is the one <see cref="LaterWorld"/> further on.
/// </summary>
/// <remarks>
/// Established from the executable's code (the user's allowed last resort) and the data. The terrain loader
/// (0x800317AC) reads unit n at n · 7 · 4096. The world map's set-up (0x80037AD8) builds the 16 × 16 table the lookup
/// (0x8003B0A0 and the five beside it) reads as tile = table[row mod 16][column mod 16]: entry (r, c) = r + 16 c; then (8, 11) =
/// 259 when flag 532 is set, (4, 9) = 258 with flag 766, (12, 7) = 256 and (12, 8) = 257 with flag 767; with flag 456
/// set, 260 is added to every entry. The data agrees: with this layout every tile's edge heights meet its neighbours'
/// (mean difference 0.1 unit over 450 edges; read in file order the land edges miss by 19 units).
/// </remarks>
public sealed class WorldMap : IDisposable
{
    public const string File = "STG/OUTMAP.BIN";
    public const int UnitSize = 0x7000, Units = 520, Side = 16, TileSize = 1280, LaterWorld = 260, LaterWorldFlag = 456;

    private readonly FileStream _file;
    /// <summary>Decoded tiles, a cache (the file can always be read again).</summary>
    private readonly Dictionary<int, RoomMesh> _tiles = new();

    public WorldMap(string path)
    {
        _file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (_file.Length != (long)Units * UnitSize) { _file.Dispose(); throw new InvalidDataException("OUTMAP.BIN is not the retail world map."); }
    }

    public void Dispose() => _file.Dispose();

    /// <summary>The tile at <paramref name="column"/>, <paramref name="row"/> (wrapping round the world), by the story flags <paramref name="flag"/> reports.</summary>
    public static int TileAt(int column, int row, Func<int, bool> flag)
    {
        int c = ((column % Side) + Side) % Side, r = ((row % Side) + Side) % Side;
        int tile = (r, c) switch
        {
            (8, 11) when flag(532) => 259,
            (4, 9) when flag(766) => 258,
            (12, 7) when flag(767) => 256,
            (12, 8) when flag(767) => 257,
            _ => Side * c + r,
        };
        return flag(LaterWorldFlag) ? tile + LaterWorld : tile;
    }

    /// <summary>Tile <paramref name="tile"/>'s mesh, in its own 0..1280 units.</summary>
    public RoomMesh Tile(int tile)
    {
        if ((uint)tile >= Units) throw new ArgumentOutOfRangeException(nameof(tile), $"The world map has no tile {tile}.");
        if (_tiles.TryGetValue(tile, out var mesh)) return mesh;
        var unit = new byte[UnitSize];
        _file.Position = (long)tile * UnitSize;
        _file.ReadExactly(unit);
        int vertices = BitConverter.ToUInt16(unit, 0x08) + 0x10, count = BitConverter.ToUInt16(unit, 0x0C);
        int end = vertices + 8 * count;
        if (end > UnitSize) throw new InvalidDataException($"World map tile {tile} runs past its unit.");
        return _tiles[tile] = RoomMesh.Decode(unit[..end]);
    }

    /// <summary>
    /// The tiles within <paramref name="radius"/> tiles of the one holding (<paramref name="x"/>, <paramref name="z"/>)
    /// as one mesh in world units. The world wraps: the tile at column c is the one at c mod 16 (<see cref="TileAt"/>),
    /// and a tile past the world's edge is drawn where it lies, so the terrain runs on without a gap (the executable
    /// keeps the unwrapped place, 0x800379CC, and reads the tile table modulo 16, 0x8003B080). The mesh's grid
    /// reaches past the world's edge to hold those tiles.
    /// </summary>
    public RoomMesh Around(int x, int z, int radius, Func<int, bool> flag)
    {
        int column = x / TileSize, row = z / TileSize;
        var parts = new List<(RoomMesh, int, int)>();
        for (int c = column - radius; c <= column + radius; c++)
            for (int r = row - radius; r <= row + radius; r++)
                parts.Add((Tile(TileAt(c, r, flag)), c * TileSize, r * TileSize));
        int margin = radius * TileSize / RoomMesh.CellSize, cells = (Side + 2 * radius) * TileSize / RoomMesh.CellSize;
        return RoomMesh.Join(parts, cells, cells, -margin, -margin);
    }
    /// <summary>Where the map's tint zones lie in the running executable, and how many there are.</summary>
    public const uint TintZoneAddress = 0x800EB4C8;
    public const int TintZoneCount = 5;

    /// <summary>
    /// The map's tint zones, read from the installed executable (eight bytes each: the centre's x and z as half-words,
    /// the colour's red, green and blue, and the radius in 1024s). The map's frame (0x8003B638, read as the user's
    /// allowed last resort) takes the first zone whose centre lies nearer the leader than its radius and tints the
    /// picture 128 + (colour − 128) · (radius − distance) / radius, a channel at a time; outside every zone, or once flag
    /// 456 or 1101 is set, nothing is tinted.
    /// </summary>
    public static TintZone[] ReadTintZones(ReadOnlySpan<byte> executable)
    {
        var table = Installation.GameExecutable.From(executable, TintZoneAddress);
        var zones = new TintZone[TintZoneCount];
        for (int i = 0; i < zones.Length; i++)
        {
            var zone = table[(8 * i)..];
            zones[i] = new TintZone(System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(zone), System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(zone[2..]),
                zone[4], zone[5], zone[6], zone[7] << 10);
        }
        return zones;
    }

    /// <summary>The tint at map point (<paramref name="x"/>, <paramref name="z"/>) under <paramref name="zones"/>, or null outside them.</summary>
    public static (int Red, int Green, int Blue)? TintAt(IReadOnlyList<TintZone> zones, int x, int z)
    {
        foreach (var zone in zones)
        {
            long dx = x - zone.X, dz = z - zone.Z;
            int distance = (int)Math.Sqrt(dx * dx + dz * dz);
            if (distance >= zone.Radius) continue;
            int Blend(int colour) => 128 + (colour - 128) * (zone.Radius - distance) / zone.Radius;
            return (Blend(zone.Red), Blend(zone.Green), Blend(zone.Blue));
        }
        return null;
    }
}

/// <summary>A tint zone of the world map (see <see cref="WorldMap.ReadTintZones"/>).</summary>
public readonly record struct TintZone(short X, short Z, byte Red, byte Green, byte Blue, int Radius);

