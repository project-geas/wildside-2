// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Formats;
using Wol.Games.Wild2.Scenes.Field;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Synthetic checks of the message family (opcodes 0x03, 0x04 and 0x06) and of the message text it decodes. The
/// compiled programs run on the engine's flow runtime against a recording stage that completes nothing by itself, so
/// each check shows exactly when a program waits and what completes it.
/// </summary>
public partial class EventContracts
{
    /// <summary>A program on the shared <see cref="StageRecorder"/>; its calls are read back as message calls.</summary>
    private sealed class MessageHost
    {
        public readonly FieldWorld World;
        public readonly StageRecorder Recorder;
        public readonly FlowRuntime<FieldWorld, EventCommand> Runtime;

        public MessageHost(EventScript script, FieldWorld world)
        {
            World = world;
            var stage = DispatchProxy.Create<IFieldStage, StageRecorder>();
            Recorder = (StageRecorder)(object)stage;
            var presentation = new RecordingPresentation(stage, world);
            Runtime = new FlowRuntime<FieldWorld, EventCommand>(world, script.Programs, presentation);
            presentation.Runtime = Runtime; Recorder.Runtime = Runtime;
        }

        /// <summary>The stage calls so far: "show" with its message or "close", and the receipt each waits on.</summary>
        public List<(string Call, PresentationReceipt Receipt, FieldMessage? Message)> Calls => Recorder.Calls.Select(call => call.Method switch
        {
            nameof(IFieldStage.ShowMessage) => ("show", (PresentationReceipt)call.Arguments[0]!, (FieldMessage?)call.Arguments[1]),
            nameof(IFieldStage.CloseMessage) => ("close", (PresentationReceipt)call.Arguments[0]!, (FieldMessage?)null),
            _ => throw new InvalidOperationException($"the message checks call no stage member {call.Method}"),
        }).ToList();

        public void Settle() { for (int tick = 0; tick < 4; tick++) Runtime.AdvanceTick(); }
    }

    private MessageHost Host(Code code, FieldWorld? world = null)
    {
        var host = new MessageHost(EventCompiler.Compile(code.Slot()), world ?? new FieldWorld());
        Expect(host.Runtime.Start(0), "the program starts");
        host.Settle();
        return host;
    }

    private static int[] Ascii(string text) => text.Select(character => (int)character).ToArray();

    private static string Show(MessageLine line) => (line.Centred ? "^" : "") + string.Concat(line.Runs.Select(run => run switch
    {
        MessageGlyphs glyphs => glyphs.Text,
        MessagePartyName name => $"<pc{name.Member}>",
        MessageCharacterName name => $"<npc{name.Name}>",
        MessageButton button => $"<button{button.Button}>",
        MessageColour colour => $"<colour{colour.Colour}>",
        MessageSlow => "<slow>",
        MessageWait wait => $"<wait{wait.Frames}>",
        MessagePace pace => $"<pace{pace.Value}>",
        MessageNumber number => $"<{number.Value}>",
        MessageItemName item => $"<item{item.Slot}>",
        MessageItemIcon item => $"<itemicon{item.Slot}>",
        MessageToolName tool => $"<tool{tool.Slot}>",
        MessageToolIcon tool => $"<toolicon{tool.Slot}>",
        _ => "<?>",
    }));

    /// <summary>Pages as "line/line:Advance|…", then the ending and the options.</summary>
    private static string Show(MessageText text) =>
        string.Join("|", text.Pages.Select(page => string.Join("/", page.Lines.Select(Show)) + ":" + page.Advance))
        + " " + text.Ending + (text.Options.Length > 0 ? " [" + string.Join(",", text.Options.Select(Show)) + "]" : "");

    private static MessageText Decode(string text) => MessageText.Decode(Encoding.ASCII.GetBytes(text));

