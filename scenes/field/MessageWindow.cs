// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>What the message window is doing (<see cref="MessageWindow.Phase"/>).</summary>
public enum MessagePhase : byte
{
    /// <summary>No window.</summary>
    Closed,
    /// <summary>The outline grows from the anchor (<see cref="FieldMessage.OpenFrames"/>).</summary>
    Opening,
    /// <summary>The window is up: a page is being drawn, held for a button, or a choice is open.</summary>
    Open,
    /// <summary>The fill is gone and the outline shrinks back (<see cref="FieldMessage.CloseFrames"/>).</summary>
    Closing,
    /// <summary>The window has shrunk away but is not released yet (<see cref="MessageWindow.ReleaseFrames"/>).</summary>
    Releasing,
}

/// <summary>
/// The field's message window, the one presenter of opcodes 0x06 and 0x04 (<see cref="IFieldStage.ShowMessage"/>,
/// <see cref="IFieldStage.CloseMessage"/>): the window's open and close animation, its pages and their lines, the
/// advance marker, choices and menus. It counts 60 Hz frames (<see cref="Frame"/>), takes Cross and the d-pad
/// (<see cref="Press"/>), completes the receipts it holds on the event runtime, and draws on the doubled 320 by 240
/// screen through the shared <see cref="WindowArt"/>.
/// </summary>
/// <remarks>
/// <para>Timings are <see cref="FieldMessage"/>'s, measured in the reference footage. Geometry, measured on the truck
/// briefing (slot 70 +0x1931) at 640 by 480 and halved: the window is (10, 163) 300 by 68 with its gold border on the
/// skin's edge rows; the first line's glyph cells start at x 19 and y 173.5, and lines are 17.25 apart (the footage's
/// first ink rows 349, 383 and 418 at 640 by 480; text is placed on the doubled grid, so a half line is one 640-line row). A mode-3
/// rectangle names the text area: slot 25's black window for Lilka's sister, rectangle (20, 24, 280, 64), covers
/// (10, 25)–(310, 91), so the window is the rectangle widened by 10 on each side.</para>
/// <para>The first line of the first page is the speaker's name, drawn green, when the window is anchored to an
/// actor or the second line opens with a quote mark (<c>@</c> or <c>(</c>): the truck's "Commander", "Musketeer A"
/// and the choice +0x2984's "Ashley" (a party name, anchor 0) are green in the footage, and later pages have no name
/// line (the camp's page 3 starts at the top line).</para>
/// <para>Between a button at a message's end and the next window's outline the footage shows 36 frames (18 ticks)
/// whenever the script does no more than 0x04 and 0x03 between them (36 of 49 such transitions in slots 1, 23, 70 and
/// 72, the rest within 2 to 5 frames), and 36 + 2 × the ticks of each 0x0E wait between them otherwise. The outline
/// shrinks in <see cref="FieldMessage.CloseFrames"/>; the rest of the 36 is <see cref="ReleaseFrames"/>, after which 0x04
/// completes. Not established: the advance marker's art (it is drawn as a green triangle the size and place the
/// footage shows), the button glyphs' art (drawn as an outlined cell), item and tool names and icons (not drawn),
/// the colours of codes 11 1 and up, and code 14 and 15's pacing.</para>
/// </remarks>
public partial class MessageWindow : Node2D
{
    /// <summary>Frames after the outline has shrunk until 0x04 completes and a new window may open (see the remarks).</summary>
    public const int ReleaseFrames = 36 - FieldMessage.CloseFrames;
    public static readonly Rect2I DefaultWindow = new(10, 163, 300, 68);
    private const int TextLeft = 9, WidenX = 10, ExtraHeight = 4;
    private const float TextTop = 10.5f;
    private const float LinePitch = 17.25f;
    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Green = new(116 / 255f, 211 / 255f, 119 / 255f),
        Yellow = new(240 / 255f, 232 / 255f, 96 / 255f), Outline = new(1, 1, 1), Marker = new(0, 207 / 255f, 141 / 255f),
        Highlight = new(1, 1, 1, 0.26f);

    private WindowArt _art = null!;
    private FieldWorld _world = null!;
    private IFlowControl<FieldWorld> _events = null!;
    private Func<MessagePlacement, Vector2> _anchor = null!;

