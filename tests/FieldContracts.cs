// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Runtime.Field;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Field rooms. Without <c>--view</c> (headless): every field of the installed STGMAP.BIN that is a room decodes
/// (sections, uploads, VRAM, mesh), the counts match the retail data and each textured primitive's page is loaded by
/// its room. With <c>--view=FIELD</c> (a rendering display): the room is drawn through <see cref="FieldRoomView"/> and
/// <see cref="FieldCameraRig"/> and saved to <c>--capture=FILE</c>; the camera is the room's default (pitch 512,
/// its header's yaw and distance, focused on its start point) unless <c>--pitch=</c>, <c>--yaw=</c>,
/// <c>--distance=</c>, <c>--focus=x,y,z</c> or <c>--h=</c> say otherwise.
/// </summary>
public partial class FieldContracts : Node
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
            if (_arguments.TryGetValue("view", out string? view)) View(disc, int.Parse(view, CultureInfo.InvariantCulture));
            else { DecodeAll(disc); GetTree().Quit(0); }
        }
        catch (Exception exception) { Fail(exception.ToString()); }
    }

    private void Fail(string message)
    {
        GD.PrintErr("FIELD_CONTRACTS_FAILED: " + message);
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
        int rooms = 0, meshes = 0, primitives = 0, vertices = 0, unloaded = 0;
        var unloadedRooms = new List<int>();
        for (int field = 0; field < map.Count; field++)
        {
            if (!map.IsRoom(field)) continue;
            FieldRoom room;
            try { room = map.Room(field); }
            catch (Exception exception) { throw new InvalidOperationException($"field {field}: {exception.Message}", exception); }
            rooms++;
            ushort[] vram = room.BuildVram();
            if (room.Mesh is not { } mesh) continue;
            meshes++;
            primitives += mesh.Primitives.Count;
            vertices += mesh.Vertices.Count;
            var loaded = new HashSet<(int, int)>();
            foreach (var (upload, _) in room.Pages())
                for (int x = upload.X; x < upload.X + upload.Width; x += 64) loaded.Add((x, upload.Y));
            bool missing = false;
            foreach (var primitive in mesh.Primitives)
                if (primitive.Textured && !loaded.Contains((primitive.PageX, primitive.PageY))) missing = true;
            if (missing) { unloaded++; unloadedRooms.Add(field); }
            Expect(vram.Length == FieldRoom.VramWidth * FieldRoom.VramHeight, "the VRAM image is 1024 by 512");
        }
        GD.Print($"fields {map.Count}, rooms {rooms}, meshes {meshes}, primitives {primitives}, vertices {vertices}; " +
            $"rooms drawing a page they do not load: {unloaded} ({string.Join(", ", unloadedRooms)}); {clock.ElapsedMilliseconds} ms");
        Expect(map.Count == 1483, $"the field table has 1483 fields, not {map.Count}");
        Expect(rooms == 1179, $"STGMAP.BIN holds 1179 rooms, not {rooms}");
        Expect(meshes == 1176, $"1176 rooms have a mesh, not {meshes}");
        Expect(unloaded <= 3, "every other room loads the pages it draws");
        var ruins = map.Room(7);
        Expect(ruins.Header.CameraYaw == 2048 && ruins.Header.CameraDistance == 512, "the Withered Ruins entrance faces yaw 2048 at distance 512");
        Expect(map.Room(72).Header.StartPoint == (784, 0, 368), "T'Bok's start point is where slot 2 enters it");
        GD.Print("FIELD_CONTRACTS_PASSED");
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
        _screen = new SubViewport { Size = new Vector2I(640, 480), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_screen);
        var view = new FieldRoomView();
        _screen.AddChild(view);
        view.SetRoom(room);
        _rig = new FieldCameraRig();
        _screen.AddChild(_rig);
        _rig.Current = true;
        var start = room.Header.StartPoint;
        float[] focus = _arguments.TryGetValue("focus", out string? f)
            ? Array.ConvertAll(f.Split(','), s => float.Parse(s, CultureInfo.InvariantCulture))
            : new float[] { start.X, start.Y, start.Z };
        int Number(string name, int fallback) => _arguments.TryGetValue(name, out string? value) ? int.Parse(value, CultureInfo.InvariantCulture) : fallback;
        float h = _arguments.TryGetValue("h", out string? hs) ? float.Parse(hs, CultureInfo.InvariantCulture) : _rig.ProjectionDistance;
        _shots.Enqueue((_arguments.GetValueOrDefault("capture", ""), focus, Number("pitch", 512), Number("yaw", room.Header.CameraYaw),
            Number("distance", room.Header.CameraDistance), h));
        if (_arguments.TryGetValue("shots", out string? shots))
            foreach (string line in System.IO.File.ReadAllLines(shots))
            {
                string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length != 8) continue;
                float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
                _shots.Enqueue((p[0], new[] { F(4), F(5), F(6) }, (int)F(1), (int)F(2), (int)F(3), F(7)));
            }
        GD.Print($"field {field}: {room.Mesh?.Primitives.Count ?? 0} primitives, header yaw {room.Header.CameraYaw}, distance {room.Header.CameraDistance}, start {start}");
        Aim();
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
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(shot.Capture)!);
            image.SavePng(shot.Capture);
        }
        if (_shots.Count > 0) { Aim(); return; }
        SetProcess(false);
        GetTree().Quit(0);
    }
}
