// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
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

    /// <summary>The room shown, or null.</summary>
    public FieldRoom? Room { get; private set; }

    /// <summary>The room's video memory as a texture (see <see cref="IFieldRoom.Vram"/>), shared by the room's materials.</summary>
    public Texture2D? Vram { get; private set; }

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

    /// <summary>Opcode 0x21. The room's tile animations are not decoded yet: the request is not shown.</summary>
    public void SetTileAnimation(in TileAnimation animation) { }

    /// <summary>Opcode 0x20. The room's marker table (resource 203) is not decoded yet: the request does nothing.</summary>
    public void UseMarker(in FieldMarker marker) { }

    /// <summary>A colour-table edit. The room's colour rows are uploaded once with the room; edits are not applied yet.</summary>
    public void EditClut(in ClutEdit edit) { }

    /// <summary>
    /// The ground height under a point (service-table entry 0x58): the room's collision with the mode as its reach
    /// (<see cref="RoomCollision.Ground(int, int, int, int)"/>); where there is no ground, the point's own height.
    /// </summary>
    public int GroundHeight(int x, int y, int z, int mode) => Room?.Collision?.Ground(x, y, z, System.Math.Abs(mode)) ?? y;

    /// <summary>A field-space point in this node's space.</summary>
    public static Vector3 Place(float x, float y, float z) => new Vector3(x, -y, -z) * UnitScale;

    /// <summary>Shows <paramref name="room"/> in place of the room shown before.</summary>
    public void SetRoom(FieldRoom room)
    {
        _instance?.QueueFree();
        _instance = null;
        Room = room;
        var vram = Vram = VramTexture(room.Vram);
        if (room.Mesh is not { } mesh) return;
        // Surface 0 is opaque; surfaces 1..4 hold the semi-transparent texels of blend modes 0..3.
        var surfaces = new Surface[5];
        for (int i = 0; i < surfaces.Length; i++) surfaces[i] = new Surface();
        foreach (var primitive in mesh.Primitives)
        {
            if (IsMarker(primitive)) continue;
            if (!primitive.SemiTransparent || primitive.Textured) surfaces[0].Add(mesh, primitive);
            // An untextured primitive names no texture page, so its blend mode is not in the data: mode 0 is assumed.
            if (primitive.SemiTransparent) surfaces[1 + (primitive.Textured ? primitive.Blend : 0)].Add(mesh, primitive);
        }
        var arrays = new ArrayMesh();
        for (int i = 0; i < surfaces.Length; i++)
        {
            if (surfaces[i].Count == 0) continue;
            surfaces[i].AddTo(arrays);
            arrays.SurfaceSetMaterial(arrays.GetSurfaceCount() - 1, Material(vram, i - 1));
        }
        _instance = new MeshInstance3D { Mesh = arrays, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_instance);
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
    private static ShaderMaterial Material(Texture2D vram, int blend)
    {
        string mode = blend switch
        {
            -1 => "blend_mix",
            0 => "blend_mix",       // (B + F) / 2
            1 => "blend_add",       // B + F
            2 => "blend_sub",       // B - F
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

    /// <summary>One surface's vertex arrays, two triangles a quad (corners 0-1-2 and 1-3-2, the GPU's order).</summary>
    private sealed class Surface
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Color> _colours = new();
        private readonly List<Vector2> _uvs = new();
        private readonly List<float> _pages = new(), _kinds = new();

        public int Count => _vertices.Count;

        public void Add(RoomMesh mesh, RoomPrimitive primitive)
        {
            Corner(mesh, primitive, 0); Corner(mesh, primitive, 1); Corner(mesh, primitive, 2);
            if (primitive.Quad) { Corner(mesh, primitive, 1); Corner(mesh, primitive, 3); Corner(mesh, primitive, 2); }
        }

        private void Corner(RoomMesh mesh, RoomPrimitive primitive, int k)
        {
            var v = mesh.Vertices[primitive.Indices[k]];
            _vertices.Add(Place(v.X, v.Y, v.Z));
            var (r, g, b) = primitive.Colours[k];
            _colours.Add(new Color(r / 255f, g / 255f, b / 255f));
            var (u, tv) = primitive.Textured ? primitive.TexCoords[k] : ((byte)0, (byte)0);
            _uvs.Add(new Vector2(u, tv));
            _pages.AddRange(new float[] { primitive.PageX, primitive.PageY, primitive.ClutX, primitive.ClutY });
            _kinds.AddRange(new float[] { primitive.Textured ? primitive.Depth : -1, primitive.SemiTransparent ? 1 : 0, 0, 0 });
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
