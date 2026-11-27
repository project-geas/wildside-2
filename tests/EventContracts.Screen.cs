// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Tests;

/// <summary>Synthetic checks of the screen, sound and scene opcodes and of the command cells.</summary>
public partial class EventContracts
{
    /// <summary>
    /// Compiles the slot, runs program 0 to its end on <paramref name="world"/> with a recording stage that completes
    /// every awaited command at once, and returns the stage calls as (method, arguments…) tuples.
    /// </summary>
    private List<string> Present(Code code, FieldWorld world)
    {
        var script = EventCompiler.Compile(code.Slot());
        Expect(script.Pending.Count == 0, "the program has no pending instruction");
        var stage = DispatchProxy.Create<IFieldStage, StageRecorder>();
        var recorder = (StageRecorder)(object)stage;
        var presentation = new RecordingPresentation(stage, world);
        var runtime = new FlowRuntime<FieldWorld, EventCommand>(world, script.Programs, presentation);
        presentation.Runtime = runtime; recorder.Runtime = runtime; recorder.Satisfied = true;
        Expect(runtime.Start(0), "the program starts");
        for (int tick = 0; tick < 16 && runtime.Status(0) != FlowStatus.Complete; tick++) runtime.AdvanceTick();
        Expect(runtime.Status(0) == FlowStatus.Complete, $"the program completes, not {runtime.Status(0)}");
        return recorder.Calls.Select(call => Call(call.Method, call.Arguments.Where(argument => argument is not PresentationReceipt).ToArray())).ToList();
    }

    private List<string> Present(Code code) => Present(code, new FieldWorld());

    private static string Call(string method, params object?[] arguments) => $"{method}({string.Join(", ", arguments)})";

    private void Gives(List<string> given, string what, params string[] expected)
    {
        Expect(given.SequenceEqual(expected), $"{what}: expected [{string.Join("; ", expected)}], got [{string.Join("; ", given)}]");
    }

