// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The world map's places and its Search System (field 0, slot 0). Slot 0's records from 5 on are places
/// (<see cref="EventRecord.IsPlace"/>): record r stands at its markers in field 0 with its model and record shape, and
/// its entry r leads into the place (T'Bok's entry 6 enters slot 2, field 72; the forest's entry 22 says "My pursuers
/// are near!!" until flag 6 is set). Signposts (records 77 and 78) and hidden treasures (entries 79 on) are found by
/// searching.
/// </summary>
/// <remarks>
/// Established from the executable's code (the user's allowed last resort): the map's frame (0x80041A6C) runs the
/// search (0x800670E4) once as the radar goes up, with a reach of 224 (288 while byte 0x8011B04C is 2, not modelled).
/// Its marker list is gone through in order, and the first marker whose record has kind bit 0x20 (searchable: the
/// places 0xB0, signs and treasures 0xA8; the forest's 0x88 is not) and stands within the reach of the leader (in x and
/// z) is the search's: flag 965 is set when the leader stands inside the record's box (its marker plus both offsets of
/// its record shape, the sizes about it; record 0x31's box 8 larger each way, record 8's only within 16 in height) and
/// cleared otherwise, var[13] takes the record and var[20] its byte +9, and the record's entry starts with flag 964. The slot's place entries do the rest (slot 0 entry
/// 5: with 965 the leader walks in and the place is entered; with 964 a hidden place is revealed, its found flag set;
/// started by a talk, it is entered). The radar's rings are not drawn, and flag 998 (a second point the search tests,
/// G+0x97C) is not modelled.
/// </remarks>
public partial class FieldHost
{
    /// <summary>How near a search finds a place, sign or treasure, in field units (0x800670E4's caller passes 0xE0, or 288 when expanded).</summary>
    public const int SearchReach = 224, ExpandedSearchReach = 288;
    private const int SearchFlag = 964, SearchInsideFlag = 965, Searchable = 0x20;

    /// <summary>Whether the world map runs (field 0).</summary>
    public bool OnWorldMap => _room.Room?.Index == WorldField;

    /// <summary>The record the last search found, or null.</summary>
    public int? LastSearch { get; private set; }

    /// <summary>Square on the world map: the search (see the remarks).</summary>
    private void Search()
    {
        if (Slot == null || _room.Room is not { } room) return;
        var leader = World.Leader.Position;
        int lx = leader.X >> 8, ly = leader.Y >> 8, lz = leader.Z >> 8;
        _radar = new SearchRadar(0, lx, ly, lz);
        LastSearch = null;
        foreach (var marker in room.Markers)
        {
            if (marker.Record < 0 || marker.Record >= Slot.Records.Length) continue;
            var record = Slot.Records[marker.Record];
            if ((record.Kind & Searchable) == 0) continue;
            int reach = World.Settings[MapCompassSetting] == 2 ? ExpandedSearchReach : SearchReach;
            long dx = lx - marker.X, dz = lz - marker.Z;
            if ((int)Math.Sqrt(dx * dx + dz * dz) > reach) continue;
            var shape = room.Shape(marker.Record);
            int x = marker.X + shape.OffsetX + shape.BoxOffsetX, y = marker.Y + shape.OffsetY + shape.BoxOffsetY, z = marker.Z + shape.OffsetZ + shape.BoxOffsetZ;
            int margin = marker.Record == 0x31 ? 8 : 0;
            bool inside = lx >= x - shape.SizeX / 2 - margin && lx <= x + shape.SizeX / 2 + margin
                && lz >= z - shape.SizeZ / 2 - margin && lz <= z + shape.SizeZ / 2 + margin
                && (marker.Record != 8 || Math.Abs(ly - y) < 16);
            World.Flags[SearchInsideFlag] = inside ? 1 : 0;
            // The scripts read the record as var[13] (the marker opcode 0x20's number) and its byte +9 as var[20] (the
            // light pillar's size).
            World.Variables[13] = marker.Record;
            World.Variables[20] = record.Flags >> 8;
            LastSearch = marker.Record;
            GD.Print($"WORLD_SEARCH: record {marker.Record} at frame {Frames}{(inside ? ", standing on it" : "")}");
            World.RequestEvent(record.Entry, SearchFlag, -1, record);
            return;
        }
        GD.Print($"WORLD_SEARCH: nothing near at frame {Frames}");
    }

