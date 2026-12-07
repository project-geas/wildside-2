// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Events;

/// <summary>What a message window is anchored to (the first s16 operand of opcode 0x03).</summary>
public enum MessageAnchorKind : byte
{
    /// <summary>-9: no actor. The window has the stage's default place, or the rectangle of mode 3.</summary>
    Screen,
    /// <summary>-1: the actor whose script is running (the program presenting the message; see the receipt's slot).</summary>
    Self,
    /// <summary>0 and above: the actor with that index in the field's actor table.</summary>
    Actor,
}

/// <summary>Window style bits of opcode 0x03 mode 3. Only these four bits occur (values 1, 2, 18 and 34).</summary>
[Flags]
public enum MessageWindowStyle : ushort
{
    None = 0,
    /// <summary>Bit 0: the text is drawn with no window. Footage: Lilka's "Oh, boy" (slot 1 +0x291B after +0x290D), Brad's sepia flashbacks (slot 24 +0x2AC4 after +0x2AB6).</summary>
    Borderless = 0x01,
    /// <summary>Bit 1: the window appears and goes without the outline animation. Footage: the item-get banner and the tutorial box (slot 23 +0x1FBA after a call to +0x0D82).</summary>
    Instant = 0x02,
    /// <summary>Bit 4 (always with bit 1): a black window instead of the marble one. Footage: Lilka's sister at the top of the screen (slot 25, after a call to +0x161D).</summary>
    Dark = 0x10,
    /// <summary>Bit 5 (always with bit 1, 55 uses): its effect is not established.</summary>
    Bit5 = 0x20,
}

/// <summary>
/// A window rectangle (mode 3), on the picture's 224 lines: bottom (20,152,280,64), top (20,24,280,64), middle
/// (20,94,280,64), banner (8,12,304,28). The window it opens is the field's message window's
/// <c>WindowFor</c> (scenes/field/MessageWindow.cs), which widens the rectangle by 10 and shows it on the 240 lines.
/// </summary>
public readonly record struct MessageRectangle(short X, short Y, short Width, short Height);

/// <summary>
/// Where the next message window opens (opcode 0x03), kept in <see cref="FieldWorld.MessagePlacement"/> until the
/// next 0x03. <see cref="OffsetX"/>..<see cref="OffsetZ"/> (mode 4) displace the anchor actor's point in world units.
/// </summary>
public readonly record struct MessagePlacement(MessageAnchorKind Anchor, short Actor, short OffsetX, short OffsetY, short OffsetZ,
    MessageRectangle? Rectangle, MessageWindowStyle Style)
{
    /// <summary>Before any 0x03: the screen anchor with the stage's default window.</summary>
    public static readonly MessagePlacement Default = new(MessageAnchorKind.Screen, -9, 0, 0, 0, null, MessageWindowStyle.None);
}

/// <summary>
/// One message as the stage shows it (opcode 0x06): where its window opens when none is open, and its decoded text
/// with parameters and menu options already resolved.
/// </summary>
/// <remarks>
/// The timing constants are measured in the reference footage over 109 dialogue boxes (60 Hz frames).
/// </remarks>
public sealed record FieldMessage(MessagePlacement Placement, MessageText Text)
{
    /// <summary>The outline grows from the anchor's screen point to the full window in 18–21 frames (20 in 63 of 109 boxes).</summary>
    public const int OpenFrames = 20;
    /// <summary>The first page's text appears this many frames after the window's fill.</summary>
    public const int FirstPageDelay = 6;
    /// <summary>
    /// An <see cref="MessageWindowStyle.Instant"/> window and its first page's first line appear together, one game frame
    /// (two of these frames) after the opcode. Footage: the item-get banner "Mini Carrot acquired." (longplay 365.3 s)
    /// shows its fill and text in the same frame, and the ledge lesson's box (slot 23 +0x01FBA, 494.5 s) appears with its
    /// first line one game frame after the frame in which the lesson's camera (set just before it in the same tick) took effect.
    /// </summary>
    public const int InstantDelay = 2;
    /// <summary>
    /// An <see cref="MessageWindowStyle.Instant"/> window goes at once at its last button, and its 0x04 completes this
    /// many frames later (a normal window's <c>CloseFrames</c> + <c>ReleaseFrames</c> make 36). Footage: after the ledge
    /// lesson's last page (longplay 505.8 s) the camera that slot 23 +0x03F55 restores two ticks after the close (the
    /// script's 0x0E 2 and the next tick) is back 4 game frames after the box went (±1, the footage's 30 Hz).
    /// </summary>
    public const int InstantReleaseFrames = 4;
    /// <summary>A page is not typed per character: its lines appear this many frames apart (1 line at once, 3 lines complete at 12).</summary>
    public const int LineInterval = 6;
    /// <summary>After the button at a <see cref="MessagePageAdvance.Button"/> break the next page appears this many frames later (51 of 55).</summary>
    public const int PageAdvanceDelay = 10;
    /// <summary>The fill disappears and the outline shrinks back over 22–24 frames.</summary>
    public const int CloseFrames = 23;

    /// <summary>
    /// The result effect the stage passes to <see cref="IFlowControl{TWorld}.Complete{TResult}"/> when the player picks
    /// option <c>index</c> (0-based) of a <see cref="MessageEnding.Menu"/> or <see cref="MessageEnding.Choice"/>: the
    /// result register holds the index. Evidence: the scripts test the register only against 0..n-1 after an n-option
    /// message (slot 0 +0x2D54: option 5 of the six-option digit menu leads to the "(Continued)" page).
    /// </summary>
    public static readonly FlowResultEffect<FieldWorld, int> StoreChoice = (FieldWorld world, in int index) => world.Result = index;
}
