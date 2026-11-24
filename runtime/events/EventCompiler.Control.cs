// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>Control flow: end and return, subroutine calls, jumps, conditionals and loops.</summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x00: ends the script, or returns from the current subroutine. Evidence: every subroutine body ends in 0x00, and
    /// a caller reads the result register its callee set just before it (slot 2 +0x0A5F).
    /// </summary>
    [EventOpcode(0x00, "end")]
    private void EndOrReturn()
    {
        if (_site.Context is not { } callee) { End(); return; }
        Goto(Follow(callee.CallOffset, callee.ReturnOffset, callee.Caller, callee.ReturnOpen, leavesLoop: false));
    }

    /// <summary>
    /// 0x01 u16: calls the subroutine at the address; 0x00 returns to the next instruction. Inside an argument frame
    /// (0x10 .. 0x11) the callee sees the frame's arguments; otherwise it shares its caller's. See <see cref="CallContext"/>
    /// for why calls are inlined.
    /// </summary>
    [EventOpcode(0x01, "gosub")]
    private void Gosub()
    {
        int target = Target();
        var caller = _site.Context;
        int depth = (caller?.Depth ?? 0) + 1;
        if (depth > MaximumCallDepth) throw Fail(EventFault.BadTarget, $"subroutine calls nest deeper than {MaximumCallDepth}");
        for (var frame = caller; frame != null; frame = frame.Caller)
            if (frame.Target == target) throw Fail(EventFault.BadTarget, $"the subroutine at +0x{target:X5} calls itself");
        if (_site.Open is { Message: true }) throw Fail(EventFault.BadOperand, "a call between message parameters and their message");
        var (argumentBase, argumentCount) = _site.Open is { } open ? (open.Base, open.Count) : (caller?.ArgumentBase ?? 0, caller?.ArgumentCount ?? 0);
        var callee = new CallContext(caller, target, _at, _pc, _site.Open, argumentBase, argumentCount, depth);
        Goto(new Site(target, callee, null));
    }

    /// <summary>0x09 u16: continues at the address.</summary>
    [EventOpcode(0x09, "goto")]
    private void Jump() => Goto(Follow(Target()));

    /// <summary>0x0A u16: leaves the innermost 0x0C loop; the address is always that loop's exit.</summary>
    [EventOpcode(0x0A, "break")]
    private void Break()
    {
        int exit = Target();
        if (InnermostLoop(_at) is not { } loop) throw Fail(EventFault.BadTarget, "0x0A is not inside a 0x0C loop");
        if (loop.Exit != exit) throw Fail(EventFault.BadTarget, $"0x0A leaves to +0x{exit:X5}, not to its loop's exit +0x{loop.Exit:X5}");
        Goto(Follow(exit, leavesLoop: true));
    }

    /// <summary>0x0B E u16: continues at the address when E is zero.</summary>
    [EventOpcode(0x0B, "if")]
    private void IfNot()
    {
        var condition = Expression().Evaluate;
        int target = Target();
        Branch(condition, Follow(target));
    }

    /// <summary>
    /// 0x0C E u16: while E is non-zero runs the body that follows up to the address, then tests again; when E is zero
    /// continues at the address. See the class remarks for the evidence.
    /// </summary>
    [EventOpcode(0x0C, "while")]
    private void While()
    {
        var condition = Expression().Evaluate;
        int exit = Target();
        RegisterLoop(exit);
        Branch(condition, Follow(exit));
    }
}
