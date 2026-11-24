// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// A field actor's sprite: plays one motion (<see cref="ActorMotionBanks.Resolve"/>) at the field's 30 game frames a
/// second and draws the shown frame's parts at the node's position, which is the actor's foot point in screen pixels
/// (the field scene projects the actor's position there and sets <see cref="Node2D.Scale"/> to the screen's pixel size).
/// </summary>
/// <remarks>
/// Drawn as the PlayStation GPU draws a textured quad: each part's four corners as two triangles (corners 0, 1, 2 and
/// 1, 2, 3) with affine texture coordinates, texels fetched with no filtering, colour 0 not drawn, and the first part on
/// top. The part textures are decoded once per part and kept.
/// </remarks>
public partial class ActorSprite : Node2D
{
    /// <summary>One game frame of the field, in seconds.</summary>
    public const double GameFrame = 1.0 / 30.0;

    private ActorMotionSource _motion;
    private readonly Dictionary<SpritePart, ImageTexture> _textures = new(ReferenceEqualityComparer.Instance);
    private double _time;

    /// <summary>The playback, null until <see cref="Play"/>.</summary>
    public SpriteMotionClock? Clock { get; private set; }

    public ActorSprite() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>Starts <paramref name="motion"/> from its first key.</summary>
    public void Play(ActorMotionSource motion)
    {
        if (!ReferenceEquals(motion.Set, _motion.Set)) _textures.Clear();
        _motion = motion;
        Clock = new SpriteMotionClock(motion.Set, motion.Sequence);
        _time = 0;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (Clock is null) return;
        _time += delta;
        while (_time >= GameFrame)
        {
            _time -= GameFrame;
            int key = Clock.Key;
            Clock.Advance();
            if (Clock.Key != key) QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (Clock?.Frame is not { } frame) return;
        var item = GetCanvasItem();
        int[] indices = [0, 1, 2, 1, 2, 3];
        Vector2[] uvs = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];
        Color[] colours = [Colors.White, Colors.White, Colors.White, Colors.White];
        for (int i = frame.PartCount - 1; i >= 0; i--)
        {
            var part = _motion.Set.Parts[frame.FirstPart + i];
            if (part.Width == 0 || part.Height == 0) continue;
            if (!_textures.TryGetValue(part, out var texture))
                _textures[part] = texture = ImageTexture.CreateFromImage(RetailContent.ImageOf(_motion.Pictures.Picture(part)));
            var points = new Vector2[4];
            for (int c = 0; c < 4; c++) { var (x, y) = part.Corner(c); points[c] = new Vector2(x, y); }
            RenderingServer.CanvasItemAddTriangleArray(item, indices, points, colours, uvs, texture: texture.GetRid());
        }
    }
}
