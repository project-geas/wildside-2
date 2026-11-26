// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The render block's points and anchors that slot routines place. Established by reading the routines' code (the
/// user's allowed last resort) and written independently.
/// </summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// Sets <see cref="Render15136"/> to 2 and clears <see cref="Render17D"/> and <see cref="Render17E"/>; then point B
    /// (<see cref="RenderPointBX"/>…) becomes (x, y, z), or with x = -1 render anchor <paramref name="anchor"/>'s x, y and
    /// the anchor's z (each as 16 bits). Returns -1, or the anchor z as an unsigned halfword in the -1 case (the
    /// routine's v0). Slot 112's routine 0x0c8cde645015eec5 (2 sites, (0, -300, -200)) uses anchor 0; slot 24's
    /// 0x6fab6e3adcaede6e (2 sites, (-1, -60, 200)) anchor 1.
    /// </summary>
    public int PlaceRenderPointB(int x, int y, int z, int anchor)
    {
        Render15136 = 2; Render17E = 0; Render17D = 0;
        if (x != -1)
        {
            RenderPointBX = (short)x; RenderPointBY = (short)y; RenderPointBZ = (short)z;
            return -1;
        }
        RenderPointBY = (short)y; RenderPointBX = (short)RenderAnchorX[anchor]; RenderPointBZ = (short)RenderAnchorZ[anchor];
        return (ushort)RenderAnchorZ[anchor];
    }

    /// <summary>
    /// Point A of the render block, as two slot routines set it (the routines' code, the user's allowed last resort): the
    /// mode bytes as <see cref="PlaceRenderPoints"/> leaves them (+0x15136 = 2, +0x17D and +0x17E cleared) and point A =
    /// (x, y, z) as 16 bits, returning -1. With x = -1, point A is instead render anchor <paramref name="anchor"/>'s x, y,
    /// and that anchor's z plus <paramref name="zOffset"/> (the anchor words read as unsigned 16 bits), and the routine
    /// returns that z. Slot 24's render_point_a (0x3cf54d55fc1ff9f9, 8 sites) uses anchor 1 and +200; slot 112's C0470
    /// (2 sites) anchor 0 and -200. The value goes to the result register.
    /// </summary>
    public int PlaceRenderPointA(int x, int y, int z, int anchor, int zOffset)
    {
        Render15136 = 2; Render17D = 0; Render17E = 0;
        if (x != -1)
        {
            RenderPointAX = (short)x; RenderPointAY = (short)y; RenderPointAZ = (short)z;
            return -1;
        }
        int anchorZ = (ushort)RenderAnchorZ[anchor] + zOffset;
        RenderPointAY = (short)y;
        RenderPointAX = (short)RenderAnchorX[anchor];
        RenderPointAZ = (short)anchorZ;
        return anchorZ;
    }

    /// <summary>
    /// Three bytes of the render block (service-table entry 0x70) that <c>render_mode_set</c> writes: +0x17D = 5,
    /// +0x17E = 1 and +0x15136 = 2; <see cref="PlaceRenderPoints"/> sets +0x15136 to 2 and clears the other two. Their
    /// meaning is not established; the survey called the routine "light_mode5".
    /// 18 sites in 16 slots, each with three 0 arguments the routine does not read.
    /// </summary>
    public byte Render17D, Render17E, Render15136;

    /// <summary>
    /// The model anchors of the render block (service-table entry 0x70; the anchor of model <c>m</c> is the pair of
    /// words at +0x15320 and +0x15328 of its 0x808-byte record): the x and z, in field units, that
    /// <see cref="PlaceRenderPoints"/> circles around. The field scene fills them. 16 records with headroom: the scripts
    /// pass 0 and 8.
    /// </summary>
    public readonly int[] RenderAnchorX = new int[RenderAnchors], RenderAnchorZ = new int[RenderAnchors];

    public const int RenderAnchors = 16;

    /// <summary>
    /// The two points of the render block that <see cref="PlaceRenderPoints"/> writes (+0x17C +48..+52 and +56..+60,
    /// s16 x, y, z). The survey named the routine light_setup; the arguments (a far, high first point and a near, low
    /// second one) fit an eye and a look-at point, but what the renderer does with them is not established.
    /// </summary>
    public short RenderPointAX, RenderPointAY, RenderPointAZ, RenderPointBX, RenderPointBY, RenderPointBZ;

    /// <summary>
    /// light_setup(model, y1, angle1, radius1, y2, angle2, radius2) (C0035, 77 sites): point A becomes the anchor plus
    /// (radius1 * sin(angle1), -, radius1 * cos(angle1)) / 4096 at height y1, point B the same with the second triple;
    /// a model of 8 or more turns both angles by half a turn. Sets <see cref="Render15136"/> to 2 and clears the two
    /// bytes. Returns point A's z before it is stored as 16 bits (the routine's v0), which goes to the result
    /// register. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public int PlaceRenderPoints(int model, int y1, int angle1, int radius1, int y2, int angle2, int radius2)
    {
        if (model < 0 || model >= RenderAnchors) throw new InvalidOperationException($"render model {model} is outside 0..{RenderAnchors - 1}");
        int x = RenderAnchorX[model], z = RenderAnchorZ[model];
        Render15136 = 2; Render17D = 0; Render17E = 0;
        if (model >= 8) { angle1 += 2048; angle2 += 2048; }
        RenderPointBX = (short)(x + Fixed((long)radius2 * FieldOverlay.Sine(angle2)));
        RenderPointBY = (short)y2;
        RenderPointBZ = (short)(z + Fixed((long)radius2 * FieldOverlay.Cosine(angle2)));
        RenderPointAX = (short)(x + Fixed((long)radius1 * FieldOverlay.Sine(angle1)));
        RenderPointAY = (short)y1;
        int az = z + Fixed((long)radius1 * FieldOverlay.Cosine(angle1));
        RenderPointAZ = (short)az;
        return az;
    }

    /// <summary>Render block +0x190 and +0x192 (s16), which slot 24's turning orbit sets to 20. Meaning not established.</summary>
    public short Render190, Render192;

    /// <summary>
    /// Render point A on an orbit round point B (slot 24's and slot 25's orbit handlers): the mode bytes become
    /// <see cref="Render15136"/> = 2, <see cref="Render17E"/> = <paramref name="mode"/>, <see cref="Render17D"/> = 0; with
    /// h = cos(angle) × length / 4096, point A is (B.x + sin(turn) × h / 4096, B.y - sin(elevation) × length / 4096,
    /// B.z - cos(turn) × h / 4096) (products shifted right by 12, as the routines do).
    /// </summary>
    public void PlaceRenderPointOrbit(int elevation, int angle, int turn, int length, byte mode)
    {
        Render15136 = 2; Render17E = mode; Render17D = 0;
        RenderPointAY = (short)(RenderPointBY - (FieldOverlay.Sine(elevation) * length >> 12));
        int across = FieldOverlay.Cosine(angle) * length >> 12;
        RenderPointAX = (short)(RenderPointBX + (FieldOverlay.Sine(turn) * across >> 12));
        RenderPointAZ = (short)(RenderPointBZ - (FieldOverlay.Cosine(turn) * across >> 12));
    }
}
