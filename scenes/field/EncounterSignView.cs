// SPDX-License-Identifier: AGPL-3.0-only
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The "!" balloon over the leader while a random encounter's sign shows (<see cref="EncounterState.Sign"/>): red with a
/// white "!" for a battle that follows (<see cref="EncounterSign.Forced"/>), white with a dark "!" for one the player may
/// still cancel (<see cref="EncounterSign.Cancellable"/>). The host calls <see cref="Frame"/> once a game frame.
/// </summary>
/// <remarks>
/// <para><b>Pictures.</b> SYS/SY0.BIN's system picture 4 (<see cref="SystemPictures"/>) holds three 22 by 16 balloons on
/// its top rows: at x 185 a balloon in colours 1..5 with its "!" in 13..15, at 209 the same in 6..10, at 233 a balloon in
/// 15 with its "!" in 11..14. The footage's red balloon (longplay 528.95 s, field 15) has the first's shape, its white
/// one (932.45 s) the third's.</para>
/// <para><b>Colours.</b> As for <see cref="ControlGem"/>, no 16-colour table of SY0.BIN gives the footage's colours
/// (its table 133 has the red balloon's dark red and white "!" but cyan at 3, which the footage does not show), so the
/// colours here are measured on the footage: each index the mean of its pixels, the balloon placed where it fits best.</para>
/// <para><b>Place.</b> Both footage balloons cover screen columns 148..169 and lines 64..79 of the 320 by 240 screen
/// while the camera keeps the leader at its centre (160, 120): the balloon's top-left is the leader's projected point
/// plus (<see cref="OffsetX"/>, <see cref="OffsetY"/>).</para>
/// </remarks>
public partial class EncounterSignView : Node2D
{
    public const int Picture = 4, Width = 22, Height = 16, ForcedX = 185, GreenX = 209, CancellableX = 233, SourceY = 0;
    public const int OffsetX = -12, OffsetY = -56;

    private static readonly Color Clear = new(0, 0, 0, 0);

    /// <summary>The red balloon's footage colours, indices 0..15 (0 transparent; 6..12 do not occur).</summary>
    private static readonly Color[] ForcedColours =
    [
        Clear, Rgb(48, 7, 6), Rgb(94, 9, 3), Rgb(134, 12, 3), Rgb(159, 15, 4), Rgb(180, 24, 9),
        Clear, Clear, Clear, Clear, Clear, Clear, Clear,
        Rgb(186, 130, 120), Rgb(199, 191, 185), Rgb(235, 230, 232),
    ];

    /// <summary>The green balloon's colours (over-level cancellable encounter, x 209): indices 6..10 green body, 13..15 white "!".</summary>
    private static readonly Color[] GreenColours =
    [
        Clear, Clear, Clear, Clear, Clear, Clear,
        Rgb(8, 48, 12), Rgb(12, 92, 20), Rgb(18, 136, 30), Rgb(26, 168, 44), Rgb(44, 198, 64),
        Clear, Clear,
        Rgb(140, 198, 152), Rgb(192, 224, 198), Rgb(235, 245, 236),
    ];

    /// <summary>The white balloon's footage colours, indices 0..15 (0 transparent; 2..10 do not occur).</summary>
    private static readonly Color[] CancellableColours =
    [
        Clear, Rgb(60, 58, 57), Clear, Clear, Clear, Clear, Clear, Clear, Clear, Clear, Clear,
        Rgb(83, 83, 81), Rgb(174, 172, 170), Rgb(186, 185, 184), Rgb(213, 213, 213), Rgb(236, 236, 236),
    ];

    private static Color Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    private ImageTexture? _forced, _green, _cancellable;
    private EncounterSign _sign;
    private bool _isGreen;
    private Vector2 _at;

    /// <summary>The sign shown now.</summary>
    public EncounterSign Sign => _sign;
    /// <summary>The balloon's top-left on the 320 by 240 screen while shown.</summary>
    public Vector2 At => _at;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        Scale = new Vector2(2, 2);
        Visible = false;
    }

    /// <summary>One game frame: <paramref name="sign"/> over the leader projected at <paramref name="leader"/> (null when the
    /// leader is off screen). <paramref name="green"/> selects the green over-level cancellable balloon (x 209).</summary>
    public void Frame(EncounterSign sign, Vector2? leader, bool green = false)
    {
        if (sign == EncounterSign.None || leader is not { } point) { _sign = EncounterSign.None; _isGreen = false; Visible = false; return; }
        _sign = sign;
        _isGreen = sign == EncounterSign.Cancellable && green;
        _at = point + new Vector2(OffsetX, OffsetY);
        Visible = true;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_sign == EncounterSign.None) return;
        var pictures = GetNode<RetailContent>("/root/RetailContent").SystemPictures;
        var texture = _sign == EncounterSign.Forced
            ? _forced ??= Texture(pictures, ForcedX, ForcedColours)
            : _isGreen
                ? _green ??= Texture(pictures, GreenX, GreenColours)
                : _cancellable ??= Texture(pictures, CancellableX, CancellableColours);
        DrawTexture(texture, _at);
    }

    private static ImageTexture Texture(SystemPictures pictures, int left, Color[] colours)
    {
        var image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgba8);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) image.SetPixel(x, y, colours[pictures.Index(Picture, left + x, SourceY + y)]);
        return ImageTexture.CreateFromImage(image);
    }
}
