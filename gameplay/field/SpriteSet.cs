// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// One step of a sprite sequence: show <see cref="Frame"/> for <see cref="Ticks"/> game frames, or for good when
/// <see cref="Holds"/>. The field draws at 30 Hz (the retail picture changes on every second 60 Hz field), and the
/// footage of Ashley running holds each pose for 2 or 4 of those frames, as her run sequences' keys say.
/// </summary>
public readonly record struct SpriteKey(ushort Duration, ushort Frame)
{
    /// <summary>Bit 15 of the duration: the sequence stops on this key (84 of Ashley's 583 keys; every one of them is
    /// a sequence's last key).</summary>
    public bool Holds => (Duration & 0x8000) != 0;
    /// <summary>The game frames the key lasts when it does not hold (2, 4, 6, 8, 12 or 100 in Ashley's set).</summary>
    public int Ticks => Math.Max(1, Duration & 0x7FFF);
    /// <summary>Frame 0xFFFF draws nothing for the key's time.</summary>
    public bool Blank => Frame == 0xFFFF;
}

/// <summary>A sequence: <see cref="KeyCount"/> keys from <see cref="FirstKey"/>.</summary>
public readonly record struct SpriteSequence(int KeyCount, int FirstKey);

/// <summary>A frame: <see cref="PartCount"/> parts from <see cref="FirstPart"/>; the first part is drawn on top.</summary>
public readonly record struct SpriteFrame(int PartCount, int FirstPart);

/// <summary>
/// One textured quad of a frame, 16 bytes: u8 u, u8 v, u16 clut, u8 width, u8 height, u16 source, then four corners
/// (s8 x, s8 y) relative to the actor's foot point, in the order top-left, top-right, bottom-left, bottom-right of
/// the texture. Mirrored poses swap the corners' x (the data holds them mirrored; nothing is flipped at draw time).
/// </summary>
/// <remarks>
/// What <see cref="Source"/> and <see cref="Clut"/> mean depends on where the set's pixels are:
/// <list type="bullet">
/// <item>Sets drawn from video memory (the room's banks 0–4 and the character file's shared sets): <see cref="Source"/>
/// is a GPU texture page word, <see cref="Clut"/> a GPU colour-table word and <see cref="U"/>, <see cref="V"/> the
/// texel origin; <see cref="FieldVram"/> draws them.</item>
/// <item>A character's own set (<see cref="CharacterRecord.Character"/>): its pixels are cels in the record. The low 12
/// bits of <see cref="Source"/> are the cel index (the executable masks the word with 0xFFF before it copies the cel to
/// video memory); bits 12 and 13 are flags whose effect is not established. The clut word's low six bits pick one of
/// the record's 16 palettes (<see cref="CharacterRecord.Palettes"/>); see <see cref="CharacterRecord"/> for the rest.</item>
/// </list>
/// </remarks>
public sealed record SpritePart(byte U, byte V, ushort Clut, byte Width, byte Height, ushort Source, sbyte[] Corners)
{
    public const int Size = 16;

    /// <summary>Corner <paramref name="corner"/> (0 top-left, 1 top-right, 2 bottom-left, 3 bottom-right of the texture).</summary>
    public (int X, int Y) Corner(int corner) => (Corners[2 * corner], Corners[2 * corner + 1]);

    /// <summary>The cel a character part shows.</summary>
    public int Cel => Source & 0xFFF;

    /// <summary>
    /// A part drawn from video memory is semi-transparent when bit 15 of its clut word is set (the GPU's colour-table
    /// word has only 15 bits): its texels with bit 15 blend by <see cref="BlendRule"/>, the others are opaque, as the GPU
    /// draws a semi-transparent textured primitive. Established on the ruins' brazier flames (the room bank 0's sequence
    /// 5, clut 0xFA86, page word 0x2F: rule 1, additive), whose texels but the outline have bit 15 and which the footage
    /// shows lighter than their pictures where they overlap the lit wall (longplay 281–290 s).
    /// </summary>
    public bool SemiTransparent => (Clut & 0x8000) != 0;

    /// <summary>The page word's blend rule (bits 5–6): 0 (B + F) / 2, 1 B + F, 2 B − F, 3 B + F / 4.</summary>
    public int BlendRule => Source >> 5 & 3;
}

