// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// System's Compass: the needle at the screen's edge on the side where north lies, pointing that way, pulsing, and full
/// bright again whenever the camera turns (0x8003B960, read as the user's allowed last resort and written here
/// independently). The host calls <see cref="Frame"/> once a game frame.
/// </summary>
/// <remarks>
/// <para><b>Picture.</b> SY0.BIN's picture 1 (the boot loads it to texture page x 896, y 256, 0x800303B0; its loader
/// numbers the pictures from 1) at u 192..207, v 224..247, a diamond red at its north end, in palette 28 (colour table 0x7F0A: column 160, row 508, the boot's palettes 16..31 at rows 496..511), an
/// opaque quad whose corners are (-7, 0), (8, 0), (-7, 23) and (8, 23) about its pivot.</para>
/// <para><b>Angle.</b> North's direction on screen, <c>a = (room header +0x12 + camera yaw) mod 4096</c> (the room's
/// <see cref="Wol.Games.Wild2.Field.FieldRoomHeader.North"/> left out while flag 1023 is set). The pivot runs round a 288
/// by 192 rectangle about (160, 112) of the 320 by 240 screen, moved by ScreenLocation: on its right side (x 144) for a
/// in [512, 1536), y = (a − 1024) × 96 / 512; its bottom (y 96) for [1536, 2560), x = −(a − 2048) × 144 / 512; its left
/// (x −144) for [2560, 3584), y = −(a − 3072) × 96 / 512; else its top (y −96), x = a × 144 / 512 (a above 2048 taken
/// less 4096). The needle turns by a about its pivot, so it reaches in from the edge.</para>
/// <para><b>Pulse.</b> The quad's colour (gp+0x3CC) steps by 8 a frame between 0 and 255 and back, the texture modulated
/// by it over 128; a change of the camera's yaw sets it to 255, falling.</para>
/// <para><b>When.</b> The setting is Yes (G+0x993 = 0), the field shows it (0x800F5FA4 bit 31, set as field play starts,
/// 0x8002ADA8, and cleared by events and the transitions; here: while the player has control), and on the world map
/// G+0x9B2 is not 1 (that setting's meaning is not established).</para>
/// </remarks>
public partial class CompassView : Node2D
{
    public const int Picture = 1, SourceU = 192, SourceV = 224, Width = 16, Height = 24, Palette = 28;
    public const int CentreX = 160, CentreY = 112, SideX = 144, SideY = 96;
    private static readonly Vector2[] Corners = [new(-8, -14), new(8, -14), new(-8, 10), new(8, 10)];

    private ImageTexture? _needle;
    private int _level, _lastYaw = int.MinValue;
    private bool _falling;
    private float _angle, _shade;
    private Vector2 _pivot;

    /// <summary>The pulse's colour now (0..255) and the needle's pivot on the 320 by 240 screen.</summary>
    public int Level => _level;
    public Vector2 Pivot => _pivot;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Scale = new Vector2(2, 2);
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        Visible = false;
    }

    /// <summary>One game frame: shown or not, the room's north, the camera's applied yaw and the ScreenLocation offset.</summary>
    public void Frame(bool shown, int north, int yaw, Vector2I offset, bool held = false)
    {
        if (held && Visible) return;
        if (!shown) { Visible = false; _level = 0; _falling = false; return; }
        int a = ((north + yaw) % 4096 + 4096) % 4096;
        int x, y;
        if (a >= 512 && a < 1536) (x, y) = (SideX, (a - 1024) * 96 / 512);
        else if (a >= 1536 && a < 2560) (x, y) = (-(a - 2048) * 144 / 512, SideY);
        else if (a >= 2560 && a < 3584) (x, y) = (-SideX, -(a - 3072) * 96 / 512);
        else (x, y) = ((a >= 2048 ? a - 4096 : a) * 144 / 512, -SideY);
        _pivot = new Vector2(CentreX + offset.X + x, CentreY + offset.Y + y);
        _angle = a * MathF.Tau / 4096;
        if (yaw != _lastYaw) { _level = 255; _falling = true; _lastYaw = yaw; }
        _shade = _level / 128f;
        Visible = true;
        QueueRedraw();
        // The step after the draw (0x8003BE84).
        if (_falling) { _level -= 8; if (_level <= 0) { _level = 0; _falling = false; } }
        else { _level += 8; if (_level >= 255) { _level = 255; _falling = true; } }
    }

    public override void _Draw()
    {
        _needle ??= ImageTexture.CreateFromImage(RetailContent.ImageOf(GetNode<RetailContent>("/root/RetailContent").SystemPictures
            .Cut(Picture, SourceU, SourceV, Width, Height, Palette)));
        float c = MathF.Cos(_angle), s = MathF.Sin(_angle);
        var points = new Vector2[4];
        for (int i = 0; i < 4; i++) points[i] = _pivot + new Vector2(c * Corners[i].X - s * Corners[i].Y, s * Corners[i].X + c * Corners[i].Y);
        var colour = new Color(_shade, _shade, _shade);
        // Corners 0, 1, 3, 2 as a polygon; the texture's corners in the same order.
        DrawPolygon([points[0], points[1], points[3], points[2]], [colour, colour, colour, colour],
            [new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1)], _needle);
    }
}
