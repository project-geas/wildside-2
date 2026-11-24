// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R4 natives (fingerprints ≡ 4 mod 5, second round). Each behaviour was established by reading the routine's
/// code (the user's allowed last resort), written independently, and checked against the arguments the scripts pass.
/// Survey clusters are named for cross-reference; the state lives in <c>FieldOverlay.SlotEffectsR4.cs</c> and
/// <c>FieldWorld.RoomR4.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// C0073(task, actor, model, point) (slot 65, 31 sites): see <see cref="FieldOverlay.StartModelEffect"/>. The point is
    /// three halfwords at a script address (expression 0x15); one outside the slot's valid image is rejected.
    /// </summary>
    [EventNative("slot65.model_effect", 0xeb0ad926715dbea8)]
    private void ModelEffect(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) =>
        {
            int offset = EventSlot.OffsetOf((ushort)a[3]);
            if (offset < EventSlot.ScriptStart || offset + 6 > slot.ValidLength)
                throw new InvalidOperationException($"C0073: point {a[3]:X4} lies outside slot {slot.Index}'s valid image");
            var point = slot.Image.Span[offset..];
            world.Overlay.StartModelEffect(world, a[0], a[1], a[2], BinaryPrimitives.ReadInt16LittleEndian(point),
                BinaryPrimitives.ReadInt16LittleEndian(point[2..]), BinaryPrimitives.ReadInt16LittleEndian(point[4..]));
        });
    }

    /// <summary>
    /// C0081() (slot 35, 27 sites, all opcode 0x12; the routine returns nothing meaningful): sets the room up for the
    /// current scenario's second progress halfword (<see cref="ScenarioMark.Second"/>) from 584 to 593:
    /// <list type="bullet">
    /// <item>584, 585: unless flag 458 is set, the light task 11 (<see cref="FieldOverlay.StartSlot35Light"/>) with the
    /// routine's first pair of points; 588, 589: unless flag 460, with its second pair; 593: unless flag 459, with its
    /// third pair.</item>
    /// <item>586: with flag 461, actors 112, 113, 114 and 47 move 96 up; then with flag 489 actor 147 is placed at
    /// (272, -160, 336) and actor 148 at (240, -160, 336).</item>
    /// <item>587: with flag 464, actor 55 is placed at (176, -32, 176), actor 54 turned to (0, 2048, 0) and actor 111 to
    /// (0, 0, 0) (<see cref="FieldActor.SetRotation"/>).</item>
    /// <item>591: with flag 465, actor 64 moves 96 down.</item>
    /// <item>592: with flag 469, actors 106, 107 and 108 move 96 down, actor 80 is placed at (256, -32, 416), actors
    /// 68..74 move 96 down, and actors 75..79 are placed at (304, -64, 432), (272, -64, 400), (304, -64, 400),
    /// (272, -64, 368) and (304, -64, 368).</item>
    /// </list>
    /// Points and moves are script units (field units shifted left by 8); a move adds to the position, a placement
    /// replaces it. The routine's helper takes each actor through the actor lookup. The three point pairs are 16-byte
    /// tables in the slot's data whose addresses the routine builds with lui/addiu pairs; they are read from the
    /// installed slot when the call is compiled.
    /// </summary>
    [EventNative("slot35.scenario_room", 0xd8cd60be08c8c78c)]
    private void Slot35ScenarioRoom(EventNativeCall call)
    {
        short[] first = LightPoints(0x78, 0x80), second = LightPoints(0x1AC, 0x1B4), third = LightPoints(0x3AC, 0x3B0);
        NativeEffect(call, 0, (world, _) =>
        {
            switch ((short)world.ScenarioProgress[world.Scenario].Second)
            {
                case 584 or 585: if (world.Flags[458] == 0) world.Overlay.StartSlot35Light(11, first); break;
                case 588 or 589: if (world.Flags[460] == 0) world.Overlay.StartSlot35Light(11, second); break;
                case 593: if (world.Flags[459] == 0) world.Overlay.StartSlot35Light(11, third); break;
                case 586:
                    if (world.Flags[461] != 0) foreach (int actor in (ReadOnlySpan<int>)[112, 113, 114, 47]) Move(world, actor, 0, -96, 0);
                    if (world.Flags[489] != 0) { Place(world, 147, 272, -160, 336); Place(world, 148, 240, -160, 336); }
                    break;
                case 587:
                    if (world.Flags[464] == 0) break;
                    Place(world, 55, 176, -32, 176);
                    world.Actor(54).SetRotation(0, 2048, 0);
                    world.Actor(111).SetRotation(0, 0, 0);
                    break;
                case 591: if (world.Flags[465] != 0) Move(world, 64, 0, 96, 0); break;
                case 592:
                    if (world.Flags[469] == 0) break;
                    foreach (int actor in (ReadOnlySpan<int>)[106, 107, 108]) Move(world, actor, 0, 96, 0);
                    Place(world, 80, 256, -32, 416);
                    for (int actor = 68; actor <= 74; actor++) Move(world, actor, 0, 96, 0);
                    Place(world, 75, 304, -64, 432); Place(world, 76, 272, -64, 400); Place(world, 77, 304, -64, 400);
                    Place(world, 78, 272, -64, 368); Place(world, 79, 304, -64, 368);
                    break;
            }
        });

        static void Move(FieldWorld world, int actor, int x, int y, int z)
        {
            var position = world.Actor(actor).Position;
            position.Set(position.X + (x << 8), position.Y + (y << 8), position.Z + (z << 8));
        }

        static void Place(FieldWorld world, int actor, int x, int y, int z) => world.Actor(actor).Position.Set(x << 8, y << 8, z << 8);

        short[] LightPoints(int lui, int addiu)
        {
            var image = Slot.Image.Span;
            uint high = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + lui - EventSlot.Base)..]);
            uint low = BinaryPrimitives.ReadUInt32LittleEndian(image[(int)(call.Address + addiu - EventSlot.Base)..]);
            if (high >> 26 != 15 || low >> 26 != 9) throw Fail(EventFault.BadOperand, $"slot35.scenario_room at {call.Address:X8} does not build a point table address");
            int table = (int)(unchecked((high << 16) + (uint)(short)low) - EventSlot.Base);
            if (table < EventSlot.ScriptStart || table + 16 > EventSlot.Size) throw Fail(EventFault.BadOperand, "slot35.scenario_room's point table lies outside the slot's image");
            var points = new short[8];
            for (int i = 0; i < 8; i++) points[i] = BinaryPrimitives.ReadInt16LittleEndian(image[(table + 2 * i)..]);
            return points;
        }
    }

    /// <summary>C0177(task, actor) (slot 28, 9 sites): see <see cref="FieldOverlay.StartSlot28Burst"/>.</summary>
    [EventNative("slot28.burst", 0xa820aa9843c1b312)]
    private void Slot28Burst(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot28Burst(world, a[0], a[1]));

    /// <summary>C0396() (slot 65, 3 sites): see <see cref="FieldWorld.ResetOrder"/>.</summary>
    [EventNative("slot65.order_reset", 0x579fff59b2f548cc)]
    private void OrderReset(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ResetOrder());

    /// <summary>C0362(task, actor, direction) (slot 52, 3 sites): see <see cref="FieldOverlay.StartSlot52Turn"/>.</summary>
    [EventNative("slot52.turn_task", 0xa4f1845a8831fbce)]
    private void Slot52Turn(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot52Turn(a[0], a[1], a[2]));

    /// <summary>C0571(task) (slot 19, 2 sites): see <see cref="FieldOverlay.StartSlot19Entries"/>.</summary>
    [EventNative("slot19.entries_task", 0x9169477e59c3f869)]
    private void Slot19Entries(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot19Entries(a[0]));

    /// <summary>C0556(task) (slot 24, 2 sites): see <see cref="FieldOverlay.StartSlot24Task"/>.</summary>
    [EventNative("slot24.flagged_task", 0x14b64d25b409b107)]
    private void Slot24FlaggedTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot24Task(a[0]));
}
