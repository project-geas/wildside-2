// SPDX-License-Identifier: AGPL-3.0-only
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
    /// marks a colour table semi-transparent (<see cref="ClutSemiTransparency"/>). The routine returns nothing
    /// meaningful. 66 sites in 28 slots, row 4 at every one.
    /// </summary>
    [EventNative("display.clut_task", 0xe283d0c30b49d55c)]
    private void ClutTask(EventNativeCall call)
    {
        Emit(new Instruction(world =>
        {
            var a = call.Evaluate(world, 3);
            bool started = world.Overlay.StartClutTask(world, a[0], a[1], a[2]) >= 0;
            var edit = new ClutSemiTransparency((short)a[2]);
            return new EventCommand((IFieldStage stage, FieldWorld _, in PresentationReceipt _) =>
            {
                if (started) stage.MarkClutSemiTransparent(edit);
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
    /// <summary>C0098(task, actor, x, y, z, step) (slot 21, 21 sites): see <see cref="FieldOverlay.StartTurn"/>.</summary>
    [EventNative("slot21.turn_task", 0xf421791073a265b1)]
    private void TurnTask(EventNativeCall call) =>
        NativeEffect(call, 6, (world, a) => world.Overlay.StartTurn(world, a[0], a[1], a[2], a[3], a[4], a[5]));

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
}
