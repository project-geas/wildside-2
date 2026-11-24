// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Wol.Engine.Flow;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-4 natives (fingerprints ≡ 4 mod 5). Each behaviour was established by reading the routine's code (the
/// user's allowed last resort), written independently, and checked against the arguments the scripts pass. Survey
/// clusters are named for cross-reference; state lives in <c>FieldOverlay.TailP4.cs</c> and <c>FieldWorld.TailP4.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>C0016 actor_effect_task(task, actor): see <see cref="FieldOverlay.StartRing"/>. 213 sites in 38 slots.</summary>
    [EventNative("actor.ring_task", 0xc7e16b49eb58e2ba)]
    private void ActorRingTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartRing(world, a[0], a[1]));

    /// <summary>
    /// C0035 light_setup(model, y1, angle1, radius1, y2, angle2, radius2): see <see cref="FieldWorld.PlaceRenderPoints"/>;
    /// its value goes to the result register. 77 sites, every one with opcode 0x12.
    /// </summary>
    [EventNative("render.place_points", 0xd513524c0806928b)]
    private void RenderPlacePoints(EventNativeCall call) =>
        NativeValue(call, 7, (world, a) => world.PlaceRenderPoints(a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>
    /// C0041 vram_copy_task(task, a, row): <see cref="FieldOverlay.StartClutTask"/>; when it starts the task the stage
    /// marks a colour table semi-transparent (<see cref="ClutOperation.SetSemiTransparentOpaque"/>). The routine returns nothing
    /// meaningful. 66 sites in 28 slots, row 4 at every one.
    /// </summary>
    [EventNative("display.clut_task", 0xe283d0c30b49d55c)]
    private void ClutTask(EventNativeCall call) => ClutTask(call, pool: false);

    /// <summary>C0201(task, a, row) (slot 66, 8 sites): as C0041 with <see cref="FieldOverlay.StartClutPoolTask"/>.</summary>
    [EventNative("display.clut_pool_task", 0x22c57bb0ebb1f647)]
    private void ClutPoolTask(EventNativeCall call) => ClutTask(call, pool: true);

    private void ClutTask(EventNativeCall call, bool pool)
    {
        Emit(new Instruction(world =>
        {
            var a = call.Evaluate(world, 3);
            bool started = (pool ? world.Overlay.StartClutPoolTask(world, a[0], a[1], a[2]) : world.Overlay.StartClutTask(world, a[0], a[1], a[2])) >= 0;
            var edit = ClutEdit.Row((short)a[2], ClutOperation.SetSemiTransparentOpaque);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (started) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>
    /// C0021 self_actor_flags(): bit 0x20 of the running actor's <see cref="FieldActor.Flags"/> (0x20 or 0). The routine
    /// indexes the actor table with the script context's running actor index. 57 sites.
    /// </summary>
    [EventNative("actor.running_flag_20", 0xdbf538c97933a5a1)]
    private void RunningActorFlag20(EventNativeCall call) =>
        NativeValue(call, 0, (world, _) => (int)(world.Actor(EventActor.Current).Flags & 0x20));

    /// <summary>
    /// C0050(actor) (slot 39, 50 sites over actors 73..82): the looked-up actor's <see cref="FieldActor.Entry2A"/> becomes
    /// 0, its <see cref="FieldActor.MotionCounter12"/> goes up by one, and the flag its object names
    /// (<see cref="FieldActor.ObjectFlag"/>) is set unless that is -1. Returns nothing meaningful.
    /// </summary>
    [EventNative("actor.mark_counted", 0x298f3e08919a102d)]
    private void ActorMarkCounted(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Entry2A = 0;
        actor.MotionCounter12++;
        if (actor.ObjectFlag != -1) world.Flags[actor.ObjectFlag] = 1;
    });

    /// <summary>C0063() (slot 92, 38 sites): see <see cref="FieldOverlay.ResetEffects"/>.</summary>
    [EventNative("slot92.reset_effects", 0x3196d3c0919ef216)]
    private void ResetEffects(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.ResetEffects());

    /// <summary>C0070(task, value) (slot 57, 32 sites): see <see cref="FieldOverlay.StartValueTask"/>.</summary>
    [EventNative("slot57.value_task", 0x53f3fa82347f7fca)]
    private void ValueTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartValueTask(a[0], a[1]));

    /// <summary>C0074(task, actor, x, y, z, speed, absolute) (slot 114, 29 sites): see <see cref="FieldOverlay.StartWalk"/>.</summary>
    [EventNative("slot114.walk_task", 0x2c1eff5f0367fe19)]
    private void WalkTask(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.StartWalk(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>
    /// C0077 actor_model_colour(actor, red, green, blue) with -1 for the field (28 sites): the field's colour bytes
    /// (<see cref="FieldWorld.FieldRed"/>…, G+0x818 block +0x29..+0x2B) for actor -1, otherwise the looked-up actor's
    /// model colour bytes (motion player +0x1D..+0x1F). The same state as <c>actor.model_colour</c>, whose routine names
    /// the field with 0 instead. Script context: slot 3 passes (-1, 32, 32, 32) and (-1, 0, 0, 0).
    /// </summary>
    [EventNative("actor.model_colour_field_minus_one", 0xaf88f30fae4bbbf9)]
    private void ActorModelColourFieldMinusOne(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        if (a[0] == -1) { world.FieldRed = (byte)a[1]; world.FieldGreen = (byte)a[2]; world.FieldBlue = (byte)a[3]; return; }
        var actor = world.Actor(a[0]);
        actor.ModelRed = (byte)a[1]; actor.ModelGreen = (byte)a[2]; actor.ModelBlue = (byte)a[3];
    });

    /// <summary>C0084(task, source, x, y, z) (slot 29, 26 sites): see <see cref="FieldOverlay.StartParticles"/>.</summary>
    [EventNative("slot29.particle_task", 0xad2ae2d82a687e2d)]
    private void ParticleTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartParticles(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0088(task, record, x, y, z) (slot 97, 25 sites): see <see cref="FieldOverlay.StartSprite"/>.</summary>
    [EventNative("slot97.sprite_task", 0xdca98f2af2b74dfd)]
    private void SpriteTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSprite(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0091(task, kind, a, b, c, d) (slot 58, 24 sites): see <see cref="FieldOverlay.StartEmitter"/>.</summary>
    [EventNative("slot58.emitter_task", 0x6a66b5dee9e64ef7)]
    private void EmitterTask(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartEmitter(world, a[0], a[1], a[2], a[3], a[4], a[5]));
    /// <summary>C0098(task, actor, x, y, z, step) (slot 21, 21 sites): see <see cref="FieldOverlay.StartSlot21Turn"/>.</summary>
    [EventNative("slot21.turn_task", 0xf421791073a265b1)]
    private void TurnTask(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartSlot21Turn(world, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0101(task, amplitude) (slot 38, 20 sites): see <see cref="FieldOverlay.StartHorizontalShake"/>.</summary>
    [EventNative("slot38.shake_x_task", 0x9926c8fc3272ebbb)]
    private void HorizontalShakeTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartHorizontalShake(world, a[0], a[1]));

    /// <summary>C0114(task, actor, mode, red, green, blue, frames) (slot 26, 17 sites): see <see cref="FieldOverlay.StartColourFade"/>.</summary>
    [EventNative("slot26.colour_fade_task", 0x62ec7513c3848dd8)]
    private void ColourFadeTask(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.StartColourFade(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));
    /// <summary>C0025 test_clear_pending() (16 sites): see <see cref="FieldWorld.TakePending"/>.</summary>
    [EventNative("field.take_pending", 0x7d4d97b5bc3d0939)]
    private void TakePending(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.TakePending());

    /// <summary>C0122(index, value) (slot 46, 16 sites): <see cref="FieldOverlay.Slot46Table"/>[index] = value.</summary>
    [EventNative("slot46.table_set", 0x0105496de9fa9a9a)]
    private void Slot46TableSet(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.Slot46Table[a[0]] = a[1]);

    /// <summary>C0133(task) (15 sites): see <see cref="FieldOverlay.StartTaskOnce"/>.</summary>
    [EventNative("task.start_once", 0xa00e1d7c9f2352bf)]
    private void TaskStartOnce(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartTaskOnce(a[0]));

    /// <summary>C0141(task, value) (slot 59, 13 sites): see <see cref="FieldOverlay.StartFlaggedTask"/>.</summary>
    [EventNative("slot59.flagged_task", 0x93e649bebd84fc9c)]
    private void FlaggedTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartFlaggedTask(world, a[0], a[1]));

    /// <summary>C0151() (slot 3, 12 sites): see <see cref="FieldWorld.StartFieldState64"/>.</summary>
    [EventNative("field.state_64", 0x80edd34bac818450)]
    private void FieldState64(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.StartFieldState64());
    /// <summary>C0171(task, keyA, keyB, red, green, blue, value) (slot 1, 10 sites): see <see cref="FieldOverlay.StartStrips"/>.</summary>
    [EventNative("slot1.strip_task", 0xa7729f1d51d6d87c)]
    private void StripTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 7, (world, a) => world.Overlay.StartStrips(slot, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));
    }

    /// <summary>C0158(task, actor, x, y, z) (slot 16, 10 sites): see <see cref="FieldOverlay.StartMarker"/>.</summary>
    [EventNative("slot16.marker_task", 0xdc3c430283c7b5f9)]
    private void MarkerTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartMarker(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0164(task, actor) (slot 21, 10 sites): see <see cref="FieldOverlay.StartActorObject"/>.</summary>
    [EventNative("slot21.actor_object_task", 0xbcf448550d39b80b)]
    private void ActorObjectTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartActorObject(world, a[0], a[1]));
    /// <summary>C0167(task) (slot 36, 10 sites): see <see cref="FieldOverlay.ToggleHorizontalShake"/>.</summary>
    [EventNative("slot36.shake_x_toggle", 0xf93255bbfab769aa)]
    private void HorizontalShakeToggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleHorizontalShake(world, a[0], rejectFull: false));

    /// <summary>C0166(task, a, b, c) (slot 72, 10 sites): see <see cref="FieldOverlay.StartSlot72Task"/>.</summary>
    [EventNative("slot72.task", 0xdce58bf7fb747db1)]
    private void Slot72Task(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot72Task(a[0], a[1], a[2], a[3]));

    /// <summary>C0189(task, value) (slot 24, 8 sites): see <see cref="FieldOverlay.StartSlot24Task"/>.</summary>
    [EventNative("slot24.task", 0x76bc6b3c723971e3)]
    private void Slot24Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot24Task(a[0], a[1]));

    /// <summary>C0187(task, a, b, c) (slot 39, 8 sites): see <see cref="FieldOverlay.StartSlot39Entry"/>.</summary>
    [EventNative("slot39.entry_task", 0x09888b790ba2f1f5)]
    private void Slot39EntryTask(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot39Entry(a[0], a[1], a[2], a[3]));

    /// <summary>C0207(task) (slot 53, 8 sites): see <see cref="FieldOverlay.ToggleSlot53Task"/>.</summary>
    [EventNative("slot53.task_toggle", 0xe4e854a45421580b)]
    private void Slot53TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot53Task(a[0]));

    /// <summary>
    /// C0208(actor) (slot 59, 8 sites, actor 222): the looked-up actor's bytes +0x20 and +0x21 become the field state's
    /// byte +0x00 (<see cref="FieldWorld.FieldState00"/>).
    /// </summary>
    [EventNative("actor.copy_field_byte", 0x35944ce052d5c5f1)]
    private void ActorCopyFieldByte(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(a[0]);
        actor.Entry20 = actor.Entry21 = world.FieldState00;
    });
    /// <summary>
    /// C0219(reference, actor, dx, dy, dz) (slot 4, 7 sites, for example (47, 49, 18, -16, 16)): the second actor's
    /// position becomes the first's plus the offsets taken as 16 bits and shifted left by 8. Both are found with the
    /// actor lookup (ids as 16 bits; no leader special case, unlike <c>actor.place_at</c>).
    /// </summary>
    [EventNative("actor.place_from", 0xa714ac8480f06432)]
    private void ActorPlaceFrom(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
    {
        var from = world.Actor((short)a[0]).Position;
        world.Actor((short)a[1]).Position.Set(from.X + ((short)a[2] << 8), from.Y + ((short)a[3] << 8), from.Z + ((short)a[4] << 8));
    });

    /// <summary>C0215(task) (slot 25, 7 sites): the task toggle, written inline: see <see cref="FieldOverlay.ToggleTask"/>.</summary>
    [EventNative("slot25.task_toggle", 0x77deedf8db7b4ac5)]
    private void Slot25TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTask(a[0]));

    /// <summary>C0249(task, a, b, c, d) (slot 15, 6 sites): see <see cref="FieldOverlay.StartSlot15Task"/>.</summary>
    [EventNative("slot15.task", 0x7b8060004c1931d4)]
    private void Slot15Task(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot15Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0236(task, value, from, to) (slot 40, 6 sites): see <see cref="FieldOverlay.StartSlot40Entry"/>.</summary>
    [EventNative("slot40.entry_task", 0x94cdd08ad8ba03af)]
    private void Slot40EntryTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot40Entry(slot, a[0], a[1], a[2], a[3]));
    }

    /// <summary>C0226(actor, x, y, z) (slot 57, 6 sites): the looked-up actor's <see cref="FieldActor.BoxOffsetX"/>, Y and Z (bytes).</summary>
    [EventNative("actor.set_offset", 0x14b010562bae3a51)]
    private void ActorSetOffset(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.BoxOffsetX = (sbyte)a[1]; actor.BoxOffsetY = (sbyte)a[2]; actor.BoxOffsetZ = (sbyte)a[3];
    });

    /// <summary>C0235(task, point) (slot 74, 6 sites): see <see cref="FieldOverlay.StartSlot74Entry"/>.</summary>
    [EventNative("slot74.entry_task", 0xa39d16ed47173733)]
    private void Slot74EntryTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot74Entry(slot, a[0], a[1]));
    }
    /// <summary>C0279(task, a, b, c, d) (slot 6, 5 sites): see <see cref="FieldOverlay.StartSlot6Task"/>.</summary>
    [EventNative("slot6.task", 0xcb461170f45abe6c)]
    private void Slot6Task(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot6Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>C0258(task) (slot 10, 5 sites): starts the task in the first free record, without looking for a running one; see <see cref="FieldOverlay.StartTask"/>.</summary>
    [EventNative("slot10.task_start", 0x1b2711b8d3ee3014)]
    private void Slot10TaskStart(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartTask(a[0]));

    /// <summary>C0260(bits) (slot 26, 5 sites, bits 1, 2 and 4): ORs the low byte into <see cref="FieldOverlay.Slot26Bits"/>.</summary>
    [EventNative("slot26.set_bits", 0x450895906c8bb23b)]
    private void Slot26SetBits(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.Slot26Bits |= (byte)a[0]);

    /// <summary>C0266(task, value) (slot 113, 5 sites): see <see cref="FieldOverlay.StartSlot113Task"/>.</summary>
    [EventNative("slot113.task", 0x921630a71d364ec3)]
    private void Slot113Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot113Task(world, a[0], a[1]));

    /// <summary>C0333(actor, mask) (slot 30, 4 sites): clears <paramref name="call"/>'s mask bits from the looked-up actor's <see cref="FieldActor.Flags"/>.</summary>
    [EventNative("actor.clear_flags", 0x1f70ca2acefc58ab)]
    private void ActorClearFlagWord(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor((short)a[0]).Flags &= ~(uint)a[1]);
    /// <summary>C0330(task) (slot 34, 4 sites): see <see cref="FieldOverlay.ToggleSlot34Task"/>.</summary>
    [EventNative("slot34.task_toggle", 0xb1f6267e9f8774b1)]
    private void Slot34TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot34Task(a[0]));

    /// <summary>
    /// C0324(a, b) (slot 35, 4 sites): 1 when the zero-terminated byte strings at the two script addresses (expression
    /// 0x15) have the same length and bytes, otherwise 0. A string that runs past the slot's valid image is rejected.
    /// </summary>
    [EventNative("slot.strings_equal", 0x9b5be2b42869a651)]
    private void StringsEqual(EventNativeCall call)
    {
        var slot = Slot;
        NativeValue(call, 2, (_, a) => Text(a[0]).SequenceEqual(Text(a[1])) ? 1 : 0);

        System.ReadOnlySpan<byte> Text(int address)
        {
            int start = EventSlot.OffsetOf((ushort)address);
            if (start < EventSlot.ScriptStart || start >= slot.ValidLength)
                throw new System.InvalidOperationException($"C0324: string {address:X4} lies outside slot {slot.Index}'s valid image");
            var bytes = slot.Image.Span[start..slot.ValidLength];
            int length = bytes.IndexOf((byte)0);
            if (length < 0) throw new System.InvalidOperationException($"C0324: string {address:X4} is not terminated in slot {slot.Index}");
            return bytes[..length];
        }
    }

    /// <summary>
    /// C0300(actor, point) (slot 38, 4 sites): var[0] = 1 when the looked-up actor stands within 32 map units along x and
    /// 48 along z of the point (two halfwords x, z at the script address), comparing whole map units (rounded towards
    /// zero); otherwise var[0] = 0.
    /// </summary>
    [EventNative("actor.near_point", 0xd3ae10f3bae86632)]
    private void ActorNearPoint(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            int offset = EventSlot.OffsetOf((ushort)a[1]);
            if (offset < EventSlot.ScriptStart || offset + 4 > slot.ValidLength)
                throw new System.InvalidOperationException($"C0300: point {a[1]:X4} lies outside slot {slot.Index}'s valid image");
            short x = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[offset..]);
            short z = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(slot.Image.Span[(offset + 2)..]);
            var position = world.Actor(a[0]).Position;
            world.Variables[0] = System.Math.Abs(position.X / 256 - x) < 32 && System.Math.Abs(position.Z / 256 - z) < 48 ? 1 : 0;
        });
    }

    /// <summary>
    /// C0341(record, value) (slot 39, 4 sites): saves <see cref="FieldWorld.RecordByteA1"/>[record] in
    /// <see cref="FieldOverlay.SavedCharacterByte"/> and stores the low byte of the value there.
    /// </summary>
    [EventNative("game.swap_record_byte", 0x317e55d9efa1dd56)]
    private void SwapRecordByte(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        world.Overlay.SavedCharacterByte = world.RecordByteA1[a[0]];
        world.RecordByteA1[a[0]] = (byte)a[1];
    });

    /// <summary>C0331(task) (slot 40, 4 sites): see <see cref="FieldOverlay.ToggleSlot40Task"/>.</summary>
    [EventNative("slot40.task_toggle", 0x072da3e75923b54e)]
    private void Slot40TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot40Task(a[0]));

    /// <summary>C0297(task, actor, value) (slot 47, 4 sites): see <see cref="FieldOverlay.StartSlot47Entry"/>.</summary>
    [EventNative("slot47.entry_task", 0xb920d0c7b8a0550b)]
    private void Slot47EntryTask(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot47Entry(world, a[0], a[1], a[2]));

    /// <summary>
    /// C0317() (slot 53, 4 sites): for each of the current scenario's six party places in order, a member that is not
    /// -1 is stored in var[0]; so var[0] ends as the last member, and is left alone when the party is empty.
    /// </summary>
    [EventNative("party.last_member_to_var0", 0x8746171988c998ed)]
    private void PartyLastMember(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        for (int i = 0; i < FieldWorld.PartySize; i++)
            if (world.PartyMembers[world.Scenario * FieldWorld.PartySize + i] is var member && member != -1) world.Variables[0] = member;
    });

    /// <summary>
    /// C0288() (slot 53, 4 sites): the first of the first scenario's party places 0..4 that holds a member (not
    /// negative). When none does, the routine returns the address it computed last, G + 0x25 (G at 0x8011A6F0).
    /// </summary>
    [EventNative("party.first_member", 0xc0c401e49971b375)]
    private void PartyFirstMember(EventNativeCall call) => NativeValue(call, 0, (world, _) =>
    {
        for (int i = 0; i < 5; i++)
            if (world.PartyMembers[i] >= 0) return world.PartyMembers[i];
        return FieldWorld.GameStateAddress + 0x25;
    });
    /// <summary>
    /// overlay_picture_task(task, picture): see <see cref="FieldOverlay.StartPicture"/>. The thirteen fingerprints are
    /// copies linked into different slots whose instructions are the same apart from slot addresses (checked by listing
    /// each one's constants and stores: flag 1017, 1, 0, 0, 0, 88, 32).
    /// </summary>
    [EventNative("overlay.picture_task", 0xaace510f7aafd9d0, 0x533e3b4fd3037c8a, 0xeba57638bf5106f7, 0x981458c5ae99957e,
        0x0d026a1c2feb7bfa, 0xd2c5770001b39f5e, 0x31c56d709ad26147, 0x8286e1b0c8c699f8, 0xc6152616820b86a0,
        0xa738029ce0664ca6, 0x6386b040e2ee395f, 0xe5f890d2a8c2b5e1, 0x82a7ee2f5e2479dd)]
    private void PictureTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartPicture(world, a[0], a[1]));

    /// <summary>C0124(task, a, b) (slots 19, 33, 43): see <see cref="FieldOverlay.StartSlot124Task"/>; the three fingerprints are copies (same instructions and constants).</summary>
    [EventNative("overlay.task_124", 0x30ae7126e110535c, 0xbe59d5820fd84f98, 0x96a18a811969894f)]
    private void Slot124Task(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot124Task(world, a[0], a[1], a[2]));
    /// <summary>
    /// C0320(actor, target) (slot 31, 4 sites, actors 110..115 towards 117): turns the actor towards the target: with
    /// d the target's position minus the actor's in whole map units (each rounded towards zero, then 16 bits), its
    /// <see cref="FieldActor.RotationY"/> becomes atan2(-dz, dx) - 1024 (<see cref="FieldWorld.Atan2"/>).
    /// </summary>
    [EventNative("actor.face_actor", 0xe8234e150e8cd71d)]
    private void ActorFaceActor(EventNativeCall call) => NativeEffect(call, 2, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        var target = world.Actor((short)a[1]).Position;
        short dx = (short)(target.X / 256 - actor.Position.X / 256), dz = (short)(target.Z / 256 - actor.Position.Z / 256);
        actor.RotationY = (short)(FieldWorld.Atan2(-dz, dx) - 1024);
    });

    /// <summary>C0352(task, actor) (slot 16, 3 sites): see <see cref="FieldOverlay.StartSlot16Task"/>.</summary>
    [EventNative("slot16.task", 0xfd62c08b0416e3ef)]
    private void Slot16Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot16Task(world, a[0], a[1]));

    /// <summary>C0386(task) (slot 32, 3 sites): <see cref="FieldOverlay.StartSlot32Task"/>, then the colour-table edit of row 8 when it does not stop.</summary>
    [EventNative("slot32.clut_task", 0x615a033f02fc1b19)]
    private void Slot32ClutTask(EventNativeCall call)
    {
        Emit(new Instruction(world =>
        {
            var a = call.Evaluate(world, 1);
            bool edits = world.Overlay.StartSlot32Task(world, a[0]);
            var edit = ClutEdit.Row(8, ClutOperation.SetSemiTransparentOpaque);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (edits) stage.EditClut(edit);
            });
        }));
    }

    /// <summary>
    /// C0361() (slot 33, 3 sites): actor 52's <see cref="FieldActor.RotationZ"/> becomes 512; actors 53 and 54 each turn
    /// by -512 about z and their box size (<see cref="FieldActor.BoxSizeX"/>…) becomes 0. The routine names the actors itself.
    /// </summary>
    [EventNative("slot33.pose_52_54", 0xf191518e7a09849d)]
    private void Slot33Pose(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.Actor(52).RotationZ = 512;
        foreach (int id in (ReadOnlySpan<int>)[53, 54])
        {
            var actor = world.Actor(id);
            actor.RotationZ = (short)(actor.RotationZ - 512);
            actor.BoxSizeX = actor.BoxSizeY = actor.BoxSizeZ = 0;
        }
    });

    /// <summary>
    /// C0364(actor, x, y, z) (slot 45, 3 sites, for example (75, 3072, 3072, 3072)): the looked-up actor's
    /// <see cref="FieldActor.ScaleX"/>, Y and Z, stored as three separate halfwords (unlike <c>actor.scale</c>).
    /// </summary>
    [EventNative("actor.scale_axes", 0xbe0aa3f490edcd1a)]
    private void ActorScaleAxes(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.ScaleX = (short)a[1]; actor.ScaleY = (short)a[2]; actor.ScaleZ = (short)a[3];
    });
    /// <summary>C0309(task) (slot 110, 4 sites): <see cref="FieldOverlay.ToggleTaskWithWord4"/> with 159.</summary>
    [EventNative("slot110.task_toggle", 0xe274342611a1b3aa)]
    private void Slot110TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTaskWithWord4(a[0], 159));

    /// <summary>C0407(task) (slot 89, 3 sites): <see cref="FieldOverlay.ToggleTaskWithWord4"/> with 512.</summary>
    [EventNative("slot89.task_toggle", 0xc1327e7535b946b4)]
    private void Slot89TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTaskWithWord4(a[0], 512));

    /// <summary>C0391(task) (slot 117, 3 sites): <see cref="FieldOverlay.ToggleTaskWithWord4"/> with var[2] (read as 16 bits).</summary>
    [EventNative("slot117.task_toggle", 0x13ddb2aefc83b508)]
    private void Slot117TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTaskWithWord4(a[0], (short)world.Variables[2]));

    /// <summary>C0377(task, mode) (slot 94, 3 sites): see <see cref="FieldOverlay.StartSlot94Task"/>.</summary>
    [EventNative("slot94.task", 0x82678ba96b950d1d)]
    private void Slot94Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot94Task(world, a[0], a[1]));

    /// <summary>C0484(task, actor, dx, dy, dz, value) (slot 15, 2 sites): see <see cref="FieldOverlay.StartSlot15Effect"/>.</summary>
    [EventNative("slot15.effect_task", 0xe38dde7703397305)]
    private void Slot15EffectTask(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartSlot15Effect(world, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>C0513(task) (slot 19, 2 sites): see <see cref="FieldOverlay.StartSlot19Task"/>.</summary>
    [EventNative("slot19.task", 0xe1d589590dd6b89a)]
    private void Slot19Task(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot19Task(world, a[0]));

    /// <summary>
    /// C0500(x, y) (slot 15, 2 sites, (0, 486) and (0, 488)): clears the semi-transparency bit of the 256 colours at
    /// VRAM (x, y), a <see cref="ClutOperation.ClearSemiTransparent"/> edit.
    /// </summary>
    [EventNative("vram.clut_opaque", 0xb5858e02351777a6)]
    private void ClutOpaque(EventNativeCall call) => Emit(new Instruction(world =>
    {
        var a = call.Evaluate(world, 2);
        var edit = new ClutEdit((short)a[0], (short)a[1], 256, 1, ClutOperation.ClearSemiTransparent);
        return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) => stage.EditClut(edit));
    }));
    /// <summary>
    /// C0107(step) (slot 28, 18 sites, steps 1..8): a room-state routine. Step 2 sets story flag 51, 4 sets 53, 7 sets
    /// 56 and 8 sets 55. Step 3 sets flag 52; then, when flag 53 is set, clears <see cref="FieldActor.Word1E"/> of
    /// actors 43, 44, 45, 31, 34 and 35, and of actors 30, 32 and 33 when flags 57, 58 and 59 are set; when flag 53 is
    /// clear it clears flags 57, 58 and 59 instead. Step 5 moves actor 50 to x 0x11000, z 0xD000 when flag 62 is set,
    /// actor 53 to 0xF000, 0x5000 when flag 63 is, and actor 56 to 0x17000, 0x5000 when flag 64 is. Other steps do
    /// nothing. Established from the routine's code (the user's allowed last resort); actors 31, 34 and 35 come from a
    /// three-halfword table in the slot's data.
    /// </summary>
    [EventNative("slot28.room_step", 0x7cd79a2072b864f1)]
    private void Slot28RoomStep(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        switch ((short)(a[0] - 2))
        {
            case 0: world.Flags[51] = 1; break;
            case 1:
                world.Flags[52] = 1;
                if (world.Flags[53] != 0)
                {
                    foreach (int id in (ReadOnlySpan<int>)[43, 31, 44, 34, 45, 35]) world.Actor(id).Word1E = 0;
                    if (world.Flags[57] != 0) world.Actor(30).Word1E = 0;
                    if (world.Flags[58] != 0) world.Actor(32).Word1E = 0;
                    if (world.Flags[59] != 0) world.Actor(33).Word1E = 0;
                }
                else world.Flags[57] = world.Flags[58] = world.Flags[59] = 0;
                break;
            case 2: world.Flags[53] = 1; break;
            case 3:
                if (world.Flags[62] != 0) { var p = world.Actor(50).Position; p.X = 0x11000; p.Z = 0xD000; }
                if (world.Flags[63] != 0) { var p = world.Actor(53).Position; p.X = 0xF000; p.Z = 0x5000; }
                if (world.Flags[64] != 0) { var p = world.Actor(56).Position; p.X = 0x17000; p.Z = 0x5000; }
                break;
            case 5: world.Flags[56] = 1; break;
            case 6: world.Flags[55] = 1; break;
        }
    });
    /// <summary>
    /// actor_hop(task, actor, height, count, frames) (slots 6 and 24, 25 sites, for example (4, 42, 12, 3, 8)): see
    /// <see cref="FieldOverlay.StartHop"/>, whose handler partition 2 bound. Argument order checked against the
    /// launcher's code: a2 is negated and shifted into the amplitude, a3 is the count, the fifth argument divides 2048.
    /// </summary>
    [EventNative("actor.hop", 0x7c03ad199a587c84)]
    private void ActorHop(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartHop(world, a[0], a[1], a[2], a[3], a[4]));
}
