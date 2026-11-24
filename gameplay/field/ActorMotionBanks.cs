// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Field;

/// <summary>A motion resolved to its sprite set, the sequence in it and where its parts' pixels are.</summary>
public readonly record struct ActorMotionSource(SpriteSet Set, int Sequence, ISpritePictures Pictures);

/// <summary>
/// The motion banks a field has loaded, and the one resolution of a motion number (<c>bank × 1000 + sequence</c>, the
/// number event opcodes 0x1A and 0x1B and the actor records use) to its sprites. In the field there are no separate
/// models: an actor looks like whatever sequence it plays, so a motion number picks both the character and its pose.
/// </summary>
/// <remarks>
/// <para>The executable loads banks below 10 as resource 400 + bank and the others as resource 490 + bank (opcode 0x1A's
/// handler); its resource lookup (the code, the user's allowed last resort) maps ids 400–499 to the room's section
/// table (<see cref="StageMapRoom"/>: bank 0–4 is section 4–8) and ids 500–999 to the pointer table of the loaded
/// character record (<see cref="CharacterRecord"/>, id − 500): banks 10–16 are the record's seven shared sets and bank 19
/// the character's own set. Banks 17 and 18 would name the palettes and the cels, and 5–9 room sections that hold no sprite
/// sets; no actor record names them.</para>
/// <para>Which banks the retail data use: in the 8,909 actor records of the STGEVT slots (P2, 20 bytes each) the
/// motion-like words at +0, +2 and +4 that are not negative all fall in banks 0–4 (+4 is 1099 for the Musketeers of the
/// truck and the Withered Ruins: bank 1, sequence 99, the Musketeer standing with his back to the camera; sequences
/// 99–103 turn him step by step to face it). Which word is the record's motion and which are its two own motions
/// (opcode 0x1A -1 and -2) is not established. Bank 19 is the leader's: the leader's motions are not script numbers in
/// these records.</para>
/// </remarks>
public sealed class ActorMotionBanks
{
    public const int SharedFirstBank = 10, CharacterBank = 19;

    public StageMapRoom Room { get; }
    /// <summary>The character record loaded for the leader.</summary>
    public CharacterRecord Leader { get; }

    public ActorMotionBanks(StageMapRoom room, CharacterRecord leader) { Room = room; Leader = leader; }

    /// <summary>The bank's set and where its pixels are, or null when the bank is empty or names no set.</summary>
    public (SpriteSet Set, ISpritePictures Pictures)? Bank(int bank) => bank switch
    {
        >= 0 and < StageMapRoom.Banks => Room.MotionBanks[bank] is { } set ? (set, Room.Vram) : null,
        >= SharedFirstBank and < SharedFirstBank + CharacterRecord.SharedSets => (Leader.Shared[bank - SharedFirstBank], Room.Vram),
        CharacterBank => (Leader.Character, Leader),
        _ => null,
    };

    /// <summary>Motion <paramref name="motion"/> (bank × 1000 + sequence).</summary>
    public ActorMotionSource Resolve(int motion)
    {
        if (motion < 0) throw new ArgumentOutOfRangeException(nameof(motion), $"motion {motion} is not a bank and sequence.");
        int bank = motion / 1000, sequence = motion % 1000;
        var source = Bank(bank) ?? throw new ArgumentException($"motion {motion}: room {Room.Index} has no bank {bank}.", nameof(motion));
        if (sequence >= source.Set.Sequences.Count)
            throw new ArgumentException($"motion {motion}: bank {bank} of room {Room.Index} has {source.Set.Sequences.Count} sequences.", nameof(motion));
        return new ActorMotionSource(source.Set, sequence, source.Pictures);
    }
}
