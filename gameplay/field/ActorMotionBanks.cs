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
/// table (<see cref="FieldRoom"/>: bank 0–4 is section 4–8) and ids 500–999 to the pointer table of the loaded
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

    public FieldRoom Room { get; }
    /// <summary>The character record loaded for the leader.</summary>
    public CharacterRecord Leader { get; }

    /// <summary>The room banks 0..4 as loaded: the room's own, or where the room has none, the one the previous room had
    /// loaded (with that room's pixels).</summary>
    private readonly (SpriteSet Set, ISpritePictures Pictures)?[] _loaded = new (SpriteSet, ISpritePictures)?[FieldRoom.Banks];

    private readonly FieldVram? _liveVram;
    private readonly ISpritePictures _leaderPictures;

    /// <summary>
    /// The banks of <paramref name="room"/> for <paramref name="leader"/>. A room bank the room's sections leave empty
    /// keeps what <paramref name="previous"/> had loaded there: the room load fills only the banks the room has, so
    /// field 71 (Brad's Gremalkin hall, which has none) shows the actors of field 70's bank 4 that its scripts name
    /// (motion 4046 after the battle). When <paramref name="liveVram"/> is supplied, the room's banks, shared sets and
    /// leader palette read from that mutable VRAM so colour-table edits (such as sepia) reach actor sprites too.
    /// </summary>
    public ActorMotionBanks(FieldRoom room, CharacterRecord leader, ActorMotionBanks? previous = null, FieldVram? liveVram = null)
    {
        Room = room; Leader = leader; _liveVram = liveVram;
        var vram = liveVram ?? room.Vram;
        _leaderPictures = liveVram != null ? leader.WithVram(liveVram) : leader;
        for (int bank = 0; bank < FieldRoom.Banks; bank++)
            _loaded[bank] = room.MotionBanks[bank] is { } set ? (set, vram) : previous?._loaded[bank];
    }

    /// <summary>Where <paramref name="set"/>'s pixels and live palettes come from (the live room VRAM when supplied, so colour-table edits apply).</summary>
    public ISpritePictures Pictures(SpriteSet set) =>
        ReferenceEquals(set, Leader.Character) ? _leaderPictures : _liveVram ?? Room.Vram;

    /// <summary>The bank's set and where its pixels are, or null when the bank is empty or names no set.</summary>
    public (SpriteSet Set, ISpritePictures Pictures)? Bank(int bank) => bank switch
    {
        >= 0 and < FieldRoom.Banks => _loaded[bank],
        >= SharedFirstBank and < SharedFirstBank + CharacterRecord.SharedSets => (Leader.Shared[bank - SharedFirstBank], _liveVram ?? Room.Vram),
        CharacterBank => (Leader.Character, _leaderPictures),
        _ => null,
    };

    /// <summary>
    /// Motion <paramref name="motion"/> (bank × 1000 + sequence) and the set it plays in; false when the
    /// room's bank holds no such sequence. The retail's own data names one: the Guild Galad Master's
    /// motion 1103 in field 568, whose bank 1 holds 100 sequences, and the retail reads past the set's
    /// sequences there; the actor shows no picture for it.
    /// </summary>
    public bool TryResolve(int motion, out ActorMotionSource source)
    {
        source = default;
        if (motion < 0) throw new ArgumentOutOfRangeException(nameof(motion), $"motion {motion} is not a bank and sequence.");
        int bank = motion / 1000, sequence = motion % 1000;
        var banked = Bank(bank) ?? throw new ArgumentException($"motion {motion}: room {Room.Index} has no bank {bank}.", nameof(motion));
        if (sequence >= banked.Set.Sequences.Count) return false;
        source = new ActorMotionSource(banked.Set, sequence, banked.Pictures);
        return true;
    }

    /// <summary>Motion <paramref name="motion"/> (bank × 1000 + sequence); the room's bank must hold it.</summary>
    public ActorMotionSource Resolve(int motion)
    {
        if (TryResolve(motion, out var source)) return source;
        int bank = motion / 1000;
        throw new ArgumentException($"motion {motion}: bank {bank} of room {Room.Index} has no such sequence.", nameof(motion));
    }
}
