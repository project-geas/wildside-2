// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace Wol.Games.Wild2.Field;

/// <summary>
/// The retail default names, as SYS/UTIL.OVR on disc 1 holds them: the eight characters' names (text code <c>05 n</c>,
/// name entry bank 0) and the thirteen names the player may give people met in the story (text code <c>0A n</c>, name
/// entry bank 4), each a zero-terminated ASCII string. A new game starts with these, and the name entry screen's
/// RESET returns to them.
/// </summary>
/// <remarks>
/// Found by data inspection. UTIL.OVR is loaded at <see cref="LoadAddress"/>: at file 0x34D64 a table of 32-bit
/// addresses lists the strings, characters 0..7 first (Ashley, Brad, Lilka, Tim, Kanon, Marivel, Anastasia, Lucied),
/// then people 0..12 (Irving, Altaecia, Marina, Colette, Billy, Tony, Scott, Rassyu, Amy, Kate, Erwin, Terry, Pooka),
/// then three addresses of an empty string. The strings themselves lie in the opposite order before the table (Pooka
/// first, Ashley last, around file 0x29940), and every address resolves with that load address to the start of one, so
/// the table and the load address confirm each other. The order agrees with the scripts and the footage: the name
/// entry for the boy hostage (slot 23 +0x47AA) names person 5 and the footage shows "Tony" offered and kept, which the
/// later lines print as <c>0A 5</c>; slot 2's puppy entry (+0x2087) names person 7, the dog of <c>0A 7</c>; the
/// entries for Musketeer B (slot 70), the escapee (slot 24) and the mysterious girl (slot 1) name characters 0, 1 and
/// 2, offered as "Ashley", "Brad" and "Lilka" in the footage.
/// </remarks>
public sealed class DefaultNames
{
    public const string File = "SYS/UTIL.OVR";
    public const uint LoadAddress = 0x80150000;
    public const int Characters = 8, People = 13;
    private const int Table = 0x34D64;

    /// <summary>The characters' names by character number (0 Ashley, 1 Brad, 2 Lilka, …).</summary>
    public IReadOnlyList<byte[]> CharacterNames { get; }
    /// <summary>The people's names by the number text code 0A gives them (5 the hostage Tony, 7 the dog, …).</summary>
    public IReadOnlyList<byte[]> PersonNames { get; }

    private DefaultNames(byte[][] characters, byte[][] people) { CharacterNames = characters; PersonNames = people; }

    /// <summary>Reads the names from the verified UTIL.OVR.</summary>
    public static DefaultNames Decode(byte[] overlay)
    {
        byte[] Name(int index)
        {
            int at = Table + 4 * index;
            if (at + 4 > overlay.Length) throw new InvalidDataException("The default name table lies outside UTIL.OVR.");
            long offset = (long)BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at)) - LoadAddress;
            if (offset < 0 || offset >= Table) throw new InvalidDataException($"Default name {index} points outside UTIL.OVR.");
            int end = Array.IndexOf(overlay, (byte)0, (int)offset);
            if (end < 0 || end - offset > 16) throw new InvalidDataException($"Default name {index} is not a short string.");
            return overlay.AsSpan((int)offset, end - (int)offset).ToArray();
        }
        var characters = new byte[Characters][];
        for (int i = 0; i < Characters; i++) characters[i] = Name(i);
        var people = new byte[People][];
        for (int i = 0; i < People; i++) people[i] = Name(Characters + i);
        return new DefaultNames(characters, people);
    }
}