    /// <summary>
    /// The world map's sky, drawn behind the terrain as backdrops (the executable's routine 0x80038500 and the cell table
    /// 0x80037AD8 builds, read as the user's allowed last resort). Its look is picked by flags: 456 set (the later world)
    /// mode 2, else 1101 set mode 1, else mode 0 (the footage's blue sky with white clouds over Brad's walk, longplay
    /// ~51:00). The sky is a lattice of 64-pixel cells in three bands that end at the horizon (where a point 768 units
    /// ahead on the ground meets the screen, 12 lines down), textured from field 0's pages, drifting 0x40/256 pixels a
    /// frame and moving by half the camera's sideways turn.
    /// <list type="bullet">
    /// <item>Mode 0: page 0x6F (x 960, 4-bit) through colour table 0x7A80 (row 490), texture rows 64–255, corners 128.</item>
    /// <item>Mode 1: the same page and table, the texture rows scrolling a row a frame within 64–191, the corners blue
    /// (0x10 over 0x15, 0x15 over 0x30, 0x30 over 0x80 from the top band down), the lattice's points wobbling.</item>
    /// <item>Mode 2: page 0x6C (x 768) through 0x79C0 (row 487), each point wobbling and coloured by its cell, whose
    /// colour steps 4 a frame toward a target and takes a new random one on reaching it (one channel always 0).</item>
    /// </list>
    /// A cell starts with amplitude 16 (the last row 0), a speed of 16–31 and a random angle; a point wobbles by
    /// amplitude · (cos, sin) of its angle, which mode 2 advances by the speed each frame. The routine's rotation of the
    /// lattice (angles at gp+0x94, zero on the map) leaves it in place. Not established: the routine's lattice spans 256
    /// pixels from the drift's offset − 128, and how the original fills the rest of the screen was not found; here the
    /// four columns repeat across it. The horizon's averaging over four frames is not modelled.
    /// </summary>
    private void SkyFrame()
    {
        if (!OnWorldMap) return;
        int mode = World.Flags[SkyAnimatedFlag] != 0 ? 2 : World.Flags[SkyNightFlag] != 0 ? 1 : 0;
        if (_skyCells == null) SeedSky();
        var cells = _skyCells!;
        if (mode == 2)
            for (int row = 0; row < SkyRows - 1; row++)
                for (int column = 0; column < SkyRows - 1; column++)
                {
                    ref var cell = ref cells[row * SkyRows + column];
                    cell.Angle = (cell.Angle + cell.Speed) & 4095;
                    cell.Colour = (Toward(cell.Colour.R, cell.Target.R), Toward(cell.Colour.G, cell.Target.G), Toward(cell.Colour.B, cell.Target.B));
                    if (cell.Colour == cell.Target) cell.Target = SkyColour();
                    if (column == 0) cells[row * SkyRows + SkyRows - 1] = cell;
                }
        _skyScrollV = (_skyScrollV + 1) & 127;
        var leader = World.Leader.Position;
        int yaw = World.Camera.YawApplied;
        int dx = FieldOverlay.Sine(yaw) * SkyReach / 4096, dz = FieldOverlay.Cosine(yaw) * SkyReach / 4096;
        // The point ahead: of the two along the camera's line, the one higher on the screen.
        Vector2? ahead = null;
        foreach (int sign in (ReadOnlySpan<int>)[1, -1])
            if (_camera.Project(leader.X + sign * (dx << 8), leader.Y, leader.Z + sign * (dz << 8)) is { } point && (ahead is not { } best || point.Y < best.Y)) ahead = point;
        if (ahead is not { } horizonPoint) return;
        int rawHorizon = (int)horizonPoint.Y + SkyHorizonDrop - TaskDrawLayer.PictureTop;
        _horizonHistory[_horizonAt++ & 3] = rawHorizon;
        if (_horizonCount < 4) _horizonCount++;
        int horizonSum = 0;
        for (int i = 0; i < _horizonCount; i++) horizonSum += _horizonHistory[i];
        int horizon = horizonSum / _horizonCount;
        int sideways = (int)horizonPoint.X;
        _skyScroll = (_skyScroll + (mode == 0 ? SkyDrift : 2 * SkyDrift) + (_skySideways is int last ? (sideways - last) << 7 : 0)) & 0xFFFF;
        _skySideways = sideways;
        int left = (_skyScroll >> 8) - 256;
        (ushort page, ushort clut) = mode == 2 ? (SkyAnimatedPage, SkyAnimatedClut) : (SkyPage, SkyClut);
        for (int column = 0; left + 64 * column < 320; column++)
        {
            int c = column & 3;
            byte u = (byte)(64 * c), uRight = (byte)(u + 63);
            for (int band = 1; band < 4; band++)
            {
                OverlayVertex Point(int pc, int pr, byte pu, byte pv, (int R, int G, int B) colour)
                {
                    int x = left + 64 * (column + pc - c), y = horizon + 64 * pr - 256;
                    if (mode != 0)
                    {
                        var cell = cells[pr * SkyRows + pc];
                        x += FieldOverlay.Cosine(cell.Angle) * cell.Amplitude >> 12;
                        y += FieldOverlay.Sine(cell.Angle) * cell.Amplitude >> 12;
                    }
                    return new OverlayVertex((short)x, (short)y, pu, pv, (byte)colour.R, (byte)colour.G, (byte)colour.B);
                }
                (int, int, int) Corner(int pc, int pr) => mode switch
                {
                    2 => cells[pr * SkyRows + pc].Colour,
                    1 => (0, 0, pr == band ? SkyBandTop[band - 1] : SkyBandBottom[band - 1]),
                    _ => (128, 128, 128),
                };
                byte v, vBottom;
                if (mode == 1) { v = (byte)(((64 * band + _skyScrollV) & 127) + 64); vBottom = (byte)(v + (band == 3 ? 63 : 64)); }
                else { v = (byte)(64 * band); vBottom = (byte)(band == 3 ? 255 : 64 * band + 63); }
                World.Overlay.Draws.Add(new ScreenTexturedBackdrop(
                    Point(c, band, u, v, Corner(c, band)), Point(c + 1, band, uRight, v, Corner(c + 1, band)),
                    Point(c, band + 1, u, vBottom, Corner(c, band + 1)), Point(c + 1, band + 1, uRight, vBottom, Corner(c + 1, band + 1)),
                    page, clut));
            }
        }
    }

