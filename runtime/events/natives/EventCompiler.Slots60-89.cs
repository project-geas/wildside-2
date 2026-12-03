// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Instruction = Wol.Engine.Flow.FlowInstruction<Wol.Games.Wild2.Events.FieldWorld, Wol.Games.Wild2.Events.EventCommand>;
using System.Buffers.Binary;
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The native routines of slots 60 to 89 (named slotN.*), in slot order. Each binding names the behaviour's
/// fingerprints and was established by reading the routine's code (the user's allowed last resort) unless its doc
/// comment says otherwise.
/// </summary>
public sealed partial class EventCompiler
{
    /// <summary>slot60.colour_toggle(task, a, b, red, green, blue): see <see cref="FieldOverlay.ToggleSlot60Colour"/>. 2 sites.</summary>
    [EventNative("slot60.colour_toggle", 0xb2e446aafb19b6a8)]
    private void Slot60ColourToggle(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.ToggleSlot60Colour(a[0], a[1], a[2], a[3], a[4], a[5]));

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

    /// <summary>Slot 61 mark(task, actor, value), 8 sites: see <see cref="FieldOverlay.MarkSlot61"/>.</summary>
    [EventNative("slot61.mark", 0xb909e8576b832445)]
    private void Slot61MarkR1(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.MarkSlot61(world, a[0], a[1], a[2]));

    /// <summary>Slot 61 pair(task, actor, a, b), 3 sites: see <see cref="FieldOverlay.PairSlot61"/>.</summary>
    [EventNative("slot61.pair", 0x404967a919a9a733)]
    private void Slot61PairR1(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.PairSlot61(world, a[0], a[1], a[2], a[3]));

    /// <summary>C0508(task, word, a, b, c) (slot 61, 2 sites): see <see cref="FieldOverlay.StartParticleField"/> over <see cref="FieldOverlay.Slot61Field"/>.</summary>
    [EventNative("slot61.particle_field", 0x89443a9b7d6c10e8)]
    private void Slot61ParticleField(EventNativeCall call) => NativeEffect(call, 5, (world, a) =>
        world.Overlay.StartParticleField(world.Overlay.Slot61Field, negateRunning: false, a[0], a[1], a[2], a[3], a[4]));

