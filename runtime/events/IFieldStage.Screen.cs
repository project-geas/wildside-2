// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>A colour of the screen effects, 8 bits per channel.</summary>
public readonly record struct ScreenColor(byte Red, byte Green, byte Blue);

/// <summary>How a full-screen fade overlay is blended with the picture (the PlayStation's four semi-transparency rules).</summary>
public enum ScreenBlend : byte
{
    /// <summary>Half the picture plus half the overlay.</summary>
    Average = 0,
    /// <summary>The picture plus the overlay: an overlay ramping to white fades to white.</summary>
    Add = 1,
    /// <summary>The picture minus the overlay: an overlay ramping to white fades to black.</summary>
    Subtract = 2,
    /// <summary>The picture plus a quarter of the overlay.</summary>
    AddQuarter = 3,
}

/// <summary>
/// A full-screen fade (opcode 0x15 0xFF): an overlay colour that starts at <paramref name="From"/> and moves every
/// channel toward <paramref name="To"/> by <paramref name="Step"/> per frame, blended by <paramref name="Blend"/>. A step
/// of 0 removes the overlay; 255 jumps to <paramref name="To"/> at once. The overlay stays at <paramref name="To"/>
/// until the next fade. The script does not wait for it (0x0E -1 does). <paramref name="SecondLayer"/> (bit 7 of the
/// blend byte) links the overlay into the second of the two drawing lists the fade can use; which screen layers that
/// list covers (for example the message windows) is not established.
/// </summary>
public readonly record struct ScreenFade(ScreenColor From, ScreenColor To, ScreenBlend Blend, int Step, bool SecondLayer = false)
{
    /// <summary>Frames until every channel reaches <see cref="To"/>; 0 when the step is 0 (no overlay).</summary>
    public int Frames
    {
        get
        {
            if (Step == 0) return 0;
            int distance = System.Math.Max(System.Math.Abs(To.Red - From.Red), System.Math.Max(System.Math.Abs(To.Green - From.Green), System.Math.Abs(To.Blue - From.Blue)));
            return (distance + Step - 1) / Step;
        }
    }
}

/// <summary>
/// The field's colour multiplier (opcode 0x15 0xF4), where 0x80 in a channel is neutral, 0x40 half bright and 0 black;
/// it dims the 3D scene while text and overlays stay as they are. Every channel moves toward <paramref name="Target"/>
/// by <paramref name="Step"/> per frame. <paramref name="HoldFrames"/> 0 sets the target at once; a positive value
/// returns the target to neutral (0x80) after that many frames; a negative value keeps the target.
/// </summary>
public readonly record struct FieldTint(ScreenColor Target, int HoldFrames, int Step)
{
    public const byte Neutral = 0x80;
}

/// <summary>Background tile animation <paramref name="Index"/> of the room runs or stands still (opcode 0x21).</summary>
public readonly record struct TileAnimation(int Index, bool Running);

/// <summary>A rectangle of the 320-pixel-wide screen.</summary>
public readonly record struct ScreenRect(short X, short Y, short Width, short Height);

/// <summary>
/// A screen-region effect (opcode 0x26): the area <paramref name="Source"/> of the picture is held and shown at
/// <paramref name="Destination"/>, with effect <paramref name="Mode"/>, until <see cref="IFieldStage.StopScreenCapture"/>.
/// </summary>
public readonly record struct ScreenCapture(ScreenRect Source, ScreenRect Destination, int Mode);

/// <summary>Screen presentation: fades, the field tint, tile animations and screen-region effects.</summary>
public partial interface IFieldStage
{
    void Fade(in ScreenFade fade);
    void Tint(in FieldTint tint);
    void SetTileAnimation(in TileAnimation animation);
    void CaptureScreen(in ScreenCapture capture);
    void StopScreenCapture();
}