    /// <summary>The sky's cell table as the map starts (0x80037AD8): see <see cref="SkyFrame"/>.</summary>
    private void SeedSky()
    {
        var cells = new SkyCell[SkyRows * SkyRows];
        for (int row = 0; row < SkyRows; row++)
        {
            for (int column = 0; column < SkyRows - 1; column++)
            {
                var cell = new SkyCell { Amplitude = row == SkyRows - 1 ? 0 : SkyAmplitude, Angle = World.NextRandom(4096), Speed = World.NextRandom(16) + 16 };
                cell.Target = SkyColour();
                cell.Colour = row == SkyRows - 1 ? (0, 0, 0) : SkyColour();
                if (row == SkyRows - 1) cell.Target = (0, 0, 0);
                cells[row * SkyRows + column] = cell;
            }
            cells[row * SkyRows + SkyRows - 1] = cells[row * SkyRows];
        }
        _skyCells = cells;
    }

    /// <summary>A random cell colour: each channel a multiple of 4 below 128, one of the three then 0.</summary>
    private (int R, int G, int B) SkyColour()
    {
        int r = World.NextRandom(128) & 0xFC, b = World.NextRandom(128) & 0xFC, g = World.NextRandom(128) & 0xFC;
        return World.NextRandom(3) switch { 0 => (0, g, b), 1 => (r, 0, b), _ => (r, g, 0) };
    }

