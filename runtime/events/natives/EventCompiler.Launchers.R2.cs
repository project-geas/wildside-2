// SPDX-License-Identifier: AGPL-3.0-only
using System.Buffers.Binary;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R2 native routines (fingerprints ≡ 2 mod 5) that start tasks or read field state. Each behaviour was
/// established by reading the routine's code (the user's allowed last resort, local disassembly of the slot routine
/// only), written independently and checked against the arguments the scripts pass. State lives in
/// <c>FieldOverlay.Launchers.R2.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// spark_fountain(task) (2 sites, slots 3 and 4, task 13): see <see cref="FieldOverlay.StartSparks"/>; its handler
    /// is the spark fountain (0x1c6d0963657955eb). The routine's code (the user's allowed last resort) starts the task
    /// without a running check, frees the 36 sparks only when a record was free, then frees the ring sources and fills
    /// the circle and order tables, as that method does.
    /// </summary>
    [EventNative("display.spark_fountain_start", 0x1d91348391dc27aa)]
    private void SparkFountainStart(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSparks(a[0]));

    /// <summary>particles(task, ground, landing): see <see cref="FieldOverlay.StartParticles"/>. 24 sites in slots 2, 24 and 85.</summary>
    [EventNative("display.particles", 0x20feaa3cf58da5d7)]
    private void Particles(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartParticles(a[0], a[1], a[2]));

    /// <summary>slot47.mover(task, actor, direction, word): see <see cref="FieldOverlay.StartSlot47Mover"/>. 15 sites.</summary>
    [EventNative("slot47.mover", 0x1b28b5d302e10871)]
    private void Slot47Mover(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot47Mover(world, a[0], a[1], a[2], a[3]));

    /// <summary>slot66.table_toggle(task): see <see cref="FieldOverlay.ToggleSlot66Table"/>. 12 sites.</summary>
    [EventNative("slot66.table_toggle", 0xaa7e025b12f8c834)]
    private void Slot66TableToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot66Table(world, a[0]));

    /// <summary>camera.glide(task, actor, frames, mode): see <see cref="FieldOverlay.ToggleGlide"/>. 9 sites in slot 3.</summary>
    [EventNative("camera.glide", 0x4eb01062b9cca4d3)]
    private void CameraGlide(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.ToggleGlide(world, a[0], a[1], a[2], a[3]));

    /// <summary>slot3.ramp(task, rising, frames, hold): see <see cref="FieldOverlay.ToggleRamp"/>. 8 sites.</summary>
    [EventNative("slot3.ramp", 0x7e313eb3fd6c696e,
        // slot 41's copy (only link addresses differ)
        0x65d379b856d8df5f)]
    private void Slot3Ramp(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleRamp(a[0], a[1], a[2], a[3]));

    /// <summary>anchor_toggle(task, actor, x, y, z): see <see cref="FieldOverlay.ToggleAnchor"/>. 8 sites in slots 17 and 61.</summary>
    [EventNative("display.anchor_toggle", 0x5fe8750e9ad0f7b4)]
    private void AnchorToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleAnchor(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot58.spinner(task, actor, speed, crosswise): see <see cref="FieldOverlay.StartSpinner"/>. 8 sites.</summary>
    [EventNative("slot58.spinner", 0x2771c8f2ae0603a0)]
    private void Slot58Spinner(EventNativeCall call) =>
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSpinner(world, a[0], a[1], a[2], a[3]));

    /// <summary>slot26.group_release(value): see <see cref="FieldOverlay.ReleaseSlot26Group"/>; it returns 0. 7 sites.</summary>
    [EventNative("slot26.group_release", 0xd81c05327eeac4d9)]
    private void Slot26GroupRelease(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.Overlay.ReleaseSlot26Group(a[0]));

    /// <summary>slot31.toggle(task, mode): see <see cref="FieldOverlay.ToggleSlot31"/>. 6 sites.</summary>
    [EventNative("slot31.toggle", 0x99c5410820798747)]
    private void Slot31ModeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot31(world, a[0], a[1]));

    /// <summary>slot40.actor_toggle(task, actor): see <see cref="FieldOverlay.ToggleSlot40Actor"/>. 6 sites.</summary>
    [EventNative("slot40.actor_toggle", 0x522d8e73bbfd8fbe)]
    private void Slot40ActorToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot40Actor(world, a[0], a[1]));

    /// <summary>
    /// Slot 4's fountain story routine (18 sites, no arguments): see <see cref="FieldWorld.Slot4Fountain"/>. Its three
    /// actor ids are the three halfwords of slot 4's data at 0x80152C84, which the routine copies before it runs (as
    /// does <c>story.slot4_clear_1e</c>); they are read from the installed slot here.
    /// </summary>
    [EventNative("story.slot4_fountain", 0xa84be545ebcebdc9)]
    private void Slot4Fountain(EventNativeCall call)
    {
        const uint table = 0x80152C84;
        if (Slot.Index != 4 || !Slot.Contains(table + 5))
            throw Fail(EventFault.BadOperand, $"the slot 4 fountain routine is linked in slot {Slot.Index}, whose actor table is not established");
        var bytes = Slot.Image.Span[(int)(table - EventSlot.Base)..];
        short[] actors = [BinaryPrimitives.ReadInt16LittleEndian(bytes), BinaryPrimitives.ReadInt16LittleEndian(bytes[2..]), BinaryPrimitives.ReadInt16LittleEndian(bytes[4..])];
        NativeEffect(call, 0, (world, _) => world.Slot4Fountain(actors));
    }

    /// <summary>data_channel(task, channel, address): see <see cref="FieldOverlay.SetDataChannel"/>. 4 sites in slots 2 and 27.</summary>
    [EventNative("display.data_channel", 0x491056a578e596f3)]
    private void DataChannel(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.SetDataChannel(a[0], a[1], a[2]));

    /// <summary>slot17.actor_task(task, actor): see <see cref="FieldOverlay.StartSlot17Actor"/>. 4 sites.</summary>
    [EventNative("slot17.actor_task", 0x920ccea43aff25cc)]
    private void Slot17ActorTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot17Actor(world, a[0], a[1]));

    /// <summary>slot28.toggle(task): see <see cref="FieldOverlay.ToggleSlot28"/>. 4 sites.</summary>
    [EventNative("slot28.toggle", 0x46b18bf99ec6de4a)]
    private void Slot28Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot28(a[0]));

    /// <summary>slot34.contact(): <see cref="FieldOverlay.Slot34Contact"/>, to the result register. 4 sites.</summary>
    [EventNative("slot34.contact", 0x41cac2798d81f677)]
    private void Slot34Contact(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Overlay.Slot34Contact);

    /// <summary>slot43.toggle(task, value): see <see cref="FieldOverlay.ToggleSlot43"/>. 4 sites.</summary>
    [EventNative("slot43.toggle", 0x75b01d00851a5060)]
    private void Slot43Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot43(a[0], a[1]));

    /// <summary>
    /// slot48.actor_byte_48(actor, value) (4 sites): the looked-up actor's (id taken as 16 bits)
    /// <see cref="FieldActor.Byte48"/> = the value's low byte. The routine's value is an address and not meaningful.
    /// </summary>
    [EventNative("slot48.actor_byte_48", 0xb0a6859dbeac4dab)]
    private void Slot48ActorByte48(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor((short)a[0]).Byte48 = (byte)a[1]);

    /// <summary>slot49.party_reset(scenario): see <see cref="FieldWorld.ResetSlot49Party"/>; its value goes to the result register. 4 sites.</summary>
    [EventNative("slot49.party_reset", 0xf4bcac857bb86c0f)]
    private void Slot49PartyReset(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.ResetSlot49Party(a[0]));

    /// <summary>slot73.toggle(task, value): see <see cref="FieldOverlay.ToggleSlot73Task5"/>. 4 sites.</summary>
    [EventNative("slot73.task5_toggle", 0x8e5fb97d1f9e3f35)]
    private void Slot73Task5Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot73Task5(a[0], a[1]));

    /// <summary>scenario.mark_with_leader_words(first, second, a, b, c, d): see <see cref="FieldWorld.MarkWithLeaderWords"/>. 3 sites.</summary>
    [EventNative("scenario.mark_with_leader_words", 0x310b6da4bf38a1f6)]
    private void MarkWithLeaderWords(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.MarkWithLeaderWords(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>slot28.leader_in_box(actor): see <see cref="FieldWorld.LeaderInBox"/>; to the result register. 3 sites.</summary>
    [EventNative("slot28.leader_in_box", 0xcb5e8dbadd192aaf)]
    private void Slot28LeaderInBox(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.LeaderInBox(a[0]));

    /// <summary>
    /// slot39.box_117() (3 sites): actor 117's box size becomes 16, 32, 16 (<see cref="FieldActor.BoxSizeX"/>, Y, Z).
    /// The routine's value is an address and not meaningful.
    /// </summary>
    [EventNative("slot39.box_117", 0xb501a09bed3ce00e)]
    private void Slot39Box117(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        var actor = world.Actor(117);
        actor.BoxSizeX = 16; actor.BoxSizeY = 32; actor.BoxSizeZ = 16;
    });

    /// <summary>
    /// character.restore_byte_a1(character) (3 sites in slots 39, 49 and 61): the character's
    /// <see cref="FieldCharacter.ByteA1"/> takes back <see cref="FieldOverlay.SavedCharacterByte"/>, which
    /// <c>game.swap_record_byte</c> saved. The routine's value is an address and not meaningful.
    /// </summary>
    [EventNative("character.restore_byte_a1", 0x249c92794248ace9)]
    private void RestoreCharacterByte(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Characters[a[0]].ByteA1 = world.Overlay.SavedCharacterByte);

    /// <summary>slot97.toggle(task, mode): see <see cref="FieldOverlay.ToggleSlot97Mode"/>. 3 sites.</summary>
    [EventNative("slot97.mode_toggle", 0x1d15db3bc4d01351)]
    private void Slot97ModeToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot97Mode(a[0], a[1]));

    /// <summary>slot86.toggle(task): see <see cref="FieldWorld.ToggleSlot86"/>. 3 sites.</summary>
    [EventNative("slot86.toggle", 0x2aab68935ce7bb35)]
    private void Slot86Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.ToggleSlot86(a[0]));

    /// <summary>slot59.block78_is_14(): see <see cref="FieldWorld.FieldBlock78Is14"/>; its value goes to the result register. 16 sites.</summary>
    [EventNative("slot59.block78_is_14", 0x01dc055435226586)]
    private void Slot59Block78(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.FieldBlock78Is14());
}
