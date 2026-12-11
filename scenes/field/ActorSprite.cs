// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// A field actor's sprite: draws one frame of a sprite set at the node's position, which is the actor's foot point in
/// screen pixels. It keeps no time: whoever owns the motion (the field's actor layer, <see cref="FieldActors"/>, which
/// advances each actor's <see cref="SpriteMotionClock"/> once a game frame) hands it the frame to show with
/// <see cref="Show"/>.
/// </summary>
/// <remarks>
/// Drawn as the PlayStation GPU draws a textured quad: each part's four corners as two triangles (corners 0, 1, 2 and
/// 1, 2, 3) with affine texture coordinates, texels fetched with no filtering, colour 0 not drawn, and the first part on
/// top. A semi-transparent part (<see cref="SpritePart.SemiTransparent"/>) draws its texels without bit 15 opaque and
/// blends those with bit 15 by its rule, on a canvas item of that rule drawn over the sprite's opaque texels. A mirrored
/// frame negates the corners' x about the foot point (the walking and running sets hold five of the eight directions;
/// see <see cref="FieldActors"/>). The part textures are decoded once per part and kept while the set stays the same.
/// <para>Depth: given the room's depth (<see cref="Occlude"/>, the room view's
/// <see cref="Wol.Games.Wild2.Runtime.Field.FieldRoomView.Depth"/>), a texel is not drawn where the room's nearest opaque
/// texel is nearer the camera than the sprite's foot point by more than <see cref="DepthBias"/> field units, as the
/// PlayStation's ordering table draws a wall nearer the camera over a sprite behind it (field 16's flame behind its
/// wall, longplay 428 s).</para>
/// </remarks>
public partial class ActorSprite : Node2D
{
    private SpriteSet? _set;
    private ISpritePictures? _pictures;
    private SpriteFrame? _frame;
    private bool _mirrored;
    private readonly Dictionary<(SpritePart, SpriteTexels), ImageTexture> _textures = new();
    /// <summary>One canvas item per blend rule, under the sprite's own, created on first use.</summary>
    private readonly Rid[] _blendItems = new Rid[4];
    /// <summary>Behind-parent subtractive canvas item for the retail actor ground shadow (0x80063380).</summary>
    private Rid _shadowItem;
    /// <summary>The shared 16×16 retail ground shadow texture, or null when this sprite casts no shadow.</summary>
    public Texture2D? ShadowTexture { get; set; }
    /// <summary>The sprite's own material (rule -1, opaque texels) and one per blend rule, each with this sprite's depth.</summary>
    private readonly ShaderMaterial?[] _materials = new ShaderMaterial?[5];
    private static readonly Shader?[] Shaders = new Shader?[5];
    private Texture2D? _depth;
    private float _distance, _rise, _bias = DepthBias;
    private Vector2 _origin, _viewSize = new(640, 480);

    /// <summary>How far, in field units, the room may stand in front of a sprite's foot point and still not hide it: a
    /// sprite's floor and the ground at its feet stand about as near as its foot point.</summary>
    public const float DepthBias = 16f;

    public ActorSprite() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The frame shown, or null when the key is blank or nothing is shown.</summary>
    public SpriteFrame? Frame => _frame;
    /// <summary>True when the frame is drawn mirrored.</summary>
    public bool Mirrored => _mirrored;

    /// <summary>Shows <paramref name="frame"/> of <paramref name="set"/> (null: nothing), mirrored or not; redraws only on a change.</summary>
    public void Show(SpriteSet set, ISpritePictures pictures, SpriteFrame? frame, bool mirrored)
    {
        if (!ReferenceEquals(set, _set) || !ReferenceEquals(pictures, _pictures)) { _textures.Clear(); _set = set; _pictures = pictures; }
        if (_frame == frame && _mirrored == mirrored) return;
        _frame = frame; _mirrored = mirrored;
        QueueRedraw();
    }