    private static int Toward(int value, int target) => value < target ? value + 4 : value > target ? value - 4 : value;

    private struct SkyCell
    {
        public int Amplitude, Speed, Angle;
        public (int R, int G, int B) Colour, Target;
    }

    private const int SkyRows = 5, SkyAmplitude = 16;
    private static readonly int[] SkyBandTop = [0x10, 0x15, 0x30], SkyBandBottom = [0x15, 0x30, 0x80];
    private const ushort SkyAnimatedPage = 0x6C, SkyAnimatedClut = 0x79C0;
    private SkyCell[]? _skyCells;
    private int _skyScrollV;
    private const int SkyAnimatedFlag = 456, SkyNightFlag = 1101, SkyReach = 768, SkyHorizonDrop = 12, SkyDrift = 0x40;
    private const ushort SkyPage = 0x6F, SkyClut = 0x7A80;
    private int _skyScroll;
    private int? _skySideways;
    private readonly int[] _horizonHistory = new int[4];
    private int _horizonAt, _horizonCount;

    /// <summary>
    /// The world map's rain while flag 123 is set (the executable's 0x80042B20, called from the map's frame at
    /// 0x8003B4A0; read as the user's allowed last resort; footage: Brad's walk to T'Bok, longplay ~51:00). It keeps 96
    /// drops in 24 groups of four. Each frame the first group whose first drop is idle is woken, its four drops at a
    /// random x and z within ±256 of the camera's focus and 256 above it. A falling drop is a gouraud line, additive,
    /// from (40, 40, 60) at the drop to (20, 20, 30) 32 units above it, and falls 20 units a frame; once below the focus'
    /// height it splashes: two additive dots (40, 40, 60), the splash's count pixels left and right of it and as many
    /// up, the count running 2 to 5 before the drop is idle again.
    /// </summary>
    private void RainFrame()
    {
        if (!OnWorldMap || World.Flags[RainFlag] == 0) { Array.Clear(_rain); return; }
        int group = 0;
        while (group < RainGroups && _rain[group * 4].State != 0) group++;
        if (group < RainGroups)
            for (int drop = group * 4; drop < group * 4 + 4; drop++)
                _rain[drop] = new RainDrop(1, World.NextRandom(512) - 256, -256, World.NextRandom(512) - 256);
        var focus = World.Camera.FocusApplied;
        int fx = focus.X >> 8, fy = focus.Y >> 8, fz = focus.Z >> 8;
        var bright = new ScreenColor(40, 40, 60);
        for (int i = 0; i < _rain.Length; i++)
        {
            var drop = _rain[i];
            if (drop.State == 0) continue;
            var at = new TaskPoint((short)(fx + drop.X), (short)(fy + drop.Y), (short)(fz + drop.Z));
            if (drop.State == 1)
            {
                var top = at with { Y = (short)(at.Y - RainLength) };
                World.Overlay.Draws.Add(new TaskWorldLine(new TaskVertex(at, bright), new TaskVertex(top, new ScreenColor(20, 20, 30)), ScreenBlend.Add));
                int y = drop.Y + RainFall;
                _rain[i] = drop with { Y = y, State = y > 0 ? 2 : 1 };
                continue;
            }
            World.Overlay.Draws.Add(new TaskPointDot(at, (short)-drop.State, (short)-drop.State, bright));
            World.Overlay.Draws.Add(new TaskPointDot(at, (short)drop.State, (short)-drop.State, bright));
            _rain[i] = drop with { State = drop.State + 1 >= RainSplashEnd ? 0 : drop.State + 1 };
        }
    }

