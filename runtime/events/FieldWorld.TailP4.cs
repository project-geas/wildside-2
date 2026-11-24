// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Actor members that the partition-4 native routines read and write. Established from those routines' code (the
/// user's allowed last resort); offsets are the actor entry's own, or those of the blocks it points to (+0x00 the
/// actor's object, +0x04 the motion player).
/// </summary>
public sealed partial class FieldActor
{
    /// <summary>Entry +0x2A (s16): cleared by the counter routine of slot 39 (<c>actor.mark_counted</c>); its meaning is not established.</summary>
    public short Entry2A;

    /// <summary>Motion player +0x12 (u16): counted up by one by <c>actor.mark_counted</c>; its meaning is not established.</summary>
    public ushort MotionCounter12;

    /// <summary>
    /// Object +0x02 (s16): a story flag tied to the actor, -1 for none. <c>actor.mark_counted</c> sets the flag it names.
    /// </summary>
    public short ObjectFlag = -1;
}

/// <summary>
/// World services the partition-4 routines use: the actor index lookup and the engine's sine and cosine.
/// </summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// The actor lookup helper as a table index, the form the task launchers test: the highest index from count-1 down
    /// to 1 whose <see cref="FieldActor.Id"/> equals <paramref name="id"/>, otherwise 0, which the launchers read as
    /// "no such actor" (the helper never checks index 0). Established from the helper's code (the user's allowed last
    /// resort); <see cref="Actor(int)"/> is the same search returning the entry.
    /// </summary>
    public int ActorIndex(int id)
    {
        for (int index = Actors.Count - 1; index > 0; index--)
            if (Actors[index].Id == id) return index;
        return 0;
    }

    /// <summary>
    /// Service-table entry 0x04: the sine of a 4096-to-the-turn angle in 4096ths (1.0 = 4096). Computed exactly and
    /// rounded; the retail table's own rounding is not reproduced.
    /// </summary>
    public static int Sine(int angle) => (int)Math.Round(Math.Sin((angle & 4095) * Math.PI / 2048) * 4096);

    /// <summary>Service-table entry 0x08: the cosine counterpart of <see cref="Sine"/>.</summary>
    public static int Cosine(int angle) => (int)Math.Round(Math.Cos((angle & 4095) * Math.PI / 2048) * 4096);

    /// <summary>
    /// The PS1 C division the routines compile to (<c>x / 4096</c> as an arithmetic shift after adding 4095 to a negative
    /// value): rounds towards zero.
    /// </summary>
    private static int Fixed(long product) => (int)(product / 4096);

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

    /// <summary>Render block +0x15136: set to 2 by <see cref="PlaceRenderPoints"/>. Meaning not established.</summary>
    public byte RenderMode = 0;

    /// <summary>Render block +0x17D and +0x17E: cleared by <see cref="PlaceRenderPoints"/>. Meaning not established.</summary>
    public byte RenderByte17D, RenderByte17E;

    /// <summary>
    /// light_setup(model, y1, angle1, radius1, y2, angle2, radius2) (C0035, 77 sites): point A becomes the anchor plus
    /// (radius1 * sin(angle1), -, radius1 * cos(angle1)) / 4096 at height y1, point B the same with the second triple;
    /// a model of 8 or more turns both angles by half a turn. Sets <see cref="RenderMode"/> to 2 and clears the two
    /// bytes. Returns point A's z before it is stored as 16 bits (the routine's v0), which goes to the result
    /// register. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public int PlaceRenderPoints(int model, int y1, int angle1, int radius1, int y2, int angle2, int radius2)
    {
        if (model < 0 || model >= RenderAnchors) throw new InvalidOperationException($"render model {model} is outside 0..{RenderAnchors - 1}");
        int x = RenderAnchorX[model], z = RenderAnchorZ[model];
        RenderMode = 2; RenderByte17D = 0; RenderByte17E = 0;
        if (model >= 8) { angle1 += 2048; angle2 += 2048; }
        RenderPointBX = (short)(x + Fixed((long)radius2 * Sine(angle2)));
        RenderPointBY = (short)y2;
        RenderPointBZ = (short)(z + Fixed((long)radius2 * Cosine(angle2)));
        RenderPointAX = (short)(x + Fixed((long)radius1 * Sine(angle1)));
        RenderPointAY = (short)y1;
        int az = z + Fixed((long)radius1 * Cosine(angle1));
        RenderPointAZ = (short)az;
        return az;
    }
    /// <summary>
    /// A halfword of the block the field state (G+0x818) points to at +0x78, at +0x27D4: a pending mark that
    /// <see cref="TakePending"/> consumes. Who sets it is not established.
    /// </summary>
    public short FieldPending;

    /// <summary>
    /// test_clear_pending() (C0025, 16 sites in 16 slots): 1 when <see cref="FieldPending"/> is set, clearing it;
    /// otherwise 0. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public int TakePending()
    {
        if (FieldPending == 0) return 0;
        FieldPending = 0;
        return 1;
    }

    /// <summary>
    /// Field state (G+0x818) halfwords +0x5E, +0x64, +0x66, +0x68, +0x6A and byte +0x6C, written by C0151. Their meaning
    /// is not established; the values (1, a copy of +0x5E, 4096, 8, 0) look like a mode, a start value, a 1.0 scale and a
    /// step.
    /// </summary>
    public short FieldState5E, FieldState64, FieldState66, FieldState68 = 0, FieldState6A;
    public byte FieldState6C;

    /// <summary>C0151() (slot 3, 12 sites): +0x64 = 1, +0x66 = +0x5E, +0x68 = 4096, +0x6A = 8, +0x6C = 0. Established from the routine's code.</summary>
    public void StartFieldState64()
    {
        FieldState64 = 1; FieldState66 = FieldState5E; FieldState68 = 4096; FieldState6A = 8; FieldState6C = 0;
    }
    /// <summary>Field state (G+0x818) byte +0x00, which C0208 copies into an actor's bytes +0x20 and +0x21. Meaning not established.</summary>
    public byte FieldState00;
}

public sealed partial class FieldActor
{
    /// <summary>Entry bytes +0x20 and +0x21: set from <see cref="FieldWorld.FieldState00"/> by C0208. Meaning not established.</summary>
    public byte Entry20, Entry21;
    /// <summary>
    /// Entry bytes +0x24, +0x25, +0x26 (signed): an offset in map units that C0226 sets and the C0073 launcher adds to
    /// the actor's position (shifted left by 8) as the origin of its effect. Meaning beyond that not established.
    /// </summary>
    public sbyte OffsetX, OffsetY, OffsetZ;
    /// <summary>Entry +0x4A (s16) and byte +0x49: set to 5 and 0 by C0297 of slot 47. Meaning not established.</summary>
    public short Entry4A;
    public byte Entry49;
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// G+0xA1 + 0x7C·i: one byte of each 124-byte record of the game-state block, which C0341 swaps (8 records with
    /// headroom; the scripts pass 1 and 2). What the records are (character records seem likely) is not established.
    /// </summary>
    public readonly byte[] RecordByteA1 = new byte[8];

    /// <summary>The address of the game-state block G (service-table entry 0x18), which C0288 can return.</summary>
    public const int GameStateAddress = unchecked((int)0x8011A6F0);
    /// <summary>
    /// Service-table entry 0x5C: the angle of (x, y) in 4096ths of a turn, -2048..2048. Computed exactly and rounded; the
    /// retail approximation is not reproduced.
    /// </summary>
    public static int Atan2(int y, int x) => (int)Math.Round(Math.Atan2(y, x) * 2048 / Math.PI);
}