    public MessagePhase Phase { get; private set; }
    /// <summary>The message the window shows, or null.</summary>
    public FieldMessage? Message { get; private set; }
    /// <summary>The page shown (0-based); -1 before the first appears.</summary>
    public int PageIndex { get; private set; } = -1;
    /// <summary>The page whose text is on screen (0-based), or -1 while none is (before the first, and during a page change's delay).</summary>
    public int PageShown => Phase == MessagePhase.Open && PageIndex >= 0 && _pageFrame >= 0 ? PageIndex : -1;
    /// <summary>True while the shown page is complete and the window waits for Cross.</summary>
    public bool AwaitingButton => Phase == MessagePhase.Open && _pageDrawn && _receiptOpen && NeedsButton;
    /// <summary>The highlighted option while a choice or menu is open, else -1.</summary>
    public int Choice => Phase == MessagePhase.Open && _pageDrawn && Options.Length > 0 && _receiptOpen ? _choice : -1;
    /// <summary>The window's rectangle on the 320 by 240 screen.</summary>
    public Rect2I Window { get; private set; } = DefaultWindow;

    private PresentationReceipt _receipt;
    private bool _receiptOpen, _pageDrawn, _speaker, _instant;
    private int _frames, _pageFrame, _pageLength, _choice;
    private Vector2 _from;
    private readonly List<(PresentationReceipt Receipt, FieldMessage Message)> _queued = new();
    private readonly List<PresentationReceipt> _closeWaits = new();

    private MessageLine[] Options => Message?.Text.Options ?? Array.Empty<MessageLine>();
    private bool LastPage => Message != null && PageIndex == Message.Text.Pages.Length - 1;
    private bool NeedsButton => !LastPage ? Message!.Text.Pages[PageIndex].Advance == MessagePageAdvance.Button
        : Message!.Text.Ending is MessageEnding.Close or MessageEnding.KeepAfterButton or MessageEnding.Menu or MessageEnding.Choice;