    /// <summary>A raindrop: 0 idle, 1 falling, 2..5 splashing (the splash's size); its place from the camera's focus.</summary>
    private readonly record struct RainDrop(int State, int X, int Y, int Z);

    private const int RainFlag = 123, RainGroups = 24, RainLength = 32, RainFall = 20, RainSplashEnd = 6;
    private readonly RainDrop[] _rain = new RainDrop[RainGroups * 4];
    /// <summary>The map's tint at the leader (<see cref="Wol.Games.Wild2.Field.WorldMap.TintAt"/>), neutral elsewhere.</summary>
    private (int Red, int Green, int Blue) MapTint()
    {
        if (!OnWorldMap || World.Flags[SkyAnimatedFlag] != 0 || World.Flags[SkyNightFlag] != 0) return (128, 128, 128);
        _tintZones ??= Wol.Games.Wild2.Field.WorldMap.ReadTintZones(GetNode<Wol.Games.Wild2.Runtime.RetailContent>("/root/RetailContent").Executable);
        var at = World.Leader.Position;
        return Wol.Games.Wild2.Field.WorldMap.TintAt(_tintZones, at.X >> 8, at.Z >> 8) ?? (128, 128, 128);
    }

    private Wol.Games.Wild2.Field.TintZone[]? _tintZones;
    /// <summary>
    /// Opcode 0x20: a marker of the room (the one whose number is <see cref="FieldMarker.Marker"/>; the executable reads
    /// resource 203's eight-byte records, x, y, z and number) used as the focus of the camera, or as the point request
    /// (0x800670A4: the request goes active at the marker, or the leader's own place, with the value as its size).
    /// The request shows only on the world map, where its light pillar runs (<see cref="PillarFrame"/>).
    /// </summary>
    public void UseMarker(in FieldMarker marker)
    {
        int x, y, z;
        if (marker.Use == FieldMarkerUse.PlayerPoint)
        {
            var leader = World.Leader.Position;
            (x, y, z) = (leader.X >> 8, leader.Y >> 8, leader.Z >> 8);
        }
        else
        {
            if (_room.Room is not { } room) return;
            int number = marker.Marker;
            RoomMarker? found = null;
            foreach (var candidate in room.Markers) if (candidate.Record == number) { found = candidate; break; }
            if (found is not { } at) return;
            (x, y, z) = (at.X, at.Y, at.Z);
        }
        if (marker.Use == FieldMarkerUse.Camera) { World.Camera.FocusTarget.Set(x << 8, y << 8, z << 8); return; }
        _pillar = new LightPillar(0, x, y, z, marker.Value);
    }

    /// <summary>The point request's light pillar while it runs (the executable's state at 0x8011DD78).</summary>
    private LightPillar? _pillar;

    private readonly record struct LightPillar(int Count, int X, int Y, int Z, int Size);

