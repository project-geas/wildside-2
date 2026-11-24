// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>Screen presentation: fades and the field tint (0x15), tile animations (0x21) and screen regions (0x26).</summary>
/// <remarks>
/// <para><b>How these were established.</b> Data inspection fixed the operand layouts and the reading of the values;
/// the retail statement handlers (table at EXE 0x800EB920, read as the user's allowed last resort) settled what each
/// field does. None of these opcodes makes the script wait: each handler returns "continue at once" or "continue next
/// frame"; a fade is waited for by the 0x0E wait that follows it.</para>
/// </remarks>
public sealed partial class EventCompiler
{
    /// <summary>
    /// 0x15 selector …: a screen colour effect. Selector 0xFF, then RGB, RGB, u8 blend, u8 step: a full-screen fade
    /// (<see cref="ScreenFade"/>). Selector 0xF4, then RGB, u16 hold, u8 step: the field tint (<see cref="FieldTint"/>).
    /// </summary>
    /// <remarks>
    /// <para><b>Data</b> (1,289 sites): <c>FF 000000 FFFFFF 02 10</c> before a room change and <c>FF FFFFFF 000000 02 08</c>
    /// after one, <c>FF 000000 FFFFFF 01 xx</c> where the picture turns white (the Millennium Puzzle, footage 3666.0),
    /// <c>FF 000000 000000 00 00</c> clears; the blend byte is 0, 1, 2, 0x81 or 0x82 (53 sites). The F4 form uses 0x80 grey as neutral: it is set to
    /// 0x00 or 0x40 around narration (slot 27 +0x4E1C "Inside the …", restored with 0x80 after the 0x04 message close).</para>
    /// <para><b>Code</b>: the first colour is the overlay's start, the second its end, the step is added to every channel
    /// each frame until it reaches the end (0 removes the overlay), and the blend byte's low 7 bits are the semi-transparency rule; bit 7 makes the draw
    /// routine link the overlay into its second drawing list.
    /// For F4 the step is per frame, a hold of 0 applies the colour at once, a positive hold counts frames down and then
    /// returns the target to 0x80, and a negative hold (0xFFFF) keeps it. Other selectors never occur and are rejected
    /// (the retail handler reads no operands for them).</para>
    /// <para><b>Footage</b>: slot 70 calls shared fade subroutines with steps 0x20, 0x10, 0x08 and 0x04 (8 to 64
    /// frames), the range of the measured fades of its scenes (5 to 109 frames, measured as brightness ramps, which the
    /// camera moving during a fade stretches); a per-fade match is not established.</para>
    /// </remarks>
    [EventOpcode(0x15, "screen.color")]
    private void ScreenColorEffect()
    {
        byte selector = U8();
        if (selector == 0xFF)
        {
            var from = new ScreenColor(U8(), U8(), U8());
            var to = new ScreenColor(U8(), U8(), U8());
            byte blend = U8();
            if ((blend & 0x7F) > (byte)ScreenBlend.AddQuarter) throw Fail(EventFault.BadOperand, $"unknown fade blend 0x{blend:X2}");
            var fade = new ScreenFade(from, to, (ScreenBlend)(blend & 0x7F), U8(), SecondLayer: (blend & 0x80) != 0);
            Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.Fade(fade))));
            return;
        }
        if (selector == 0xF4)
        {
            var target = new ScreenColor(U8(), U8(), U8());
            var tint = new FieldTint(target, S16(), U8());
            Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.Tint(tint))));
            return;
        }
        throw Fail(EventFault.BadOperand, $"unknown 0x15 selector 0x{selector:X2}");
    }

    /// <summary>
    /// 0x21 u8 index, u8 running: background tile animation <c>index</c> stops (running 0) or runs again (non-zero).
    /// </summary>
    /// <remarks>
    /// <b>Code</b>: the handler sets (0) or clears (non-zero) the "stopped" bit of record <c>index</c> of the room's
    /// tile-animation table, whose per-frame update writes successive tile numbers into the background map and skips
    /// stopped records. <b>Data</b>: 7 sites, all with running 0 (<c>21 00 00</c>, <c>21 01 00</c>); slot 76 stops
    /// animation 1 four times next to scenery changes.
    /// </remarks>
    [EventOpcode(0x21, "tile.animation")]
    private void TileAnimationSwitch()
    {
        var animation = new TileAnimation(U8(), U8() != 0);
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.SetTileAnimation(animation))));
    }

    /// <summary>
    /// 0x26 4×s16 source, 4×s16 destination, s16 mode: holds a region of the picture and shows it elsewhere
    /// (<see cref="ScreenCapture"/>); a negative mode ends the effect. The script continues on the next frame.
    /// </summary>
    /// <remarks>
    /// <b>Data</b>: only slot 24 (Brad's flashbacks) uses it, eight times: <c>(0,0,106,224)</c>, <c>(214,0,106,224)</c>
    /// and <c>(0,0,320,224)</c> with mode 1, each followed by a 32-frame wait, then an all-zero record with mode -1.
    /// <b>Code</b>: the handler copies both rectangles and the mode into the effect's state and raises the effect's two
    /// display bits; mode -1 clears them. What the effect draws is not established from the footage yet.
    /// </remarks>
    [EventOpcode(0x26, "screen.capture")]
    private void ScreenRegion()
    {
        var source = new ScreenRect(S16(), S16(), S16(), S16());
        var destination = new ScreenRect(S16(), S16(), S16(), S16());
        int mode = S16();
        if (mode < 0) Emit(new Instruction(_ => new EventCommand(static (IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.StopScreenCapture())));
        else
        {
            var capture = new ScreenCapture(source, destination, mode);
            Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.CaptureScreen(capture))));
        }
        Emit(new Instruction(FlowOperation.Delay, 1));
    }
}