    private void ScreenSoundSceneChecks()
    {
        var black = new ScreenColor(0, 0, 0);
        var white = new ScreenColor(255, 255, 255);
        static ActorCoordinate At(int value) => new(ActorCoordinateKind.Value, value);
        var leaderAxis = new ActorCoordinate(ActorCoordinateKind.Leader);

        // 0x15: fades and the field tint.
        var fade = new ScreenFade(black, white, ScreenBlend.Subtract, 16);
        Gives(Present(Main().B(0x15, 0xFF, 0, 0, 0, 255, 255, 255, 2, 16).B(0x15, 0xFF, 255, 255, 255, 0, 0, 0, 0x81, 0)
            .B(0x15, 0xF4, 0x40, 0x40, 0x40).H(-1).B(2).B(0x15, 0xF4, 0x80, 0x80, 0x80).H(64).B(4).B(0x00)), "0x15",
            Call("Fade", fade), Call("Fade", new ScreenFade(white, black, ScreenBlend.Add, 0, SecondLayer: true)),
            Call("Tint", new FieldTint(new ScreenColor(0x40, 0x40, 0x40), -1, 2)), Call("Tint", new FieldTint(new ScreenColor(0x80, 0x80, 0x80), 64, 4)));
        Expect(fade.Frames == 16 && new ScreenFade(black, white, ScreenBlend.Subtract, 255).Frames == 1, "a fade lasts 255 / step frames");
        Rejects(Main().B(0x15, 0x01), EventFault.BadOperand, Code.Start, 0x15, "an unknown 0x15 selector");
        Rejects(Main().B(0x15, 0xFF, 0, 0, 0, 0, 0, 0, 4, 8), EventFault.BadOperand, Code.Start, 0x15, "an unknown fade blend");

        // 0x21 tile animations, 0x26 screen regions.
        Gives(Present(Main().B(0x21, 1, 0).B(0x21, 0, 1)
            .B(0x26).H(214).H(0).H(106).H(224).H(0).H(0).H(320).H(224).H(1)
            .B(0x26).H(0).H(0).H(0).H(0).H(0).H(0).H(0).H(0).H(-1).B(0x00)), "0x21 and 0x26",
            Call("SetTileAnimation", new TileAnimation(1, false)), Call("SetTileAnimation", new TileAnimation(0, true)),
            Call("CaptureScreen", new ScreenCapture(new ScreenRect(214, 0, 106, 224), new ScreenRect(0, 0, 320, 224), 1)), Call("StopScreenCapture"));

        // 0x22: -1 keeps an entry; the script waits for the load.
        var world = new FieldWorld { EffectBank = 5 };
        Gives(Present(Main().B(0x22).H(38).H(-1).B(0x22).H(-1).H(599).B(0x00), world), "0x22",
            Call("LoadSoundSets", new SoundSets(38, 5, MusicKept: false, EffectsKept: true)), Call("LoadSoundSets", new SoundSets(38, 599, MusicKept: true, EffectsKept: false)));
        Expect(world.EffectBank == 599 && world.MusicBank == 38, "0x22 sets the music entry (first operand) and the effect entry (second operand)");

        // 0x02 ends the event, even inside a subroutine.
        world = Run(Main().B(0x01).To("sub").Set(c => c.Imm(1), c => c.Var(0)).B(0x00)
            .At("sub").Set(c => c.Imm(1), c => c.Var(1)).B(0x02).Set(c => c.Imm(1), c => c.Var(2)).B(0x00));
        Expect(world.Variables[0] == 0 && world.Variables[1] == 1 && world.Variables[2] == 0, "0x02 halts the event from a subroutine");

        // 0x16: game screens from var[0..3]; screen 9 is the chapter-end request.
        world = new FieldWorld();
        world.Variables[0] = 7; world.Variables[1] = 1; world.Variables[2] = 2; world.Variables[3] = 3;
        Gives(Present(Main().B(0x16).Set(c => c.Imm(9), c => c.Var(0)).B(0x16).B(0x00), world), "0x16",
            Call("OpenSystemScreen", new SystemScreen(SystemScreen.MemoryService, 1, 2, 3)), Call("RequestChapterSave"));

        // 0x17 / 0x18: show and hide actors; flag 964 replaces a non-zero number with var[13].
        Gives(Present(Main().B(0x17).H(5).B(0x18).H(-1).B(0x17).H(0)
            .Set(c => c.Imm(1), c => c.Flag(964)).Set(c => c.Imm(12), c => c.Var(13)).B(0x18).H(5).B(0x18).H(0).B(0x00)), "0x17 and 0x18",
            Call("ShowActor", EventActor.WithId(5), true), Call("ShowActor", EventActor.Current, false), Call("ShowActor", EventActor.Leader, true),
            Call("ShowActor", EventActor.WithId(12), false), Call("ShowActor", EventActor.Leader, false));

        // 0x1E: u8 stage, s16 formation, u8 mode; the request names its slot and offset for the battle stop.
        Gives(Present(Main().B(0x1E, 0x40).H(70).B(0).B(0x1E, 0x8E).H(0x1DF).B(1).B(0x00)), "0x1E",
            Call("RequestBattle", new BattleRequest(64, 70, 0, 7, Code.Start)), Call("RequestBattle", new BattleRequest(0x8E, 0x1DF, 1, 7, Code.Start + 5)));

        // 0x1F: -3 reads var[0..2]; a negative actor below -1 reads var[20 + n].
        world = new FieldWorld();
        world.Variables[0] = 300; world.Variables[18] = 44;
        Gives(Present(Main().B(0x1F).H(0).H(-3).H(-1).H(100).B(0x1F).H(-2).H(-2).H(16).H(-3).B(0x00), world), "0x1F",
            Call("StartGuidedMove", new GuidedMove(EventActor.Leader, At(300), ActorCoordinate.Keep, At(100))),
            Call("StartGuidedMove", new GuidedMove(EventActor.WithId(44), leaderAxis, At(16), At(0))));

        // 0x20: markers.
        world = new FieldWorld();
        world.Variables[13] = 4; world.Variables[20] = 7;
        Gives(Present(Main().B(0x20).H(-1).B(1).B(0x20).H(-1).B(0xFF).B(0x20).H(3).B(2).B(0x00), world), "0x20",
            Call("UseMarker", new FieldMarker(4, FieldMarkerUse.Camera, 0)), Call("UseMarker", new FieldMarker(4, FieldMarkerUse.Point, 7)),
            Call("UseMarker", new FieldMarker(3, FieldMarkerUse.PlayerPoint, 32)));

        // 0x23 / 0x24 / 0x25: scene objects and the shared animation set.
        Gives(Present(Main().B(0x23).H(0x178).H(0x800).B(0x24).H(0x178).B(0x81, 1).B(0x24).H(0).B(0x06, 0).B(0x25, 7).B(0x00)), "0x23, 0x24 and 0x25",
            Call("SetSceneObjectRate", new SceneObjectRate(0x178, 0x800)), Call("PlaySceneObjectAnimation", new SceneObjectAnimation(0x178, 1, true, 1)),
            Call("PlaySceneObjectAnimation", new SceneObjectAnimation(0, 6, false, 0)), Call("RequestSharedAnimations", 7));

        // 0x27: game modes from var[1].
        world = new FieldWorld();
        var modes = Main().Set(c => c.Imm(9997), c => c.Var(1)).B(0x27).Set(c => c.Imm(700), c => c.Var(1)).B(0x27)
            .Set(c => c.Imm(9999), c => c.Var(1)).B(0x27)
            .Set(c => c.Imm(9998), c => c.Var(1)).Set(c => c.Imm(2), c => c.Var(0)).Set(c => c.Imm(3), c => c.Var(2)).B(0x27).B(0x00);
        Gives(Present(modes, world), "0x27", Call("RequestGameMode", 1000), Call("RequestGameMode", 700), Call("RequestChapterSave"), Call("SwitchScenario", 2));
        Expect(world.Scenario == 2 && world.PartyLeaders[2] == 3 && world.PartyCell(-3) == 3, "0x27 with 9998 switches the scenario and sets its leader");

        // 0x29: world objects; object 1 also sets flag 532.
        world = new FieldWorld();
        Gives(Present(Main().B(0x29, 1, 1).H(100).H(-2).H(300).B(4).B(0x29, 0, 0).H(-1).H(-1).H(-1).B(0xFF).B(0x00), world), "0x29",
            Call("PlaceWorldObject", new WorldObject(1, true, At(100), leaderAxis, At(300), 4)),
            Call("PlaceWorldObject", new WorldObject(0, false, ActorCoordinate.Keep, ActorCoordinate.Keep, ActorCoordinate.Keep, WorldObject.KeepHeading)));
        Expect(world.Flags[532] == 1, "0x29 on object 1 sets flag 532");
        Rejects(Main().B(0x29, 0, 0xFF).H(0).H(0).H(0).B(0), EventFault.BadOperand, Code.Start, 0x29, "0x29 with a negative shown byte");

        CommandCellChecks();
    }