    /// <summary>
    /// One frame of the point request's light pillar on the world map (0x8004200C, read as the user's allowed last
    /// resort). On its first count the leader turns to face the point (unless flag 1835 is set). While the count is
    /// under 64 it draws 32 additive walls about the point, the request's size out and 250 units high, as bright as the
    /// count (wall i from angle i · 128 − (count − 62) to i · 128 + count + 66), and on the screen a disc count · 4
    /// pixels wide, count · 4 bright at its middle; from 64 a ring, its inside (count − 64) · 16 pixels out and
    /// 255 − (count − 64) · 20 bright, fading out to 256 pixels. At 64 it sets var[9] (the signs' and places' scripts
    /// wait on it), and at 80 it ends.
    /// </summary>
    private void PillarFrame()
    {
        if (_pillar is not { } pillar) return;
        if (!OnWorldMap) { _pillar = null; return; }
        int count = pillar.Count;
        if (count == 1 && World.Flags[PillarNoTurnFlag] == 0)
        {
            var leader = World.Leader.Position;
            double angle = Math.Atan2(pillar.X - (leader.X >> 8), pillar.Z - (leader.Z >> 8));
            int facing = ((int)Math.Round(angle * 16 / Math.Tau) + 16) & 15;
            World.Leader.Facing = new ActorFacing(ActorFacingKind.Direction, facing);
            Movement.Facing = facing;
        }
        if (count < PillarRise)
        {
            byte bright = (byte)count;
            var colour = new ScreenColor(bright, bright, bright);
            for (int i = 0; i < PillarWalls; i++)
            {
                int a = i * 128 - (count - 62), b = i * 128 + count + 66;
                TaskPoint At(int angle, int lift) => new((short)(pillar.X + (FieldOverlay.Cosine(angle) * pillar.Size >> 12)), (short)(pillar.Y - lift),
                    (short)(pillar.Z + (FieldOverlay.Sine(angle) * pillar.Size >> 12)));
                World.Overlay.Draws.Add(new TaskFieldQuad(new(At(a, 0), colour), new(At(b, 0), colour), new(At(a, PillarHeight), colour), new(At(b, PillarHeight), colour),
                    ScreenBlend.Add, TaskQuadDepth.Average, 0));
            }
            byte middle = (byte)Math.Min(255, count * 4);
            World.Overlay.Draws.Add(new TaskScreenDisc((short)pillar.X, (short)pillar.Y, (short)pillar.Z, (short)(count * 4), new ScreenColor(middle, middle, middle), new ScreenColor(0, 0, 0)));
        }
        else
        {
            byte inner = (byte)Math.Max(0, 255 - (count - PillarRise) * 20);
            World.Overlay.Draws.Add(new TaskScreenRing((short)pillar.X, (short)pillar.Y, (short)pillar.Z, (short)((count - PillarRise) * 16), 256,
                new ScreenColor(inner, inner, inner), new ScreenColor(0, 0, 0)));
        }
        if (count == PillarRise) World.Variables[PillarDoneVariable] = 1;
        _pillar = count + 1 >= PillarEnd ? null : pillar with { Count = count + 1 };
    }

    private const int PillarRise = 64, PillarEnd = 80, PillarWalls = 32, PillarHeight = 250, PillarDoneVariable = 9, PillarNoTurnFlag = 1835;

    private SearchRadar? _radar;
    private readonly record struct SearchRadar(int Count, int X, int Y, int Z);
    private const int RadarFrames = 20;

    /// <summary>Draws the expanding radar pulse ring around the leader on the world map after <see cref="Search"/>.</summary>
    private void RadarFrame()
    {
        if (_radar is not { } radar) return;
        if (!OnWorldMap) { _radar = null; return; }
        int c = radar.Count;
        byte glow = (byte)Math.Max(0, 220 - c * 11);
        World.Overlay.Draws.Add(new TaskScreenRing((short)radar.X, (short)radar.Y, (short)radar.Z,
            (short)(c * 8), (short)(c * 10 + 16), new ScreenColor(0, glow, glow), new ScreenColor(0, 0, 0)));
        if (c >= 4)
        {
            int ic = c - 4;
            byte innerGlow = (byte)Math.Max(0, 180 - ic * 11);
            World.Overlay.Draws.Add(new TaskScreenRing((short)radar.X, (short)radar.Y, (short)radar.Z,
                (short)(ic * 6), (short)(ic * 8 + 10), new ScreenColor(0, innerGlow, innerGlow), new ScreenColor(0, 0, 0)));
        }
        _radar = c + 1 >= RadarFrames ? null : radar with { Count = c + 1 };
    }
}




