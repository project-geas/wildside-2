// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using System;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Scenes.Field;

namespace Wol.Games.Wild2.Runtime.Field;

/// <summary>
/// Draws a field room: the room's mesh, textured from its own VRAM image and shaded by its gouraud colours, as the
/// scene component the field scene hosts. Field space (x, y down, z) maps to Godot as (x, -y, -z) scaled by
/// <see cref="UnitScale"/>, a rotation, so pictures are not mirrored. Opaque primitives (and the opaque texels of
/// semi-transparent ones) go into one surface; the semi-transparent texels of each blend mode into one surface each.
/// Back faces are culled, as the retail field does: the meshes store faces meant to be seen from both sides twice,
/// once each way round, and the footage of the Withered Ruins entrance and Lilka's house only matches with the near
/// walls (seen from behind) left out. Depth is a depth buffer, not the GPU's ordering table. Opaque untextured flat
/// primitives are not drawn (<see cref="IsMarker"/>).
/// </summary>
public partial class FieldRoomView : Node3D, IFieldRoom
{
    /// <summary>Where the rooms come from: the field number opcode 0x0D names, decoded by <see cref="RetailContent.Room"/>.</summary>
    public RetailContent? Content { get; set; }

    /// <summary>Godot units per field unit.</summary>
    public const float UnitScale = 1f / 64f;
    private const string ShaderInclude = "res://runtime/field/FieldRoom.gdshaderinc";

    private MeshInstance3D? _instance;

    /// <summary>The render layer only the depth pass draws (the field camera leaves it out).</summary>
    public const uint DepthLayer = 1u << 19;
    /// <summary>The camera distance, in field units, that the depth pass's 0 stands for; nearer is larger.</summary>
    public const float DepthRange = 4096f;

    private SubViewport? _depthView;
    private Camera3D? _depthCamera;

    /// <summary>
    /// The room's depth as the field camera sees it, the size of the room's picture: in each pixel the nearest opaque
    /// texel's camera distance d (field units) as 1 − d / <see cref="DepthRange"/>, its 8-bit steps in red and the
    /// remainder in green; 0 where the room has nothing. The field's sprites test their own distance against it
    /// (<see cref="Wol.Games.Wild2.Scenes.Field.ActorSprite"/>), so walls nearer the camera hide them, as the
    /// PlayStation's ordering table draws nearer polygons over farther sprites.
    /// </summary>
    public Texture2D Depth => DepthView().GetTexture();

