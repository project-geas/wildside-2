// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Formats;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Messages and their window: 0x03 places the next window, 0x06 shows a message, 0x04 closes the window.
/// </summary>
/// <remarks>
/// <para>Established by data inspection over every reached instruction of the 120 slots, and timed against the
/// reference footage (see <see cref="FieldMessage"/> for the window's timings and <see cref="MessageText"/> for the
/// text). Name entry is not reached from these opcodes: it is a script subroutine the scripts call after a message
/// (slot 2 +0x207B calls +0x11D9 and then pushes the name's index and default text).</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>
    /// The script variables that hold a <c>18 n</c> menu's option texts, var[25] to var[25 + n - 1], as u16 script
    /// addresses. Evidence: 411 of the 417 reached menus are preceded by <c>var[25 + i] = address</c> for exactly their
    /// n options (slot 0 +0x2D40: six digit options in var[25..30]); the other six (slots 53 and 66) fill them through
    /// a call or an indexed store.
    /// </summary>
    public const int MenuOptionVariable = 25;

    /// <summary>
    /// 0x03 u8 mode, s16 anchor, then by mode: 0 nothing; 3 u16 style and a 4×s16 rectangle; 4 a 3×s16 offset. Sets
    /// where the next message window opens (<see cref="FieldWorld.MessagePlacement"/>).
    /// </summary>
    /// <remarks>
    /// <para>Data: 4,558 of the 4,871 mode-0 uses directly precede a 0x06; the anchor is -9, -1 or an actor index
    /// 0..222, and it is constant per speaker (footage, the truck: Commander 2, Musketeer A 7, Musketeer B 1). The
    /// footage shows each box's outline growing from its speaker's screen position, so the anchor is the actor the
    /// window grows from. -1 occurs in NPC talk scripts (slot 1 +0x16EB, "Memory Service"), so it is the actor whose
    /// script runs; -9 precedes system lines with no speaker ("Can't carry any more money.", slot 2 +0x0A98).</para>
    /// <para>Mode 3 (531 uses) always has anchor -9 and one of 25 rectangles that lie on the picture's 224 lines, with
    /// style 1, 2, 18 or 34 (see <see cref="MessageWindowStyle"/> for the footage of each bit); any other style bit is
    /// rejected. Most mode-3 uses are whole entries of their own (slot 23 +0x0D73: <c>03 03 … ; 00</c>) that scripts
    /// call before a message.</para>
    /// <para>Mode 4 (28 uses) names an actor and three small signed values (slot 39 +0x4008: actor 102, 0, -64, 0),
    /// read as an offset from the actor's point; not confirmed in footage.</para>
    /// </remarks>
    [EventOpcode(0x03, "message.place")]
    private void PlaceMessage()
    {
        byte mode = U8();
        if (mode is not (0 or 3 or 4)) throw Fail(EventFault.BadOperand, $"unknown 0x03 mode {mode}");
        short anchor = S16();
        var kind = anchor switch
        {
            -9 => MessageAnchorKind.Screen,
            -1 => MessageAnchorKind.Self,
            >= 0 => MessageAnchorKind.Actor,
            _ => throw Fail(EventFault.BadOperand, $"unknown message anchor {anchor}"),
        };
        var placement = new MessagePlacement(kind, anchor, 0, 0, 0, null, MessageWindowStyle.None);
        if (mode == 3)
        {
            ushort style = U16();
            const ushort known = (ushort)(MessageWindowStyle.Borderless | MessageWindowStyle.Instant | MessageWindowStyle.Dark | MessageWindowStyle.Bit5);
            if ((style & ~known) != 0) throw Fail(EventFault.BadOperand, $"unknown message window style 0x{style:X4}");
            placement = placement with { Style = (MessageWindowStyle)style, Rectangle = new MessageRectangle(S16(), S16(), S16(), S16()) };
        }
        else if (mode == 4)
        {
            placement = placement with { OffsetX = S16(), OffsetY = S16(), OffsetZ = S16() };
        }
        Effect(world => world.MessagePlacement = placement);
    }

    /// <summary>
    /// 0x04: closes the message window and waits until it has closed (<see cref="IFieldStage.CloseMessage"/>).
    /// </summary>
    /// <remarks>
    /// Data: 6,573 of the 6,795 reached 0x04 directly follow a message, most others follow a jump that joins the
    /// branches of an NPC's lines. It also closes a window a message kept open: slot 1 +0x3043 ends in <c>17</c>, the
    /// script then fades the screen, and its 0x04 comes four instructions later. Footage: the box shrinks over 22–24
    /// frames before the script goes on.
    /// </remarks>
    [EventOpcode(0x04, "message.close")]
    private void CloseMessageWindow() => Emit(new Instruction(_ => CloseCommand));

    private static readonly EventCommand CloseCommand =
        new((IFieldStage stage, FieldWorld world, in PresentationReceipt receipt) => stage.CloseMessage(receipt), OwnsCompletion: true);

    /// <summary>
    /// 0x06 text: shows a message in the window and waits as its ending says (<see cref="IFieldStage.ShowMessage"/>).
    /// The message parameters pushed just before it are drawn by its <c>01</c>/<c>02</c> codes; their number must match.
    /// </summary>
    /// <remarks>
    /// Why the message waits, and for what: after a <c>18 n</c> menu, 159 messages are followed directly by a read or
    /// test of the result register with no 0x04 between (slot 1 +0x4EC3 stores it in var[63] at once), so the message
    /// returns only once the pick is made. The lift's menu (slot 7 +0x02223) is one of them: a 0x04 follows it and then
    /// var[3] = result, and the floor the party is taken to is the option that was picked. Messages ending in <c>17</c> or <c>10</c> are followed by script work and
    /// further messages into the same window, so they return with the window open; a plain message returns at its
    /// last button and its 0x04 (6,084 directly follow) waits for the box to close.
    /// </remarks>
    [EventOpcode(0x06, "message.show")]
    private void ShowMessage()
    {
        var text = Text();
        var (first, count) = MessageParameters();
        MessageText shape;
        try { shape = MessageText.Decode(text.Span); }
        catch (InvalidDataException error) { throw Fail(EventFault.BadOperand, error.Message); }
        if (shape.Arguments.Length != count)
            throw Fail(EventFault.BadOperand, $"the text draws {shape.Arguments.Length} parameters but {count} were pushed");
        EventCommandAction show;
        if (count == 0 && shape.Ending != MessageEnding.Menu)
        {
            show = (IFieldStage stage, FieldWorld world, in PresentationReceipt receipt) =>
                stage.ShowMessage(receipt, new FieldMessage(world.MessagePlacement, shape));
        }
        else
        {
            var slot = Slot;
            int at = _at;
            show = (IFieldStage stage, FieldWorld world, in PresentationReceipt receipt) =>
                stage.ShowMessage(receipt, new FieldMessage(world.MessagePlacement, ResolveMessage(slot, at, text, shape, first, world)));
        }
        var command = new EventCommand(show, OwnsCompletion: true);
        Emit(new Instruction(_ => command));
    }

    /// <summary>Decodes a message with its parameters' values and its menu's option texts, read from the world when it is shown.</summary>
    private static MessageText ResolveMessage(EventSlot slot, int at, ReadOnlyMemory<byte> text, MessageText shape, int first, FieldWorld world)
    {
        var arguments = new MessageArgument[shape.Arguments.Length];
        for (int i = 0; i < arguments.Length; i++)
        {
            int value = world.Arguments[first + i];
            arguments[i] = shape.Arguments[i] == MessageArgumentKind.Number ? new MessageArgument(value, default) : new MessageArgument(value, ScriptText(slot, at, value));
        }
        var options = new ReadOnlyMemory<byte>[shape.Ending == MessageEnding.Menu ? shape.OptionCount : 0];
        for (int i = 0; i < options.Length; i++) options[i] = ScriptText(slot, at, world.Variables[MenuOptionVariable + i]);
        try { return MessageText.Decode(text.Span, arguments, options); }
        catch (InvalidDataException error) { throw new InvalidOperationException($"STGEVT slot {slot.Index} +0x{at:X5}: {error.Message}"); }
    }

    /// <summary>The text at a u16 script address (expression leaf 0x15), up to its terminator, which must lie in the valid script.</summary>
    private static ReadOnlyMemory<byte> ScriptText(EventSlot slot, int at, int address)
    {
        if (address is < 0 or > ushort.MaxValue) throw new InvalidOperationException($"STGEVT slot {slot.Index} +0x{at:X5}: text address {address} is not a u16 script address");
        int start = slot.Offset((ushort)address);
        var bytes = slot.Image.Span[..slot.ValidLength];
        int end = start >= slot.CodeStart && start < bytes.Length ? bytes[start..].IndexOf((byte)0) : -1;
        if (end < 0) throw new InvalidOperationException($"STGEVT slot {slot.Index} +0x{at:X5}: text address {address:X4} names no terminated text in the valid script");
        return slot.Image.Slice(start, end);
    }
}
