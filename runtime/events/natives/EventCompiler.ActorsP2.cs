// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-2 actor natives: flag, colour and placement changes of entries of <see cref="FieldWorld.Actors"/>, and
/// two rooms' own actor set-up routines. Each behaviour was established by reading the routine's code (the user's
/// allowed last resort, the slot routine only) and is written independently. Survey clusters are named for
/// cross-reference.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0136 actor_set_flags(actor, word, word50): ORs into <see cref="FieldActor.Flags"/> and <see cref="FieldActor.Flags50"/>; the actor id is taken as 16 bits. 14 sites.</summary>
    [EventNative("actor_set_flags", 0x3bd1f10f9af4b2cf)]
    private void ActorSetFlags(EventNativeCall call) => NativeEffect(call, 3, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.Flags |= (uint)a[1];
        actor.Flags50 = (ushort)(actor.Flags50 | a[2]);
    });

    /// <summary>C0144 actor_clear_flags(actor, word, word50): clears those bits; the counterpart of actor_set_flags. 13 sites.</summary>
    [EventNative("actor_clear_flags", 0x91715113cdb4ac93)]
    private void ActorClearFlags(EventNativeCall call) => NativeEffect(call, 3, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.Flags &= ~(uint)a[1];
        actor.Flags50 = (ushort)(actor.Flags50 & ~a[2]);
    });

    /// <summary>
    /// C0213 actor_mark_arc(actor): sets the arc mark (flag 0x200 of <see cref="FieldActor.Flags50"/>) on an actor that
    /// has the guard bit 0x4000, as actor_arc_move does (see <see cref="FieldOverlay.ArcMove"/>). 7 sites.
    /// </summary>
    [EventNative("actor_mark_arc", 0xa8a1c55612503b85)]
    private void ActorMarkArc(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        if ((actor.Flags50 & 0x4000) != 0) actor.Flags50 |= 0x200;
    });

    /// <summary>C0269 actor_clear_box_size(actor): the actor's box size (<see cref="FieldActor.BoxSizeX"/>…) to 0. 5 sites; its copy C0623 (slot 5, 1 site, actor 70) does the same.</summary>
    [EventNative("actor_clear_box_size", 0xe44fc85712b27b59, 0x52ab3774f2423031)]
    private void ActorClearBoxSize(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0;
    });

    /// <summary>
    /// C0118 actor_restore_colour(actor), slot 57 (17 sites, ids 64..80): the model colour the fade lowers
    /// (<see cref="FieldActor.ShadeRed"/>…) back to 128 each with its flags cleared, and entry bytes +0x59 and +0x4A
    /// cleared.
    /// </summary>
    [EventNative("actor_restore_colour", 0x66e8afb94cb8eeaa)]
    private void ActorRestoreColour(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Byte59 = 0; actor.Word4A = 0;
        actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = 128; actor.ShadeCode = 0;
    });

    /// <summary>C0138 actor_set_48(actor), slot 65 (14 sites): entry byte +0x48 = 84.</summary>
    [EventNative("actor_set_48", 0x388a7a1dd185a9c9)]
    private void ActorSet48(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(a[0]).Byte48 = 84);

    /// <summary>C0252 actor_clear_49(actor), slot 65 (6 sites): entry bytes +0x49 and +0x59 and halfword +0x4A to 0.</summary>
    [EventNative("actor_clear_49", 0xdb45fc6970392ad8)]
    private void ActorClear49(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Byte49 = 0; actor.Word4A = 0; actor.Byte59 = 0;
    });

    /// <summary>C0210 order_record(piece): see <see cref="FieldWorld.RecordOrder"/>.</summary>
    [EventNative("order_record", 0x2ed4870e3a8af1bc)]
    private void OrderRecord(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.RecordOrder(a[0]));

    /// <summary>
    /// C0104 room_actors_3(), slot 3 (19 sites): when flag 110 is set: with flag 111, actor 85's
    /// <see cref="FieldActor.Word1E"/> is cleared; otherwise by the scenario's second progress half-word (<see cref="ScenarioMark.Second"/>, signed):
    /// 197 clears actor 86's, 200 actor 60's, and 186 places three actors at fixed points (field units × 256):
    /// (0x50800, -8192, 0x32800), (0x4C000, -8192, 0x30800) and (0x4F000, -8192, 0x30000). The three actor ids are a
    /// table of three halfwords in the slot's data, whose address the routine builds with its second and sixth
    /// instructions (lui, addiu); they are read from the installed slot when the call is compiled.
    /// </summary>
    [EventNative("room_actors_3", 0x342c5c08d803aa07)]
    private void RoomActors3(EventNativeCall call)
    {
        var image = Slot.Image.Span;
        uint lui = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + 4 - EventSlot.Base)..]);
        uint addiu = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + 0x14 - EventSlot.Base)..]);
        if (lui >> 26 != 15 || addiu >> 26 != 9) throw Fail(EventFault.BadOperand, $"room_actors_3 at {call.Address:X8} does not build its table address");
        int table = (int)(unchecked((lui << 16) + (uint)(short)addiu) - EventSlot.Base);
        if (table < EventSlot.ScriptStart || table + 6 > Slot.ValidLength) throw Fail(EventFault.BadOperand, "room_actors_3's table lies outside the slot's valid image");
        short first = BinaryPrimitives.ReadInt16LittleEndian(image[table..]), second = BinaryPrimitives.ReadInt16LittleEndian(image[(table + 2)..]),
            third = BinaryPrimitives.ReadInt16LittleEndian(image[(table + 4)..]);
        NativeEffect(call, 0, (world, _) =>
        {
            if (world.Flags[110] == 0) return;
            if (world.Flags[111] != 0) { world.Actor(85).Word1E = 0; return; }
            switch ((short)world.ScenarioProgress[world.Scenario].Second)
            {
                case 197: world.Actor(86).Word1E = 0; break;
                case 200: world.Actor(60).Word1E = 0; break;
                case 186:
                    world.Actor(first).Position.Set(0x50800, -8192, 0x32800);
                    world.Actor(second).Position.Set(0x4C000, -8192, 0x30800);
                    world.Actor(third).Position.Set(0x4F000, -8192, 0x30000);
                    break;
            }
        });
    }
}
