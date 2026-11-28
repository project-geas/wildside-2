// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// The defeat screen's pictures (<see cref="BattleDefeatArt"/>) over the fallen battle, in the original 320 by 240
/// layout, as the executable's defeat menu (0x800D364C, read as the user's allowed last resort) places them: the heading
/// and its animation at (160, 64), the Continue choice at (120, 128) and the other at (200, 128). The heading and the
/// animation are drawn at brightness 0xD0 (of 0x80 for the plain picture); each choice steps its brightness 0x30 a
/// frame towards 0xD0 while the cursor is on it and towards 0x20 while it is not (0x800D27AC). The cursor starts on
/// Continue.
/// </summary>
public partial class ContinueScreen : Node2D
{
    public static readonly Vector2 HeadingPoint = new(160, 64), ContinuePoint = new(120, 128), EndPoint = new(200, 128);
    public const int Bright = 0xD0, Dim = 0x20, Step = 0x30, Plain = 0x80;

    private BattleDefeatArt _art = null!;
    private ImageTexture _page = null!;
    private int _continueBrightness = 0xFF, _endBrightness, _animationKey, _keyFrames;

    /// <summary>The choice under the cursor: 0 Continue, 1 the other.</summary>
    public int Cursor { get; private set; }

    public void Setup(BattleDefeatArt art)
    {
        _art = art;
        var picture = new Wol.Engine.Imaging.RasterImage(BattleDefeatArt.Width, BattleDefeatArt.Height);
        for (int y = 0; y < BattleDefeatArt.Height; y++)
            for (int x = 0; x < BattleDefeatArt.Width; x++) picture.SetPixel(x, y, FieldVram.Colour(art.Colours[art.Index(x, y)]));
        _page = ImageTexture.CreateFromImage(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(picture));
        TextureFilter = TextureFilterEnum.Nearest;
        Step1();
    }

    /// <summary>Moves the cursor to <paramref name="choice"/> (0 Continue, 1 the other).</summary>
    public void Choose(int choice) { Cursor = Math.Clamp(choice, 0, 1); QueueRedraw(); }

    /// <summary>One battle frame (30 Hz): the choices' brightness and the animation's key.</summary>
    public void Step1()
    {
        _continueBrightness = Math.Clamp(_continueBrightness + (Cursor == 0 ? Step : -Step), Dim, Bright);
        _endBrightness = Math.Clamp(_endBrightness + (Cursor == 1 ? Step : -Step), Dim, Bright);
        var sequence = _art.Set.Sequences[BattleDefeatArt.Animation];
        if (++_keyFrames >= _art.Set.Keys[sequence.FirstKey + _animationKey].Ticks)
        {
            _keyFrames = 0;
            _animationKey = (_animationKey + 1) % sequence.KeyCount;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_page == null) return;
        DrawSequence(BattleDefeatArt.Heading, 0, HeadingPoint, Bright);
        DrawSequence(BattleDefeatArt.Animation, _animationKey, HeadingPoint, Bright);
        DrawSequence(BattleDefeatArt.ContinueChoice, 0, ContinuePoint, _continueBrightness);
        DrawSequence(BattleDefeatArt.EndChoice, 0, EndPoint, _endBrightness);
    }

    private void DrawSequence(int sequenceIndex, int key, Vector2 at, int brightness)
    {
        var set = _art.Set;
        var sequence = set.Sequences[sequenceIndex];
        int frameIndex = set.Keys[sequence.FirstKey + key].Frame;
        if (frameIndex >= set.Frames.Count) return;
        var frame = set.Frames[frameIndex];
        float level = brightness / (float)Plain;
        var tint = new Color(level, level, level);
        for (int p = frame.PartCount - 1; p >= 0; p--)
        {
            var part = set.Parts[frame.FirstPart + p];
            Vector2 Corner(int k) { var (x, y) = part.Corner(k); return at + new Vector2(x, y); }
            float u0 = part.U / (float)BattleDefeatArt.Width, v0 = part.V / (float)BattleDefeatArt.Height;
            float u1 = (part.U + part.Width) / (float)BattleDefeatArt.Width, v1 = (part.V + part.Height) / (float)BattleDefeatArt.Height;
            // Corners 0..3: the texture's top-left, top-right, bottom-left and bottom-right; drawn round the quad.
            DrawPolygon([Corner(0), Corner(1), Corner(3), Corner(2)], [tint, tint, tint, tint],
                [new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1)], _page);
        }
    }
}
