// SPDX-License-Identifier: AGPL-3.0-only
using System.Linq;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of the partition-4 native behaviours and task handlers, with test values written here, no disc bytes.</summary>
public partial class EventContracts
{
    private static FieldWorld TailP4World()
    {
        var world = new FieldWorld();
        world.Actors.Add(new FieldActor { Id = 0 });
        var a = new FieldActor { Id = 7 };
        a.Position.Set(10 * 256, -3 * 256 - 5, 700);
        world.Actors.Add(a);
        world.Actors.Add(new FieldActor { Id = 9, ModelRed = 40, ModelGreen = 50, ModelBlue = 60 });
        return world;
    }

    private void TailP4Checks()
    {
        // actor.ring_task: toggles; an unknown actor leaves the record free.
        var world = TailP4World(); var overlay = world.Overlay;
        overlay.StartRing(world, 3, 99);
        Expect(overlay.Tasks.All(task => task == 0), "the ring task does not start for an actor that is not in the table");
        overlay.StartRing(world, 3, 7);
        Expect(overlay.Tasks[0] == 3 && overlay.Ring is { Actor: 7, ScaleX: 4096, Radius: 0, Word2E: 20 } && overlay.Ring.Spin[1] == 2048
            && overlay.Ring.Phase[1] == 1 << 27, "the ring task starts with its fixed parameters");
        overlay.StartRing(world, 3, 7);
        Expect(overlay.Tasks[0] == 0, "a second call stops it");

        // light_setup: two points on circles around the anchor; models from 8 turn by half a turn.
        world = TailP4World();
        world.RenderAnchorX[8] = 1000; world.RenderAnchorZ[8] = -500;
        int z = world.PlaceRenderPoints(8, -120, 0, 200, -50, 1024, 20);
        Expect(world is { RenderPointAX: 1000, RenderPointAY: -120, RenderPointAZ: -700, RenderPointBX: 980, RenderPointBY: -50, RenderPointBZ: -500, Render15136: 2 }
            && z == -700, "light_setup places both points and returns the first z");

        // The CLUT task: started once, var[0] cleared, arguments in the record.
        world = TailP4World(); overlay = world.Overlay; world.Variables[0] = 5;
        Expect(overlay.StartClutTask(world, 14, 0, 4) == 0 && world.Variables[0] == 0 && overlay.RecordWords[0, 3] == 4, "the CLUT task stores its row");
        Expect(overlay.StartClutTask(world, 14, 0, 4) == -1 && overlay.Tasks[0] == 0, "and a second call stops it without an edit");

        // The walk pool: relative ends, one entry per actor, a negative actor stops it.
        world = TailP4World(); overlay = world.Overlay;
        overlay.StartWalk(world, 4, 7, 1, 2, 3, 32, 0);
        overlay.StartWalk(world, 4, 7, 9, 9, 9, 32, 1);
        Expect(overlay.Walks[0] is { Active: 1, FromX: 10, FromY: -3, FromZ: 2, ToX: 11, ToY: -1, ToZ: 5 } && overlay.Walks[1].Active == 0,
            "a walk starts at the actor (map units, toward zero) and a second one for the same actor is ignored");
        overlay.StartWalk(world, 4, -7, 0, 0, 0, 0, 0);
        Expect(overlay.Walks[0].Active == 0, "a negative actor stops its walk");

        // Emitters: a kind tied to a clear story flag frees itself again.
        world = TailP4World(); overlay = world.Overlay;
        overlay.StartEmitter(world, 27, 101, 0, 24, -16, 0);
        Expect(overlay.Emitters[0].Kind == 0, "kind 101 needs flag 1385");
        world.Flags[1385] = 1;
        overlay.StartEmitter(world, 27, 101, 0, 24, -16, 0);
        Expect(overlay.Emitters[0] is { Kind: 101, B: 24, C: -16 }, "with the flag set the emitter stays");

        // Colour fades start from the model colour and divide 4096 by the frames.
        world = TailP4World(); overlay = world.Overlay;
        overlay.StartColourFade(world, 5, 9, 1, 128, 128, 128, 10);
        Expect(overlay.ColourFades[0] is { Actor: 9, FromRed: 40, FromBlue: 60, ToGreen: 128, Step: 409 } && overlay.ColourFadesStarted == 1,
            "a colour fade starts from the actor's model colour");

        // The pending mark is consumed once.
        world = TailP4World(); world.FieldPending = 3;
        Expect(world.TakePending() == 1 && world.TakePending() == 0, "test_clear_pending answers 1 once");

        // The slot 38 shake and its handler: the amplitude flips with the handler phase; stopping recentres.
        world = TailP4World(); overlay = world.Overlay;
        overlay.StartHorizontalShake(world, 6, 3);
        world.HandlerPhase = 1; overlay.HorizontalShakeHandler(world, 0);
        world.HandlerPhase = 0; overlay.HorizontalShakeHandler(world, 0); overlay.HorizontalShakeHandler(world, 0);
        Expect(world.DisplayX == -3, "the shake handler adds -amplitude or +amplitude by phase");
        overlay.StartHorizontalShake(world, 6, 3);
        Expect(world.DisplayX == 0 && overlay.Tasks[0] == 0, "stopping the shake puts the offset back");

        // The slot 72 periodic task writes its byte every b frames, starting at phase c.
        world = TailP4World(); overlay = world.Overlay;
        overlay.StartSlot72Task(0, 1, 5, 3, 2);
        int writes = 0;
        for (int frame = 0; frame < 7; frame++) { world.ServiceByte7C = 0; overlay.Slot72Handler(world, 0); if (world.ServiceByte7C == 5) writes++; }
        Expect(writes == 2, "the periodic task writes on frames 1 and 4 of 7");
        overlay.StartSlot72Task(1, 2, 9, 2, 0);
        writes = 0;
        for (int frame = 0; frame < 4; frame++) { world.ServiceByte7C1 = 0; overlay.Slot72SecondSignal(world, 1); if (world.ServiceByte7C1 == 9) writes++; }
        Expect(writes == 2 && world.ServiceByte7C == 0, "the second signal block writes byte +1 every 2 frames, and only it");

        // Toggles that seed record +0x04; the name card waits on flag 1017.
        world = TailP4World(); overlay = world.Overlay;
        overlay.ToggleSeeded(2, 512);
        Expect(overlay.Tasks[0] == 2 && overlay.RecordWords[0, 2] == 512, "a toggle stores its record value");
        world.Flags[1017] = 1; overlay.StartNameCard(world, 9, 6);
        Expect(overlay.Tasks[1] == 0, "no name card while flag 1017 is set");
        world.Flags[1017] = 0; overlay.StartNameCard(world, 9, 6);
        Expect(overlay.Tasks[1] == 9 && overlay.NameCard is { Picture: 6, Top: 88, X: 32, Right: 1 }, "the name card starts with its block");

        // atan2 turns one actor to face another.
        Expect(FieldWorld.Atan2(0, 1) == 0 && FieldWorld.Atan2(1, 0) == 1024, "atan2 is in 4096ths of a turn");
    }
}
