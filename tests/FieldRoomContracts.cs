// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Runtime.Field;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Field rooms. Without <c>--view</c> (headless): every field of the installed STGMAP.BIN that is a room decodes
/// (sections, uploads, VRAM, mesh), the counts match the retail data and each textured primitive's page is loaded by
/// its room. With <c>--view=FIELD</c> (a rendering display): the room is drawn through <see cref="FieldRoomView"/> and
/// <see cref="FieldCameraRig"/> and saved to <c>--capture=FILE</c>; the camera is the scripts' most common one (pitch
/// 512, yaw 0, distance 512, focused on the room's start point) unless <c>--pitch=</c>, <c>--yaw=</c>,
/// <c>--distance=</c>, <c>--focus=x,y,z</c> or <c>--h=</c> say otherwise. The room is drawn as the field draws
/// it: the 3D picture on 224 of the screen's 240 lines and stretched to the screen when it is shown, so the camera
/// sees the picture's own 320 by 224 grid and a camera fitted here is the field's camera (the camp's fit in
/// FieldCameraRig's remarks was made here).
/// </summary>
public partial class FieldRoomContracts : Node
{
    private readonly Dictionary<string, string> _arguments = new();
    private int _frames;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            int equals = argument.IndexOf('=');
            if (argument.StartsWith("--", StringComparison.Ordinal) && equals > 2) _arguments[argument[2..equals]] = argument[(equals + 1)..];
        }
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (!content.Installed) { Fail(content.Failure); return; }
        string disc = new RetailInstallation(content.GlobalRoot).DiscPath(RetailDiscs.First);
        try
        {
            if (_arguments.TryGetValue("vertices", out var area))
            {
                // --vertices=field:x0:z0:x1:z1: the room mesh's vertices in that area (a reading aid for heights).
                var bounds = area.Split(':').Select(int.Parse).ToArray();
                using var map = StageMap.Open(disc);
                var room = map.Room(bounds[0]);
                foreach (var v in room.Mesh?.Vertices ?? [])
                    if (v.X >= bounds[1] && v.X <= bounds[3] && v.Z >= bounds[2] && v.Z <= bounds[4]) GD.Print($"VERTEX ({v.X},{v.Y},{v.Z})");
                GetTree().Quit(0);
                return;
            }
            if (_arguments.TryGetValue("ground", out var groundArea))
            {
                // --ground=field:x0:z0:x1:z1: the ground under the points of that square (a reading aid for heights).
                var bounds = groundArea.Split(':').Select(int.Parse).ToArray();
                using var map = StageMap.Open(disc);
                var room = map.Room(bounds[0]);
                var collision = room.Collision;
                for (int x = bounds[1]; x <= bounds[3]; x++)
                    for (int z = bounds[2]; z <= bounds[4]; z++)
                    {
                        int? ground = collision?.Ground(x, -16, z, RoomCollision.MoveReach);
                        int? far = collision?.Ground(x, -16, z, 8);
                        GD.Print($"GROUND ({x},{z}): {ground?.ToString() ?? "none"} (reach 8: {far?.ToString() ?? "none"})");
                    }
                GetTree().Quit(0);
                return;
            }
            if (_arguments.TryGetValue("markers", out var markerField))
            {
                // --markers=field: the room's marker table and the record shapes (a reading aid for the room's places).
                using var map = StageMap.Open(disc);
                var room = map.Room(int.Parse(markerField));
                foreach (var marker in room.Markers)
                    GD.Print($"MARKER record {marker.Record} at ({marker.X},{marker.Y},{marker.Z}) gem {marker.GemFlag}");
                // The retail's actor builder (0x8005DF60) adds the record shape's first three bytes to
                // the marker's place, so the shape's raw bytes are printed for the records to be read.
                var shapes = room.Sections[Wol.Games.Wild2.Field.RecordShape.Section];
                GD.Print($"SHAPE TABLE: field {room.Index}, {shapes.Length} bytes, {shapes.Length / Wol.Games.Wild2.Field.RecordShape.Size} records");
                foreach (var record in new[] { 1, 13, 68, 105, 106 })
                {
                    if (record * Wol.Games.Wild2.Field.RecordShape.Size + 9 > shapes.Length) continue;
                    GD.Print($"SHAPE record {record}: {Convert.ToHexString(shapes.AsSpan(record * Wol.Games.Wild2.Field.RecordShape.Size, 12))}");
                }
                // The retail's marker table (resource 203) holds twenty bytes a record and its entry is
                // read by 0x8005E240, so the whole section is printed for it to be read against.
                foreach (int section in new[] { 3, 16, 17, 18 })
                {
                    var bytes = room.Sections[section];
                    GD.Print($"SECTION {section} ({bytes.Length} bytes): {Convert.ToHexString(bytes.AsSpan(0, Math.Min(200, bytes.Length)))}");
                }
                GetTree().Quit(0);
                return;
            }
            if (_arguments.TryGetValue("pages", out var pageField))
            {
                // --pages=field: each texture page a room's primitives draw, with the magnification bit.
                using var map = StageMap.Open(disc);
                var room = map.Room(int.Parse(pageField));
                foreach (var g in room.Mesh!.Primitives.Where(p => p.Textured)
                    .GroupBy(p => (p.PageX, p.PageY, p.Clut)).OrderBy(g => g.Key.Item1))
                    GD.Print($"ROOM_PAGE: the page ({g.Key.Item1},{g.Key.Item2}) the clut {g.Key.Item3} the count {g.Count()} " +
                        $"the magnification {g.First().TexturePage & 1} the page's word {g.First().TexturePage:#06x}");
                GetTree().Quit(0);
                return;
            }
            if (_arguments.TryGetValue("sections", out var field))
            {
                // --sections=field: the room's sections, their lengths and their first bytes (a reading aid).
                using var map = StageMap.Open(disc);
                var room = map.Room(int.Parse(field));
                for (int i = 0; i < room.Sections.Count; i++)
                {
                    var section = room.Sections[i];
                    GD.Print($"SECTION {i}: {section.Length} bytes: {Convert.ToHexString(section.AsSpan(0, Math.Min(32, section.Length)))}");
                }
                GetTree().Quit(0);
                return;
            }
            if (_arguments.TryGetValue("palette", out var paletteField))
            {
                // --palette=field: the room's colour rows (15-bit colours) and a sample of its primitives' colours.
                using var map = StageMap.Open(disc);
                var room = map.Room(int.Parse(paletteField));
                for (int row = 0; row * 512 < room.Sections[20].Length; row++)
                {
                    byte[] bytes = room.Sections[20].AsSpan(row * 512, 512).ToArray();
                    for (int c = 0; c < 256; c++)
                    {
                        ushort entry = BitConverter.ToUInt16(bytes, c * 2);
                        int r = (entry & 0x1F) * 8, g = (entry >> 5 & 0x1F) * 8, b = (entry >> 10 & 0x1F) * 8;
                        if (c < 24 || (r + g + b > 0 && c % 32 == 0))
                            GD.Print($"PALETTE {row} {c}: {r} {g} {b}");
                    }
                }
                int shown = 0;
                foreach (var primitive in room.Mesh?.Primitives ?? [])
                {
                    if (shown++ > 24) break;
                    GD.Print($"PRIMITIVE code {primitive.Code:X2} cell {primitive.Cell} clut {primitive.Clut:X4} page {primitive.TexturePage:X4} colours " +
                        string.Join(" ", primitive.Colours.Select(c => $"({c.R},{c.G},{c.B})")));
                }
                GetTree().Quit(0);
                return;
            }
            if (_arguments.ContainsKey("colour-max"))
            {
                // --colour-max: the highest vertex colour the rooms' meshes carry, and how many reach it.
                using var map = StageMap.Open(disc);
                var counts = new Dictionary<int, int>();
                int rooms = 0, primitives = 0;
                for (int number = 0; number < map.Count; number++)
                {
                    if (!map.IsRoom(number)) continue;
                    var room = map.Room(number);
                    if (room.Mesh is not { } mesh) continue;
                    rooms++;
                    foreach (var primitive in mesh.Primitives)
                    {
                        primitives++;
                        foreach (var colour in primitive.Colours)
                        {
                            int highest = Math.Max(colour.R, Math.Max(colour.G, colour.B));
                            counts[highest] = counts.GetValueOrDefault(highest) + 1;
                        }
                    }
                }
                GD.Print($"COLOUR_MAX: {rooms} rooms, {primitives} primitives");
                foreach (int value in counts.Keys.OrderByDescending(v => v).Take(12))
                    GD.Print($"COLOUR_MAX: colour {value} (0x{value:X2}) at {counts[value]} corners");
                GetTree().Quit(0);
                return;
            }
            if (_arguments.TryGetValue("battle-light", out var stageText))
            {
                // --battle-light=stage: the battle stage's own lighting (its scenery section 0x22).
                int stageIndex = int.Parse(stageText);
                var section = BattleStage.LightingOf(content.Battle, stageIndex);
                GD.Print($"BATTLE_LIGHT {stageIndex}: {Convert.ToHexString(section)}");
                var light = BattleLighting.ForStage(section);
                GD.Print($"BATTLE_LIGHT {stageIndex}: ambient ({light.Ambient.R},{light.Ambient.G},{light.Ambient.B}), far ({light.FarColour.R},{light.FarColour.G},{light.FarColour.B}), fog {light.FogNear}..{light.FogFar}");
                GetTree().Quit(0);
                return;
            }
            if (_arguments.TryGetValue("band", out string? bandField))
            {
                // --band=field: the room's textured primitives on one page, with their texture coordinates, and the
                // tiles of the pages the room draws (a reading aid for the room's own pictures).
                using var map = StageMap.Open(disc);
                var room = map.Room(int.Parse(bandField));
                var vram = room.Vram;
                // The room's own colour rows: the colour tables the room's primitives name.
                if (room.Sections.Count > 20 && room.Sections[20].Length >= 512)
                {
                    var rows = room.Sections[20];
                    foreach (int row in new[] { 482, 483 })
                    {
                        GD.Print($"BAND CLUT ROW {row}: the first 64 halfwords");
                        var words = new System.Text.StringBuilder();
                        for (int i = 0; i < 64 && (row - 482) * 512 + i * 2 + 1 < rows.Length; i++)
                            words.Append($"{BitConverter.ToUInt16(rows, (row - 482) * 512 + i * 2):X4} ");
                        GD.Print($"BAND CLUT ROW {row}: {words}");
                    }
                }
                // The mesh's own bytes: the header, the cell table and the first cell's primitives,
                // so the texture block's order (the uv, the colour table and the page) can be read.
                if (room.Sections.Count > 19 && room.Sections[19].Length > 4)
                {
                    try
                    {
                        var raw = Wol.Games.Wild2.Formats.Lzss.Decode(room.Sections[19], 0);
                        GD.Print($"BAND MESH BYTES: the decompressed mesh is {raw.Length} bytes");
                        // The first cells' own bytes, so a primitive's texture block can be read.
                        for (int at = 0; at < Math.Min(768, raw.Length); at += 64)
                            GD.Print($"BAND MESH BYTES {at:X4}: {Convert.ToHexString(raw.AsSpan(at, Math.Min(64, raw.Length - at)))}");
                    }
                    catch (System.Exception exception) { GD.Print($"BAND MESH BYTES: the mesh did not decode: {exception.Message}"); }
                }
                else GD.Print($"BAND MESH BYTES: the room has {room.Sections.Count} sections and the mesh section is {(room.Sections.Count > 19 ? room.Sections[19].Length : -1)} bytes");
                // The raw words of the first textured primitive of a cell: the texture block's own
                // order (the uv, the colour table and the page) is read from them.
                var first = room.Mesh!.Primitives.FirstOrDefault(p => p.Textured);
                if (first is { } one)
                {
                    var own = room.Mesh!.Primitives.Where(p => p.Cell == one.Cell).ToList();
                    GD.Print($"BAND PRIMITIVE: the cell {one.Cell}, the code 0x{one.Code:X2}, the corners {one.Corners}, " +
                        $"the colours {string.Join(" ", one.Colours.Select(c => $"({c.R},{c.G},{c.B})"))}, " +
                        $"the uv {string.Join(" ", one.TexCoords.Select(t => $"({t.U},{t.V})"))}, " +
                        $"the clut 0x{one.Clut:X}, the page 0x{one.TexturePage:X}");
                }
                foreach (var primitive in room.Mesh!.Primitives.Where(p => p.Textured))
                {
                    var high = primitive.Indices.Select(i => room.Mesh!.Vertices[i]).ToList();
                    GD.Print($"BAND primitive cell {primitive.Cell} page 0x{primitive.TexturePage:x} clut 0x{primitive.Clut:x} " +
                        $"uv {string.Join(" ", primitive.TexCoords.Select(t => $"({t.U},{t.V})"))} " +
                        $"x {high.Min(v => v.X)}..{high.Max(v => v.X)} " +
                        $"y {high.Min(v => v.Y)}..{high.Max(v => v.Y)} z {high.Min(v => v.Z)}..{high.Max(v => v.Z)}");
                }
                foreach (var slot in room.VramSlots)
                {
                    if (!slot.Loaded || slot.Width == 0) continue;
                    GD.Print($"BAND vram slot x {slot.X} y {slot.Y} {slot.Width}x{slot.Height} colour row {slot.ColourRow}");
                }
                // The mesh's grid: the columns and the rows of its cells, and each cell's place on it. A cell's
                // geometry is in the shared vertex table, so the cell says where its part stands.
                if (room.Mesh is { } mesh)
                {
                    GD.Print($"BAND MESH: {mesh.Columns} columns x {mesh.Rows} rows, the size {mesh.Width}x{mesh.Depth}, " +
                        $"{mesh.Primitives.Count} primitives, {mesh.Vertices.Count} vertices");
                    GD.Print($"BAND MESH: the empty cells {string.Join(", ", mesh.EmptyCells)}");
                    GD.Print($"BAND MESH: the vertices x {mesh.Vertices.Min(v => v.X)}..{mesh.Vertices.Max(v => v.X)}, " +
                        $"y {mesh.Vertices.Min(v => v.Y)}..{mesh.Vertices.Max(v => v.Y)}, " +
                        $"z {mesh.Vertices.Min(v => v.Z)}..{mesh.Vertices.Max(v => v.Z)}");
                    var cells = mesh.Primitives.Select(p => p.Cell).Distinct().OrderBy(c => c).ToArray();
                    foreach (int cell in cells)
                    {
                        var own = mesh.Primitives.Where(p => p.Cell == cell).SelectMany(p => p.Indices.Select(i => mesh.Vertices[i])).ToList();
                        GD.Print($"BAND CELL {cell}: the column {cell % mesh.Columns}, the row {cell / mesh.Columns}, " +
                            $"the place ({cell % mesh.Columns * RoomMesh.CellSize},{cell / mesh.Columns * RoomMesh.CellSize}), " +
                            $"{mesh.Primitives.Count(p => p.Cell == cell)} primitives, its own vertices " +
                            $"x {own.Min(v => v.X)}..{own.Max(v => v.X)}, z {own.Min(v => v.Z)}..{own.Max(v => v.Z)}");
                    }
                }
                // The field's textures are magnified, as the footage holds them: the town of Meria's room 186
                // draws its ground from a texture page whose word carries the PlayStation's magnification bit
                // (0x56), and the footage's cobbles are a smooth gradient and not the flat two by two blocks a
                // nearest fetch gives (the longplay at 5680.3 s).
                {
                    using var townMap = StageMap.Open(disc);
                    var town = townMap.Room(186);
                    var ground = town.Mesh!.Primitives.Where(p => p.Textured).ToList();
                    Expect(ground.Count > 0 && ground.All(p => p.Magnified),
                        "the town of Meria's room draws its textures magnified (the retail's own bit)");
                }
                // The page the band's primitives draw, as one picture per page and colour table.
                var groups = room.Mesh!.Primitives.Where(p => p.Textured)
                    .GroupBy(p => (p.PageX, p.PageY, p.Clut))
                    .OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item3)
                    .ToList();
                var directory = _arguments["band-out"];
                if (directory.Length > 0) System.IO.Directory.CreateDirectory(directory);
                // The room's own pages: each section's stream, the page's own header and the slot the
                // page goes to, so the pages and the slots can be checked against each other.
                {
                    int section = 21, at = 0, slotIndex = 0;
                    var slots = room.VramSlots.Where(s => s.Loaded).ToList();
                    while (slotIndex < slots.Count)
                    {
                        var slot = slots[slotIndex];
                        if (slot.Width == 0) { slotIndex++; continue; }
                        byte[] raw = room.Sections[section];
                        int header = raw.Length >= 4 ? BitConverter.ToInt32(raw, at) : -1;
                        int consumed = 0;
                        byte[] page = header is 0x8000 or 0x10000
                            ? Wol.Games.Wild2.Formats.Lzss.Decode(raw, at, out consumed)
                            : Array.Empty<byte>();
                        int width = page.Length / 2 / slot.Height;
                        GD.Print($"BAND PAGE: the section {section}, the header 0x{header:X}, the page {page.Length} bytes, " +
                            $"the width {width}, the slot x {slot.X} y {slot.Y} {slot.Width}x{slot.Height}, the colour row {slot.ColourRow}");
                        slotIndex++;
                        section++;
                        at = 0;
                    }
                }
                // Every loaded slot's page, with every colour row of the room, so a tile can be looked
                // for anywhere in the room's own pictures and not only where the mesh draws it.
                foreach (var slot in room.VramSlots)
                {
                    if (!slot.Loaded || slot.Width == 0) continue;
                    for (int row = 480; row < 496; row++)
                    {
                        // The row this slot's own colour row holds is the one that shows the page's
                        // colours; the others are read too, for the rows the scripts edit.
                        var picture = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
                        bool any = false;
                        for (int v = 0; v < 256; v++)
                            for (int u = 0; u < 256; u++)
                            {
                                ushort t = vram.Texel((ushort)(slot.X / 16 + (slot.Width / 64)), (ushort)(row << 6), u, v);
                                picture.SetPixel(u, v, new Color((t & 31) / 31f, (t >> 5 & 31) / 31f, (t >> 10 & 31) / 31f, t == 0 ? 0 : 1));
                                if (t != 0) any = true;
                            }
                        if (any && directory.Length > 0)
                            picture.SavePng(System.IO.Path.Combine(directory, $"page_{slot.X}_{slot.Y}_row{row}.png"));
                    }
                }
                foreach (var group in groups)
                {
                    int pageX = group.Key.Item1, pageY = group.Key.Item2;
                    // The page word the primitives draw, with its own depth: the room's pages are
                    // four-bit or eight-bit, and the texture fetch reads the width the depth gives.
                    ushort page = group.First().TexturePage;
                    ushort clut = group.Key.Item3;
                    var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
                    for (int v = 0; v < 256; v++)
                        for (int u = 0; u < 256; u++)
                        {
                            ushort t = vram.Texel(page, clut, u, v);
                            image.SetPixel(u, v, new Color((t & 31) / 31f, (t >> 5 & 31) / 31f, (t >> 10 & 31) / 31f, t == 0 ? 0 : 1));
                        }
                    if (directory.Length > 0) image.SavePng(System.IO.Path.Combine(directory, $"page_{pageX}_{pageY}_clut_{clut:x}.png"));
                }
                GetTree().Quit(0);
                return;
            }
            if (_arguments.ContainsKey("world-room"))
            {
                // --world-room=1: field 0's room contents (a reading aid for the world map).
                using var map = StageMap.Open(disc);
                var room = map.Room(0);
                GD.Print($"WORLD_ROOM: header {room.Header}; mesh {(room.Mesh is { } m ? $"{m.Vertices.Count} vertices, {m.Primitives.Count} primitives" : "none")}; models {room.Models.Count}");
                foreach (var slot in room.VramSlots) GD.Print($"WORLD_ROOM vram {slot}");
                for (int b = 0; b < room.MotionBanks.Count; b++) GD.Print($"WORLD_ROOM bank {b}: {(room.MotionBanks[b] is { } set ? $"{set.Sequences.Count} sequences" : "-")}");
                foreach (var marker in room.Markers) GD.Print($"WORLD_ROOM marker {marker}");
                GD.Print($"WORLD_ROOM encounters {room.Encounters}");
                // --world-room=dir: each loaded slot's page (8-bit, 128 × 256 texels) through its colour row, as PNGs.
                if (_arguments["world-room"] is var dir && dir != "1")
                {
                    var vram = room.Vram;
                    foreach (var slot in room.VramSlots)
                    {
                        if (!slot.Loaded || slot.Width == 0) continue;
                        ushort page = (ushort)((slot.X / 64) | (slot.Y / 256) << 4 | 0x80);
                        ushort clut = (ushort)(slot.ColourRow << 6);
                        var image = Image.CreateEmpty(256, 256, false, Image.Format.Rgba8);
                        for (int v = 0; v < 256; v++)
                            for (int u = 0; u < 256; u++)
                            {
                                ushort t = vram.Texel(page, clut, u, v);
                                image.SetPixel(u, v, new Color((t & 31) / 31f, (t >> 5 & 31) / 31f, (t >> 10 & 31) / 31f, t == 0 ? 0 : 1));
                            }
                        image.SavePng(System.IO.Path.Combine(dir, $"page_{slot.X}_{slot.Y}.png"));
                    }
                }
                GetTree().Quit(0);
            }
            else if (_arguments.TryGetValue("stage", out string? stage)) ViewStage(content, int.Parse(stage, CultureInfo.InvariantCulture));
            else if (_arguments.TryGetValue("view", out string? view)) View(disc, int.Parse(view, CultureInfo.InvariantCulture));
            else { DecodeAll(disc); GetTree().Quit(0); }
        }
        catch (Exception exception) { Fail(exception.ToString()); }
    }

    private void Fail(string message)
    {
        GD.PrintErr("FIELD_ROOM_CONTRACTS_FAILED: " + message);
        SetProcess(false);
        GetTree().Quit(1);
    }

    private static void Expect(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException(what);
    }

    private static void DecodeAll(string disc)
    {
        var clock = Stopwatch.StartNew();
        using var map = StageMap.Open(disc);
        var badModels = new List<string>();
        int rooms = 0, models = 0, meshes = 0, primitives = 0, vertices = 0, unloaded = 0, markers = 0, starts = 0, grounded = 0;
        var ungrounded = new List<string>();
        var unloadedRooms = new List<int>();
        for (int field = 0; field < map.Count; field++)
        {
            if (!map.IsRoom(field)) continue;
            FieldRoom room;
            try { room = map.Room(field); }
            catch (Exception exception) { throw new InvalidOperationException($"field {field}: {exception.Message}", exception); }
            rooms++;
            var vram = room.Vram;
            for (int model = 0; model < room.Models.Count; model++)
            {
                models++;
                int corners = room.Models.Vertices(model).Length;
                try
                {
                    foreach (var primitive in room.Models.Primitives(model))
                        for (int k = 0; k < primitive.Corners; k++)
                            if (primitive.Indices[k] >= corners) throw new System.IO.InvalidDataException($"vertex {primitive.Indices[k]} of {corners}");
                }
                catch (System.IO.InvalidDataException exception) { badModels.Add($"{field}/{model} ({room.Models.Objects(model)} objects): {exception.Message}"); }
            }
            markers += room.Markers.Count;
            if (room.Mesh is not { } mesh) continue;
            meshes++;
            // Every start point stands on the room's collision: the ground under it lies within the movement reach.
            var (sx, sy, sz) = room.Header.StartPoint;
            if ((sx, sy, sz) != (0, 0, 0))
            {
                starts++;
                if (room.Collision!.Ground(sx, sy, sz, RoomCollision.MoveReach) is int ground && Math.Abs(ground - sy) <= RoomCollision.MoveReach) grounded++;
                else ungrounded.Add($"{field} ({sx}, {sy}, {sz})");
            }
            primitives += mesh.Primitives.Count;
            vertices += mesh.Vertices.Count;
            var pages = new Dictionary<(int, int), bool>();
            bool missing = false;
            foreach (var primitive in mesh.Primitives)
            {
                if (!primitive.Textured) continue;
                var page = (primitive.PageX, primitive.PageY);
                if (!pages.TryGetValue(page, out bool held)) pages[page] = held = vram.PageHolds(page.Item1, page.Item2);
                if (!held) missing = true;
            }
            if (missing) { unloaded++; unloadedRooms.Add(field); }
        }
        GD.Print($"fields {map.Count}, rooms {rooms}, models {models}, meshes {meshes}, primitives {primitives}, vertices {vertices}; " +
            $"rooms drawing a page they do not load: {unloaded} ({string.Join(", ", unloadedRooms)}); {clock.ElapsedMilliseconds} ms");
        GD.Print($"models whose first object does not decode: {badModels.Count}: {string.Join("; ", badModels.GetRange(0, Math.Min(12, badModels.Count)))}");
        GD.Print($"markers {markers}; start points on the ground: {grounded} of {starts}; not: {string.Join(", ", ungrounded.GetRange(0, Math.Min(12, ungrounded.Count)))}");
        Expect(starts == 106 && grounded >= 104, "the rooms' start points (header +0x08) stand on their collision's ground (104 of 106: fields 12 and 434 not)");
        Expect(badModels.Count == 8, "only the eight 65-object models do not decode as primitives");
        Expect(map.Count == 1483, $"the field table has 1483 fields, not {map.Count}");
        Expect(rooms == 1179, $"STGMAP.BIN holds 1179 rooms, not {rooms}");
        Expect(meshes == 1176, $"1176 rooms have a mesh, not {meshes}");
        Expect(unloaded <= 3, "every other room loads the pages it draws");
        var ruins = map.Room(7);
        Expect(ruins.Header.North == 2048 && ruins.Header.Unknown10 == 512 && ruins.Mesh!.Primitives.Count == 1246, "the Withered Ruins entrance header and mesh");
        Expect(ruins.Markers.Count(m => m.Record is >= 60 and <= 63) == 4 && ruins.Markers.Count(m => m.Record == 112) == 6, "the ruins' markers: the four Musketeers and the six brazier flames");
        Expect(ruins.Collision!.Ground(288, -16, 96, RoomCollision.MoveReach) == -16 && ruins.Collision.Ground(20, 0, 100, RoomCollision.MoveReach) == null
            && ruins.Collision.Ground(288, 0, 200, RoomCollision.MoveReach) == -8, "the ruins' ground: the entrance corridor at -16, the dais at -8, none outside the walls");
        Expect(map.Room(72).Header.StartPoint == (784, 0, 368), "T'Bok's start point is where slot 2 enters it");

        // The shape table (the section 2) is the room's own, not the slot's: the rooms that share a slot have
        // different tables, and the record 68's place offsets differ with them (22 December 2026). This check
        // holds the reading, so the place a record stands at is never taken from another room's table.
        (int Length, int OffsetX, int OffsetY, int OffsetZ) ShapeOf(int field)
        {
            var room = map.Room(field);
            var shape = room.Shape(68);
            return (room.Shapes.Count * Wol.Games.Wild2.Field.RecordShape.Size, shape.OffsetX, shape.OffsetY, shape.OffsetZ);
        }
        Expect(ShapeOf(13) == (3432, 0, 0, 0), $"the field 13's shape table has 143 entries and the record 68's offsets are (0, 0, 0): {ShapeOf(13)}");
        Expect(ShapeOf(107) == (2568, -4, 0, -4), $"the field 107's table is its own and the record 68's offsets are (-4, 0, -4): {ShapeOf(107)}");
        Expect(ShapeOf(0) == (2952, 0, -4, 0), $"the field 0's table is its own and the record 68's offsets are (0, -4, 0): {ShapeOf(0)}");
        Expect(ShapeOf(13).Length != ShapeOf(7).Length || ShapeOf(13).Length != ShapeOf(107).Length,
            "the rooms that share a slot do not share their shape table");

        // The depth cueing's start, from the retail's own state block (the field's common data at 0xB2A0 plus
        // 0x1878, the entry at forty-eight bytes a field): field 13's is 34. The far colour the field's setup
        // zeroes, so the cueing mixes toward black.
        Expect(map.DepthCueingStart(13) == 34, $"field 13's depth cueing starts at 34, not {map.DepthCueingStart(13)}");
        Expect(map.DepthCueingStart(7) == 49, $"field 7's depth cueing starts at 49, not {map.DepthCueingStart(7)}");

        // Field 13's own pictures: the band is the seventeen-primitive group on the page at 448 with the
        // colour table 0x7883, and it draws the tile at (64, 0)-(94, 30), which is a braid -- the tile the
        // footage shows on the pillar. The check holds the reading, so a change in the room's own data is
        // seen.
        var pitfall = map.Room(13);
        var pitfallVram = pitfall.Vram;
        var band = pitfall.Mesh!.Primitives.Where(p => p.Clut == 0x7883).ToList();
        Expect(band.Count == 17, $"field 13's band is the seventeen-primitive group on the colour table 0x7883, not {band.Count}");
        var bandTiles = band.Select(p => (p.TexCoords[0].U, p.TexCoords[0].V)).Distinct().OrderBy(t => t).ToArray();
        Expect(band.All(p => p.TexturePage == 0x07) && bandTiles.All(t => t.U is 64 or 93 or 94) && bandTiles.All(t => t.V is 0 or 29 or 30),
            $"field 13's band draws the page at 448 and the tile at (64, 0): {string.Join(", ", bandTiles.Select(t => $"({t.U},{t.V})"))}");
        var drawn = pitfall.Mesh.Primitives.Where(p => p.Textured).Select(p => p.TexturePage).Distinct().OrderBy(p => p).ToArray();
        Expect(drawn.Length == 2 && drawn[0] == 0x07 && drawn[1] == 0x88,
            $"field 13's mesh draws two pages, 0x07 and 0x88, not {string.Join(", ", drawn.Select(p => "0x" + p.ToString("x")))}");
        // The braid: the tile at (64, 0) of the page at 448 is a braid through the band's own colour
        // table (0x7883) and the *same* braid, only dimmer, through the wall's (0x7882) -- the two
        // pictures correlate at 0.9858. The braid is what the footage shows on the pillar, so the
        // check holds the tile's own reading: its strands cross, which a ramp cannot do, and the two
        // tables give it the same shape. The far pillars draw their own tile of the same page, at
        // (136, 208)-(166, 238), and it is a braid through the band's table too -- the check holds
        // that reading as well, since the footage's braid is on the far pillars' upper faces.
        int steps = 0, texels = 0;
        var bandTile = new List<int>();
        var wallTile = new List<int>();
        for (int v = 1; v < 29; v++)
            for (int u = 65; u < 93; u++)
            {
                ushort here = pitfallVram.Texel(0x07, 0x7883, u, v);
                if (here == 0) continue;
                texels++;
                ushort right = pitfallVram.Texel(0x07, 0x7883, u + 1, v);
                if (Math.Abs(here - right) > 0x0800) steps++;
                bandTile.Add(here & 31);
                wallTile.Add(pitfallVram.Texel(0x07, 0x7882, u, v) & 31);
            }
        Expect(texels > 700 && steps > 40,
            $"the band's tile is a braid, not a ramp ({steps} of {texels} texels step from their neighbour)");
        double bandMean = bandTile.Average(), wallMean = wallTile.Average(), bandSpread = 0, wallSpread = 0, together = 0;
        for (int i = 0; i < bandTile.Count; i++)
        {
            bandSpread += (bandTile[i] - bandMean) * (bandTile[i] - bandMean);
            wallSpread += (wallTile[i] - wallMean) * (wallTile[i] - wallMean);
            together += (bandTile[i] - bandMean) * (wallTile[i] - wallMean);
        }
        double correlation = together / (Math.Sqrt(bandSpread * wallSpread) + 1e-9);
        Expect(correlation > 0.95,
            $"the tile reads the same shape through the wall's table and the band's own (the correlation {correlation:F4})");
        // The far pillars draw their own tile of the same page, at (136, 208)-(166, 238), and the footage's
        // braid is on their upper faces, so that tile must be a braid too. Its strands cross through the
        // band's table: the count of the texels that step from their neighbour says it.
        int farSteps = 0, farTexels = 0;
        for (int v = 209; v < 238; v++)
            for (int u = 137; u < 166; u++)
            {
                ushort here = pitfallVram.Texel(0x07, 0x7883, u, v);
                if (here == 0) continue;
                farTexels++;
                ushort right = pitfallVram.Texel(0x07, 0x7883, u + 1, v);
                if (Math.Abs(here - right) > 0x0800) farSteps++;
            }
        Expect(farTexels > 700 && farSteps > 40,
            $"the far pillars' tile is a braid too ({farSteps} of {farTexels} texels step from their neighbour)");
        GD.Print("FIELD_ROOM_CONTRACTS_PASSED");
    }

    private SubViewport? _screen;
    private FieldCameraRig? _rig;
    private readonly Queue<(string Capture, float[] Focus, int Pitch, int Yaw, int Distance, float H)> _shots = new();

    /// <summary>
    /// Draws field <paramref name="field"/> into a 640 by 480 screen. Each line of <c>--shots=FILE</c> is one more
    /// picture: <c>capture pitch yaw distance x y z h</c>.
    /// </summary>
    private void View(string disc, int field)
    {
        using var map = StageMap.Open(disc);
        var room = map.Room(field);
        var view = Stage();
        view.SetRoom(room);
        // --hide-clut=CLUT: the primitives of that colour table are left out, so a group can be
        // found in the picture by what changes when it is taken away; --only-clut=CLUT draws
        // that group on its own.
        int hideClut = _arguments.TryGetValue("hide-clut", out string? hc) ? Convert.ToInt32(hc, 16) : -1;
        int onlyClut = _arguments.TryGetValue("only-clut", out string? oc) ? Convert.ToInt32(oc, 16) : -1;
        if (hideClut >= 0) view.HideColourTable(hideClut);
        if (onlyClut >= 0) view.OnlyColourTable(onlyClut);
        // --cueing=FIELD: the field's depth cueing start, as the retail's own state holds it (a reading
        // aid: the cueing's start is read from the field's state, and the footage shows whether the
        // cueing is active in that field).
        if (_arguments.TryGetValue("cueing", out string? cueing))
            GD.Print($"CUEING: the field {cueing}'s cueing start is {room.DepthCueingStart}");
        var start = room.Header.StartPoint;
        Shots(new float[] { start.X, start.Y, start.Z });
        GD.Print($"field {field}: {room.Mesh?.Primitives.Count ?? 0} primitives, start {start}");
        Aim();
    }

    /// <summary><c>--stage=S</c>: battle stage S drawn as a room is, the camera as for a room, focused on (0, 0, 0) unless
    /// <c>--focus</c> says otherwise.</summary>
    private void ViewStage(RetailContent content, int index)
    {
        var stage = Wol.Games.Wild2.Battle.BattleStage.Decode(content.Battle, index);
        var vram = stage.Vram();
        var vertices = new List<RoomVertex>(stage.Vertices);
        var primitives = new List<RoomPrimitive>(stage.Primitives);
        // --units=unit:x:y:z:yaw,...: battle units in their first motion's first pose, standing on the stage.
        if (_arguments.TryGetValue("units", out string? units))
            foreach (var (spec, slot) in units.Split(',').Select((spec, slot) => (spec, slot)))
            {
                int[] u = Array.ConvertAll(spec.Split(':'), v => int.Parse(v, CultureInfo.InvariantCulture));
                var unit = Wol.Games.Wild2.Battle.BattleUnit.Decode(content.Battle, u[0]).InSlot(slot);
                foreach (var (x, y, width, height, pixels) in unit.Uploads) vram.Upload(x, y, width, height, pixels);
                // unit:x:y:z:yaw[:scale percent[:motion part[:key]]]
                var motion = Wol.Games.Wild2.Battle.BattleMotion.Decode(content.Battle.Part(Wol.Games.Wild2.Battle.BattleUnit.Entry(u[0]), u.Length > 6 ? u[6] : 1));
                motion.Pose(unit, u[1], u[2], u[3], u[4], vertices, primitives, u.Length > 5 ? u[5] / 100.0 : Wol.Games.Wild2.Battle.BattleMotion.BattleScale,
                    u.Length > 7 ? u[7] : 0);
            }
        Stage().Show(vram, vertices, primitives);
        Shots(new float[] { 0, 0, 0 });
        GD.Print($"battle stage {index}: {stage.Primitives.Count} primitives");
        Aim();
    }

    private FieldRoomView Stage()
    {
        // The room is drawn as the field draws it: the 3D picture on 224 of the screen's 240 lines, so the
        // stage is that much shorter than the screen and the picture is stretched to the screen when it is
        // shown (FieldHost's layout and FieldCameraRig's remarks). The camera then sees the picture's own
        // 320 by 224 grid, which is what the footage's field pictures show.
        float pictureLines = _arguments.TryGetValue("picture-lines", out string? lines)
            ? float.Parse(lines, CultureInfo.InvariantCulture) : FieldCameraRig.FieldPictureLines;
        _screen = new SubViewport { Size = new Vector2I(640, (int)(640 * pictureLines / FieldCameraRig.ScreenLines)), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_screen);
        var view = new FieldRoomView();
        _screen.AddChild(view);
        _rig = new FieldCameraRig();
        _rig.PictureLines = pictureLines;
        _screen.AddChild(_rig);
        _rig.Current = true;
        return view;
    }

    private void Shots(float[] start)
    {
        float[] focus = _arguments.TryGetValue("focus", out string? f)
            ? Array.ConvertAll(f.Split(','), s => float.Parse(s, CultureInfo.InvariantCulture))
            : start;
        int Number(string name, int fallback) => _arguments.TryGetValue(name, out string? value) ? int.Parse(value, CultureInfo.InvariantCulture) : fallback;
        float h = _arguments.TryGetValue("h", out string? hs) ? float.Parse(hs, CultureInfo.InvariantCulture) : _rig!.ProjectionDistance;
        _shots.Enqueue((_arguments.GetValueOrDefault("capture", ""), focus, Number("pitch", 512), Number("yaw", 0),
            Number("distance", Events.FieldCamera.DefaultDistance), h));
        if (_arguments.TryGetValue("shots", out string? shots))
            foreach (string line in System.IO.File.ReadAllLines(shots))
            {
                string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length != 8) continue;
                float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
                _shots.Enqueue((p[0], new[] { F(4), F(5), F(6) }, (int)F(1), (int)F(2), (int)F(3), F(7)));
            }
    }

    private void Aim()
    {
        var shot = _shots.Peek();
        _rig!.ProjectionDistance = shot.H;
        _rig.Place(shot.Focus[0], shot.Focus[1], shot.Focus[2], shot.Pitch, shot.Yaw, shot.Distance);
    }

    public override void _Process(double delta)
    {
        if (_screen is null || ++_frames < 3) return;
        _frames = 0;
        var shot = _shots.Dequeue();
        if (shot.Capture.Length > 0)
        {
            var image = _screen.GetTexture().GetImage();
            image.Convert(Image.Format.Rgba8);
            // The picture is shown on the screen's 240 lines, so the stage's 224 are stretched to them.
            if (image.GetSize() != new Vector2I(640, 480)) image.Resize(640, 480, Image.Interpolation.Bilinear);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(shot.Capture)!);
            image.SavePng(shot.Capture);
        }
        if (_shots.Count > 0) { Aim(); return; }
        SetProcess(false);
        GetTree().Quit(0);
    }
}
