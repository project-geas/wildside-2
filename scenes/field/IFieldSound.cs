// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>The sound driver's seam (opcodes 0x1C, 0x1D, 0x22 and the wait 0x0E -18).</summary>
public interface IFieldSound
{
    /// <summary>Opcode 0x1C: <c>sound | options &lt;&lt; 16</c> to the sound driver.</summary>
    void PlaySound(int sound, int options);

    /// <summary>Opcode 0x1D: a 24-bit music command.</summary>
    void ControlMusic(int command);

    /// <summary>Opcode 0x22: loads the two sound entries.</summary>
    void Load(in SoundSets sets);

    /// <summary>True once the entries <see cref="Load"/> asked for are ready.</summary>
    bool Loaded { get; }

    /// <summary>True while the driver is in its sequence state short of step 4 (opcode 0x0E -18 waits).</summary>
    bool SequenceRunning { get; }
}