    private void CommandCellChecks()
    {
        // Party (bank 0x22): join, leave, leader. Each write leaves its answer in the result register.
        var world = new FieldWorld();
        static void Cell(Code c, int bank, int index) => c.B(bank).Imm(index);
        world = Run(Main()
            .Set(c => c.Imm(1), c => Cell(c, 0x22, -1)).Set(c => c.B(0x11), c => c.Var(0))
            .Set(c => c.Imm(1), c => Cell(c, 0x22, -1)).Set(c => c.B(0x11), c => c.Var(1))
            .Set(c => c.Imm(22), c => Cell(c, 0x22, -1))
            .Set(c => c.Imm(4), c => Cell(c, 0x22, -1))
            .Set(c => c.Imm(1), c => Cell(c, 0x22, -2))
            .Set(c => c.Imm(8), c => Cell(c, 0x22, -3)).Set(c => c.Flag(971), c => c.Var(2)).Set(c => c.B(0x22).Imm(-3), c => c.Var(3))
            .Set(c => c.Imm(0), c => Cell(c, 0x22, -3)).Set(c => c.Flag(971), c => c.Var(4))
            .Set(c => c.Imm(0), c => Cell(c, 0x22, -4)).Set(c => c.B(0x22).Imm(-3), c => c.Var(5))
            .B(0x00), world);
        Expect(world.Variables[0] == 0 && world.Variables[1] == -1, "cell22[-1] answers 0 on joining and -1 for a member");
        Expect(world.PartyCell(0) == 2 && world.PartyCell(1) == 4 && world.PartyCell(2) == -1, "22 adds character 2; cell22[-2] removes and the rest move up");
        Expect(world.Variables[2] == 1 && world.Variables[3] == 0 && world.Variables[4] == 0, "leader 8 is Ashley with flag 971; leader 0 clears it");
        Expect(world.Variables[5] == 2 && world.PartyLeaders[0] == 2 && world.PartyRevision > 0, "cell22[-4] makes the first member the leader");

        // Items (bank 0x26): add, read, remove; refusals answer -1.
        world = Run(Main()
            .Set(c => c.Imm(372), c => Cell(c, 0x26, -1)).Set(c => c.B(0x11), c => c.Var(0)).Set(c => c.B(0x26).Imm(372), c => c.Var(1))
            .Set(c => c.Imm(372), c => Cell(c, 0x26, -1))
            .Set(c => c.Imm(372), c => Cell(c, 0x26, -2)).Set(c => c.B(0x26).Imm(372), c => c.Var(2))
            .Set(c => c.Imm(372), c => Cell(c, 0x26, -2)).Set(c => c.B(0x26).Imm(372), c => c.Var(3))
            .Set(c => c.Imm(372), c => Cell(c, 0x26, -2)).Set(c => c.B(0x11), c => c.Var(4))
            .B(0x00));
        Expect(world.Variables[0] == 0 && world.Variables[1] == 1, "cell26[-1] adds an item and cell26[n] reads it as carried");
        Expect(world.Variables[2] == 1 && world.Variables[3] == 0 && world.ItemCounts[372] == 0, "cell26[-2] removes one at a time");
        Expect(world.Variables[4] == -1, "removing an item that is not carried answers -1");
        world = new FieldWorld(); world.ItemCounts[5] = FieldWorld.MaximumItemCount;
        Expect(world.AddItem(5) == -1, "a full stack refuses another item");

        // Tools (bank 0x2A): three places per character.
        world = Run(Main()
            .Set(c => c.Imm(4), c => Cell(c, 0x2A, -1)).Set(c => c.Imm(3), c => Cell(c, 0x2A, -1)).Set(c => c.Imm(5), c => Cell(c, 0x2A, -1))
            .Set(c => c.Imm(4), c => Cell(c, 0x2A, -1)).Set(c => c.B(0x11), c => c.Var(0)).B(0x00));
        Expect(world.Characters[1].Tool(0) == 4 && world.Characters[1].Tool(1) == 3 && world.Characters[1].Tool(2) == 5 && world.Variables[0] == -1, "cell2A[-1] fills character n / 3's three places, then answers -1");

        Rejects(Main().Set(c => c.Imm(1), c => Cell(c, 0x26, -3)), EventFault.BadOperand, Code.Start, 0x08, "a command cell the scripts do not use");
    }
}
