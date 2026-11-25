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
    private static readonly CanvasItemMaterial?[] BlendMaterials = new CanvasItemMaterial?[4];

    public ActorSprite() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>The frame shown, or null when the key is blank or nothing is shown.</summary>
    public SpriteFrame? Frame => _frame;
    /// <summary>True when the frame is drawn mirrored.</summary>
    public bool Mirrored => _mirrored;

    /// <summary>Shows <paramref name="frame"/> of <paramref name="set"/> (null: nothing), mirrored or not; redraws only on a change.</summary>
    public void Show(SpriteSet set, ISpritePictures pictures, SpriteFrame? frame, bool mirrored)
    {
        if (!ReferenceEquals(set, _set)) { _textures.Clear(); _set = set; }
        _pictures = pictures;
        if (_frame == frame && _mirrored == mirrored) return;
        _frame = frame; _mirrored = mirrored;
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        for (int i = 0; i < _blendItems.Length; i++)
            if (_blendItems[i].IsValid) { RenderingServer.FreeRid(_blendItems[i]); _blendItems[i] = default; }
    }

    public override void _Draw()
    {
        foreach (var blend in _blendItems) if (blend.IsValid) RenderingServer.CanvasItemClear(blend);
        if (_frame is not { } frame || _set is null || _pictures is null) return;
        var item = GetCanvasItem();
        int side = _mirrored ? -1 : 1;
        for (int i = frame.PartCount - 1; i >= 0; i--)
        {
            var part = _set.Parts[frame.FirstPart + i];
            if (part.Width == 0 || part.Height == 0) continue;
            var points = new Vector2[4];
            for (int c = 0; c < 4; c++) { var (x, y) = part.Corner(c); points[c] = new Vector2(side * x, y); }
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
    }

    private static readonly int[] Indices = [0, 1, 2, 1, 2, 3];
    private static readonly Vector2[] Uvs = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];

    private void Add(Rid item, SpritePart part, SpriteTexels texels, Vector2[] points, Color colour)
    {
        if (!_textures.TryGetValue((part, texels), out var texture))
            _textures[(part, texels)] = texture = ImageTexture.CreateFromImage(RetailContent.ImageOf(_pictures!.Picture(part, texels)));
        RenderingServer.CanvasItemAddTriangleArray(item, Indices, points, [colour, colour, colour, colour], Uvs, texture: texture.GetRid());
    }

    /// <summary>The canvas item that blends by <paramref name="rule"/>, drawn over the sprite's own.</summary>
    private Rid BlendItem(int rule)
    {
        if (_blendItems[rule].IsValid) return _blendItems[rule];
        var material = BlendMaterials[rule] ??= new CanvasItemMaterial
        {
            BlendMode = rule switch
            {
                0 => CanvasItemMaterial.BlendModeEnum.Mix,
                2 => CanvasItemMaterial.BlendModeEnum.Sub,
                _ => CanvasItemMaterial.BlendModeEnum.Add,
            },
        };
        var item = _blendItems[rule] = RenderingServer.CanvasItemCreate();
        RenderingServer.CanvasItemSetParent(item, GetCanvasItem());
        RenderingServer.CanvasItemSetMaterial(item, material.GetRid());
        RenderingServer.CanvasItemSetDefaultTextureFilter(item, RenderingServer.CanvasItemTextureFilter.Nearest);
        return item;
    }
}
