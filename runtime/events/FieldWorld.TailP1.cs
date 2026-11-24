// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Actor members that the partition-1 native routines and task handlers (<c>natives/EventCompiler.TailP1.cs</c>,
/// <c>FieldOverlay.TailP1.cs</c>) read and write. Established from those routines' code (the user's allowed last
/// resort); offsets are the 92-byte entry's own, or those of the blocks it points to (+0x00 the object, +0x08 the model).
/// </summary>
public sealed partial class FieldActor
{
    /// <summary>
    /// Object +0x09: a second actor id next to <see cref="Id"/> (+0x0A). The fade task looks it up as an actor and fades
    /// that actor's model colour together with this one's, so it names a companion actor (a shadow or a part, for
    /// example); which one is not established.
    /// </summary>
    public byte CompanionId;

    /// <summary>
    /// Model +0x04, +0x05, +0x06: a colour the fade task ramps from 128 to 0, and model +0x07, which it sets to 0x21
    /// (33) on every frame of the fade. The layout is that of a GPU primitive's colour and command bytes; how the
    /// field scene uses them is not established.
    /// </summary>
    public byte ShadeRed, ShadeGreen, ShadeBlue, ShadeCode;

    /// <summary>Entry +0x1E (s16): cleared by the fade task when an actor's fade ends. Its meaning is not established.</summary>
    public short Word1E;

    /// <summary>Entry +0x49 (byte) and +0x4A (s16): cleared by slot 30's palette task launcher for actor 77. Meaning not established.</summary>
    public byte Byte49;
    /// <inheritdoc cref="Byte49"/>
    public short Word4A;
}

public sealed partial class FieldWorld
{
    /// <summary>
    /// The halfword at +0x06 of the block service-table entry 0x9C points to. Slot 10's and slot 49's pulse task swings
    /// it between 128 and 255 (128 + 127·|sin|) and its launcher puts it back to 128 when it stops the task, so 128 is
    /// its resting value. What it controls is not established.
    /// </summary>
    public short Level9C;

    /// <summary>
    /// Halfword +0x5E of the field-state block (G+0x818). field_word_5e returns it; slot 23 +0x03ED7 stores it in var[4]
    /// and turns it into a yaw as (256·var[4]) mod 2048, so it reads as an eighth-of-a-turn direction. Nothing in the
    /// event routines writes it; its owner is the field code, and its meaning is not established.
    /// </summary>
    public short FieldWord5E;
}
