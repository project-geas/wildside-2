// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3: state that native routines write into their slot's own image. The installed image is immutable, so
/// each such piece is a typed member of the slot's overlay, initialised from the slot data where the routine reads it
/// first. Established by reading the routines' code (the user's allowed last resort) and written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- slot 62: the flag-lit actor chain (0x524389587f6c4357) ------------------------------------------------------

    /// <summary>
    /// One 44-byte entry of slot 62's actor chain table (slot data at 0x8014EED4, ended by a key of 0): the key the
    /// scripts name (+0x00, 931..), the actor (+0x02), the index of the next entry of the same chain (+0x04, -1 ends it),
    /// the story flag that lights it (+0x06), its level (+0x08, 0..4096; the slot's task handler raises it by 96 a frame
    /// while the flag is set), a halfword the handler sets to 4096 while the leader stands near the actor (+0x0C), and
    /// the fourteen halfwords +0x0E..+0x2A the handler draws with, kept as the slot data has them.
    /// </summary>
    public sealed class ActorChainLink
    {
        public short Key, Actor, Next, Flag, Level, Word0A, Word0C;
        public readonly short[] Shape = new short[ShapeWords];
        public const int ShapeWords = 15;

        public ActorChainLink Copy()
        {
            var copy = new ActorChainLink { Key = Key, Actor = Actor, Next = Next, Flag = Flag, Level = Level, Word0A = Word0A, Word0C = Word0C };
            Shape.CopyTo(copy.Shape, 0);
            return copy;
        }
    }

    /// <summary>Slot 62's chain table as the slot data holds it at <paramref name="address"/>, up to the entry whose key is 0.</summary>
    public static ActorChainLink[] ReadActorChain(EventSlot slot, uint address)
    {
        var links = new List<ActorChainLink>();
        for (int offset = (int)(address - EventSlot.Base); ; offset += 44)
        {
            if (offset < EventSlot.ScriptStart || offset + 2 > slot.ValidLength)
                throw new InvalidOperationException($"the actor chain table of slot {slot.Index} runs past its valid image");
            var bytes = slot.Image.Span[offset..];
            short key = BinaryPrimitives.ReadInt16LittleEndian(bytes);
            if (key == 0) return links.ToArray();
            if (offset + 44 > slot.ValidLength) throw new InvalidOperationException($"the actor chain table of slot {slot.Index} runs past its valid image");
            var link = new ActorChainLink
            {
                Key = key, Actor = BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]), Next = BinaryPrimitives.ReadInt16LittleEndian(bytes[4..]),
                Flag = BinaryPrimitives.ReadInt16LittleEndian(bytes[6..]), Level = BinaryPrimitives.ReadInt16LittleEndian(bytes[8..]),
                Word0A = BinaryPrimitives.ReadInt16LittleEndian(bytes[10..]), Word0C = BinaryPrimitives.ReadInt16LittleEndian(bytes[12..]),
            };
            for (int i = 0; i < ActorChainLink.ShapeWords; i++) link.Shape[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes[(14 + 2 * i)..]);
            links.Add(link);
        }
    }

    /// <summary>The slot's chain table once a launcher has touched it (a copy of the slot data it was given), else null.</summary>
    public ActorChainLink[]? ActorChain;

    /// <summary>The overlay word the chain launcher leaves for its handler: the index of the chain's first entry, -1 for none.</summary>
    public int ActorChainHead;

    /// <summary>
    /// The chain launcher (slot 62, 41 sites, task 3 with keys 931..944): when the task runs, stops it and returns. Else,
    /// with a free record, sets <see cref="ActorChainHead"/> to -1, then to the index of the first entry whose key is
    /// <paramref name="key"/> (the scan stops at the table's end); none: nothing more. Found: starts the task and walks the
    /// chain from that entry: an entry whose story flag is clear gets level 0, +0x0C 0 and its actor's
    /// <see cref="FieldActor.BoxSizeY"/> 48 (the actor lookup's index 0 for an absent actor); one whose flag is set gets
    /// level 4096; then its next entry, until -1. <paramref name="table"/> is the slot data's table, copied on first use.
    /// </summary>
    public void StartActorChain(FieldWorld world, ActorChainLink[] table, int task, int key)
    {
        if (FindTask(task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = FindTask(0);
        if (record < 0) return;
        ActorChain ??= Array.ConvertAll(table, link => link.Copy());
        ActorChainHead = Array.FindIndex(ActorChain, link => link.Key == key);
        if (ActorChainHead < 0) return;
        Tasks[record] = (short)task;
        for (int index = ActorChainHead; index != -1; index = ActorChain[index].Next)
        {
            var link = ActorChain[index];
            if (world.Flags[link.Flag] == 0) { link.Level = 0; link.Word0C = 0; world.Actor(link.Actor).BoxSizeY = 48; }
            else link.Level = 4096;
        }
    }

    // ---- slot 27: actor yaw into a parameter block (0x195f67b1cd53c8e1) ---------------------------------------------

    /// <summary>
    /// Halfword +0x0A of slot 27's 22-byte parameter blocks (script data named by its u16 script address, expression
    /// 0x15) as <see cref="CopyYawToBlock"/> wrote it; a reader of a block takes +0x0A from here when present and from the
    /// slot data otherwise. Slot 27 hands the block at 0x91A8 to its effect launcher (0xc35afb05ed254f85) right after each
    /// write, which copies +0x08..+0x0C as the effect's rotation.
    /// </summary>
    public readonly Dictionary<ushort, short> BlockYaw = new();

    /// <summary>
    /// actor_yaw_to_block(actor, block) (slot 27, 17 sites, actors 84..136): the looked-up actor's model y rotation
    /// (<see cref="FieldActor.RotationY"/>) becomes +0x0A of the block, and is returned zero-extended (the routine's v0).
    /// </summary>
    public int CopyYawToBlock(FieldWorld world, int actor, int block)
    {
        short yaw = world.Actor(actor).RotationY;
        BlockYaw[(ushort)block] = yaw;
        return (ushort)yaw;
    }
}