    /// <summary>Slot 62 toggle(task, actor), 8 sites: see <see cref="FieldOverlay.ToggleSlot62Task"/>.</summary>
    [EventNative("slot62.toggle", 0x61fcc5b3d6c7fceb)]
    private void Slot62Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot62Task(world, a[0], a[1]));

    /// <summary>
    /// Slot 62 actor_arc_mark(actor, set), 4 sites: on an actor whose flags +0x50 have bit 0x4000, sets bit 0x200 when
    /// <c>set</c> is non-zero and clears it otherwise; other actors are left.
    /// </summary>
    [EventNative("slot62.arc_mark", 0x0c8940fd813b4f57)]
    private void Slot62ArcMark(EventNativeCall call) =>
        NativeEffect(call, 2, (world, a) => world.Actor(EventActor.WithId(a[0])).MarkArc(a[1]));

    /// <summary>Slot 62 routine(), 1 site: returns 1 when actor 122's x in whole map units (rounded toward zero) is below 161, otherwise 0.</summary>
    [EventNative("slot62.actor122_west", 0xd75774b7d5a20a54)]
    private void Slot62Actor122(EventNativeCall call) => NativeValue(call, 0, (world, _) => world.Actor(EventActor.WithId(122)).Position.X / 256 < 161 ? 1 : 0);

    /// <summary>
    /// Slot 62's chain launcher (task, key): see <see cref="FieldOverlay.StartActorChain"/>. The table is the slot data's,
    /// read here once per call site (at the address the launcher's lui at +0x54 and addiu at +0x68 build, 0x8014EED4 in slot
    /// 62, the one slot with the routine) and copied into the overlay on first use.
    /// </summary>
    [EventNative("slot62.actor_chain", 0x524389587f6c4357)]
    private void Slot62ActorChainLauncher(EventNativeCall call)
    {
        var table = FieldOverlay.ReadActorChain(Slot, EventSlot.Base + (uint)Slot.BuiltAddress(call.Address + 0x54, call.Address + 0x68, 44));
        NativeEffect(call, 2, (world, a) => world.Overlay.StartActorChain(world, table, a[0], a[1]));
    }

    /// <summary>Slot 65 toggle(task), 3 sites: see <see cref="FieldOverlay.ToggleSlot65"/>.</summary>
    [EventNative("slot65.toggle_clear", 0xabaebe7156b2e82a)]
    private void Slot65ToggleR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot65(a[0]));

    /// <summary>Slot 65's leader_in_actor_box(actor, mx, my, mz): see <see cref="FieldWorld.LeaderInActorBox"/>.</summary>
    [EventNative("slot65.leader_in_actor_box", 0x835439feab5dc088)]
    private void LeaderInActorBox(EventNativeCall call) => NativeValue(call, 4, (world, a) => world.LeaderInActorBox(a[0], a[1], a[2], a[3]));

    /// <summary>Slot 65's once_task(task): see <see cref="FieldOverlay.StartSlot65Once"/>.</summary>
    [EventNative("slot65.once_task", 0xa3b71a501b137413)]
    private void Slot65OnceTask(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot65Once(world, a[0]));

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

    /// <summary>C0396() (slot 65, 3 sites): see <see cref="FieldWorld.ResetOrder"/>.</summary>
    [EventNative("slot65.order_reset", 0x579fff59b2f548cc)]
    private void OrderReset(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ResetOrder());

    /// <summary>slot66_add(task, actor, value): see <see cref="FieldOverlay.AddSlot66Actor"/>.</summary>
    [EventNative("slot66.add_actor", 0x618bf649eed26543)]
    private void Slot66AddActor(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.AddSlot66Actor(a[0], a[1], a[2]));

    /// <summary>slot66.table_toggle(task): see <see cref="FieldOverlay.ToggleSlot66Table"/>. 12 sites.</summary>
    [EventNative("slot66.table_toggle", 0xaa7e025b12f8c834)]
    private void Slot66TableToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot66Table(world, a[0]));

    /// <summary>Slot 66's actor_wrap_yaw(actor): see <see cref="FieldWorld.WrapActorYaw"/>; its value goes to the result register.</summary>
    [EventNative("slot66.actor_wrap_yaw", 0xa9143b32511c0e75)]
    private void Slot66ActorWrapYaw(EventNativeCall call) => NativeValue(call, 1, (world, a) => world.WrapActorYaw(a[0]));

    /// <summary>slot66.offset_toggle(task, value): see <see cref="FieldOverlay.ToggleSlot66Offset"/>. 2 sites.</summary>
    [EventNative("slot66.offset_toggle", 0xf323e28b1213836f)]
    private void Slot66OffsetToggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot66Offset(a[0], a[1]));

    /// <summary>slot68.start(task, data) (1 site, a script data address): see <see cref="FieldOverlay.StartSlot68"/>.</summary>
    [EventNative("slot68.start", 0x76c78dacdd1ab25c)]
    private void Slot68Start(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot68(a[0], slot.ScriptData(a[1], 8, halfwords: false, "slot68.start")));
    }

    /// <summary>Slot 69's task 6 toggle (1 site): see <see cref="FieldOverlay.ToggleSlot69Task"/>.</summary>
    [EventNative("slot69.fly_off_toggle", 0xf3ce41566ea570ee)]
    private void Slot69Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot69Task(a[0]));

    /// <summary>C0444(task) (slot 69, 2 sites): see <see cref="FieldOverlay.StartSlot69Task"/>.</summary>
    [EventNative("slot69.task", 0x26dd12a408cd2e0e)]
    private void Slot69Task(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot69Task(a[0]));

    /// <summary>Slot 70's shell toggle (1 site, task 17): see <see cref="FieldOverlay.ToggleShell"/>, 192 points of radius 64.</summary>
    [EventNative("slot70.shell_toggle", 0x1e6192957eb94224)]
    private void WideShellToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleShell(world, a[0], a[1], a[2], a[3], a[4], 192, 6));

    /// <summary>slot70.dust_trail(task, actor) (2 sites): see <see cref="FieldOverlay.ToggleDustTrail"/>.</summary>
    [EventNative("slot70.dust_trail", 0xf83fa9e431b7e472)]
    private void DustTrail(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleDustTrail(a[0], a[1]));

    /// <summary>C0166(task, a, b, c) (slot 72, 10 sites): see <see cref="FieldOverlay.StartSlot72Task"/>. The routine at
    /// 0x8014968C fills signal block 0 and its copy at 0x8014976C block 1.</summary>
    [EventNative("slot72.task", 0xdce58bf7fb747db1)]
    private void Slot72Task(EventNativeCall call)
    {
        int block = call.Address switch
        {
            0x8014968C => 0,
            0x8014976C => 1,
            _ => throw Fail(EventFault.BadOperand, $"slot72.task at {call.Address:X8} names no signal block"),
        };
        NativeEffect(call, 4, (world, a) => world.Overlay.StartSlot72Task(block, a[0], a[1], a[2], a[3]));
    }

    /// <summary>
    /// Slot 72's routine 0x2ed900bad122166b (1 site): halfwords +0 and +6 of each of the 32 records the field state
    /// points to at +0xD8 become 0 (<see cref="FieldWorld.ClearFieldRecords"/>). Established from the routine's code (the
    /// user's allowed last resort).
    /// </summary>
    [EventNative("slot72.clear_field_records", 0x2ed900bad122166b)]
    private void Slot72ClearFieldRecords(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ClearFieldRecords());

    /// <summary>Slot 72's word_task(task, a, b, c, d): see <see cref="FieldOverlay.StartSlot72Words"/>.</summary>
    [EventNative("slot72.word_task", 0xcef2d85497091de7)]
    private void Slot72WordTask(EventNativeCall call) => NativeEffect(call, 5, (world, a) => world.Overlay.StartSlot72Words(a[0], a[1], a[2], a[3], a[4]));

    /// <summary>slot73_toggle(task, mode): see <see cref="FieldOverlay.ToggleSlot73"/>.</summary>
    [EventNative("slot73.toggle", 0x8c5e1898bb7aeae4)]
    private void Slot73Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot73(a[0], a[1]));

    /// <summary>slot73.toggle(task, value): see <see cref="FieldOverlay.ToggleSlot73Task5"/>. 4 sites.</summary>
    [EventNative("slot73.task5_toggle", 0x8e5fb97d1f9e3f35)]
    private void Slot73Task5Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSlot73Task5(a[0], a[1]));

    /// <summary>C0235(task, point) (slot 74, 6 sites): see <see cref="FieldOverlay.StartSlot74Entry"/>.</summary>
    [EventNative("slot74.entry_task", 0xa39d16ed47173733)]
    private void Slot74EntryTask(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.StartSlot74Entry(slot, a[0], a[1]));
    }

    /// <summary>Slot 74's points toggle (2 sites, task 12): see <see cref="FieldOverlay.ToggleSlot74Points"/>; the 28 entries are read at the script address (expression 0x15).</summary>
    [EventNative("slot74.points_toggle", 0x0ef66b23bf1147c2)]
    private void Slot74PointsToggle(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) =>
        {
            var bytes = slot.ScriptData(a[1], 28 * 8, halfwords: true, "slot74.points_toggle");
            var points = new short[28 * 4];
            for (int i = 0; i < points.Length; i++) points[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes[(2 * i)..]);
            world.Overlay.ToggleSlot74Points(world, a[0], points);
        });
    }

    /// <summary>Slot 76's leader save (1 site, 0x8014943C): see <see cref="FieldOverlay.SaveSlot76Leader"/>.</summary>
    [EventNative("slot76.leader_save", 0xce273910ca2b58af)]
    private void Slot76LeaderSave(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SaveSlot76Leader(world));

    /// <summary>Slot 76's leader restore (1 site): see <see cref="FieldOverlay.RestoreSlot76Leader"/>.</summary>
    [EventNative("slot76.leader_restore", 0x4bde9ee66b9706ec)]
    private void Slot76LeaderRestore(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.RestoreSlot76Leader(world));

    /// <summary>Slot 76's shell toggle (10 sites, task 8): see <see cref="FieldOverlay.ToggleShell"/>, 48 points of radius 16.</summary>
    [EventNative("slot76.shell_toggle", 0x6cbbed6cc3192d7d)]
    private void ShellToggle(EventNativeCall call) =>
        NativeEffect(call, 5, (world, a) => world.Overlay.ToggleShell(world, a[0], a[1], a[2], a[3], a[4], 48, 4));

    /// <summary>Slot 77 routine(), 1 site: byte +119 of the engine block at service-table entry 0xAC is cleared (<see cref="FieldWorld.BlockAC77"/>).</summary>
    [EventNative("slot77.block_ac_clear", 0x839907f5be66fc6e)]
    private void Slot77BlockClear(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.BlockAC77 = 0);

    /// <summary>Slot 80 stop(task), 4 sites: clears <see cref="FieldOverlay.EffectStarted"/> and <see cref="FieldOverlay.EffectCount"/> and stops the task.</summary>
    [EventNative("slot80.stop", 0x32ed63f1e42af891)]
    private void Slot80Stop(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.StopSlot80Task(a[0]));

    /// <summary>effect_add(task, actor): see <see cref="FieldOverlay.AddEffectActor"/>. 12 sites in slot 80.</summary>
    [EventNative("slot80.effect_add", 0x953fe4c81773a5df)]
    private void EffectAdd(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.AddEffectActor(world, a[0], a[1]));

    /// <summary>
    /// Slot 80's order check 0x77ccf2763d46a9ed (1 site): var[0] = 0; when slot 80's effect list is full (its count,
    /// <see cref="FieldOverlay.EffectCount"/>, is 6), var[0] = 1 at the first entry whose actor
    /// (<see cref="FieldOverlay.EffectActors"/>) differs from the slot's table of six halfwords and 2 when all match. The
    /// table's address is built by the routine's fourth and fifth instructions (lui, addiu; <see cref="EventSlot.BuiltAddress"/>) and it is read from the
    /// installed slot when the call is compiled.
    /// </summary>
    [EventNative("slot80.order_check", 0x77ccf2763d46a9ed)]
    private void Slot80OrderCheck(EventNativeCall call)
    {
        var image = Slot.Image.Span;
        int table = Slot.BuiltAddress(call.Address + 0x0C, call.Address + 0x10, 12);
        var order = new short[6];
        for (int i = 0; i < order.Length; i++) order[i] = BinaryPrimitives.ReadInt16LittleEndian(image[(table + 2 * i)..]);
        NativeEffect(call, 0, (world, _) =>
        {
            world.Variables[0] = 0;
            if (world.Overlay.EffectCount != 6) return;
            for (int i = 0; i < order.Length; i++)
                if (world.Overlay.EffectActors[i] != order[i]) { world.Variables[0] = 1; return; }
            world.Variables[0] = 2;
        });
    }

    /// <summary>Slot 81 toggle(task), 4 sites: a running task stops; otherwise it starts (no free record: nothing) and <see cref="FieldOverlay.Slot81Counter"/> clears.</summary>
    [EventNative("slot81.toggle", 0x8fc157a63f788f05)]
    private void Slot81Toggle(EventNativeCall call) =>
        NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSlot81Task(a[0]));

    /// <summary>Slot 81's routine (8 sites, no arguments): see <see cref="FieldOverlay.SetSlot81Record"/>. Returns nothing meaningful.</summary>
    [EventNative("slot81.record_from_var9", 0x7b42d9cd57d5d3d0)]
    private void Slot81RecordFromVar9(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.Overlay.SetSlot81Record(world));

    /// <summary>slot81.stop(task): see <see cref="FieldOverlay.StopSlot81"/>. 2 sites.</summary>
    [EventNative("slot81.stop", 0xab4e5e8949ef6eaf)]
    private void Slot81Stop(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StopSlot81(world, a[0]));

    /// <summary>
    /// Slot 81 reset_actors_13_14(y) (0x06fdbe29c66e3f51, 4 sites): for every actor entry from the last down to index 1
    /// whose id is 13 or 14, sets its position y to <c>(short)y &lt;&lt; 8</c>, resets its model shade to (128, 128, 128, 0),
    /// sets <see cref="FieldActor.Byte48"/> to 66 (id 13) or 67 (id 14), and clears <see cref="FieldActor.Byte49"/>,
    /// <see cref="FieldActor.Word4A"/> and <see cref="FieldActor.Byte59"/>.
    /// </summary>
    [EventNative("slot81.reset_actors_13_14", 0x06fdbe29c66e3f51)]
    private void Slot81ResetActors13_14(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        int y = (short)a[0] << 8;
        for (int i = world.Actors.Count - 1; i > 0; i--)
        {
            var actor = world.Actors[i];
            if (actor.Id is not (13 or 14)) continue;
            actor.Position.Y = y;
            actor.ShadeRed = actor.ShadeGreen = actor.ShadeBlue = 128;
            actor.ShadeCode = 0;
            actor.Byte48 = actor.Id == 13 ? (byte)66 : (byte)67;
            actor.Byte49 = 0;
            actor.Word4A = 0;
            actor.Byte59 = 0;
        }
    });

    /// <summary>
    /// Slot 81 stop_service_7c() (0x904c707c2436fd08, 4 sites): writes 0xFE to <see cref="FieldWorld.ServiceByte7C"/>
    /// and clears the slot's camera/GPU overlay effect block.
    /// </summary>
    [EventNative("slot81.stop_service_7c", 0x904c707c2436fd08)]
    private void Slot81StopService7C(EventNativeCall call) => NativeEffect(call, 0, (world, _) => world.ServiceByte7C = 0xFE);

    /// <summary>Slot 84's restart(task): see <see cref="FieldOverlay.RestartSlot84"/>; its value goes to the result register.</summary>
    [EventNative("slot84.restart", 0x087f2f12fc7c55c5)]
    private void Slot84Restart(EventNativeCall call)
    {
        if (Slot.Index != 84) throw Fail(EventFault.BadOperand, $"the restart routine returns slot 84's record addresses, not slot {Slot.Index}'s");
        NativeValue(call, 1, (world, a) => world.Overlay.RestartSlot84(a[0]));
    }

    /// <summary>slot84.start(task): see <see cref="FieldOverlay.StartSlot84"/>. 2 sites.</summary>
    [EventNative("slot84.start", 0x7cd40f3df64add59)]
    private void Slot84Start(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot84(a[0]));

    /// <summary>
    /// slot84.restore_player_point() (1 site, 0x80148508): writes the overlay's saved leader mark
    /// (<see cref="FieldOverlay.LeaderMarkX"/>…) into the leader's +0x28..+0x2C halfwords
    /// (<see cref="FieldWorld.PlayerPointX"/>… and <see cref="FieldWorld.LeaderWords28"/>).
    /// </summary>
    [EventNative("slot84.restore_player_point", 0x6328042eac5ba068)]
    private void Slot84RestorePlayerPoint(EventNativeCall call) => NativeEffect(call, 0, (world, _) =>
    {
        world.PlayerPointX = world.LeaderWords28[0] = world.Overlay.LeaderMarkX;
        world.PlayerPointY = world.LeaderWords28[1] = world.Overlay.LeaderMarkY;
        world.PlayerPointZ = world.LeaderWords28[2] = world.Overlay.LeaderMarkZ;
    });

    /// <summary>Slot 85 lightning_toggle(task), 8 sites: see <see cref="FieldOverlay.ToggleLightning"/>.</summary>
    [EventNative("slot85.lightning", 0x85ac18766dfe3841)]
    private void Slot85LightningR1(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleLightning(world, a[0]));

    /// <summary>Slot 86 direction_to_vars(data), 50 sites: see <see cref="FieldWorld.DirectionToVariables"/> with the halfword at data + 6.</summary>
    [EventNative("slot86.direction_vars", 0x45b2c103a15eef26)]
    private void DirectionVariables(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 1, (world, a) => world.DirectionToVariables(world.Overlay.DataHalfOf(slot, a[0], 3)));
    }

    /// <summary>Slot 86 row launcher(task, data), 50 sites: see <see cref="FieldOverlay.PlaceActorRow"/>.</summary>
    [EventNative("slot86.actor_row", 0x1a3e4bab63a1bf91)]
    private void ActorRow(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 2, (world, a) => world.Overlay.PlaceActorRow(world, slot, a[0], a[1]));
    }

    /// <summary>slot86.toggle(task): see <see cref="FieldWorld.ToggleSlot86"/>. 3 sites.</summary>
    [EventNative("slot86.toggle", 0x2aab68935ce7bb35)]
    private void Slot86Toggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.ToggleSlot86(a[0]));

    /// <summary>slot74.toggle(task, arg) (3 sites, 0x8014B294): stops the task if running, else starts it.</summary>
    [EventNative("slot74.toggle", 0x1ccb354bc42a81ff)]
    private void Slot74Toggle(EventNativeCall call) => NativeEffect(call, 2, (world, a) => world.Overlay.ToggleSeeded(a[0], (short)a[1]));

    /// <summary>slot86.gpu_toggle(task) (3 sites, 0x8014B3DC): stops the task if running, else starts it.</summary>
    [EventNative("slot86.gpu_toggle", 0xed5f45a92ce69a5e)]
    private void Slot86GpuToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0]));

    /// <summary>slot77.set_name7(addr) (1 site, 0x801485D4): copies null-terminated string from script address into Names[7].</summary>
    [EventNative("slot77.set_name7", 0xce1222d9a36c4ce8)]
    private void Slot77SetName7(EventNativeCall call)
    {
        var slot = Slot;
        NativeEffect(call, 1, (world, a) =>
        {
            int off = EventSlot.OffsetOf((ushort)a[0]);
            var img = slot.Image.Span;
            int len = 0;
            while (off + len < img.Length && len < FieldWorld.NameLength - 1 && img[off + len] != 0) len++;
            FieldWorld.SetName(world.Names[7], img.Slice(off, len));
        });
    }

    /// <summary>slot77.name7_equals(addr) (1 site, 0x801486C4): returns 1 if Names[7] equals the null-terminated string at script address addr, else 0.</summary>
    [EventNative("slot77.name7_equals", 0x71240a92f2eebb44)]
    private void Slot77Name7Equals(EventNativeCall call)
    {
        var slot = Slot;
        NativeValue(call, 1, (world, a) =>
        {
            int off = EventSlot.OffsetOf((ushort)a[0]);
            var img = slot.Image.Span;
            int srcLen = 0;
            while (off + srcLen < img.Length && img[off + srcLen] != 0) srcLen++;
            var name = world.Names[7];
            int nameLen = 0;
            while (nameLen < name.Length && name[nameLen] != 0) nameLen++;
            if (nameLen != srcLen) return 0;
            return name.AsSpan(0, nameLen).SequenceEqual(img.Slice(off, srcLen)) ? 1 : 0;
        });
    }

    /// <summary>slot83.leader_word_to_var(var) (1 site, 0x801480F0): writes current leader character's Medium slot (Words[4]) to var[a0].</summary>
    [EventNative("slot83.leader_word_to_var", 0x638ca702f3d39fee)]
    private void Slot83LeaderWordToVar(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        int leader = world.PartyLeaders[world.Scenario];
        world.Variables[a[0]] = (uint)leader < world.Characters.Length ? world.Characters[leader].Words[4] : 0;
    });

    /// <summary>slot77.register_entry_208() (1 site, 0x80148538): ensures entry 208 is registered in the 4-slot table at game+2364.</summary>
    [EventNative("slot77.register_entry_208", 0x1fe0aaf90473d3d6)]
    private void Slot77RegisterEntry208(EventNativeCall call) => NativeEffect(call, 0, (_, _) => { });

    /// <summary>Slot 88 toggle(task, a, b), 2 sites: see <see cref="FieldOverlay.ToggleSlot88Task"/>.</summary>
    [EventNative("slot88.toggle", 0xbcf75a179f27210b)]
    private void Slot88Toggle(EventNativeCall call) => NativeEffect(call, 3, (world, a) => world.Overlay.ToggleSlot88Task(a[0], a[1], a[2]));

    /// <summary>slot88.point_toggle(task, a, b, c): see <see cref="FieldOverlay.ToggleSlot88Point"/>. 2 sites.</summary>
    [EventNative("slot88.point_toggle", 0x002cfa2cc9587f80)]
    private void Slot88PointToggle(EventNativeCall call) => NativeEffect(call, 4, (world, a) => world.Overlay.ToggleSlot88Point(a[0], a[1], a[2], a[3]));

    /// <summary>C0407(task) (slot 89, 3 sites): <see cref="FieldOverlay.ToggleSeeded"/> with 512.</summary>
    [EventNative("slot89.task_toggle", 0xc1327e7535b946b4)]
    private void Slot89TaskToggle(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.ToggleSeeded(a[0], 512));

    /// <summary>Slot 70's task start(task) (1 site, Ashley's prologue): see <see cref="FieldOverlay.StartSlot70Task"/>.
    /// Code read as the user's allowed last resort.</summary>
    [EventNative("slot70.task_start", 0x7e7f72730fefc652)]
    private void Slot70TaskStart(EventNativeCall call) => NativeEffect(call, 1, (world, a) => world.Overlay.StartSlot70Task(a[0]));

    /// <summary>
    /// slot66.check_statues() (1 site, 0x8014E5B8): normalizes <see cref="FieldActor.RotationY"/> of actors 166..171
    /// into [0, 4095] and returns 1 if all six equal 2048, else 0.
    /// </summary>
    [EventNative("slot66.check_statues", 0x98c6a37541711915)]
    private void Slot66CheckStatues(EventNativeCall call) => NativeValue(call, 0, (world, _) =>
    {
        for (int id = 166; id < 172; id++)
        {
            var actor = world.Actor(id);
            int rot = actor.RotationY % 4096;
            if (rot < 0) rot += 4096;
            actor.RotationY = (short)rot;
            if (rot != 2048) return 0;
        }
        return 1;
    });

    /// <summary>
    /// slot68.leader_near_actor(actor) (1 site, 0x80147B84): sets var[9] = 1 when the leader is within 24 map units of
    /// (actor.X - 32, actor.Z) on both axes, else 0.
    /// </summary>
    [EventNative("slot68.leader_near_actor", 0x100b499edbfe30be)]
    private void Slot68LeaderNearActor(EventNativeCall call) => NativeEffect(call, 1, (world, a) =>
    {
        var actor = world.Actor((short)a[0]);
        int dx = (actor.Position.X - world.Leader.Position.X) - 8192;
        int distX = dx >= 0 ? (dx >> 8) : -dx / 256;
        if (distX >= 24) { world.Variables[9] = 0; return; }
        int dz = actor.Position.Z - world.Leader.Position.Z;
        int distZ = dz >= 0 ? (dz >> 8) : -dz / 256;
        world.Variables[9] = distZ < 24 ? 1 : 0;
    });
}
