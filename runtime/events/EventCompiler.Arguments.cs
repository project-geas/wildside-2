// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Argument frames and message parameters, both pushed by 0x0F into <see cref="FieldWorld.Arguments"/>.
/// </summary>
/// <remarks>
/// <para><b>Subroutine frames.</b> All 1,455 frames in the retail scripts have the shape <c>0x10, 0x0F E (1 to 4
/// times), 0x01 address, 0x11</c>; the callee reads the pushed values with expression leaf 0x16 (see the expression
/// remarks for their order).</para>
/// <para><b>Message parameters.</b> 0x0F outside a frame occurs in 119 runs of 1 to 3 pushes, and every run is
/// directly followed by a 0x06 message whose text holds exactly as many value codes (0x01 string, 0x02 number):
/// slot 0 +0x0B97 pushes var[0] before "\x02 Gella acquired."; slot 1 +0x3B04 pushes three values for a message with
/// three codes. Such a run is an implicit frame that the next message consumes through
/// <see cref="MessageParameters"/>; anything else following it is rejected.</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>0x10: opens an argument frame on top of the current one.</summary>
    [EventOpcode(0x10, "frame.open")]
    private void OpenArguments()
    {
        if (_site.Open != null) throw Fail(EventFault.BadOperand, "an argument frame is already open");
        _next = Follow(_pc) with { Open = new OpenFrame(ArgumentTop, 0, Message: false) };
    }

    /// <summary>0x0F E: evaluates E and pushes it onto the open frame, or starts a run of message parameters.</summary>
    [EventOpcode(0x0F, "frame.push")]
    private void PushArgument()
    {
        var open = _site.Open ?? new OpenFrame(ArgumentTop, 0, Message: true);
        var value = Expression().Evaluate;
        int slot = open.Base + open.Count;
        if (slot >= ArgumentCapacity) throw Fail(EventFault.BadOperand, $"argument frames hold more than {ArgumentCapacity} values");
        Effect(world => world.Arguments[slot] = value(world));
        _next = Follow(_pc) with { Open = open with { Count = open.Count + 1 } };
    }

    /// <summary>0x11: closes the open argument frame.</summary>
    [EventOpcode(0x11, "frame.close")]
    private void CloseArguments()
    {
        if (_site.Open is not { Message: false }) throw Fail(EventFault.BadOperand, "0x11 closes no argument frame");
        _next = Follow(_pc) with { Open = null };
    }

    /// <summary>The first free place in <see cref="FieldWorld.Arguments"/> above the current subroutine's frame.</summary>
    private int ArgumentTop => _site.Context is { } context ? context.ArgumentBase + context.ArgumentCount : 0;

    /// <summary>
    /// For a 0x06 message: the place and number of the message parameters pushed just before it (none when it has
    /// none), which the message consumes.
    /// </summary>
    private (int Base, int Count) MessageParameters()
    {
        if (_site.Open is not { Message: true } parameters) return (ArgumentTop, 0);
        _next = Follow(_pc) with { Open = null };
        return (parameters.Base, parameters.Count);
    }
}
