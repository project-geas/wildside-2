// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 slot-specific natives (fingerprints that are 1 mod 5). Each behaviour was established by reading the
/// routine's code in the installed slot (the user's allowed last resort) and is written independently; the state lives
/// in <c>FieldOverlay.Scenes.R1.cs</c>.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 30 scene_step(n), 18 sites: see <see cref="FieldOverlay.Slot30SceneStep"/>.</summary>
    [EventNative("slot30.scene_step", 0x22304dba48a7b803)]
    private void Slot30SceneStepR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.Slot30SceneStep(world, a[0]));

    /// <summary>Slot 30 rays_toggle(task), 3 sites (task 12): see <see cref="FieldOverlay.ToggleSlot30Rays"/>.</summary>
    [EventNative("slot30.rays_toggle", 0x10710952aa20995b)]
    private void Slot30RaysToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot30Rays(world, a[0]));

    /// <summary>ambient_sound(task, data, interval, frames), 5 sites in slots 3, 4 and 26: see <see cref="FieldOverlay.AddAmbientSound"/>.</summary>
    [EventNative("ambient.sound", 0x36a04ac0a707547b)]
    private void AmbientSoundR1(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 4, (world, a) => world.Overlay.AddAmbientSound(slot, a[0], a[1], a[2], a[3]));
    }

    /// <summary>actor_lift(task, actor, height, frames, absolute), 6 sites in slots 35 and 38: see <see cref="FieldOverlay.StartLift"/>.</summary>
    [EventNative("actor.lift", 0x422bff12b7eeee91)]
    private void ActorLiftR1(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartLift(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 85 lightning_toggle(task), 8 sites: see <see cref="FieldOverlay.ToggleLightning"/>.</summary>
    [EventNative("slot85.lightning", 0x85ac18766dfe3841)]
    private void Slot85LightningR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleLightning(world, a[0]));

    /// <summary>Slot 117 motion_blend_toggle(task, actor, mode), 8 sites: see <see cref="FieldOverlay.ToggleMotionBlend"/>.</summary>
    [EventNative("slot117.motion_blend", 0x05194bfa32cdfa24)]
    private void Slot117MotionBlendR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleMotionBlend(world, a[0], a[1], a[2]));

    /// <summary>Slot 61 mark(task, actor, value), 8 sites: see <see cref="FieldOverlay.MarkSlot61"/>.</summary>
    [EventNative("slot61.mark", 0xb909e8576b832445)]
    private void Slot61MarkR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.MarkSlot61(world, a[0], a[1], a[2]));

    /// <summary>Slot 52 toggle(task, a, b, c, d), 8 sites: see <see cref="FieldOverlay.ToggleSlot52"/>.</summary>
    [EventNative("slot52.toggle", 0x6aef71ccff7a3568)]
    private void Slot52ToggleR1(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.ToggleSlot52(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>swirl_toggle(task, x, y, z), 6 sites in slots 15 and 33: see <see cref="FieldOverlay.ToggleSwirl"/>.</summary>
    [EventNative("swirl.toggle", 0x33b4a07b639303da)]
    private void SwirlToggleR1(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSwirl(world, a[0], a[1], a[2], a[3]));

    /// <summary>tint_toggle(task, a, b, red, green, blue), 5 sites in slots 55 and 77: see <see cref="FieldOverlay.ToggleTint"/>.</summary>
    [EventNative("tint.toggle", 0x15d37444aba41d2e)]
    private void TintToggleR1(EventNativeCall call) => NativeEffect(call, 6, (world, a) => world.Overlay.ToggleTint(a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>Slot 113 actor_task(task, actor, value), 5 sites: see <see cref="FieldOverlay.StartSlot113Task"/>.</summary>
    [EventNative("slot113.actor_task", 0x45f1062b06866187)]
    private void Slot113ActorTaskR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot113Task(world, a[0], a[1], a[2]));

    /// <summary>Slot 5 flags_inverted(actor, clear, low, high, word50), 5 sites: see <see cref="FieldActor.ChangeFlagsInverted"/> (the actor by id, 16 bits).</summary>
    [EventNative("slot5.flags_inverted", 0xa71ca5d4c9677fad)]
    private void Slot5FlagsInvertedR1(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Actor((short)a[0]).ChangeFlagsInverted(a[1], a[2], a[3], a[4]));

    /// <summary>set_party(a, b, c, d, e, f), 5 sites in slots 7, 39, 40 and 69: see <see cref="FieldWorld.SetScenarioParty"/>.</summary>
    [EventNative("party.set_scenario", 0x68bf5afb88869f65)]
    private void SetScenarioPartyR1(EventNativeCall call) => NativeEffect(call, 6, (world, a) => world.SetScenarioParty(a));

    /// <summary>Slot 14 room_setup(), 6 sites: see <see cref="FieldWorld.Slot14RoomSetup"/>.</summary>
    [EventNative("slot14.room_setup", 0x230a2b89c7810319)]
    private void Slot14RoomSetupR1(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Slot14RoomSetup());

    /// <summary>Slot 92 take_pair(), 1 site: see <see cref="FieldWorld.TakeGamePair"/>.</summary>
    [EventNative("slot92.take_pair", 0x90b27202f5fdc6d4)]
    private void Slot92TakePairR1(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.TakeGamePair());

    /// <summary>Slot 32 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleSlot32"/>.</summary>
    [EventNative("slot32.toggle_leader", 0x982a448eedfe6c26)]
    private void Slot32ToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot32(world, a[0]));

    /// <summary>toggle_clear4(task), 3 sites in slots 25 and 50: see <see cref="FieldOverlay.ToggleClearing"/>.</summary>
    [EventNative("task.toggle_clear4", 0x4ed35365e1720e55)]
    private void ToggleClear4R1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleClearing(a[0]));

    /// <summary>
    /// toggle_arg(task, value), 3 sites in slots 26, 38 and 118: a running task stops; otherwise the first free record
    /// starts it with +4 = value and +6 = 0 (<see cref="FieldOverlay.ToggleSeeded"/>; none free: the retail routine writes
    /// past the records, not modelled).
    /// </summary>
    [EventNative("task.toggle_arg_zero", 0xb96280fa73c9f9cd)]
    private void ToggleArgZeroR1(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSeeded(a[0], (short)a[1], 0));

    /// <summary>
    /// party_first_to_var(i), 3 sites in slots 32, 49 and 53: var[i] = 0 when the first place of the current scenario's
    /// list (<see cref="FieldWorld.PartyMembers"/>) is 0 (Ashley), otherwise 1 (an empty place, -1, gives 1 too).
    /// </summary>
    [EventNative("party.first_to_var", 0x269415ea186815c4)]
    private void PartyFirstToVariableR1(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.PartyMembers[world.Scenario * FieldWorld.PartySize] != 0 ? 1 : 0);

    /// <summary>Slot 38 actor_box_16_32(actor), 3 sites: the actor's box size (<see cref="FieldActor.BoxSizeX"/>…) becomes 16, 32, 16 (the actor by id, 16 bits).</summary>
    [EventNative("slot38.box_16_32", 0x9ad638644aedf579)]
    private void Slot38BoxR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        actor.BoxSizeX = 16; actor.BoxSizeY = 32; actor.BoxSizeZ = 16;
    });

    /// <summary>Slot 45 toggle(task), 3 sites: see <see cref="FieldOverlay.ToggleSlot45"/>.</summary>
    [EventNative("slot45.toggle_clear", 0x04fd4fa9f4b1501e)]
    private void Slot45ToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot45(a[0]));

    /// <summary>Slot 65 toggle(task), 3 sites: see <see cref="FieldOverlay.ToggleSlot65"/>.</summary>
    [EventNative("slot65.toggle_clear", 0xabaebe7156b2e82a)]
    private void Slot65ToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot65(a[0]));

    /// <summary>Slot 28 start(task, actor, unused), 3 sites: see <see cref="FieldOverlay.StartSlot28"/>.</summary>
    [EventNative("slot28.start", 0x4dd9e413c24f4756)]
    private void Slot28StartR1(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot28(a[0], a[1]));

    /// <summary>Slot 38 grow_toggle(task, actor, mode), 4 sites: see <see cref="FieldOverlay.ToggleSlot38Grow"/>.</summary>
    [EventNative("slot38.grow_toggle", 0x41fbff3cad1cf97d)]
    private void Slot38GrowR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleSlot38Grow(world, a[0], a[1], a[2]));

    /// <summary>Slot 26 add(task, actor, a, b), 3 sites: see <see cref="FieldOverlay.AddSlot26"/>.</summary>
    [EventNative("slot26.add", 0xe29386f35745521c)]
    private void Slot26AddR1(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.AddSlot26(world, a[0], a[1], a[2], a[3]));

    /// <summary>
    /// name_card(task, picture), 20 sites in 15 slots: <see cref="FieldOverlay.StartNameCard"/>. These 15 fingerprints are
    /// further copies of the name card launcher bound in <c>EventCompiler.TailP3.cs</c>, each checked by running its
    /// code on a local interpreter (the user's allowed last resort): the slot's flag test of 1017, the running-task test,
    /// a free record, then 1, 0, 0, 0, 88, 32 into the card's block (+6, +4, +2, +0, +8, +10) and the picture.
    /// </summary>
    [EventNative("name_card_r1",
        0x454b913dd85b00c7, 0xeab89b24deea26f3, 0x54a59c64bc1a91a7, 0x64e617a75891e87e, 0xcbe48649212e4d7a, 0x2b6f5beb4b2dfdad,
        0xf6a9cfd1af1bc06f, 0x78dfea5bda75fcce, 0x60c507116ef425da, 0xba12787ee3ef861f, 0xe10aa906a8b9de6f, 0xa33f37616679a9b5,
        0xb448a35c5e73d665, 0xe702b4a295519d4a, 0x54fad8a012ee62ca)]
    private void NameCardLauncherR1(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartNameCard(world, a[0], a[1]));

    /// <summary>Slot 53 toggle(task, value), 1 site: see <see cref="FieldOverlay.ToggleSlot53"/>.</summary>
    [EventNative("slot53.toggle", 0x1b205a2faf7beb89)]
    private void Slot53ToggleR1(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot53(a[0], a[1]));

    /// <summary>sphere_burst(task, actor, dx, dy, dz), 5 sites in slots 21, 37, 60 and 85: see <see cref="FieldOverlay.StartSphereBurst"/>.</summary>
    [EventNative("sphere.burst", 0x0c89c51c0d21afa6)]
    private void SphereBurstR1(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSphereBurst(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 61 pair(task, actor, a, b), 3 sites: see <see cref="FieldOverlay.PairSlot61"/>.</summary>
    [EventNative("slot61.pair", 0x404967a919a9a733)]
    private void Slot61PairR1(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.PairSlot61(world, a[0], a[1], a[2], a[3]));

    /// <summary>actor_swirl(task, actor, dx, dy, dz, e, f), 3 sites in slot 66: see <see cref="FieldOverlay.ToggleActorSwirl"/>.</summary>
    [EventNative("swirl.actor_toggle", 0x088d4b779de31f8a)]
    private void ActorSwirlR1(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.ToggleActorSwirl(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>A copy of task_toggle (stop the record running the id, else start it in the first free one), 4 sites in slot 69: <see cref="FieldOverlay.ToggleTask"/>.</summary>
    [EventNative("task.toggle_r1", 0x956f6168b8b5b24d)]
    private void TaskToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleTask(a[0]));

    /// <summary>A copy of task_stop (free the first record running the id), 3 sites in slot 31: <see cref="FieldOverlay.StopTask"/>.</summary>
    [EventNative("task.stop_r1", 0xc553000739b465ab)]
    private void TaskStopR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StopTask(a[0]));
}