/// <summary>
/// A set of sprite sequences, the format the field's actor motions are kept in (the room's motion banks and the
/// character file's sets). Established by data inspection: four u32 words (0, then the offsets of the keys, the frames
/// and the parts, relative to the end of these 16 bytes), then the sequences (u16 key count, u16 first key), the keys
/// (u16 duration, u16 frame), the frames (u16 part count, u16 first part) and the 16-byte parts. A motion number's
/// sequence (<see cref="ActorMotionBanks"/>) is an index into <see cref="Sequences"/>.
/// </summary>
public sealed class SpriteSet
{
    public IReadOnlyList<SpriteSequence> Sequences { get; }
    public IReadOnlyList<SpriteKey> Keys { get; }
    public IReadOnlyList<SpriteFrame> Frames { get; }
    public IReadOnlyList<SpritePart> Parts { get; }

    private SpriteSet(SpriteSequence[] sequences, SpriteKey[] keys, SpriteFrame[] frames, SpritePart[] parts)
    {
        Sequences = sequences; Keys = keys; Frames = frames; Parts = parts;
    }

    /// <summary>True when <paramref name="data"/> holds a set at <paramref name="offset"/>: the header's leading zero
    /// and three ascending, word-aligned offsets inside <paramref name="length"/>.</summary>
    public static bool IsSet(ReadOnlySpan<byte> data, int offset, int length)
    {
        if (length < 16 || offset < 0 || offset + 16 > data.Length) return false;
        uint zero = BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
        uint keys = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 4)..]);
        uint frames = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 8)..]);
        uint parts = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 12)..]);
        return zero == 0 && keys > 0 && keys <= frames && frames <= parts && parts + 16 < (uint)length && ((keys | frames | parts) & 3) == 0;
    }

    /// <summary>
    /// Decodes the set at <paramref name="offset"/>, which may not reach past <paramref name="length"/> bytes. The
    /// parts run to the last one a frame uses (the character file's last set is followed by unrelated bytes).
    /// </summary>
    public static SpriteSet Decode(ReadOnlySpan<byte> data, int offset, int length)
    {
        if (!IsSet(data, offset, length)) throw new InvalidDataException($"No sprite set at 0x{offset:X}.");
        int body = offset + 16, limit = offset + Math.Min(length, data.Length - offset);
        int keysAt = body + BinaryPrimitives.ReadInt32LittleEndian(data[(offset + 4)..]);
        int framesAt = body + BinaryPrimitives.ReadInt32LittleEndian(data[(offset + 8)..]);
        int partsAt = body + BinaryPrimitives.ReadInt32LittleEndian(data[(offset + 12)..]);
        var sequences = new SpriteSequence[(keysAt - body) / 4];
        for (int i = 0; i < sequences.Length; i++)
            sequences[i] = new(BinaryPrimitives.ReadUInt16LittleEndian(data[(body + 4 * i)..]), BinaryPrimitives.ReadUInt16LittleEndian(data[(body + 4 * i + 2)..]));
        var keys = new SpriteKey[(framesAt - keysAt) / 4];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = new(BinaryPrimitives.ReadUInt16LittleEndian(data[(keysAt + 4 * i)..]), BinaryPrimitives.ReadUInt16LittleEndian(data[(keysAt + 4 * i + 2)..]));
        var frames = new SpriteFrame[(partsAt - framesAt) / 4];
        int partCount = 0;
        for (int i = 0; i < frames.Length; i++)
        {
            frames[i] = new(BinaryPrimitives.ReadUInt16LittleEndian(data[(framesAt + 4 * i)..]), BinaryPrimitives.ReadUInt16LittleEndian(data[(framesAt + 4 * i + 2)..]));
            partCount = Math.Max(partCount, frames[i].FirstPart + frames[i].PartCount);
        }
        if (partsAt + partCount * SpritePart.Size > limit)
            throw new InvalidDataException($"The sprite set at 0x{offset:X} uses {partCount} parts, past its end.");
        var parts = new SpritePart[partCount];
        for (int i = 0; i < partCount; i++)
        {
            var record = data.Slice(partsAt + SpritePart.Size * i, SpritePart.Size);
            var corners = new sbyte[8];
            for (int c = 0; c < 8; c++) corners[c] = (sbyte)record[8 + c];
            parts[i] = new SpritePart(record[0], record[1], BinaryPrimitives.ReadUInt16LittleEndian(record[2..]), record[4], record[5],
                BinaryPrimitives.ReadUInt16LittleEndian(record[6..]), corners);
        }
        foreach (var sequence in sequences)
            if (sequence.KeyCount == 0 || sequence.FirstKey + sequence.KeyCount > keys.Length)
                throw new InvalidDataException($"A sequence of the sprite set at 0x{offset:X} names keys past its {keys.Length}.");
        foreach (var key in keys)
            if (!key.Blank && key.Frame >= frames.Length)
                throw new InvalidDataException($"A key of the sprite set at 0x{offset:X} names frame {key.Frame} of {frames.Length}.");
        return new SpriteSet(sequences, keys, frames, parts);
    }
}
