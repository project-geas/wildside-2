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
/// briefing (slot 70 +0x1931) at 640 by 480 and halved: the window is (20, 163) 280 by 69 with its gold border on the
/// skin's edge rows (the footage's gold columns at 20 and 298 and its gold rows at 163 and 229, 212 s); the first line's
/// glyph cells start at x 28 and y 173.5, and lines are 17.25 apart (the footage's first ink rows 349, 383 and 418 at
/// 640 by 480; text is placed on the doubled grid, so a half line is one 640-line row). A mode-3
/// rectangle is the window, on the picture's 224 lines: slot 25's black window for Lilka's sister, rectangle
/// (20, 24, 280, 64) opens the window (20, 26, 280, 69), the rectangle shown on the screen's 240 lines (× 15/14). The
/// instant marble boxes (tutorials, item banners) are the rectangle too: see <see cref="WindowOf"/>. The window a
/// placement opens is <see cref="WindowFor"/>.</para>
/// <para>Instant windows (<see cref="MessageWindowStyle.Instant"/>) appear with their first line one game frame after
/// the opcode (<see cref="FieldMessage.InstantDelay"/>) and release <see cref="FieldMessage.InstantReleaseFrames"/>
/// after their last page.</para>
/// <para>The first line of the first page is the speaker's name, drawn green, when the window is anchored to an
/// actor or the second line opens with a quote mark (<c>@</c> or <c>(</c>): the truck's "Commander", "Musketeer A"
/// and the choice +0x2984's "Ashley" (a party name, anchor 0) are green in the footage, and later pages have no name
/// line (the camp's page 3 starts at the top line).</para>
/// <para>Between a button at a message's end and the next window's outline the footage shows 36 frames (18 ticks)
/// whenever the script does no more than 0x04 and 0x03 between them (36 of 49 such transitions in slots 1, 23, 70 and
/// 72, the rest within 2 to 5 frames), and 36 + 2 × the ticks of each 0x0E wait between them otherwise. The outline
/// shrinks in <see cref="FieldMessage.CloseFrames"/>; the rest of the 36 is <see cref="ReleaseFrames"/>, after which 0x04
/// completes. The colour of code 11 1 is the gold of an item name: the footage's purest gold pixels are
/// (255, 185, 0) in the chest's "Mini Carrot acquired." banner (365.75 s) and in the battle's result lines
/// (556.5 s and 557.5 s), and the framebuffer's nearest five-bit colour is (31, 23, 0) = (255, 189, 0), which is
/// what is drawn. The advance marker of a page with more to come is a green shard at the box's bottom centre, seven
/// pixels wide at the top and narrowing to the tip over nine lines, which blinks: it is drawn for sixteen frames and
/// left out for sixteen (the footage's shard is on from 207.967 s to 208.183 s and off from 208.200 s to 208.450 s at
/// the truck briefing's first box, 495 s at the ledge lesson, 252 s at the Tony scene and 5680 s at the Meria thanks);
/// the last page's marker is a spinning emerald at the screen's bottom right, its lit half sweeping round in a
/// thirty-two-frame cycle (the footage's truck briefing's second box at 215 s, the ledge lesson's next box at 502.5 s
/// and the Tony scene's "Mhm..." at 257 s, the gem's rows 210 to 220 and its columns 283 to 291 in all three). The
/// item-get banner carries the emerald, not the shard (the footage's banner at 365.6 s shows it at columns 295 to 301
/// and rows 21 to 31). Not established: the button glyphs' art
/// (drawn as an outlined cell) and the colours of codes 11 2 and up. Codes 14 and 15 follow WILDARM2.EXE 0x8007AF54 /
/// 0x8007AF78 / 0x8007B728 (character-by-character pacing at <c>2 * (dd / 2 + 1)</c> 60 Hz frames per character).</para>
/// </remarks>
public partial class MessageWindow : Node2D
{
    /// <summary>Frames after the outline has shrunk until 0x04 completes and a new window may open (see the remarks).</summary>
    public const int ReleaseFrames = 36 - FieldMessage.CloseFrames;
    public static readonly Rect2I DefaultWindow = new(20, 163, 280, 69);
    private const int TextLeft = 8;
    private const float TextTop = 10.5f;
    private const float LinePitch = 17.25f;
    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f), Green = new(116 / 255f, 211 / 255f, 119 / 255f),
        Gold = new(255 / 255f, 189 / 255f, 0 / 255f), Outline = new(1, 1, 1), Marker = new(0, 207 / 255f, 141 / 255f),
        GemDark = new(0, 107 / 255f, 68 / 255f), Highlight = new(1, 1, 1, 0.26f);

    private WindowArt _art = null!;
    private FieldWorld _world = null!;
    private IFlowControl<FieldWorld> _events = null!;
    private Func<MessagePlacement, Vector2> _anchor = null!;
    private Func<int, Texture2D?>? _itemIcons, _toolIcons;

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

    /// <summary>The characters that appeared this frame (the printer's count, 0x800F691C, 0x8007B640): a line's, or a
    /// part's after a wait, the frame its time is reached.</summary>
    public int PrintedThisFrame { get; private set; }

    /// <summary>The shown page's typing state for a stall dump: the frame it is on, the frame it must reach, whether
    /// it is drawn, and the page's advance marker. Null when no page is being typed.</summary>
    public (int Frame, int Length, bool Drawn, MessagePageAdvance Advance, bool ReceiptOpen)? PageState =>
        Phase == MessagePhase.Open && PageIndex >= 0 && Message != null && PageIndex < Message.Text.Pages.Length
            ? (_pageFrame, _pageLength, _pageDrawn, Message.Text.Pages[PageIndex].Advance, _receiptOpen) : null;

    private PresentationReceipt _receipt;
    private bool _receiptOpen, _pageDrawn, _speaker, _instant;
    /// <summary>An <see cref="MessageWindowStyle.Instant"/> window: it appears with its first page (see <see cref="FieldMessage.InstantDelay"/>).</summary>
    private bool _withPage;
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
    public void Setup(WindowArt art, FieldWorld world, IFlowControl<FieldWorld> events, Func<MessagePlacement, Vector2> anchor, Func<int, Texture2D?>? itemIcons = null, Func<int, Texture2D?>? toolIcons = null)
    {
        _art = art; _world = world; _events = events; _anchor = anchor; _itemIcons = itemIcons; _toolIcons = toolIcons;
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
        Window = WindowFor(placement);
        _instant = (placement.Style & (MessageWindowStyle.Instant | MessageWindowStyle.Borderless)) != 0;
        _from = _anchor(placement);
        var first = message.Text.Pages.Length > 0 ? message.Text.Pages[0].Lines : Array.Empty<MessageLine>();
        _speaker = first.Length > 1 && (placement.Anchor != MessageAnchorKind.Screen || StartsWithQuote(first[1]));
        PageIndex = -1; _pageDrawn = false;
        Phase = MessagePhase.Opening; _frames = 0;
        _withPage = (placement.Style & (MessageWindowStyle.Instant | MessageWindowStyle.Borderless)) == MessageWindowStyle.Instant;
        if (_instant) { Phase = MessagePhase.Open; StartPage(0, _withPage ? FieldMessage.InstantDelay : FieldMessage.FirstPageDelay); }
        QueueRedraw();
    }

    /// <summary>
    /// The window a rectangle opens, whatever the style: the rectangle itself, its top and height on a 224-line grid
    /// shown on the 240 lines (× 15/14), the border drawn inside the rectangle as the marble window's is (its gold row
    /// the third of the skin's four-line edge piece). The retail has one window routine: the instant marble boxes (the
    /// tutorial boxes and the item-get banner) and the marble window below are the same rectangle, placed the same way.
    /// Footage (longplay, 640 by 480 doubled, the field's 686 columns for 320): the ledge lesson's and the Gems
    /// lesson's boxes, rectangle (20, 152, 280, 64) (slot 23 +0x00D82), open the window (20, 163, 280, 69), whose
    /// gold border columns are at 20 and 298 and whose rows at 163 and 229 (500 s); "Carrot acquired.",
    /// rectangle (8, 12, 304, 28) (+0x00D73), opens (8, 13, 304, 30), its gold border rows at 13 and 41 and its columns
    /// at 8 and 310 (365.6 s); the truck briefing's marble window (the bottom rectangle, the default window
    /// <see cref="DefaultWindow"/>) has its gold border columns at 20 and 298 (212 s).
    /// </summary>
    private static Rect2I WindowOf(MessageRectangle r)
    {
        int top = (int)Math.Round(r.Y * 240 / 224.0), height = (int)Math.Ceiling(r.Height * 240 / 224.0);
        return new Rect2I(r.X, top, r.Width, height);
    }

    /// <summary>
    /// The window a placement opens: the default window (20, 163, 280, 69) without a rectangle and the rectangle
    /// itself with one (<see cref="WindowOf"/>).
    /// </summary>
    public static Rect2I WindowFor(in MessagePlacement placement) => placement.Rectangle is not { } r ? DefaultWindow
        : WindowOf(r);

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
        int time = 0, charStep = 0;
        for (int line = 0; line < lines.Length; line++)
        {
            time += LineDelay(page, line);
            foreach (var run in lines[line].Runs)
            {
                switch (run)
                {
                    case MessageWait wait: time += wait.Frames; break;
                    case MessageSlow: charStep = 2; break;
                    case MessagePace pace when charStep > 0: charStep = 2 * (pace.Value / 2 + 1); break;
                    case MessageColour or MessageButton or MessageItemIcon or MessageToolIcon: break;
                    default:
                        if (charStep > 0) time += Text(run).Length * charStep;
                        break;
                }
            }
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
        PrintedThisFrame = 0;
        switch (Phase)
        {
            case MessagePhase.Opening when _frames >= FieldMessage.OpenFrames:
                Phase = MessagePhase.Open;
                StartPage(0, FieldMessage.FirstPageDelay);
                break;
            case MessagePhase.Open when PageIndex >= 0 && !_pageDrawn:
                ++_pageFrame;
                PrintedThisFrame = PrintedAt(_pageFrame);
                if (_pageFrame >= _pageLength) PageDrawn();
                break;
            case MessagePhase.Closing when _frames >= FieldMessage.CloseFrames:
                Phase = MessagePhase.Releasing; _frames = 0;
                break;
            case MessagePhase.Releasing when _frames >= (_withPage ? FieldMessage.InstantReleaseFrames : ReleaseFrames):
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
        if (_withPage && PageIndex == 0 && _pageFrame < 0) return;
        if (dark) DrawRect(new Rect2(Window.Position, Window.Size), Colors.Black);
        else if (!borderless) _art.DrawWindow(this, Window);
        if (PageIndex < 0 || _pageFrame < 0) return;
        DrawPage();
    }

    /// <summary>The characters of the shown page whose time is <paramref name="frame"/> (the timing of <see cref="DrawPage"/>).</summary>
    private int PrintedAt(int frame)
    {
        if (frame < 0) return 0;
        var lines = Message!.Text.Pages[PageIndex].Lines;
        int time = 0, count = 0, charStep = 0;
        for (int index = 0; index < lines.Length; index++)
        {
            time += LineDelay(PageIndex, index);
            if (time > frame) break;
            foreach (var run in lines[index].Runs)
            {
                if (run is MessageWait wait) { time += wait.Frames; if (time > frame) return count; }
                else if (run is MessageSlow) charStep = 2;
                else if (run is MessagePace pace) { if (charStep > 0) charStep = 2 * (pace.Value / 2 + 1); }
                else if (run is not (MessageColour or MessageButton or MessageItemIcon or MessageToolIcon))
                {
                    int len = Text(run).Length;
                    if (charStep > 0)
                    {
                        if (frame >= time && frame < time + len * charStep && (frame - time) % charStep == 0) count++;
                        time += len * charStep;
                        if (time > frame) return count;
                    }
                    else if (time == frame) count += len;
                }
            }
        }
        return count;
    }

    private void DrawPage()
    {
        var page = Message!.Text.Pages[PageIndex];
        int time = 0, slot = 0, charStep = 0;
        var lines = page.Lines;
        bool choosing = LastPage && Options.Length > 0;
        for (int index = 0; index < lines.Length; index++, slot++)
        {
            time += LineDelay(PageIndex, index);
            if (time > _pageFrame) return;
            var colour = PageIndex == 0 && index == 0 && _speaker ? Green : White;
            time = DrawLine(lines[index], slot, colour, time, ref charStep);
        }
        if (choosing && _pageDrawn)
        {
            int optionStep = 0;
            for (int option = 0; option < Options.Length; option++, slot++) DrawLine(Options[option], slot, White, int.MinValue, ref optionStep, option == _choice);
        }
        // The advance marker: a page with more to come shows a green shard at the box's bottom centre, the last page
        // a spinning emerald at the box's own bottom right.
        if (AwaitingButton && !choosing)
        {
            if (LastPage)
            {
                // The last page's prompt: a spinning emerald at the window's bottom right, its lit half sweeping
                // round in a thirty-two-frame cycle (the footage's truck briefing's second box at 215 s, the ledge
                // lesson's next box at 502.5 s and the Tony scene's "Mhm..." at 257 s; the gem's rows 210 to 220 and
                // its columns 283 to 291 in the first two, and the item-get banner's gem at 295 to 301 and rows 21 to
                // 31, 365.6 s; its own window's bottom right it is, thirteen pixels in and sixteen and a half up).
                float phase = _pageFrame * (MathF.Tau / 32f);
                float halfW = MathF.Max(0.5f, 4.5f * MathF.Abs(MathF.Cos(phase)));
                float cx = Window.End.X - 13f, cy = Window.End.Y - 16.5f;
                var tip = new Vector2(cx, cy - 5.5f);
                var foot = new Vector2(cx, cy + 5.5f);
                var left = new Vector2(cx - halfW, cy);
                var right = new Vector2(cx + halfW, cy);
                DrawColoredPolygon([tip, left, foot], MathF.Cos(phase) >= 0 ? Marker : GemDark);
                DrawColoredPolygon([tip, foot, right], MathF.Cos(phase) >= 0 ? GemDark : Marker);
            }
            else
            {
                // A page with more to come: a green shard at the box's bottom centre, seven pixels wide at the top
                // and narrowing in steps to the tip over nine lines (footage: the truck briefing's first box at
                // 208 s, the ledge lesson's first box at 495 s, the Tony scene's "Excellent, as you can see!" at
                // 252 s and the Meria thanks at 5680 s; the shard's rows 222 to 231 and its columns 154 to 161 in
                // all four, the same in every frame of a page: it does not spin). It blinks: it is drawn for 16
                // frames and left out for 16, so the page's prompt appears and disappears (the footage's shard is
                // on from 207.967 s to 208.183 s and off from 208.200 s to 208.450 s, and so on).
                float left = Window.Position.X + Window.Size.X / 2f - 6f, top = Window.End.Y - 9.5f;
                if (_pageFrame % 32 < 16)
                    DrawColoredPolygon([new Vector2(left, top), new Vector2(left + 7f, top), new Vector2(left + 7f, top + 3),
                        new Vector2(left + 6f, top + 3), new Vector2(left + 6f, top + 4.5f), new Vector2(left + 5f, top + 4.5f),
                        new Vector2(left + 5f, top + 5.5f), new Vector2(left + 4.5f, top + 5.5f), new Vector2(left + 4.5f, top + 7f),
                        new Vector2(left + 4f, top + 7f), new Vector2(left + 4f, top + 9f), new Vector2(left + 3f, top + 9f),
                        new Vector2(left + 3f, top + 7f), new Vector2(left + 2f, top + 7f), new Vector2(left + 2f, top + 5.5f),
                        new Vector2(left + 1f, top + 5.5f), new Vector2(left + 1f, top + 4.5f), new Vector2(left, top + 4.5f),
                        new Vector2(left, top + 3f)], Marker);
            }
        }
    }

    /// <summary>Draws one line in text slot <paramref name="slot"/>; runs after a wait not yet reached are left out. Returns the time after the line's waits.</summary>
    private int DrawLine(MessageLine line, int slot, Color colour, int time, ref int charStep, bool highlighted = false)
    {
        float top = Mathf.Floor((Window.Position.Y + TextTop + slot * LinePitch) * 2) / 2;
        int x = Window.Position.X + TextLeft;
        string text = Text(line);
        int width = _art.Measure(text);
        foreach (var run in line.Runs)
        {
            if (run is MessageButton) width += 11;
            else if (run is MessageItemIcon icon && _itemIcons?.Invoke(_world.Variables[icon.Slot]) != null) width += 13;
            else if (run is MessageToolIcon toolIcon && _toolIcons?.Invoke(_world.Variables[toolIcon.Slot]) != null) width += 13;
        }
        if (line.Centred) x = Window.Position.X + (Window.Size.X - width) / 2;
        if (highlighted) DrawRect(new Rect2(x - 1, top - 1, width + 9, 14), Highlight);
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
                case MessageSlow:
                    charStep = 2;
                    break;
                case MessagePace pace:
                    if (charStep > 0) charStep = 2 * (pace.Value / 2 + 1);
                    break;
                case MessageColour code: colour = code.Colour switch { 0 => White, 1 => Gold, _ => Green }; break;
                case MessageButton button:
                    DrawButtonGlyph(button.Button, x, row + 1);
                    x += 11;
                    break;
                case MessageItemIcon icon:
                    if (_itemIcons?.Invoke(_world.Variables[icon.Slot]) is { } tex)
                    {
                        DrawTextureRect(tex, new Rect2(x, row, 12, 12), false);
                        x += 13;
                    }
                    break;
                case MessageToolIcon icon:
                    if (_toolIcons?.Invoke(_world.Variables[icon.Slot]) is { } toolTex)
                    {
                        DrawTextureRect(toolTex, new Rect2(x, row, 12, 12), false);
                        x += 13;
                    }
                    break;
                default:
                    string runText = Text(run);
                    if (charStep > 0 && time != int.MinValue)
                    {
                        int visible = _pageFrame < time ? 0 : Math.Min(runText.Length, (_pageFrame - time) / charStep + 1);
                        if (visible > 0) x = _art.Write(this, runText[..visible], x, row, colour);
                        time += runText.Length * charStep;
                        if (visible < runText.Length) { DrawSetTransformMatrix(Transform2D.Identity); return time; }
                    }
                    else
                    {
                        x = _art.Write(this, runText, x, row, colour);
                    }
                    break;
            }
        }
        DrawSetTransformMatrix(Transform2D.Identity);
        return time;
    }

    /// <summary>The text a line draws, its names and numbers filled in.</summary>
    internal string Text(MessageLine line)
    {
        var text = new StringBuilder();
        foreach (var run in line.Runs) text.Append(Text(run));
        return text.ToString();
    }

    private void DrawButtonGlyph(int button, int x, int y)
    {
        var center = new Vector2(x + 4.5f, y + 4.5f);
        DrawCircle(center, 4.5f, new Color(0.16f, 0.18f, 0.22f));
        switch (button)
        {
            case 0: // Triangle (green)
                DrawPolyline([new(x + 4.5f, y + 1.5f), new(x + 7.5f, y + 7f), new(x + 1.5f, y + 7f), new(x + 4.5f, y + 1.5f)], new Color(0.32f, 0.88f, 0.56f), 1.1f);
                break;
            case 1: // Circle (red)
                DrawArc(center, 2.8f, 0, MathF.Tau, 12, new Color(0.95f, 0.36f, 0.36f), 1.1f);
                break;
            case 2: // Cross (blue)
                DrawLine(new(x + 2f, y + 2f), new(x + 7f, y + 7f), new Color(0.45f, 0.65f, 0.98f), 1.1f);
                DrawLine(new(x + 7f, y + 2f), new(x + 2f, y + 7f), new Color(0.45f, 0.65f, 0.98f), 1.1f);
                break;
            case 3: // Square (pink)
                DrawRect(new Rect2(x + 2f, y + 2f, 5f, 5f), new Color(0.92f, 0.48f, 0.78f), filled: false, width: 1.1f);
                break;
            default:
                DrawRect(new Rect2(x + 1f, y + 1f, 7f, 7f), White, filled: false, width: 1f);
                break;
        }
    }

    /// <summary>What a run writes: its glyphs, a name from the world's name table, an item's or tool's name, or a number.</summary>
    private string Text(MessageRun run) => run switch
    {
        MessageGlyphs glyphs => glyphs.Text,
        MessagePartyName name => FieldWorld.NameText(_world.CharacterNames[name.Member]),
        MessageCharacterName name => FieldWorld.NameText(_world.Names[name.Name]),
        MessageNumber number => number.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        MessageItemName item => _world.ItemNames?[_world.Variables[item.Slot]] ?? "",
        MessageToolName tool => _world.ItemNames?.Tool(_world.Variables[tool.Slot]) ?? "",
        _ => "",
    };
}