    private void MessageChecks()
    {
        // 0x03: the three modes set the placement of the next window and keep it.
        var placed = Host(Main().B(0x03, 0).H(-1).B(0x00));
        Expect(placed.World.MessagePlacement == new MessagePlacement(MessageAnchorKind.Self, -1, 0, 0, 0, null, MessageWindowStyle.None), "0x03 mode 0 with -1 anchors to the running actor");
        placed = Host(Main().B(0x03, 3).H(-9).H(0x12).H(20).H(24).H(280).H(64).B(0x00));
        Expect(placed.World.MessagePlacement == new MessagePlacement(MessageAnchorKind.Screen, -9, 0, 0, 0, new MessageRectangle(20, 24, 280, 64),
            MessageWindowStyle.Instant | MessageWindowStyle.Dark), "0x03 mode 3 sets a style and a screen rectangle");
        placed = Host(Main().B(0x03, 4).H(102).H(0).H(-64).H(0).B(0x00));
        Expect(placed.World.MessagePlacement == new MessagePlacement(MessageAnchorKind.Actor, 102, 0, -64, 0, null, MessageWindowStyle.None), "0x03 mode 4 anchors to an actor with an offset");
        Expect(new FieldWorld().MessagePlacement == MessagePlacement.Default, "before any 0x03 the window has the default place");

        // The window a placement opens: the default window without a rectangle, an instant box's own rectangle and any
        // other rectangle's text area widened by 10, each on the picture's 224 lines shown on the screen's 240 lines
        // (× 15/14): the rectangle's top line is the nearest of the 240 and its height the scaled height rounded up.
        // The bottom rectangle therefore opens the default window, the one the footage shows on the truck briefing (its
        // gold border's rows at 163 and 230, longplay 212 s), and the ledge lesson's box, the same rectangle as an
        // instant box, is the footage's box: its gold border's rows are at 163 and 230 (500 s), so the box is the lines
        // 163..232.
        Expect(MessageWindow.WindowFor(new MessagePlacement(MessageAnchorKind.Screen, -9, 0, 0, 0, null, MessageWindowStyle.None)) == new Rect2I(10, 163, 300, 69),
            "a placement without a rectangle opens the default window (10, 163, 300, 69)");
        Expect(MessageWindow.WindowFor(new MessagePlacement(MessageAnchorKind.Screen, -9, 0, 0, 0, new MessageRectangle(20, 152, 280, 64), MessageWindowStyle.None)) == new Rect2I(10, 163, 300, 69),
            "the bottom rectangle opens the default window (10, 163, 300, 69)");
        Expect(MessageWindow.WindowFor(new MessagePlacement(MessageAnchorKind.Screen, -9, 0, 0, 0, new MessageRectangle(20, 24, 280, 64), MessageWindowStyle.Instant | MessageWindowStyle.Dark)) == new Rect2I(10, 26, 300, 69),
            "the top rectangle opens the window (10, 26, 300, 69)");
        Expect(MessageWindow.WindowFor(new MessagePlacement(MessageAnchorKind.Screen, -9, 0, 0, 0, new MessageRectangle(20, 152, 280, 64), MessageWindowStyle.Instant)) == new Rect2I(20, 163, 280, 69),
            "an instant box is its own rectangle (20, 163, 280, 69)");

        // 0x06 then 0x04: the message waits for the stage, then the close waits for the stage.
        var talk = Host(Main().B(0x03, 0).H(5).B(0x06).B(Ascii("Pooka\r@Hi.\x10\x0c@Bye.")).B(0).B(0x04).B(0x03, 0).H(-9).B(0x00));
        var calls = talk.Calls;
        Expect(calls.Count == 1 && calls[0].Call == "show" && talk.Runtime.Status(0) == FlowStatus.AwaitingPresentation, "0x06 shows the message and waits");
        Expect(calls[0].Message!.Placement.Anchor == MessageAnchorKind.Actor && calls[0].Message!.Placement.Actor == 5, "the message opens at the placement 0x03 set");
        Expect(Show(calls[0].Message!.Text) == "Pooka/@Hi.:Button|@Bye.:End Close", "pages, lines and the button break: " + Show(calls[0].Message!.Text));
        Expect(talk.Runtime.Complete(calls[0].Receipt), "the stage completes the message");
        talk.Settle();
        calls = talk.Calls;
        Expect(calls.Count == 2 && calls[1].Call == "close" && talk.Runtime.Status(0) == FlowStatus.AwaitingPresentation, "0x04 closes the window and waits");
        Expect(talk.Runtime.Complete(calls[1].Receipt), "the stage completes the close");
        talk.Settle();
        Expect(talk.Runtime.Status(0) == FlowStatus.Complete && talk.World.MessagePlacement == MessagePlacement.Default, "the program goes on after the window has closed");

        // Every text code.
        var codes = Decode("\x05" + "1\r\x13\x14@\x11" + "1Go\x11" + "0\x16" + "30\x0A" + "C\x0B" + "a\x06" + "0\x07" + "0\x08" + "0\x09" + "0\x0C@Next\x17\x0C@Last\x17");
        Expect(Show(codes) == "<pc1>/^<slow>@<colour1>Go<colour0><wait30><npc12><button10><item0><itemicon0><tool0><toolicon0>:Timed|@Next:Proceed|@Last:End Keep",
            "every text code decodes: " + Show(codes));
        Expect(Show(Decode("\x14\x15" + "02@Say")) == "<slow><pace2>@Say:End Close", "15 dd reads two digits");
        Expect(Show(Decode("a\x09 b")) == "a b:End Close", "a stray 09 before a non-digit draws nothing");
        Expect(Show(Decode("A\x10")) =="A:End KeepAfterButton", "10 at the end keeps the window after a button");
        Expect(Show(Decode("A\x1B")) == "A:End CloseWithoutButton", "1B at the end closes without a button");
        Expect(Show(Decode("@...\x10\x0c\x17")) == "@...:Button|:End Keep", "a page break before 17 leaves an empty page in the kept window");
        var choice = Decode("Go?\rYes\rNo\x1A" + "2");
        Expect(Show(choice) == "Go?:End Choice [Yes,No]" && choice.OptionCount == 2, "1A n takes the last n lines as options: " + Show(choice));
        var menu = Decode("Read it?\x18" + "3");
        Expect(menu.Ending == MessageEnding.Menu && menu.OptionCount == 3 && menu.Options.Length == 0, "18 n asks for n options from variables");
        Expect(Decode("\x02 and \x01").Arguments.SequenceEqual([MessageArgumentKind.Number, MessageArgumentKind.Text]), "01 and 02 draw the parameters in order");

        // Message parameters: a number and a script text with its own page break, drawn in place.
        var parameters = Host(Main().B(0x0F).Imm(1234).B(0x0F).B(0x15).To("title").B(0x06).B(Ascii("\x02 Gella, |\x01|")).B(0).B(0x04).B(0x00)
            .At("title").B(Ascii("Book\x10\x0cTwo")).B(0));
        var shown = parameters.Calls.Single().Message!.Text;
        Expect(Show(shown) == "<1234> Gella, |Book:Button|Two|:End Close", "parameters are drawn in push order, a text parameter in place: " + Show(shown));

        // A menu: the options are the texts var[25..] name; the pick goes to the result register.
        var menuProgram = Host(Main().Set(c => c.B(0x15).To("yes"), c => c.Var(25)).Set(c => c.B(0x15).To("no"), c => c.Var(26))
            .B(0x06).B(Ascii("Read it?\x18" + "2")).B(0).Set(c => c.B(0x11), c => c.Var(0)).B(0x00)
            .At("yes").B(Ascii("Yes")).B(0).At("no").B(Ascii("\x11" + "1No")).B(0));
        var asked = menuProgram.Calls.Single();
        Expect(Show(asked.Message!.Text) == "Read it?:End Menu [Yes,<colour1>No]", "the menu's options come from var[25..]: " + Show(asked.Message!.Text));
        Expect(menuProgram.Runtime.Complete(asked.Receipt, 1, FieldMessage.StoreChoice), "the stage completes the menu with the pick");
        menuProgram.Settle();
        Expect(menuProgram.Runtime.Status(0) == FlowStatus.Complete && menuProgram.World.Variables[0] == 1, "the pick is in the result register when the message returns");

        // An inline choice, then its close.
        var choiceProgram = Host(Main().B(0x06).B(Ascii("Go?\rYes\rNo\x1A" + "2")).B(0).B(0x04).Set(c => c.B(0x11), c => c.Var(1)).B(0x00));
        var offered = choiceProgram.Calls.Single();
        Expect(choiceProgram.Runtime.Complete(offered.Receipt, 1, FieldMessage.StoreChoice), "the stage completes the choice with the pick");
        choiceProgram.Settle();
        Expect(choiceProgram.Calls.Count == 2 && choiceProgram.Runtime.Complete(choiceProgram.Calls[1].Receipt), "0x04 closes the choice's window");
        choiceProgram.Settle();
        Expect(choiceProgram.World.Variables[1] == 1 && choiceProgram.Runtime.Status(0) == FlowStatus.Complete, "the choice's pick is the result");

        // Rejections: the message instruction is named, never a silent fallback.
        Rejects(Main().B(0x03, 0).H(-2), EventFault.BadOperand, Code.Start, 0x03, "an unknown message anchor");
        Rejects(Main().B(0x03, 3).H(-9).H(0x04).H(0).H(0).H(8).H(8), EventFault.BadOperand, Code.Start, 0x03, "an unknown window style bit");
        foreach (var (text, what) in new[]
        {
            ("A\x10" + "B", "10 followed by text"), ("A\x17" + "B", "17 followed by text"), ("A\x13", "13 after drawn content"),
            ("A\x18" + "2B", "18 that does not end the message"), ("A\x1B" + "B", "1B that does not end the message"), ("\x05" + "9", "an unknown party member"),
            ("\x16" + "3", "a wait with one digit"), ("A\x1F", "an unknown text code"), ("\x01", "a parameter nothing pushed"),
            ("A\rB\x1A" + "3", "a choice with more options than lines"),
        })
            Rejects(Main().B(0x06).B(Ascii(text)).B(0).B(0x04).B(0x00), EventFault.BadOperand, Code.Start, 0x06, what);
        Rejects(Main().B(0x0F).Imm(1).B(0x0F).Imm(2).B(0x06).B(Ascii("\x02")).B(0).B(0x00), EventFault.BadOperand, Code.Start + 8, 0x06, "more parameters pushed than drawn");
    }
}