    /// <summary>Gives the window its art, the world its names are read from, the runtime it completes receipts on, and
    /// the projection of a placement's anchor to the 320 by 240 screen.</summary>
    public void Setup(WindowArt art, FieldWorld world, IFlowControl<FieldWorld> events, Func<MessagePlacement, Vector2> anchor)
    {
        _art = art; _world = world; _events = events; _anchor = anchor;
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>Opcode 0x06 (see <see cref="IFieldStage.ShowMessage"/>).</summary>
    public void Show(in PresentationReceipt receipt, FieldMessage message)
    {
        if (Phase is MessagePhase.Closing or MessagePhase.Releasing) { _queued.Add((receipt, message)); return; }
        if (Phase == MessagePhase.Closed) { Open(receipt, message); return; }
        // A window a previous message kept open: the text starts on a fresh page in it, at once (not measured).
        Message = message; _receipt = receipt; _receiptOpen = true;
        StartPage(0);
    }

    /// <summary>Opcode 0x04 (see <see cref="IFieldStage.CloseMessage"/>).</summary>
    public void Close(in PresentationReceipt receipt)
    {
        if (Phase == MessagePhase.Closed) { _events.Complete(receipt); return; }
        if (Phase is MessagePhase.Opening or MessagePhase.Open) StartClosing();
        _closeWaits.Add(receipt);
    }

    /// <summary>The runtime cancelled a receipt (its program ended or was stopped): the window lets go of it.</summary>
    public void Cancel(in PresentationReceipt receipt)
    {
        if (_receiptOpen && _receipt.Equals(receipt)) _receiptOpen = false;
        var cancelled = receipt;
        _closeWaits.RemoveAll(wait => wait.Equals(cancelled));
        _queued.RemoveAll(item => item.Receipt.Equals(cancelled));
    }

    private void Open(in PresentationReceipt receipt, FieldMessage message)
    {
        Message = message; _receipt = receipt; _receiptOpen = true;
        var placement = message.Placement;
        Window = placement.Rectangle is { } r ? new Rect2I(r.X - WidenX, r.Y, r.Width + 2 * WidenX, r.Height + ExtraHeight) : DefaultWindow;
        _instant = (placement.Style & (MessageWindowStyle.Instant | MessageWindowStyle.Borderless)) != 0;
        _from = _anchor(placement);
        var first = message.Text.Pages.Length > 0 ? message.Text.Pages[0].Lines : Array.Empty<MessageLine>();
        _speaker = first.Length > 1 && (placement.Anchor != MessageAnchorKind.Screen || StartsWithQuote(first[1]));
        PageIndex = -1; _pageDrawn = false;
        Phase = MessagePhase.Opening; _frames = 0;
        if (_instant) { Phase = MessagePhase.Open; StartPage(0, FieldMessage.FirstPageDelay); }
        QueueRedraw();
    }

    private static bool StartsWithQuote(MessageLine line) =>
        line.Runs.Length > 0 && line.Runs[0] is MessageGlyphs { Text: var text } && text.Length > 0 && (text[0] == '@' || text[0] == '(');

    /// <summary>Shows page <paramref name="page"/> after <paramref name="delay"/> frames.</summary>
    private void StartPage(int page, int delay = 0)
    {
        PageIndex = page; _pageDrawn = false; _choice = 0;
        _pageFrame = -delay;
        _pageLength = PageLength(page);
        if (_pageLength == 0 && delay == 0) PageDrawn();
    }

    /// <summary>
    /// Frames from page <paramref name="page"/>'s appearance until it is complete: lines <see cref="FieldMessage.LineInterval"/>
    /// apart, the speaker's name with the first line after it (the truck's three-line first page with its name is
    /// complete at 6 frames), and every 16-code wait.
    /// </summary>
    private int PageLength(int page)
    {
        var lines = Message!.Text.Pages[page].Lines;
        int time = 0;
        for (int line = 0; line < lines.Length; line++)
        {
            time += LineDelay(page, line);
            foreach (var run in lines[line].Runs) if (run is MessageWait wait) time += wait.Frames;
        }
        return time;
    }

    /// <summary>The frames between the previous line of <paramref name="page"/> and line <paramref name="line"/>.</summary>
    private int LineDelay(int page, int line) => line == 0 || page == 0 && line == 1 && _speaker ? 0 : FieldMessage.LineInterval;

    private void PageDrawn()
    {
        _pageDrawn = true;
        if (!_receiptOpen) return;
        if (!LastPage)
        {
            if (Message!.Text.Pages[PageIndex].Advance != MessagePageAdvance.Button) StartPage(PageIndex + 1);
            return;
        }
        switch (Message!.Text.Ending)
        {
            case MessageEnding.Keep: Finish(); break;
            case MessageEnding.CloseWithoutButton: Finish(); StartClosing(); break;
        }
    }

    private void Finish()
    {
        _receiptOpen = false;
        _events.Complete(_receipt);
    }

    private void StartClosing()
    {
        Phase = MessagePhase.Closing; _frames = 0;
        if (_instant) { Phase = MessagePhase.Releasing; }
        QueueRedraw();
    }

    /// <summary>Acts on a pad press; returns whether the window used it.</summary>
    public bool Press(InputEvent input)
    {
        if (Phase != MessagePhase.Open || !_pageDrawn || !_receiptOpen) return false;
        if (Options.Length > 0 && LastPage)
        {
            if (input.IsActionPressed("ps_up")) _choice = (_choice + Options.Length - 1) % Options.Length;
            else if (input.IsActionPressed("ps_down")) _choice = (_choice + 1) % Options.Length;
            else if (input.IsActionPressed("ps_cross"))
            {
                _receiptOpen = false;
                _events.Complete(_receipt, _choice, FieldMessage.StoreChoice);
            }
            else return false;
            QueueRedraw();
            return true;
        }
        if (!NeedsButton || !input.IsActionPressed("ps_cross")) return false;
        if (!LastPage) StartPage(PageIndex + 1, FieldMessage.PageAdvanceDelay);
        else if (Message!.Text.Ending == MessageEnding.Close) { Finish(); StartClosing(); }
        else Finish();
        QueueRedraw();
        return true;
    }

    /// <summary>One 60 Hz frame of the window.</summary>
    public void Frame()
    {
        _frames++;
        switch (Phase)
        {
            case MessagePhase.Opening when _frames >= FieldMessage.OpenFrames:
                Phase = MessagePhase.Open;
                StartPage(0, FieldMessage.FirstPageDelay);
                break;
            case MessagePhase.Open when PageIndex >= 0 && !_pageDrawn:
                if (++_pageFrame >= _pageLength) PageDrawn();
                break;
            case MessagePhase.Closing when _frames >= FieldMessage.CloseFrames:
                Phase = MessagePhase.Releasing; _frames = 0;
                break;
            case MessagePhase.Releasing when _frames >= ReleaseFrames:
                Phase = MessagePhase.Closed; Message = null; PageIndex = -1;
                foreach (var wait in _closeWaits) _events.Complete(wait);
                _closeWaits.Clear();
                if (_queued.Count > 0) { var (receipt, message) = _queued[0]; _queued.RemoveAt(0); Open(receipt, message); }
                break;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Message == null || Phase == MessagePhase.Releasing) return;
        var style = Message.Placement.Style;
        bool borderless = (style & MessageWindowStyle.Borderless) != 0, dark = (style & MessageWindowStyle.Dark) != 0;
        if (Phase is MessagePhase.Opening or MessagePhase.Closing)
        {
            float t = Phase == MessagePhase.Opening ? (float)_frames / FieldMessage.OpenFrames : 1 - (float)_frames / FieldMessage.CloseFrames;
            var start = new Rect2(_from, Vector2.Zero);
            var full = new Rect2(Window.Position, Window.Size);
            var shown = new Rect2(start.Position.Lerp(full.Position, t), start.Size.Lerp(full.Size, t));
            if (!borderless) DrawRect(shown, Outline, filled: false, width: 1);
            return;
        }
        if (dark) DrawRect(new Rect2(Window.Position, Window.Size), Colors.Black);
        else if (!borderless) _art.DrawWindow(this, Window);
        if (PageIndex < 0 || _pageFrame < 0) return;
        DrawPage();
    }

    private void DrawPage()
    {
        var page = Message!.Text.Pages[PageIndex];
        int time = 0, slot = 0;
        var lines = page.Lines;
        bool choosing = LastPage && Options.Length > 0;
        for (int index = 0; index < lines.Length; index++, slot++)
        {
            time += LineDelay(PageIndex, index);
            if (time > _pageFrame) return;
            var colour = PageIndex == 0 && index == 0 && _speaker ? Green : White;
            time = DrawLine(lines[index], slot, colour, time);
        }
        if (choosing && _pageDrawn)
            for (int option = 0; option < Options.Length; option++, slot++) DrawLine(Options[option], slot, White, int.MinValue, option == _choice);
        if (AwaitingButton && !choosing)
        {
            float bounce = (_frames / 8 % 2) * 1f;
            float x = Window.Position.X + Window.Size.X / 2f - 2, y = Window.End.Y - 8 + bounce;
            DrawColoredPolygon(new[] { new Vector2(x - 4, y), new Vector2(x + 4, y), new Vector2(x, y + 8) }, Marker);
        }
    }

    /// <summary>Draws one line in text slot <paramref name="slot"/>; runs after a wait not yet reached are left out. Returns the time after the line's waits.</summary>
    private int DrawLine(MessageLine line, int slot, Color colour, int time, bool highlighted = false)
    {
        float top = Mathf.Floor((Window.Position.Y + TextTop + slot * LinePitch) * 2) / 2;
        int x = Window.Position.X + TextLeft;
        string text = Text(line);
        if (line.Centred) x = Window.Position.X + (Window.Size.X - _art.Measure(text)) / 2;
        if (highlighted) DrawRect(new Rect2(x - 1, top - 1, _art.Measure(text) + 9, 14), Highlight);
        var transform = Transform2D.Identity.Translated(new Vector2(0, top - (int)top));
        DrawSetTransformMatrix(transform);
        int row = (int)top;
        foreach (var run in line.Runs)
        {
            switch (run)
            {
                case MessageWait wait when time != int.MinValue:
                    time += wait.Frames;
                    if (time > _pageFrame) { DrawSetTransformMatrix(Transform2D.Identity); return time; }
                    break;
                case MessageColour code: colour = code.Colour switch { 0 => White, 1 => Yellow, _ => Green }; break;
                case MessageButton:
                    DrawRect(new Rect2(x, row + 2, 8, 8), colour, filled: false, width: 1);
                    x += 10;
                    break;
                default:
                    x = _art.Write(this, Text(run), x, row, colour);
                    break;
            }
        }
        DrawSetTransformMatrix(Transform2D.Identity);
        return time;
    }

    private string Text(MessageLine line)
    {
        var text = new StringBuilder();
        foreach (var run in line.Runs) text.Append(Text(run));
        return text.ToString();
    }

    /// <summary>What a run writes: its glyphs, a name from the world's name table, or a number.</summary>
    private string Text(MessageRun run) => run switch
    {
        MessageGlyphs glyphs => glyphs.Text,
        MessagePartyName name => NameText(name.Member),
        MessageCharacterName name => NameText(name.Name),
        MessageNumber number => number.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => "",
    };

    /// <summary>
    /// Name <paramref name="index"/> of <see cref="FieldWorld.Names"/>, as far as its terminator. Code 0A 7 is the dog's
    /// name, name 7; that a party member's name (code 05 n) is name n too is not established.
    /// </summary>
    private string NameText(int index)
    {
        var name = _world.Names[index];
        int length = Array.IndexOf(name, (byte)0);
        return Encoding.ASCII.GetString(name, 0, length < 0 ? name.Length : length);
    }
}
