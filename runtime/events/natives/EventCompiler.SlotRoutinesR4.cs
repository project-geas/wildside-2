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

        short[] LightPoints(uint lui, uint addiu)
        {
            int table = Slot.BuiltAddress(call.Address + lui, call.Address + addiu, 16);
            var points = new short[8];
            for (int i = 0; i < 8; i++) points[i] = BinaryPrimitives.ReadInt16LittleEndian(Slot.Image.Span[(table + 2 * i)..]);
            return points;
        }
    }

    /// <summary>
    /// C0172(actor) (slot 28, 9 sites, actors 41..49, opcode 0x12): the block routine of slot 28's room. It returns 1
    /// when the actor's push reached a target this call, otherwise 0. By the current scenario's second progress
    /// halfword (<see cref="ScenarioMark.Second"/>), with "meets" meaning the actor's box meets the target's with a
    /// margin of 8 (<see cref="FieldActor.Touches"/>) and "fires" meaning slot 28's emitter (task 4,
    /// <see cref="FieldOverlay.StartSlot28Emitter"/>) starts pattern 0 at the target:
    /// <list type="bullet">
    /// <item>174 / 177 / 179: when the actor meets actor 28 / 29 / 36, it fires there and the target's
    /// <see cref="FieldActor.Word1E"/> is cleared (179 also sets flag 54).</item>
    /// <item>178: for each of actors 30..35 the actor meets whose <see cref="FieldActor.Word1E"/> is not 0, it fires and
    /// clears it; actors 30, 32 and 33 also set flags 57, 58 and 59.</item>
    /// <item>181: as 178 for actors 37 and 38, with no flags.</item>
    /// <item>183: for actors 39 and 40 the actor meets, the target's word is cleared, and the first time (flags 60 and
    /// 61) it fires and sets the flag.</item>
    /// </list>
    /// Then, in every case, the emitter starts pattern 1 at the actor itself and the actor's
    /// <see cref="FieldActor.Word1E"/> is cleared. The emitter's two patterns are read from the installed slot: the
    /// routine calls the emitter at +0x3D0, whose lui/addiu pairs at +0x28 and +0x150 build the pattern table and the
    /// offset table.
    /// </summary>
    [EventNative("slot28.block_push", 0x6fcb84eb8de93213)]
    private void Slot28BlockPush(EventNativeCall call)
    {
        uint emitter = Slot.CallTarget(call.Address + 0x3D0);
        var patterns = new FieldOverlay.EmitterPattern[2];
        for (int kind = 0; kind < patterns.Length; kind++)
        {
            var image = Slot.Image.Span;
            int entry = Slot.BuiltAddress(emitter + 0x28, emitter + 0x2C, 12 * (kind + 1)) + 12 * kind;
            short count = BinaryPrimitives.ReadInt16LittleEndian(image[entry..]);
            int first = Slot.BuiltAddress(emitter + 0x150, emitter + 0x154, 0) + BinaryPrimitives.ReadInt16LittleEndian(image[(entry + 8)..]);
            int length = 3 * Math.Max((int)count, 0);
            if (first < EventSlot.ScriptStart || first + length > EventSlot.Size) throw Fail(EventFault.BadOperand, $"slot28.block_push: pattern {kind}'s offsets lie outside the image");
            var offsets = new sbyte[length];
            for (int i = 0; i < length; i++) offsets[i] = (sbyte)image[first + i];
            patterns[kind] = new FieldOverlay.EmitterPattern(count, offsets);
        }
        NativeValue(call, 1, (world, a) =>
        {
            var overlay = world.Overlay;
            var pusher = world.Actor(a[0]);
            int reached = 0;
            switch ((short)world.ScenarioProgress[world.Scenario].Second)
            {
                case 174: Single(28, 0); break;
                case 177: Single(29, 0); break;
                case 179: Single(36, 54); break;
                case 178:
                    for (int i = 0; i < 6; i++)
                        if (Guarded(30 + i)) { int flag = i switch { 0 => 57, 2 => 58, 3 => 59, _ => 0 }; if (flag != 0) world.Flags[flag] = 1; }
                    break;
                case 181: Guarded(37); Guarded(38); break;
                case 183:
                    for (int i = 0; i < 2; i++)
                    {
                        var target = world.Actor(39 + i);
                        if (!pusher.Touches(target, 8)) continue;
                        target.Word1E = 0; reached = 1;
                        if (world.Flags[60 + i] != 0) continue;
                        world.Flags[60 + i] = 1;
                        Fire(39 + i, 0);
                    }
                    break;
            }
            Fire(a[0], 1);
            pusher.Word1E = 0;
            return reached;

            void Fire(int actor, int pattern) => overlay.StartSlot28Emitter(world, 4, actor, pattern, patterns[pattern]);

            void Single(int actor, int flag)
            {
                var target = world.Actor(actor);
                if (!pusher.Touches(target, 8)) return;
                Fire(actor, 0);
                target.Word1E = 0;
                if (flag != 0) world.Flags[flag] = 1;
                reached = 1;
            }

            bool Guarded(int actor)
            {
                var target = world.Actor(actor);
                if (!pusher.Touches(target, 8) || target.Word1E == 0) return false;
                Fire(actor, 0);
                target.Word1E = 0;
                reached = 1;
                return true;
            }
        });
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

    /// <summary>C0552(task) (slot 31, 2 sites): see <see cref="FieldOverlay.ToggleSlot31Shake"/>.</summary>
    [EventNative("slot31.shake_toggle", 0xd19611507f73c8c9)]
    private void Slot31ShakeToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot31Shake(world, a[0]));

    /// <summary>C0526() (slot 33, 2 sites): see <see cref="FieldOverlay.SaveSlot33Box"/>.</summary>
    [EventNative("slot33.box_save", 0xb15650655c03216b)]
    private void Slot33BoxSave(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SaveSlot33Box(world));

    /// <summary>C0495() (slot 33, 2 sites): see <see cref="FieldOverlay.RestoreSlot33Box"/>.</summary>
    [EventNative("slot33.box_restore", 0x09c0355a7cef73b6)]
    private void Slot33BoxRestore(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.RestoreSlot33Box(world));

    /// <summary>C0482() (slot 33, 2 sites): see <see cref="FieldWorld.RequestFieldHit"/>.</summary>
    [EventNative("field.hit_request_level", 0x14bf4d5385e98b4e)]
    private void FieldHitRequest(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.RequestFieldHit());

    /// <summary>C0431() (slot 44, 2 sites): see <see cref="FieldWorld.ShiftLeaderX"/>.</summary>
    [EventNative("slot44.leader_shift", 0x0f8f4763d4d783a3)]
    private void Slot44LeaderShift(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ShiftLeaderX());

    /// <summary>C0564() (slot 46, 2 sites): see <see cref="FieldOverlay.ResetSlot46"/>.</summary>
    [EventNative("slot46.reset", 0x784b36475a0628bc)]
    private void Slot46Reset(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.ResetSlot46());

    /// <summary>C0444(task) (slot 69, 2 sites): see <see cref="FieldOverlay.StartSlot69Task"/>.</summary>
    [EventNative("slot69.task", 0x26dd12a408cd2e0e)]
    private void Slot69Task(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot69Task(a[0]));

    /// <summary>C0472(task) (slot 97, 2 sites): see <see cref="FieldOverlay.StartSlot97Task"/>.</summary>
    [EventNative("slot97.task", 0x7565289b820e1bd2)]
    private void Slot97Task(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot97Task(a[0]));

    /// <summary>C0470(x, y, z) (slot 112, 2 sites): see <see cref="FieldWorld.PlaceRenderPointA"/>; its value goes to the result register.</summary>
    [EventNative("render.place_point_a", 0x1cde806356e737dc)]
    private void RenderPlacePointA(EventNativeCall call) => NativeValue(call, 3, (world, a) => world.PlaceRenderPointA(a[0], a[1], a[2], 0, -200));

    /// <summary>C0588() (slot 0, 1 site): <see cref="FieldWorld.GameByte96C"/> = 99.</summary>
    [EventNative("game.byte_96c_99", 0x81d1423f436f9c7b)]
    private void GameByte96C99(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.GameByte96C = 99);

    /// <summary>C0657() (slot 0, 1 site): <see cref="FieldWorld.GameByte96C"/> = 4.</summary>
    [EventNative("game.byte_96c_4", 0xe12b5b7bab5d6f11)]
    private void GameByte96C4(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.GameByte96C = 4);

    /// <summary>C0578() (slot 27, 1 site): the field colour (<see cref="FieldWorld.FieldRed"/>…, G+0x818 block +0x29..+0x2B) becomes black.</summary>
    [EventNative("field.colour_black", 0x670157c8f79ce213)]
    private void FieldColourBlack(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.FieldRed = world.FieldGreen = world.FieldBlue = 0);

    /// <summary>C0649(n) (slot 47, 1 site): the routine is empty (it adjusts the stack and returns); the call does nothing.</summary>
    [EventNative("slot47.nothing", 0x82e3d931ba8c98e4)]
    private void Slot47Nothing(EventNativeCall call) => NativeEffect(call, 0, (_, _) => { });

    /// <summary>C0647(task) (slot 14, 1 site): <see cref="FieldOverlay.StartSeeded"/> with +0x04 = 0.</summary>
    [EventNative("slot14.task", 0x400d5cdf3e56a266)]
    private void Slot14Task(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSeeded(a[0], 0));

    /// <summary>C0624() (slot 15, 1 site): actor 59's <see cref="FieldActor.ShadeCode"/> (model +0x07) becomes 0.</summary>
    [EventNative("slot15.actor59_shade_code", 0x656785f2a472a50c)]
    private void Slot15ShadeCode(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Actor(59).ShadeCode = 0);

    /// <summary>C0756() (slot 57, 1 site): see <see cref="FieldOverlay.StartSlot57"/>.</summary>
    [EventNative("slot57.start", 0x4bd639333f8f9d86)]
    private void Slot57Start(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.StartSlot57());

    /// <summary>C0514() (slot 35, 2 sites): <see cref="FieldWorld.LatchFieldState54"/> with the value 8 built in; the routine's v0 is not kept.</summary>
    [EventNative("field.state_54_start", 0xe9e69e39e7c11353)]
    private void FieldState54Start(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.LatchFieldState54(8));

    /// <summary>C0587(task) (slot 97, 1 site): see <see cref="FieldOverlay.StartSlot97Fade"/>.</summary>
    [EventNative("slot97.fade_task", 0x458b5cc5079ce2a8)]
    private void Slot97FadeTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot97Fade(a[0]));

    /// <summary>
    /// C0704(id, from, to, unused, speed) (slot 30, 1 site): see <see cref="FieldOverlay.SetSlot30Glide"/>. The points
    /// are three 32-bit words at script addresses (expression 0x15); one outside the slot's valid image is rejected.
    /// </summary>
    [EventNative("slot30.glide", 0x690d43a766105185)]
    private void Slot30Glide(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 5, (world, a) =>
        {
            int from = Point(a[1]), to = Point(a[2]);
            var image = slot.Image.Span;
            world.Overlay.SetSlot30Glide(a[0], BinaryPrimitives.ReadInt32LittleEndian(image[from..]), BinaryPrimitives.ReadInt32LittleEndian(image[(from + 4)..]),
                BinaryPrimitives.ReadInt32LittleEndian(image[(from + 8)..]), BinaryPrimitives.ReadInt32LittleEndian(image[(to + 8)..]), a[4]);
        });

        int Point(int address)
        {
            int offset = EventSlot.OffsetOf((ushort)address);
            if (offset < EventSlot.ScriptStart || offset + 12 > slot.ValidLength)
                throw new InvalidOperationException($"C0704: point {address:X4} lies outside slot {slot.Index}'s valid image");
            return offset;
        }
    }

    /// <summary>
    /// C0723() (slot 104, 1 site): see <see cref="FieldOverlay.SetSlot104Object"/>. The three data addresses are those
    /// the routine builds with lui/addiu pairs at +0x0C/+0x28, +0x3C/+0x40 and +0x48/+0x4C, read when the call is compiled.
    /// </summary>
    [EventNative("slot104.object", 0x2892ebed7f7b3f71)]
    private void Slot104Object(EventNativeCall call)
    {
        uint Address(uint lui, uint addiu) => EventSlot.Base + (uint)Slot.BuiltAddress(call.Address + lui, call.Address + addiu, 0);
        uint data4 = Address(0x0C, 0x28), data8 = Address(0x3C, 0x40), dataC = Address(0x48, 0x4C);
        NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot104Object(world, data4, data8, dataC));
    }

    /// <summary>C0508(task, word, a, b, c) (slot 61, 2 sites): see <see cref="FieldOverlay.StartParticleField"/> over <see cref="FieldOverlay.Slot61Field"/>.</summary>
    [EventNative("slot61.particle_field", 0x89443a9b7d6c10e8)]
    private void Slot61ParticleField(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
        world.Overlay.StartParticleField(world.Overlay.Slot61Field, negateRunning: false, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0611(task, word, a, b, c) (slot 39, 1 site): see <see cref="FieldOverlay.StartParticleField"/> over <see cref="FieldOverlay.Slot39Field"/>.</summary>
    [EventNative("slot39.particle_field", 0xdb8ed4e87325cb3b)]
    private void Slot39ParticleField(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
        world.Overlay.StartParticleField(world.Overlay.Slot39Field, negateRunning: true, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// C0632(task, data) (slot 45, 1 site): see <see cref="FieldOverlay.StartSlot45Task"/>; the eight bytes are at a
    /// script address (expression 0x15), and one outside the slot's valid image is rejected.
    /// </summary>
    [EventNative("slot45.data_task", 0xb207eb8663daefb8)]
    private void Slot45DataTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            int offset = EventSlot.OffsetOf((ushort)a[1]);
            if (offset < EventSlot.ScriptStart || offset + 8 > slot.ValidLength)
                throw new InvalidOperationException($"C0632: data {a[1]:X4} lies outside slot {slot.Index}'s valid image");
            world.Overlay.StartSlot45Task(a[0], slot.Image.Span.Slice(offset, 8));
        });
    }
}
