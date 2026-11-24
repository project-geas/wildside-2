// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-0 native routines: fingerprints that are 0 mod 5, most of them local to one or a few slots. Each behaviour
/// was established by reading the routine's code (the user's allowed last resort) and is written independently; the
/// state they fill lives in <c>FieldOverlay.TailP0.cs</c> and <c>FieldWorld.TailP0.cs</c>. A routine whose return
/// value is not meaningful (a pointer left in v0) leaves the result register unchanged.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>Slot 86 direction_to_vars(data), 50 sites: see <see cref="FieldWorld.DirectionToVariables"/> with the halfword at data + 6.</summary>
    [EventNative("slot86.direction_vars", 0x45b2c103a15eef26)]
    private void DirectionVariables(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 1, (world, a) => world.DirectionToVariables(FieldOverlay.DataHalfOf(slot, a[0], 3)));
    }

    /// <summary>Slot 86 row launcher(task, data), 50 sites: see <see cref="FieldOverlay.PlaceActorRow"/>.</summary>
    [EventNative("slot86.actor_row", 0x1a3e4bab63a1bf91)]
    private void ActorRow(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.PlaceActorRow(world, slot, a[0], a[1]));
    }

    /// <summary>Slot 53 actor.mark_69(actor), 48 sites: entry +0x48 of the actor becomes 69.</summary>
    [EventNative("actor.mark_69", 0x1126bb0086eaa0be)]
    private void ActorMark69(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Byte48 = 69);

    /// <summary>actor_hop_counted(task, actor, height, count, frames), 47 sites in 11 slots: see <see cref="FieldOverlay.StartCountedHop"/>.</summary>
    [EventNative("actor.hop_counted", 0x99b7a770e504c429)]
    private void ActorHopCounted(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartCountedHop(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 40 toggle(task, value), 40 sites: see <see cref="FieldOverlay.ToggleWithValue"/>.</summary>
    [EventNative("slot40.toggle_value", 0xaacc0b99298d8610)]
    private void ToggleValue(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot40Value(a[0], a[1]));

    /// <summary>actor_pop_position(actor), 38 sites in 7 slots: see <see cref="FieldOverlay.PopPosition"/>.</summary>
    [EventNative("actor.pop_position", 0xf6e88b314388d021)]
    private void ActorPopPosition(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.PopPosition(world.Actor(EventActor.WithId((short)a[0]))));

    /// <summary>actor_move(task, actor, x, y, z, speed, absolute), 33 sites in 14 slots: see <see cref="FieldOverlay.StartMove"/>.</summary>
    [EventNative("actor.move", 0xa700b4aa82008a1e)]
    private void ActorMove(EventNativeCall call) =>
        NativeEffect(call, 7, (world, a) => world.Overlay.StartMove(world, a[0], a[1], a[2], a[3], a[4], a[5], a[6]));

    /// <summary>Slot 59 table routine(task, key, a, b), 32 sites: see <see cref="FieldOverlay.PutTriple"/>.</summary>
    [EventNative("slot59.triple", 0x71356b046d4eb2e4)]
    private void PutTriple(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.PutTriple(a[0], a[1], a[2], a[3]));

    /// <summary>Slot 45 turn routine(task, actor), 22 sites: see <see cref="FieldOverlay.StartTurn"/>.</summary>
    [EventNative("slot45.turn", 0xf4f38c69c1c718b1)]
    private void StartTurn(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartTurn(world, a[0], a[1]));

    /// <summary>Slot 45 counter routine(task, value), 16 sites: see <see cref="FieldOverlay.StartCounter"/>.</summary>
    [EventNative("slot45.counter", 0x44ea8508ae49c756)]
    private void StartCounter(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartCounter(a[0], a[1]));

    /// <summary>Slot 27 yaw task(task, actor), 18 sites: see <see cref="FieldOverlay.StartYawTask"/>.</summary>
    [EventNative("slot27.yaw_task", 0x4e0788b5d2f211ea)]
    private void StartYawTask(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartYawTask(world, a[0], a[1]));

    /// <summary>
    /// actor_hide_flag(actor, clear), 18 sites in 6 slots: flags +0x50 bit 0x40 of the actor is set when
    /// <c>clear</c> is 0 and cleared otherwise.
    /// </summary>
    [EventNative("actor.flag50_40", 0xa959ca86a0e0de9b)]
    private void ActorFlag40(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Actor(EventActor.WithId((short)a[0])).MarkFlag40(a[1]));

    /// <summary>actor_mark_200(actor), 18 sites in 6 slots: sets flags +0x50 bit 0x200 of the actor (the bit the jump routines also set).</summary>
    [EventNative("actor.flag50_200", 0xbf602017f21ed927)]
    private void ActorFlag200(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Flags50 |= 0x200);

    /// <summary>leader_save_position(), 11 sites in 10 slots: see <see cref="FieldOverlay.SaveLeaderPosition"/>.</summary>
    [EventNative("leader.save_position", 0xfa6c38f9517d5fc4)]
    private void SaveLeaderPosition(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SaveLeaderPosition(world));

    /// <summary>A routine whose code is a bare return, 9 sites: nothing.</summary>
    [EventNative("overlay.nothing", 0x4be1343fa7a2ff4c)]
    private void Nothing(EventNativeCall call) => NativeEffect(call, 0, (_, _) => { });

    /// <summary>game.word0(value), 5 sites in 2 slots: see <see cref="FieldWorld.GameWord0"/>.</summary>
    [EventNative("game.word0", 0x9b3c960c6b3edfb5)]
    private void GameWord0(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.GameWord0 = a[0]);

    /// <summary>list_add(task, value), 10 sites in 9 slots: see <see cref="FieldOverlay.AddToValueList"/>.</summary>
    [EventNative("overlay.list_add", 0x178b255ed025c0b4)]
    private void AddToValueList(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.AddToValueList(a[0], a[1]));

    /// <summary>colour_fade(task, actor, red, green, blue, frames), 21 sites in 8 slots: see <see cref="FieldOverlay.StartScaledColourFade"/>.</summary>
    [EventNative("actor.colour_fade", 0xca3a03352cb49d49)]
    private void ScaledColourFade(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartScaledColourFade(world, a[0], a[1], a[2], a[3], a[4], a[5]));

    /// <summary>Slot 31 pick(n), 16 sites: see <see cref="FieldOverlay.PickActor"/>.</summary>
    [EventNative("slot31.pick_actor", 0xb64ec238ceddce6b)]
    private void PickActor(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 1, (world, a) => world.Overlay.PickActor(world, slot, a[0]));
    }

    /// <summary>Slot 38 colour save(task, actor), 13 sites: see <see cref="FieldOverlay.SaveActorColour"/>.</summary>
    [EventNative("slot38.save_colour", 0x835145839c07aea1)]
    private void SaveActorColour(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.SaveActorColour(world, a[0], a[1]));

    /// <summary>
    /// Slot 61 actor_set_scale(actor, x, y, z), 11 sites: model +0x10, +0x12, +0x14 take the three values as separate
    /// halfwords (unlike <c>actor.scale</c>, which packs the first two into one word).
    /// </summary>
    [EventNative("slot61.actor_scale", 0x224de42400509b55, 0x386fc241893ae28f)]
    private void ActorScaleHalves(EventNativeCall call) => NativeEffect(call, 4, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId((short)a[0]));
        actor.ScaleX = (short)a[1]; actor.ScaleY = (short)a[2]; actor.ScaleZ = (short)a[3];
    });

    /// <summary>Slot 54 routine(task, value, data), 10 sites: see <see cref="FieldOverlay.StartSlot54Task"/>.</summary>
    [EventNative("slot54.task", 0x09fbf3d2a5d5acb1)]
    private void Slot54Task(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.StartSlot54Task(a[0], a[1], a[2]));

    /// <summary>
    /// Slot 32 routine(actor), 8 sites: unless bit 0 of a slot global byte is set, the actor's entry +0x59 becomes 1
    /// when it is not 2. The global is not written by any partition-0 routine; it is <see cref="FieldOverlay.Slot32Lock"/>.
    /// </summary>
    [EventNative("slot32.actor_mark", 0x4109c32b9388c43b)]
    private void Slot32ActorMark(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.MarkSlot32(world.Actor(EventActor.WithId((short)a[0]))));

    /// <summary>Slot 62 toggle(task, actor), 8 sites: see <see cref="FieldOverlay.ToggleSlot62Task"/>.</summary>
    [EventNative("slot62.toggle", 0x61fcc5b3d6c7fceb)]
    private void Slot62Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot62Task(world, a[0], a[1]));

    /// <summary>Slot 59 jump(task, actor, x, y, z), 15 sites: see <see cref="FieldOverlay.StartPointJump"/>.</summary>
    [EventNative("slot59.point_jump", 0x10bc7b11e57af3bb)]
    private void PointJump(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.StartPointJump(world, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 51 toggle(task, actor), 9 sites: see <see cref="FieldOverlay.ToggleSlot51Task"/>.</summary>
    [EventNative("slot51.toggle", 0x09aa2411bf2fb4f5)]
    private void Slot51Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot51Task(world, a[0], a[1]));

    /// <summary>Slot 26 routine(task, value), 7 sites: see <see cref="FieldOverlay.AddSlot26Group"/>.</summary>
    [EventNative("slot26.group", 0x64ae41d116014019)]
    private void Slot26Group(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.AddSlot26Group(a[0], a[1]));

    /// <summary>
    /// Slot 35 stop(task), 6 sites: frees the first record running the task and clears a slot global byte
    /// (<see cref="FieldOverlay.Slot35Byte"/>); no such record: nothing.
    /// </summary>
    [EventNative("slot35.stop", 0xac63848219426a5f)]
    private void Slot35Stop(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.StopSlot35Task(a[0]));

    /// <summary>
    /// Slot 40 toggle(task), 6 sites: stops the task when it runs; otherwise starts it (no free record: no start) and
    /// clears a slot global halfword (<see cref="FieldOverlay.Slot40Counter"/>).
    /// </summary>
    [EventNative("slot40.toggle", 0x7b5e98d5178dc796)]
    private void Slot40Toggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot40CounterTask(a[0]));

    /// <summary>Slot 31 timer(task, frames), 5 sites: see <see cref="FieldOverlay.StartSlot31Timer"/>.</summary>
    [EventNative("slot31.timer", 0x2bea68e4a9d00b4e)]
    private void Slot31Timer(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot31Timer(world, a[0], a[1]));

    /// <summary>Slot 57 toggle(task), 5 sites: see <see cref="FieldOverlay.ToggleSlot57Task"/>.</summary>
    [EventNative("slot57.toggle", 0xaf898e942460dd64)]
    private void Slot57Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot57Task(a[0]));

    /// <summary>Slot 115 toggle(task), 5 sites: see <see cref="FieldOverlay.ToggleClearedTask"/>.</summary>
    [EventNative("slot115.toggle", 0x928cc66b4a67caaa)]
    private void Slot115Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleClearedTask(a[0]));

    /// <summary>Slot 17 toggle(task, value), 4 sites: see <see cref="FieldOverlay.ToggleSlot17Task"/>.</summary>
    [EventNative("slot17.toggle", 0x06a9d53fb3dde1ef)]
    private void Slot17Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot17Task(world, a[0], a[1]));

    /// <summary>Slot 19 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleSlot19Task"/>.</summary>
    [EventNative("slot19.toggle", 0x351f93492a129a57)]
    private void Slot19Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot19Task(a[0]));

    /// <summary>Slot 31 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleThreeClearedTask"/>.</summary>
    [EventNative("slot31.toggle", 0x1a82a0c7f753460f)]
    private void Slot31Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleThreeClearedTask(a[0]));

    /// <summary>Slot 56 cam_save(), 4 sites: see <see cref="FieldOverlay.SaveCamera"/>.</summary>
    [EventNative("camera.save", 0xccdc5edb1cded005)]
    private void CameraSave(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SaveCamera(world.Camera));

    /// <summary>Slot 56 cam_restore(), 4 sites: see <see cref="FieldOverlay.RestoreCamera"/>.</summary>
    [EventNative("camera.restore", 0xc7af57c9ccb21c17)]
    private void CameraRestore(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.RestoreCamera(world.Camera));

    /// <summary>
    /// Slot 32 routine(), 4 sites: in the G+0x818 block, +0x64 (s16) and +0x6C (u8) become 1 and +0x66 (s16) takes the
    /// leader record's byte +0x15, sign-extended. See <see cref="FieldWorld.FieldBlock64"/>.
    /// </summary>
    [EventNative("slot32.field_block", 0x054c7472c16435b2)]
    private void Slot32FieldBlock(EventNativeCall call) =>
        NativeEffect(call, 0, (world, _) => world.SetSlot32FieldBlock());

    /// <summary>Slot 32 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleSlot32Task"/>.</summary>
    [EventNative("slot32.toggle", 0x83034fd553b78fc3)]
    private void Slot32Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot32Task(world, a[0]));

    /// <summary>
    /// Slot 43 routine(actor), 4 sites: when the actor's entry +0x59 is 0 it becomes 1, +0x4A clears and +0x49 takes a
    /// value chosen by the actor id: 127 gives 3, 128 gives 0, 129 gives 2, 130 gives 1; any other id leaves it.
    /// </summary>
    [EventNative("slot43.actor_mark", 0xc68e1231707ce990)]
    private void Slot43ActorMark(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId(a[0])).MarkSlot43(a[0]));

    /// <summary>Slot 52 routine(task, value, a, b, c), 4 sites: see <see cref="FieldOverlay.StartSlot52Task"/>.</summary>
    [EventNative("slot52.task", 0x643d896a2c18c4c0)]
    private void Slot52Task(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot52Task(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>
    /// Slot 62 actor_arc_mark(actor, set), 4 sites: on an actor whose flags +0x50 have bit 0x4000, sets bit 0x200 when
    /// <c>set</c> is non-zero and clears it otherwise; other actors are left.
    /// </summary>
    [EventNative("slot62.arc_mark", 0x0c8940fd813b4f57)]
    private void Slot62ArcMark(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Actor(EventActor.WithId(a[0])).MarkArc(a[1]));

    /// <summary>Slot 80 stop(task), 4 sites: clears <see cref="FieldOverlay.Slot80A"/> and <see cref="FieldOverlay.Slot80B"/> and stops the task.</summary>
    [EventNative("slot80.stop", 0x32ed63f1e42af891)]
    private void Slot80Stop(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.StopSlot80Task(a[0]));

    /// <summary>Slot 81 toggle(task), 4 sites: a running task stops; otherwise it starts (no free record: nothing) and <see cref="FieldOverlay.Slot81Counter"/> clears.</summary>
    [EventNative("slot81.toggle", 0x8fc157a63f788f05)]
    private void Slot81Toggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot81Task(a[0]));

    /// <summary>Slot 113 toggle(task), 4 sites: see <see cref="FieldOverlay.ToggleSlot113Task"/>.</summary>
    [EventNative("slot113.toggle", 0xa3aac9ee12de1246)]
    private void Slot113Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot113Task(a[0]));

    /// <summary>Slot 3 actor motion(actor, motion), 3 sites: model +0x00 (<see cref="FieldActor.Motion"/>) of the actor (id taken as 16 bits).</summary>
    [EventNative("slot3.actor_motion", 0x95ec54b4db7b48fc)]
    private void Slot3ActorMotion(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Motion = (short)a[1]);

    /// <summary>Slot 28 routine(i), 3 sites: var[i] = the leader record's byte +0x15, sign-extended (<see cref="FieldWorld.LeaderByte15"/>).</summary>
    [EventNative("leader.record15_to_var", 0x80d9871fd829465c)]
    private void LeaderRecordToVariable(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.LeaderByte15);

    /// <summary>Slot 33 start(task), 3 sites: starts the task in the first free record (none: nothing) with +4 cleared.</summary>
    [EventNative("slot33.start", 0xcb200f3022179bcd)]
    private void Slot33Start(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot33Task(a[0]));

    /// <summary>Slot 40 release(key), 3 sites: every one of the three entries whose key word equals <c>key</c> gets state 2.</summary>
    [EventNative("slot40.release", 0x0ee27559aac38600)]
    private void Slot40Release(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ReleaseSlot40(a[0]));

    /// <summary>Slot 0 routine(mode), 2 sites: <see cref="FieldWorld.FieldBlockCC"/> = mode, <see cref="FieldWorld.FieldBlockCE"/> = 0.</summary>
    [EventNative("slot0.field_mode", 0xe4baabeb656922dc)]
    private void Slot0FieldMode(EventNativeCall call) => NativeEffect(call, 1, (world, a) => { world.FieldBlockCC = (short)a[0]; world.FieldBlockCE = 0; });

    /// <summary>Slot 1 routine(x, y, z), 2 sites: <see cref="FieldWorld.FieldBlockCC"/> = 2 and the leader stands at (x, y, z) map units.</summary>
    [EventNative("slot1.place_leader", 0xe07a77a323f42420)]
    private void Slot1PlaceLeader(EventNativeCall call) =>
        NativeEffect(call, 3, (world, a) => world.PlaceLeader(a[0], a[1], a[2]));

    /// <summary>
    /// Slot 36 routine(), 3 sites: when the current scenario's second progress half-word (G+0x18 + 2s, see
    /// <see cref="FieldWorld.ScenarioProgress"/>) is 494, runs <see cref="FieldOverlay.StartSlot36Effect"/> with task 11
    /// and actor 60.
    /// </summary>
    [EventNative("slot36.effect", 0xefa38a1ea0d62cac)]
    private void Slot36Effect(EventNativeCall call) =>
        NativeEffect(call, 0, (world, _) => world.CheckSlot36Effect());

    /// <summary>Slot 19 routine(task, angle), 2 sites: see <see cref="FieldOverlay.StartSlot19AngleTask"/>; its comparison is the result.</summary>
    [EventNative("slot19.task", 0x5505cf5f7aa0677b)]
    private void Slot19AngleTask(EventNativeCall call) => NativeValue(call, 2, (world, a) => world.Overlay.StartSlot19AngleTask(world, a[0], a[1]));

    /// <summary>Slot 22 routine(actor), 2 sites: var[0] = 1 when the actor's x is below the leader's, otherwise 0.</summary>
    [EventNative("slot22.left_of_leader", 0xfad41f8eef19071d)]
    private void Slot22LeftOfLeader(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.LeftOfLeaderToVariable(world.Actor(EventActor.WithId((short)a[0]))));

    /// <summary>Slot 25 routine(), 2 sites: clears <see cref="FieldOverlay.Slot25Bytes"/>.</summary>
    [EventNative("slot25.clear", 0xdae79e72dca0e591)]
    private void Slot25Clear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => System.Array.Clear(world.Overlay.Slot25Bytes));

    /// <summary>Slot 30 routine(actor), 2 sites: clears bit 0x20 of the actor's flags +0x50.</summary>
    [EventNative("slot30.flag50_20_clear", 0x3627e2da85ae0df8)]
    private void Slot30FlagClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId((short)a[0]));
        actor.Flags50 = (ushort)(actor.Flags50 & ~0x20);
    });

    /// <summary>Slot 30 routine(actor), 2 sites: sets bit 0x20 of the actor's flags +0x50.</summary>
    [EventNative("slot30.flag50_20_set", 0xc11b6bd680a74a91)]
    private void Slot30FlagSet(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId((short)a[0])).Flags50 |= 0x20);

    /// <summary>Slot 30 routine(), 2 sites: returns the leader record's byte +0x15, sign-extended.</summary>
    [EventNative("leader.record15", 0x1ec347a661693ec2)]
    private void LeaderByte15(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.LeaderByte15);

    /// <summary>Slot 36 routine(i), 2 sites: var[i] = 1 when <see cref="FieldWorld.FieldSubBlock27D4"/> is non-zero, otherwise 0.</summary>
    [EventNative("slot36.sub_block_to_var", 0xfc4806840b845703)]
    private void Slot36SubBlock(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Variables[a[0]] = world.FieldSubBlock27D4 != 0 ? 1 : 0);

    /// <summary>Slot 46 start(task), 2 sites: when the task is not running and a record is free it starts, with <see cref="FieldOverlay.Slot46Word"/> = 24 and <see cref="FieldOverlay.Slot46Byte"/> = 0.</summary>
    [EventNative("slot46.start", 0x1b68cbe74c35317a)]
    private void Slot46Start(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot46Task(a[0]));

    /// <summary>Slot 47 toggle(task, value), 2 sites: see <see cref="FieldOverlay.ToggleSlot47Task"/>.</summary>
    [EventNative("slot47.toggle", 0x666b6a9bca80945c)]
    private void Slot47Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot47Task(a[0], a[1]));

    /// <summary>Slot 51 toggle(task), 2 sites: see <see cref="FieldOverlay.ToggleSlot51Shade"/>.</summary>
    [EventNative("slot51.shade_toggle", 0x1c4c8eec44e6779c)]
    private void Slot51Shade(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot51Shade(world, a[0]));

    /// <summary>Slot 58 routine(), 2 sites: actor 79's model scale y (<see cref="FieldActor.ScaleY"/>) becomes 6144.</summary>
    [EventNative("slot58.stretch_79", 0xec7c763317c573ab)]
    private void Slot58Stretch(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Actor(EventActor.WithId(79)).ScaleY = 6144);

    /// <summary>Slot 59 toggle(task), 2 sites: a running task stops; otherwise, when a record is free and story flag 1401 is clear, it starts.</summary>
    [EventNative("slot59.toggle_unless_1401", 0xf6b3c68867c20aa4)]
    private void Slot59Toggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot59Task(world, a[0]));

    /// <summary>
    /// The name card launcher(task, picture), 17 sites in 17 slots (one fingerprint per copy, the code the same apart from
    /// link addresses): the name card launcher, <see cref="FieldOverlay.StartNameCard"/> (block +0..+10 = 0, 0, 0, 1, 88, 32 and the picture).
    /// </summary>
    [EventNative("display.name_card_start",
        0xf89f703e092cf5ec, 0xbd77378ada5a3af3, 0xb5ec178832639c18, 0xd336bb4298f71449, 0xc1693bfdaa823895, 0xafc361dc8729ccfd,
        0xcbd53ac768925a39, 0x631795fb49f1a2cf, 0x1ac1bc5e3f459300, 0xd1f7583ffc17c4ed, 0x32b9636ca72e5c3f, 0xdb92a60dc8316560,
        0xe6a8d130b9f13a47, 0x4e9940e555bf7c1f, 0x64343b141c39e9ec, 0xd53a6a5f5ba488ca, 0x3e71e633e55d3cf7)]
    private void Flag1017Task(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartNameCard(world, a[0], a[1]));

    /// <summary>Slot 77 routine(), 1 site: byte +119 of the engine block at service-table entry 0xAC is cleared (<see cref="FieldWorld.BlockAC77"/>).</summary>
    [EventNative("slot77.block_ac_clear", 0x839907f5be66fc6e)]
    private void Slot77BlockClear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.BlockAC77 = 0);

    /// <summary>Slot 50 routine(mode), 1 site: <see cref="FieldWorld.FieldBlockCC"/> = mode.</summary>
    [EventNative("slot50.field_mode", 0xa00871c2b9ac3109)]
    private void Slot50FieldMode(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.FieldBlockCC = (short)a[0]);

    /// <summary>Slot 32 routine(), 1 site: the three service-0x9C halfwords go back to 128.</summary>
    [EventNative("slot32.block_9c_reset", 0xfc3d0e635d470d93)]
    private void Slot32BlockReset(EventNativeCall call) => NativeEffect(call, 0, (world, _) => { world.Level9C = 128; world.Block9C0A = 128; world.Block9C0E = 128; });

    /// <summary>Slot 58 area test(), 1 site: see <see cref="FieldOverlay.InSlot58Area"/>.</summary>
    [EventNative("slot58.in_area", 0x912964f34af40f7b)]
    private void Slot58InArea(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Overlay.InSlot58Area());

    /// <summary>Slot 57 stop(task), 1 site: see <see cref="FieldOverlay.StopSlot57Task"/>.</summary>
    [EventNative("slot57.stop", 0x2853c0afeded0209)]
    private void Slot57Stop(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StopSlot57Task(a[0]));

    /// <summary>Slot 43 routine(), 1 site: see <see cref="FieldOverlay.StopAllTasks"/>.</summary>
    [EventNative("overlay.stop_all", 0xf7a5975a3cf6dbf2)]
    private void StopAllTasks(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.StopAllTasks());

    /// <summary>Slot 24 start(task, value), 1 site: see <see cref="FieldOverlay.StartSlot24WordTask"/>.</summary>
    [EventNative("slot24.start", 0x78718fcfc7cf79c8)]
    private void Slot24Start(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot24WordTask(a[0], a[1]));

    /// <summary>Slot 93 toggle(task, value), 2 sites: see <see cref="FieldOverlay.ToggleSlot93Task"/>.</summary>
    [EventNative("slot93.toggle", 0xbfc9567f53a254f6)]
    private void Slot93Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot93Task(world, a[0], a[1]));

    /// <summary>Slot 97 toggle(task, a, frames), 2 sites: see <see cref="FieldOverlay.ToggleSlot97Task"/>.</summary>
    [EventNative("slot97.toggle", 0xf0043ba7f28efb46)]
    private void Slot97Toggle(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleSlot97Task(a[0], a[1], a[2]));

    /// <summary>Slot 112 toggle(task), 2 sites: <see cref="FieldOverlay.ToggleWithRecordHalf"/> with +4 = 384.</summary>
    [EventNative("slot112.toggle", 0xd0e5d7a376ed4024)]
    private void Slot112Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleWithRecordHalf(a[0], 2, 384));

    /// <summary>Slot 109 toggle(task), 2 sites: <see cref="FieldOverlay.ToggleWithRecordHalf"/> with +4 = 0.</summary>
    [EventNative("slot109.toggle", 0xf0bdf922c2c4ad0a)]
    private void Slot109Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleWithRecordHalf(a[0], 2, 0));

    /// <summary>Slot 39 routine(), 1 site: see <see cref="FieldWorld.ArmHitRequest"/>.</summary>
    [EventNative("slot39.arm_block_98", 0x011346bf7abc3821)]
    private void Slot39ArmBlock(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ArmHitRequest());

    /// <summary>Slot 35 routine(), 1 site: var[0] = 1 when the leader's y in whole map units (rounded toward zero) is -64, otherwise 0.</summary>
    [EventNative("slot35.leader_at_height", 0xcdb20bd589ddd5a7)]
    private void Slot35LeaderHeight(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Variables[0] = world.Leader.Position.Y / 256 == -64 ? 1 : 0);

    /// <summary>Slot 52 routine(actor), 1 site: sets bit 0x200 of the actor's flags +0x50 (unconditionally).</summary>
    [EventNative("slot52.flag50_200_set", 0x9af2b4d5b892fb69)]
    private void Slot52FlagSet(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId(a[0])).Flags50 |= 0x200);

    /// <summary>Slot 52 routine(actor), 1 site: clears bit 0x200 of the actor's flags +0x50 (unconditionally).</summary>
    [EventNative("slot52.flag50_200_clear", 0x9d216c0bd89cffe0)]
    private void Slot52FlagClear(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor(EventActor.WithId(a[0]));
        actor.Flags50 = (ushort)(actor.Flags50 & ~0x200);
    });

    /// <summary>Slot 62 routine(), 1 site: returns 1 when actor 122's x in whole map units (rounded toward zero) is below 161, otherwise 0.</summary>
    [EventNative("slot62.actor122_west", 0xd75774b7d5a20a54)]
    private void Slot62Actor122(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Actor(EventActor.WithId(122)).Position.X / 256 < 161 ? 1 : 0);

    /// <summary>Slot 19 routine(task), 1 site: a running task stops and var[0] = 1; otherwise var[0] = 0.</summary>
    [EventNative("slot19.stop_to_var", 0x12dc04a4eba73545)]
    private void Slot19StopToVariable(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        int record = world.Overlay.FindTask(a[0]);
        if (record >= 0) world.Overlay.Tasks[record] = 0;
        world.Variables[0] = record >= 0 ? 1 : 0;
    });

    /// <summary>Slot 39 start(task), 1 site: see <see cref="FieldOverlay.StartSlot39Task"/>.</summary>
    [EventNative("slot39.start", 0x639b8e43770a149e)]
    private void Slot39Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot39Task(a[0]));

    /// <summary>Slot 51 start(task, value), 1 site: see <see cref="FieldOverlay.StartSlot51Task"/>.</summary>
    [EventNative("slot51.start", 0x948b2e8a013bd65a)]
    private void Slot51Start(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot51Task(a[0], a[1]));

    /// <summary>Slot 88 toggle(task, a, b), 2 sites: see <see cref="FieldOverlay.ToggleSlot88Task"/>.</summary>
    [EventNative("slot88.toggle", 0xbcf75a179f27210b)]
    private void Slot88Toggle(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleSlot88Task(a[0], a[1], a[2]));

    /// <summary>colour_grid_toggle(task), 46 sites in slots 10 and 14: see <see cref="FieldOverlay.ToggleColourGrid"/>.</summary>
    [EventNative("display.colour_grid", 0xf73f1413d176b797)]
    private void ColourGridToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleColourGrid(world, a[0]));

    /// <summary>Slot 1 toggle(task, value), 4 sites: see <see cref="FieldOverlay.ToggleSlot1Task"/>.</summary>
    [EventNative("slot1.toggle", 0xc3194d9898d48365)]
    private void Slot1Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot1Task(a[0], a[1]));

    /// <summary>Slot 57 routine(actor), 6 sites: the actor's entry +0x49 becomes 2.</summary>
    [EventNative("slot57.actor_mark", 0xea4bedce6c77c711)]
    private void Slot57ActorMark(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Actor(EventActor.WithId(a[0])).Byte49 = 2);

    /// <summary>
    /// Slot 14 actor_flags(actor, clear, low, high, word50), 5 sites: a variant of <c>actor_change_flags</c> where a
    /// non-zero low byte of <c>clear</c> clears and 0 sets. Setting ors <c>high &lt;&lt; 16 | (s16)low</c> into flags
    /// +0x4C; clearing removes <c>low &lt;&lt; 16 | (s16)high</c>, the halves the other way round, as the code does.
    /// Both change flags +0x50 by <c>word50</c>.
    /// </summary>
    [EventNative("slot14.actor_flags", 0xd3f254ceee3f7d33)]
    private void Slot14ActorFlags(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Actor(EventActor.WithId((short)a[0])).ChangeFlagsSwapped(a[1], a[2], a[3], a[4]));
}