    private SubViewport DepthView()
    {
        if (_depthView != null) return _depthView;
        _depthView = new SubViewport { Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, World3D = GetViewport().FindWorld3D() };
        _depthCamera = new Camera3D
        {
            CullMask = DepthLayer, Current = true,
            Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black },
        };
        _depthView.AddChild(_depthCamera);
        AddChild(_depthView);
        _depthCamera.Current = true;
        ProcessPriority = 1000;
        return _depthView;
    }

    /// <summary>
    /// The room's frame: its video memory reaches the GPU and the depth pass's camera follows the field camera after it
    /// has moved this frame.
    /// </summary>
    /// <remarks>
    /// The room view lives in the field's own viewport (the host's 3D picture), and Godot does not run the process of a
    /// node inside a viewport of its own: the field host's frame calls this instead (see <see cref="IFieldRoom.Frame"/>).
    /// </remarks>
    public void Frame()
    {
        TickClutAnimations();
        UploadVram();
        if (_depthCamera == null || GetViewport().GetCamera3D() is not { } camera) return;
        if (GetViewport() is SubViewport view && _depthView!.Size != view.Size) _depthView.Size = view.Size;
        _depthCamera.GlobalTransform = camera.GlobalTransform;
        _depthCamera.KeepAspect = camera.KeepAspect;
        _depthCamera.Fov = camera.Fov;
        _depthCamera.Near = camera.Near;
        _depthCamera.Far = camera.Far;
    }

    /// <summary>The room shown, or null.</summary>
    public FieldRoom? Room { get; private set; }

    /// <summary>The room's video memory as a texture (see <see cref="IFieldRoom.Vram"/>), shared by the room's materials.</summary>
    public Texture2D? Vram { get; private set; }
    /// <summary>The live mutable video memory copy of the room shown (updated by <see cref="EditClut"/>).</summary>
    public FieldVram? LiveVram => _vram;
    private FieldVram? _vram;

    /// <summary>
    /// The field host's room seam (opcode 0x0D): a field number loads and shows that field's room; an entry without one
    /// keeps the room. The host places the leader and hands the room to the actors.
    /// </summary>
    public void Enter(in FieldEntry entry)
    {
        if (entry.Field is not int field) return;
        if (Content == null) throw new System.InvalidOperationException($"field {field} is entered, but the room view has no installation to read it from.");
        SetRoom(Content.Room(field));
    }

    /// <summary>The world map's field (<see cref="FieldRoom.Index"/> 0): its mesh is the terrain around the leader.</summary>
    public const int WorldField = 0;
    /// <summary>The tiles drawn round the leader's on the world map, in each direction.</summary>
    public const int WorldRadius = 2;
    /// <summary>The world map tile the terrain is centred on now (column, row), or null.</summary>
    private (int Column, int Row)? _worldTile;

    /// <summary>See <see cref="IFieldRoom.Follow"/>: the terrain is joined anew when the leader enters another tile.</summary>
    public void Follow(int x, int z, System.Func<int, bool> flag)
    {
        if (Room is not { Index: WorldField } room || Content == null) return;
        var tile = (x / WorldMap.TileSize, z / WorldMap.TileSize);
        if (_worldTile == tile) return;
        _worldTile = tile;
        Room = room.WithMesh(Content.WorldMap.Around(x, z, WorldRadius, flag));
        _instance?.QueueFree();
        _instance = null;
        ShowMesh(Room.Mesh!.Vertices, Room.Mesh.Primitives);
    }

    /// <summary>Opcode 0x21 (WILDARM2.EXE 0x80033654): pauses or resumes a room CLUT animation slot.</summary>
    public void SetTileAnimation(in TileAnimation animation)
    {
        if (animation.Index >= 0 && animation.Index < _clutAnimations.Count)
            _clutAnimations[animation.Index].Running = animation.Running;
    }

    private readonly List<ClutAnimationState> _clutAnimations = new();

    private void LoadClutAnimations(FieldRoom room)
    {
        _clutAnimations.Clear();
        foreach (var anim in room.ClutAnimations)
            _clutAnimations.Add(new ClutAnimationState(anim));
    }

    /// <summary>Advances active room CLUT animations once per NTSC game tick (WILDARM2.EXE 0x80033BFC / 0x800336BC).</summary>
    private void TickClutAnimations()
    {
        if (_vram is not { } vram || _clutAnimations.Count == 0) return;
        foreach (var state in _clutAnimations)
        {
            if (!state.Running) continue;
            var anim = state.Animation;
            int y = anim.Y;
            if (y < 0 || y >= FieldVram.Height || anim.Width <= 0) continue;
            for (int t = 0; t < anim.Tracks.Count; t++)
            {
                var track = anim.Tracks[t];
                int x = anim.X + (track.PaletteIndex % anim.Width);
                if (x >= 0 && x < FieldVram.Width)
                {
                    ushort key = track.Keys[state.Frame[t]].Colour;
                    ushort updated = (ushort)((vram[x, y] & 0x8000) | (key & 0x7FFF));
                    if (vram[x, y] != updated) { vram[x, y] = updated; _vramChanged = true; }
                }
                state.Step(t);
            }
        }
    }

    private sealed class ClutAnimationState
    {
        public RoomClutAnimation Animation { get; }
        public bool Running { get; set; } = true;
        public int[] Frame { get; }
        private readonly int[] _timer;

        public ClutAnimationState(RoomClutAnimation animation)
        {
            Animation = animation;
            int count = animation.Tracks.Count;
            Frame = new int[count];
            _timer = new int[count];
            for (int i = 0; i < count; i++)
            {
                Frame[i] = -1;
                _timer[i] = 1;
                Step(i);
            }
        }

        public void Step(int index)
        {
            _timer[index] -= 2;
            if (_timer[index] <= 0 || Frame[index] < 0)
            {
                var keys = Animation.Tracks[index].Keys;
                int next = Frame[index] + 1;
                if (next >= keys.Count) next = 0;
                Frame[index] = next;
                _timer[index] += keys[next].Duration;
            }
        }
    }

    /// <summary>A colour-table edit, applied to the room's video memory and its texture before the next frame is drawn.</summary>
    public void EditClut(in ClutEdit edit)
    {
        if (_vram is not { } vram) return;
        for (int line = 0; line < edit.Height; line++)
            for (int column = 0; column < edit.Width; column++)
            {
                int x = edit.X + column, y = edit.Y + line;
                if (x < 0 || y < 0 || x >= FieldVram.Width || y >= FieldVram.Height) continue;
                vram[x, y] = edit.ReadsSource ? edit.From(vram[edit.SourceX + column, edit.SourceY + line], vram[x, y]) : edit.Apply(vram[x, y]);
            }
        _vramChanged = true;
    }

    private bool _vramChanged;

    /// <summary>An upload into the shown video memory (LoadImage), applied before the next frame is drawn: what a battle
    /// effect brings (its texture page and colour tables).</summary>
    public void Upload(int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        if (_vram is not { } vram) return;
        vram.Upload(x, y, width, height, pixels);
        _vramChanged = true;
    }

    /// <summary>Uploads video memory once a frame after edits. The same texture object stays in use everywhere (room,
    /// sprites, task draws), so it is updated in place.</summary>
    private void UploadVram()
    {
        if (!_vramChanged || _vram is not { } vram || Vram is not ImageTexture texture) return;
        _vramChanged = false;
        texture.Update(Image.CreateFromData(FieldVram.Width, FieldVram.Height, false, Image.Format.Rg8, vram.ToBytes()));
    }

    /// <summary>
    /// The ground height under a point (service-table entry 0x58): the room's collision with the mode as its reach
    /// (<see cref="RoomCollision.Ground(int, int, int, int)"/>); where there is no ground, the point's own height.
    /// </summary>
    public int GroundHeight(int x, int y, int z, int mode) => Room?.Collision?.Ground(x, y, z, System.Math.Abs(mode)) ?? y;

    /// <summary>A field-space point in this node's space.</summary>
    public static Vector3 Place(float x, float y, float z) => new Vector3(x, -y, -z) * UnitScale;

    /// <summary>
    /// The turn of a room object: the actor's rotation (4096ths of a turn about x, y and z) as the room's models are
    /// turned by it. The field's axes are turned into the Godot's (the field's y is down and its z away from the
    /// camera), which turns each angle the other way round, and the rotations are applied x first, then y, then z, as
    /// the field camera's own rotation is rx then ry (see <see cref="FieldCameraRig"/>).
    /// </summary>
    /// <remarks>
    /// The truck of the prologue's opening (slot 70's record 17) stands with its actor turned half a turn
    /// (<see cref="FieldActor.RotationY"/> 2048), which is what makes the footage show its cab leading and its tank
    /// behind, and the wheels of the same truck (records 18..23) turn about z (their axle) as they roll.
    /// </remarks>
    public static Basis Turn(short rotationX, short rotationY, short rotationZ)
    {
        double p = -rotationX * Math.Tau / 4096, w = -rotationY * Math.Tau / 4096, r = -rotationZ * Math.Tau / 4096;
        double ca = Math.Cos(p), sa = Math.Sin(p), cb = Math.Cos(w), sb = Math.Sin(w), cc = Math.Cos(r), sc = Math.Sin(r);
        return new Basis(
            new Vector3((float)(cc * cb), (float)(sc * cb), (float)-sb),
            new Vector3((float)(cc * sb * sa - sc * ca), (float)(sc * sb * sa + cc * ca), (float)(cb * sa)),
            new Vector3((float)(cc * sb * ca + sc * sa), (float)(sc * sb * ca - cc * sa), (float)(cb * ca)));
    }

    /// <summary>Shows <paramref name="room"/> in place of the room shown before.</summary>
    public void SetRoom(FieldRoom room)
    {
        _instance?.QueueFree();
        _instance = null;
        foreach (var shown in _objects.Values) shown.QueueFree();
        _objects.Clear();
        _models.Clear();
        _depthModels.Clear();
        Room = room;
        _worldTile = null;
        // A copy: the scripts' colour edits change the room shown, not the loaded room that a later entry starts from.
        _vram = new FieldVram();
        _vram.Upload(0, 0, FieldVram.Width, FieldVram.Height, room.Vram.ToBytes());
        Vram = VramTexture(_vram);
        LoadClutAnimations(room);
        if (room.Mesh is { } mesh) ShowMesh(mesh.Vertices, mesh.Primitives);
    }

    /// <summary>
    /// Redraws the room's mesh with only the primitives of one colour table, so that group can be read in the picture
    /// on its own (a reading aid).
    /// </summary>
    public void HideColourTable(int clut)
    {
        if (Room?.Mesh is not { } mesh) return;
        Redraw(mesh.Vertices, mesh.Primitives.Where(p => p.Clut != clut));
    }

    /// <summary>
    /// Redraws the room's mesh with only the primitives of one colour table, so that group can be read in the picture
    /// on its own (a reading aid).
    /// </summary>
    public void OnlyColourTable(int clut)
    {
        if (Room?.Mesh is not { } mesh) return;
        Redraw(mesh.Vertices, mesh.Primitives.Where(p => p.Clut == clut));
    }

    /// <summary>
    /// Shows a PlayStation mesh in the room's place: <paramref name="vram"/> as its video memory and the primitives over
    /// their vertices, drawn as a room is. A battle stage (<see cref="Wol.Games.Wild2.Battle.BattleStage"/>) is drawn so.
    /// </summary>
    public void Show(FieldVram vram, IReadOnlyList<RoomVertex> vertices, IEnumerable<RoomPrimitive> primitives)
    {
        _instance?.QueueFree();
        _instance = null;
        Room = null;
        _clutAnimations.Clear();
        _vram = vram;
        Vram = VramTexture(vram);
        ShowMesh(vertices, primitives);
    }

    /// <summary>Replaces the mesh shown by <see cref="Show"/>, keeping its video memory: a moving mesh is redrawn so.</summary>
    public void Redraw(IReadOnlyList<RoomVertex> vertices, IEnumerable<RoomPrimitive> primitives)
    {
        _instance?.QueueFree();
        _instance = null;
        ShowMesh(vertices, primitives);
    }

    private void ShowMesh(IReadOnlyList<RoomVertex> vertices, IEnumerable<RoomPrimitive> primitives)
    {
        _instance = new MeshInstance3D { Mesh = Build(vertices, primitives), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _instance.AddChild(DepthTwin(Build(vertices, primitives, depth: true)));
        AddChild(_instance);
    }

    /// <summary>A mesh's depth-pass twin, drawn only in <see cref="DepthLayer"/>.</summary>
    private static MeshInstance3D DepthTwin(ArrayMesh mesh) =>
        new() { Mesh = mesh, Layers = DepthLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

    /// <summary>
    /// Primitives over their vertices as the room draws them: surface 0 opaque, then one surface for the
    /// semi-transparent texels of each blend mode 0..3 that has any, with the room's video memory.
    /// </summary>
    private ArrayMesh Build(IReadOnlyList<RoomVertex> vertices, IEnumerable<RoomPrimitive> primitives, bool depth = false)
    {
        var surfaces = new Surface[5];
        for (int i = 0; i < surfaces.Length; i++) surfaces[i] = new Surface();
        foreach (var primitive in primitives)
        {
            if (IsMarker(primitive)) continue;
            if (!primitive.SemiTransparent || primitive.Textured) surfaces[0].Add(vertices, primitive);
            // Untextured room primitives have TexturePage 0 (blend mode 0); explicit untextured effects (e.g. battle shadows) set TexturePage's blend bits.
            if (primitive.SemiTransparent) surfaces[1 + primitive.Blend].Add(vertices, primitive);
        }
        var arrays = new ArrayMesh();
        // The depth pass draws only the opaque surface: semi-transparent texels hide nothing behind them.
        for (int i = 0; i < (depth ? 1 : surfaces.Length); i++)
        {
            if (surfaces[i].Count == 0) continue;
            surfaces[i].AddTo(arrays);
            arrays.SurfaceSetMaterial(arrays.GetSurfaceCount() - 1, depth ? DepthMaterial(Vram!) : Material(Vram!, i - 1));
        }
        return arrays;
    }

    /// <summary>The objects' instances, by record, model and the object's place among that record's markers: a moving
    /// object (slot 25's blocks) keeps its instance and only moves it.</summary>
    private readonly Dictionary<(int Record, int Model, int Ordinal), MeshInstance3D> _objects = new();
    private readonly List<RoomObject> _shown = new();
    private readonly Dictionary<int, ArrayMesh> _models = new(), _depthModels = new();

    /// <summary>The objects drawn now (<see cref="ShowObjects"/>).</summary>
    public IReadOnlyCollection<RoomObject> Objects => _shown;

    /// <summary>Whether the objects' models are drawn (true); checks hide them to find their pixels.</summary>
    public bool ObjectsVisible
    {
        get => _objectsVisible;
        set { _objectsVisible = value; foreach (var shown in _objects.Values) shown.Visible = value; }
    }

    private bool _objectsVisible = true;

    /// <summary>
    /// Draws the room's objects: each object's model (<see cref="FieldRoom.Models"/>, the first object of the model)
    /// at its marker, in field units from the model's foot point, unrotated, drawn as the room's mesh is. Field 31's
    /// chest so stands on the floor between its two braziers where the footage shows it (longplay 364 s), closed as
    /// model 0 and open as model 1 (367 s).
    /// </summary>
    public void ShowObjects(IReadOnlyList<RoomObject> objects)
    {
        if (Room is not { } room) return;
        var wanted = new Dictionary<(int, int, int), RoomObject>();
        var counts = new Dictionary<(int, int), int>();
        _shown.Clear();
        foreach (var shown in objects)
        {
            if (shown.Model < 0 || shown.Model >= room.Models.Count) continue;
            int ordinal = counts.GetValueOrDefault((shown.Record, shown.Model));
            counts[(shown.Record, shown.Model)] = ordinal + 1;
            wanted[(shown.Record, shown.Model, ordinal)] = shown;
            _shown.Add(shown);
        }
        foreach (var gone in new List<(int, int, int)>(_objects.Keys))
            if (!wanted.ContainsKey(gone)) { _objects[gone].QueueFree(); _objects.Remove(gone); }
        foreach (var (key, shown) in wanted)
        {
            var at = Place(shown.X, shown.Y, shown.Z);
            var turn = Turn(shown.RotationX, shown.RotationY, shown.RotationZ);
            if (_objects.TryGetValue(key, out var existing)) { existing.Position = at; existing.Basis = turn; continue; }
            if (!_models.TryGetValue(shown.Model, out var model))
            {
                var vertices = System.Array.ConvertAll(room.Models.Vertices(shown.Model), v => new RoomVertex(v.X, v.Y, v.Z, v.W));
                _models[shown.Model] = model = Build(vertices, room.Models.Primitives(shown.Model));
                _depthModels[shown.Model] = Build(vertices, room.Models.Primitives(shown.Model), depth: true);
            }
            var instance = new MeshInstance3D { Mesh = model, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = at, Basis = turn, Visible = _objectsVisible };
            instance.AddChild(DepthTwin(_depthModels[shown.Model]));
            AddChild(instance);
            _objects[key] = instance;
        }
    }

    /// <summary>
    /// Whether a primitive is taken for an editing marker and not drawn: opaque, untextured and flat (codes 0x20 and
    /// 0x28). They carry pure editor colours ((255, 0, 0) in 560 rooms, (200, 200, 200), (0, 0, 255), (64, 0, 128),
    /// black) on whole patches of ground and wall tops, such as red patches over the T'Bok square, which no retail
    /// picture shows. This is an assumption from the data and footage, not an established rule; semi-transparent and
    /// gouraud untextured primitives (shadows, glows) are drawn.
    /// </summary>
    public static bool IsMarker(RoomPrimitive primitive) => !primitive.Textured && !primitive.Gouraud && !primitive.SemiTransparent;

    /// <summary>The room's video memory as a texture: one texel a halfword, low byte in red and high byte in green.</summary>
    private static ImageTexture VramTexture(FieldVram vram) =>
        ImageTexture.CreateFromImage(Image.CreateFromData(FieldVram.Width, FieldVram.Height, false, Image.Format.Rg8, vram.ToBytes()));

    /// <summary>The material of the opaque pass (<paramref name="blend"/> -1) or of one PlayStation blend mode.</summary>
    private ShaderMaterial Material(Texture2D vram, int blend)
    {
        string mode = blend switch
        {
            -1 => "blend_mix",
            0 => "blend_mix",       // (B + F) / 2
            1 => "blend_add",       // B + F
            2 => "blend_mix",       // B - F darkened in-place without punching alpha holes in transparent battle viewports
            _ => "blend_add",       // B + F / 4
        };
        string defines = blend < 0 ? "" : $"#define BLEND_PASS\n#define BLEND_MODE {blend}\n";
        var shader = new Shader
        {
            Code = $"shader_type spatial;\nrender_mode unshaded, cull_back, {mode}{(blend < 0 ? "" : ", depth_draw_never")};\n{defines}#include \"{ShaderInclude}\"\n",
        };
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("vram", vram);
        return material;
    }

    /// <summary>The depth pass's material: the opaque pass's texel tests, writing the fragment's camera distance.</summary>
    private static ShaderMaterial DepthMaterial(Texture2D vram)
    {
        var shader = new Shader { Code = FormattableString.Invariant($"shader_type spatial;\nrender_mode unshaded, cull_back, blend_mix;\n#define DEPTH_PASS\n#define DEPTH_UNIT {UnitScale:0.000000}\n#define DEPTH_RANGE {DepthRange:0.0}\n#include \"{ShaderInclude}\"\n") };
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("vram", vram);
        return material;
    }

    /// <summary>One surface's vertex arrays, two triangles a quad (corners 0-1-2 and 1-3-2, the GPU's order).</summary>
    private sealed class Surface
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colours = new();
        private readonly List<Vector2> _uvs = new();
        private readonly List<float> _pages = new(), _kinds = new();

        public int Count => _vertices.Count;

        public void Add(IReadOnlyList<RoomVertex> vertices, RoomPrimitive primitive)
        {
            Corner(vertices, primitive, 0); Corner(vertices, primitive, 1); Corner(vertices, primitive, 2);
            if (primitive.Quad) { Corner(vertices, primitive, 1); Corner(vertices, primitive, 3); Corner(vertices, primitive, 2); }
        }

        private void Corner(IReadOnlyList<RoomVertex> vertices, RoomPrimitive primitive, int k)
        {
            var v = vertices[primitive.Indices[k]];
            _vertices.Add(Place(v.X, v.Y, v.Z));
            var (r, g, b) = primitive.Colours[k];
            _colours.Add(new Color(r / 255f, g / 255f, b / 255f));
            var (u, tv) = primitive.Textured ? primitive.TexCoords[k] : ((byte)0, (byte)0);
            _uvs.Add(new Vector2(u, tv));
            _pages.AddRange(new float[] { primitive.PageX, primitive.PageY, primitive.ClutX, primitive.ClutY });
            // The magnification: the room's own pages have the retail's bit set (the town of Meria's room 186:
            // the page's word 0x56) and the models' pages carry it clear but are magnified in the footage, so
            // every textured primitive of the field is drawn magnified.
            _kinds.AddRange(new float[] { primitive.Textured ? primitive.Depth : -1, primitive.SemiTransparent ? 1 : 0, primitive.Textured ? 1 : 0, 0 });
        }

        public void AddTo(ArrayMesh mesh)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
            arrays[(int)Mesh.ArrayType.Custom0] = _pages.ToArray();
            arrays[(int)Mesh.ArrayType.Custom1] = _kinds.ToArray();
            var format = (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift
                | (int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift);
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, format);
        }
    }
}
