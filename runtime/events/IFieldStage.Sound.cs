// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>Sound effects and music (opcodes 0x1C, 0x1D).</summary>
public partial interface IFieldStage
{
    /// <summary>
    /// 0x1C: hands the sound driver the command <c>sound | options &lt;&lt; 16</c>. Retail scripts use sounds 0..62
    /// with options 4 (1,781 uses), 16 (473), 6 (466), 0, 8, 2 and 40. The bits, from the game's sound layer
    /// (<see cref="Runtime.FieldSound.PlaySound"/>): 0x04 the field's effects, 0x10 the slot's other table, neither the
    /// resident effects; 0x02 stops the effect instead; 0x08 concerns the second music.
    /// </summary>
    void PlaySound(int sound, int options);

    /// <summary>
    /// 0x1D: hands the music driver a 24-bit command whose low byte is a track (never 0xFF here) and whose higher bits
    /// select what to do with it (retail: 0x010000 550 uses, 0x040000 345, 0x040001 113, 0x020000 79, 0x001000 28,
    /// 0x440000 11); see <see cref="Runtime.FieldSound.ControlMusic"/> for the bits. 0x2000 and 0x4000 are compiled
    /// and never reach the stage.
    /// </summary>
    void ControlMusic(int command);
}