    /// <summary>Drops cached part textures so a colour-table edit on the underlying VRAM takes effect on the next draw.</summary>
    public void InvalidateTextures()
    {
        _textures.Clear();
        QueueRedraw();
    }

    /// <summary>
    /// Hides the sprite's texels behind the room: <paramref name="depth"/> is the room's depth picture (null: none),
    /// <paramref name="distance"/> the foot point's camera distance in field units, <paramref name="rise"/> how that
    /// distance changes for each canvas pixel up the sprite (the sprite stands upright, so with the camera looking down
    /// its upper texels are nearer), <paramref name="origin"/> the room picture's top-left on this canvas and
    /// <paramref name="viewSize"/> its size there.
    /// </summary>
    public void Occlude(Texture2D? depth, float distance, float rise, Vector2 origin, Vector2 viewSize, float bias = DepthBias)
    {
        _depth = depth; _distance = distance; _rise = rise; _origin = origin; _viewSize = viewSize; _bias = bias;
        for (int i = 0; i < _materials.Length; i++) if (_materials[i] is { } material) Apply(material);
        if (depth != null && Material == null) Material = MaterialOf(-1);
    }

    private void Apply(ShaderMaterial material)
    {
        material.SetShaderParameter("room_depth", _depth is { } depth ? depth : new Variant());
        material.SetShaderParameter("occluded", _depth != null);
        material.SetShaderParameter("distance", _distance);
        material.SetShaderParameter("rise", _rise);
        material.SetShaderParameter("bias", _bias);
        material.SetShaderParameter("anchor_y", GlobalPosition.Y);
        material.SetShaderParameter("origin", _origin);
        material.SetShaderParameter("view_size", _viewSize);
    }

    /// <summary>This sprite's material for blend rule <paramref name="rule"/> (-1: the opaque texels).</summary>
    private ShaderMaterial MaterialOf(int rule)
    {
        if (_materials[rule + 1] is { } made) return made;
        var shader = Shaders[rule + 1] ??= new Shader
        {
            Code = System.FormattableString.Invariant($$"""
                shader_type canvas_item;
                render_mode {{(rule switch { 2 => "blend_sub", 1 or 3 => "blend_add", _ => "blend_mix" })}};
                uniform sampler2D room_depth : filter_nearest;
                uniform bool occluded;
                uniform float distance;
                uniform float rise;
                uniform float bias;
                uniform float anchor_y;
                uniform vec2 origin;
                uniform vec2 view_size;
                varying vec2 at;
                #include "res://runtime/field/Depth.gdshaderinc"
                void vertex() { at = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy; }
                void fragment()
                {
                    // COLOR arrives as the texel times the vertex colour, as the default canvas shader draws it.
                    if (occluded)
                    {
                        float room = room_depth_distance(room_depth, (at - origin) / view_size, {{Wol.Games.Wild2.Runtime.Field.FieldRoomView.DepthRange:0.0}});
                        if (room > 0.0 && room < distance + max(0.0, anchor_y - at.y) * rise - bias) discard;
                    }
                }
                """),
        };
        var material = _materials[rule + 1] = new ShaderMaterial { Shader = shader };
        Apply(material);
        return material;
    }

    public override void _ExitTree()
    {
        for (int i = 0; i < _blendItems.Length; i++)
            if (_blendItems[i].IsValid) { RenderingServer.FreeRid(_blendItems[i]); _blendItems[i] = default; }
        if (_shadowItem.IsValid) { RenderingServer.FreeRid(_shadowItem); _shadowItem = default; }
    }

