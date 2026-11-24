// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Sound effects (0x1C) and music (0x1D). Established from the game's code: both handlers combine their operands into
/// one 24-bit value <c>u16 | u8 &lt;&lt; 16</c> and pass it to the sound driver, and neither blocks. No retail script
/// uses the 0x2000 and 0x4000 bits of 0x1D; they are compiled from the handler's rules.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>0x1C u16 sound, u8 options: plays a sound effect.</summary>
    [EventOpcode(0x1C, "sound")]
    private void Sound()
    {
        int sound = U16(), options = U8();
        Emit(new Instruction(_ => new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.PlaySound(sound, options))));
    }

    /// <summary>
    /// 0x1D u16, u8: a music command <c>c = u16 | u8 &lt;&lt; 16</c>. Bit 0x2000 only remembers the current music
    /// (<see cref="FieldWorld.RememberedMusic"/>). Otherwise bit 0x4000 replaces the whole command by the remembered
    /// one; then a command whose low byte is not 0xFF goes to the music driver, and a command with none of the bits
    /// 0xF3FF00 becomes the current music (-1 when its low byte is 0xFF).
    /// </summary>
    [EventOpcode(0x1D, "music")]
    private void Music()
    {
        int command = U16() | U8() << 16;
        if ((command & 0x2000) != 0)
        {
            Effect(world => world.RememberedMusic = world.Music);
            return;
        }
        bool recall = (command & 0x4000) != 0;
        Emit(new Instruction(world =>
        {
            int sent = recall ? world.RememberedMusic : command;
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if ((sent & 0xFF) != 0xFF) stage.ControlMusic(sent);
            });
        }));
        Effect(world =>
        {
            int sent = recall ? world.RememberedMusic : command;
            if ((sent & 0xF3FF00) == 0) world.Music = (sent & 0xFF) == 0xFF ? -1 : sent;
        });
    }
}
