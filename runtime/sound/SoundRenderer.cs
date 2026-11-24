// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Godot;
using Wol.Games.Wild2.Sound;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// Renders a <see cref="SpuScore"/> on the shared engine's SPU (the DSP of <c>NativePs1AudioSandbox</c>, used here
/// without running any game code: only its sound RAM and registers are written) into a 44.1 kHz stereo
/// <see cref="AudioStreamWav"/> that the engine's <c>AudioDirector</c> plays. A looping score's stream repeats its
/// loop.
/// </summary>
public static class SoundRenderer
{
    private const int TransferAddress = 0x1A6 / 2, TransferData = 0x1A8 / 2;
    private static readonly StringName SpuWriteMethod = "spu_write", RenderMethod = "render";

    public static AudioStreamWav Render(SpuScore score)
    {
        if (!ClassDB.ClassExists("NativePs1AudioSandbox")) throw new InvalidDataException("The shared engine's SPU is unavailable.");
        using var spu = ClassDB.Instantiate("NativePs1AudioSandbox").AsGodotObject();
        spu.Call(SpuWriteMethod, TransferAddress, score.SampleAddress >> 3);
        for (int at = 0; at + 1 < score.Samples.Length; at += 2) spu.Call(SpuWriteMethod, TransferData, score.Samples[at] | score.Samples[at + 1] << 8);
        var pcm = new byte[checked(score.Frames * 4)];
        long rendered = 0;
        void RenderTo(long frame)
        {
            frame = Math.Min(frame, score.Frames);
            if (frame <= rendered) return;
            byte[] block = spu.Call(RenderMethod, frame - rendered).AsByteArray();
            block.CopyTo(pcm, rendered * 4);
            rendered = frame;
        }
        foreach (var write in score.Writes)
        {
            RenderTo(write.Frame);
            spu.Call(SpuWriteMethod, write.Register / 2, write.Value);
        }
        RenderTo(score.Frames);
        var stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = true, MixRate = SoundDriver.SampleRate, Data = pcm };
        if (score.LoopEnd > score.LoopBegin && score.LoopBegin >= 0)
        {
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            stream.LoopBegin = (int)score.LoopBegin;
            stream.LoopEnd = (int)score.LoopEnd;
        }
        return stream;
    }
}