    public override void _Draw()
    {
        foreach (var blend in _blendItems) if (blend.IsValid) RenderingServer.CanvasItemClear(blend);
        if (_shadowItem.IsValid) RenderingServer.CanvasItemClear(_shadowItem);
        if (_frame is not { } frame || _set is null || _pictures is null) return;
        var item = GetCanvasItem();
        int side = _mirrored ? -1 : 1;
        int minX = int.MaxValue, maxX = int.MinValue;
        for (int i = frame.PartCount - 1; i >= 0; i--)
        {
            var part = _set.Parts[frame.FirstPart + i];
            if (part.Width == 0 || part.Height == 0) continue;
            var points = new Vector2[4];
            for (int c = 0; c < 4; c++)
            {
                var (x, y) = part.Corner(c);
                int sx = side * x;
                if (sx < minX) minX = sx;
                if (sx > maxX) maxX = sx;
                points[c] = new Vector2(sx, y);
            }
            if (!part.SemiTransparent)
            {
                Add(item, part, SpriteTexels.All, points, Colors.White);
                continue;
            }
            Add(item, part, SpriteTexels.Opaque, points, Colors.White);
            int rule = part.BlendRule;
            // Rule 0 averages (alpha one half); rule 3 adds a quarter of the texel.
            var colour = rule switch { 0 => new Color(1, 1, 1, 0.5f), 3 => new Color(0.25f, 0.25f, 0.25f), _ => Colors.White };
            Add(BlendItem(rule), part, SpriteTexels.Blended, points, colour);
        }
        if (ShadowTexture is { } shadow && minX < maxX)
        {
            // Retail 0x800633E0–0x8006366C: width = (maxX - minX) * 2 / 3, y = [-9, +7], RGB = 48 (48/128 modulation), abr = 2 (blend_sub).
            float w = (maxX - minX) * (2f / 3f);
            float halfW = w * 0.5f;
            var pts = new[] { new Vector2(-halfW, -9f), new Vector2(halfW, -9f), new Vector2(-halfW, 7f), new Vector2(halfW, 7f) };
            const float mod = 48f / 128f;
            var modColor = new Color(mod, mod, mod, 1f);
            RenderingServer.CanvasItemAddTriangleArray(ShadowItem(), Indices, pts, [modColor, modColor, modColor, modColor], Uvs, texture: shadow.GetRid());
        }
    }

    private static readonly int[] Indices = [0, 1, 2, 1, 2, 3];
    private static readonly Vector2[] Uvs = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];

    private void Add(Rid item, SpritePart part, SpriteTexels texels, Vector2[] points, Color colour)
    {
        if (!_textures.TryGetValue((part, texels), out var texture))
            _textures[(part, texels)] = texture = ImageTexture.CreateFromImage(RetailContent.ImageOf(_pictures!.Picture(part, texels)));
        RenderingServer.CanvasItemAddTriangleArray(item, Indices, points, [colour, colour, colour, colour], Uvs, texture: texture.GetRid());
    }

    /// <summary>The behind-parent subtractive canvas item for the actor's ground shadow.</summary>
    private Rid ShadowItem()
    {
        if (_shadowItem.IsValid) return _shadowItem;
        var item = _shadowItem = RenderingServer.CanvasItemCreate();
        RenderingServer.CanvasItemSetParent(item, GetCanvasItem());
        RenderingServer.CanvasItemSetDrawBehindParent(item, true);
        RenderingServer.CanvasItemSetMaterial(item, MaterialOf(2).GetRid());
        RenderingServer.CanvasItemSetDefaultTextureFilter(item, RenderingServer.CanvasItemTextureFilter.Nearest);
        return item;
    }

    /// <summary>The canvas item that blends by <paramref name="rule"/>, drawn over the sprite's own.</summary>
    private Rid BlendItem(int rule)
    {
        if (_blendItems[rule].IsValid) return _blendItems[rule];
        var item = _blendItems[rule] = RenderingServer.CanvasItemCreate();
        RenderingServer.CanvasItemSetParent(item, GetCanvasItem());
        RenderingServer.CanvasItemSetMaterial(item, MaterialOf(rule).GetRid());
        RenderingServer.CanvasItemSetDefaultTextureFilter(item, RenderingServer.CanvasItemTextureFilter.Nearest);
        return item;
    }
}
