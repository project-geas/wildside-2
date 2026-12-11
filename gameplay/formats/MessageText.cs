// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wol.Games.Wild2.Formats;

/// <summary>How a message's text ends: what happens after its last page is drawn.</summary>
public enum MessageEnding : byte
{
    /// <summary>The terminator alone: the end marker shows, a button is awaited, then the window closes.</summary>
    Close,
    /// <summary><c>10</c> before the terminator: a button is awaited and the window stays open for the next message.</summary>
    KeepAfterButton,
    /// <summary><c>17</c> before the terminator: no button; the window stays open with the page shown.</summary>
    Keep,
    /// <summary><c>1B</c> before the terminator: no button; the window closes once the last page is drawn.</summary>
    CloseWithoutButton,
    /// <summary><c>18 n</c>: a menu of n options from script variables follows the text; the pick is the result.</summary>
    Menu,
    /// <summary><c>1A n</c>: the text's own last n lines are the options; the pick is the result.</summary>
    Choice,
}

/// <summary>How the page before a page break (<c>0C</c>) is left.</summary>
public enum MessagePageAdvance : byte
{
    /// <summary><c>10 0C</c>: the advance marker shows and a button is awaited.</summary>
    Button,
    /// <summary><c>0C</c> with no wait code before it: the page clears as soon as it is drawn (after its own <c>16</c> waits).</summary>
    Timed,
    /// <summary><c>17 0C</c>: the page clears without a button.</summary>
    Proceed,
    /// <summary>The message's last page, which <see cref="MessageEnding"/> governs.</summary>
    End,
}

/// <summary>What a message parameter (pushed by opcode 0x0F before the message) is drawn as.</summary>
public enum MessageArgumentKind : byte
{
    /// <summary>Code <c>01</c>: the value is the u16 script address of a text, drawn in place.</summary>
    Text,
    /// <summary>Code <c>02</c>: the value is a number, drawn in decimal.</summary>
    Number,
}

/// <summary>
/// One message parameter's value: <see cref="Number"/> for a number, <see cref="Text"/> (the bytes before its
/// terminator) for a text.
/// </summary>
public readonly record struct MessageArgument(int Number, ReadOnlyMemory<byte> Text);

/// <summary>One drawn element of a line.</summary>
public abstract record MessageRun;

/// <summary>
/// Printable characters, kept as the game's own 7-bit codes: the font draws <c>@</c> as the opening corner quote of a
/// spoken page, <c>|</c> as a double quote and <c>*</c> as the narration mark.
/// </summary>
public sealed record MessageGlyphs(string Text) : MessageRun;

/// <summary><c>05 n</c>: the current name of playable character n (0 Ashley, 1 Brad, 2 Lilka, 3 Tim, 4 Kanon, 5 Marivel, 6 Anastasia).</summary>
public sealed record MessagePartyName(int Member) : MessageRun;

/// <summary><c>0A n</c>: named character n (0..12) from the game's name table, some named by the player (7 is the dog).</summary>
public sealed record MessageCharacterName(int Name) : MessageRun;

/// <summary><c>0B n</c>: controller button glyph n (0..11).</summary>
public sealed record MessageButton(int Button) : MessageRun;

/// <summary><c>11 n</c>: the following characters use colour n (0 white, 1 the gold of an item name, 2 tool names; 6 is rare).</summary>
public sealed record MessageColour(int Colour) : MessageRun;

/// <summary><c>14</c>: enables slow character-by-character printing (WILDARM2.EXE 0x8007AF54 sets window +0x80 = 1,
/// breaking the per-tick printer loop at 0x8007B78C after one character: 1 char per 30 Hz game tick = 2 frames at 60 Hz).</summary>
public sealed record MessageSlow : MessageRun;

/// <summary>
/// <c>15 dd</c>, two ASCII digits: when slow printing (<see cref="MessageSlow"/>) is active, sets the per-character
/// delay (WILDARM2.EXE 0x8007AF78 stores dd in 1196($gp); 0x8007B728 adds 2 each 30 Hz tick and prints when acc &gt; dd,
/// giving <c>2 * (dd / 2 + 1)</c> 60 Hz frames per character: 02 = 4 frames/char, 04 = 6 frames/char; slot 25 +0x4F42).
/// </summary>
public sealed record MessagePace(int Value) : MessageRun;

/// <summary><c>16 dd</c>: drawing pauses for <see cref="Frames"/> 60 Hz frames before the rest of the page.</summary>
public sealed record MessageWait(int Frames) : MessageRun;

/// <summary><c>02</c>: a number parameter's value.</summary>
public sealed record MessageNumber(int Value) : MessageRun;

/// <summary>
/// <c>06 n</c>: the name of the item numbered by <c>var[n]</c>. Data: the scripts set the variable just before the
/// message: slot 23's chest routine does <c>var[0] = var[10]</c>, <c>cell26[-1] = var[0]</c>, then shows
/// "<c>07 0</c> <c>06 0</c> acquired."; its tool routine sets <c>var[0]</c> and shows "<c>08 0</c>".
/// </summary>
public sealed record MessageItemName(int Slot) : MessageRun;

/// <summary><c>07 n</c>: the icon of the item held in item slot n.</summary>
public sealed record MessageItemIcon(int Slot) : MessageRun;

/// <summary><c>08 n</c>: the name of the tool held in tool slot n.</summary>
public sealed record MessageToolName(int Slot) : MessageRun;

/// <summary><c>09 n</c>: the icon of the tool held in tool slot n.</summary>
public sealed record MessageToolIcon(int Slot) : MessageRun;

/// <summary>One line of a page; <see cref="Centred"/> when it begins with code <c>13</c>.</summary>
public sealed record MessageLine(MessageRun[] Runs, bool Centred);

/// <summary>One page: its lines (a speaker line counts as one) and how it is left.</summary>
public sealed record MessagePage(MessageLine[] Lines, MessagePageAdvance Advance);

/// <summary>
/// The inline text of a STGEVT message (opcode 0x06) or a script text it draws (a message parameter or a menu
/// option), decoded into pages. This is the one decoder of that text.
/// </summary>
/// <remarks>
/// <para>Established by data inspection over every message reached from the 120 slots' entries, and timed against
/// the reference footage. The text is 7-bit ASCII with control codes:</para>
/// <list type="bullet">
/// <item><c>0D</c> ends a line. <c>0C</c> ends a page. Every one of the 6,630 <c>10</c> codes mid-message is
/// directly followed by <c>0C</c> (a button page break, 51 of 55 timed in the footage draw the next page 10 frames after
/// the press); a <c>0C</c> is otherwise preceded by a <c>16</c> wait (123 times, a timed page) or by <c>17</c> (6
/// times). Anything else after <c>10</c> or <c>17</c> is rejected.</item>
/// <item>The last code says how the message ends (see <see cref="MessageEnding"/>): 264 messages end in <c>17</c>
/// and are followed by script work with the window still up and a later 0x04 (slot 1 +0x3043); 15 end in
/// <c>10</c> and are followed by a further 0x06 into the same window (slot 2 +0x1E81); <c>18 n</c> (417) and
/// <c>1A n</c> (105) are followed by tests of the result register against 0..n-1 only; <c>1B</c> ends one fully
/// timed message (slot 110 +0x0FAE).</item>
/// <item><c>16 dd</c> is a wait in 60 Hz frames, two ASCII digits: in the footage "16'10' x3, 16'20'" (slot 23
/// +0x43D1) completes 50 frames after it starts.</item>
/// <item><c>01</c> and <c>02</c> draw the message parameters in order; in all 119 messages that have them the number
/// pushed equals the number of codes. A text parameter is a script address (slot 3 +0x182C pushes the address of a
/// book's title; slot 3 +0x1875 draws a whole book, page breaks included, from one <c>01</c>), so its text is decoded
/// here in place, with the same rules except that it cannot end the message or draw parameters itself.</item>
/// <item><c>13</c> only begins a line (after <c>0D</c>, <c>0C</c> or <c>14</c>), so it is a property of the line;
/// a <c>13</c> after drawn content is rejected.</item>
/// </list>
/// </remarks>
public sealed record MessageText(MessagePage[] Pages, MessageEnding Ending, int OptionCount, MessageLine[] Options, MessageArgumentKind[] Arguments)
{
    /// <summary>
    /// Checks a message's text (the bytes before its terminator) without its parameters or menu options: parameters
    /// draw as nothing and a menu has no options yet, while <see cref="Arguments"/> and <see cref="OptionCount"/> say
    /// what the message needs. Throws <see cref="InvalidDataException"/> naming the offending byte.
    /// </summary>
    public static MessageText Decode(ReadOnlySpan<byte> text) => Read(text, default, default, resolved: false);

    /// <summary>
    /// Decodes a message's text with the values of its parameters in push order and, for a <c>18 n</c> menu, the texts
    /// of its n options. Throws <see cref="InvalidDataException"/> naming the offending byte.
    /// </summary>
    public static MessageText Decode(ReadOnlySpan<byte> text, ReadOnlySpan<MessageArgument> arguments, ReadOnlySpan<ReadOnlyMemory<byte>> options) =>
        Read(text, arguments, options, resolved: true);

    private static MessageText Read(ReadOnlySpan<byte> text, ReadOnlySpan<MessageArgument> arguments, ReadOnlySpan<ReadOnlyMemory<byte>> options, bool resolved)
    {
        var reader = new Reader(resolved ? arguments.ToArray() : null);
        reader.Walk(text, nested: false);
        var pages = reader.Finish();
        var ending = reader.Ending;
        var optionLines = Array.Empty<MessageLine>();
        if (ending == MessageEnding.Choice)
        {
            var last = pages[^1].Lines;
            if (last.Length < reader.OptionCount) throw new InvalidDataException($"a choice of {reader.OptionCount} lines on a page of {last.Length}");
            optionLines = last[^reader.OptionCount..];
            pages[^1] = pages[^1] with { Lines = last[..^reader.OptionCount] };
        }
        else if (ending == MessageEnding.Menu && resolved)
        {
            if (options.Length != reader.OptionCount) throw new InvalidDataException($"a menu of {reader.OptionCount} options was given {options.Length}");
            optionLines = new MessageLine[options.Length];
            for (int i = 0; i < options.Length; i++) optionLines[i] = DecodeOption(options[i].Span);
        }
        if (resolved && reader.ArgumentKinds.Count != arguments.Length)
            throw new InvalidDataException($"the text draws {reader.ArgumentKinds.Count} parameters but {arguments.Length} were pushed");
        return new MessageText(pages, ending, reader.OptionCount, optionLines, reader.ArgumentKinds.ToArray());
    }

    /// <summary>A menu option: a script text of one line, which cannot break pages or draw parameters.</summary>
    private static MessageLine DecodeOption(ReadOnlySpan<byte> text)
    {
        var reader = new Reader(null) { Option = true };
        reader.Walk(text, nested: true);
        var pages = reader.Finish();
        if (pages.Length != 1 || pages[0].Lines.Length > 1) throw new InvalidDataException("a menu option spans more than one line");
        return pages[0].Lines.Length == 1 ? pages[0].Lines[0] : new MessageLine([], false);
    }

    private sealed class Reader(MessageArgument[]? arguments)
    {
        private readonly List<MessagePage> _pages = new();
        private readonly List<MessageLine> _lines = new();
        private readonly List<MessageRun> _runs = new();
        private readonly StringBuilder _glyphs = new();
        private bool _centred, _drawn;
        public readonly List<MessageArgumentKind> ArgumentKinds = new();
        public MessageEnding Ending = MessageEnding.Close;
        public int OptionCount;
        public bool Option;
        private bool _ended;

        /// <summary>Reads <paramref name="text"/>; a <paramref name="nested"/> text is a parameter or option and cannot end the message.</summary>
        public void Walk(ReadOnlySpan<byte> text, bool nested)
        {
            int i = 0;
            while (i < text.Length)
            {
                int at = i;
                byte code = text[i++];
                if (_ended) throw Bad(at, code, "follows the message's ending code");
                if (code is >= 0x20 and < 0x7F) { _glyphs.Append((char)code); _drawn = true; continue; }
                switch (code)
                {
                    case 0x0D: EndLine(); break;
                    case 0x0C: EndPage(MessagePageAdvance.Timed); break;
                    case 0x10:
                        if (Option) throw Bad(at, code, "is not allowed in a menu option");
                        if (i < text.Length && text[i] == 0x0C) { i++; EndPage(MessagePageAdvance.Button); }
                        else if (i == text.Length && !nested) End(MessageEnding.KeepAfterButton);
                        else throw Bad(at, code, "is followed by neither a page break nor the message's end");
                        break;
                    case 0x17:
                        if (Option) throw Bad(at, code, "is not allowed in a menu option");
                        if (i < text.Length && text[i] == 0x0C) { i++; EndPage(MessagePageAdvance.Proceed); }
                        else if (i == text.Length && !nested) End(MessageEnding.Keep);
                        else throw Bad(at, code, "is followed by neither a page break nor the message's end");
                        break;
                    case 0x1B:
                        if (i != text.Length || nested) throw Bad(at, code, "does not end the message");
                        End(MessageEnding.CloseWithoutButton);
                        break;
                    case 0x18:
                    case 0x1A:
                        {
                            int count = Digit(text, ref i, at, code, "0123456789");
                            if (count == 0) throw Bad(at, code, "offers no options");
                            if (i != text.Length || nested) throw Bad(at, code, "does not end the message");
                            OptionCount = count;
                            End(code == 0x18 ? MessageEnding.Menu : MessageEnding.Choice);
                            break;
                        }
                    case 0x13:
                        if (_drawn || _runs.Count > 0 && _runs[^1] is not MessageSlow) throw Bad(at, code, "centres a line that has already begun");
                        _centred = true;
                        break;
                    case 0x14: Add(new MessageSlow()); break;
                    case 0x15:
                    case 0x16:
                        {
                            int tens = Digit(text, ref i, at, code, "0123456789");
                            int units = Digit(text, ref i, at, code, "0123456789");
                            Add(code == 0x16 ? new MessageWait(tens * 10 + units) : new MessagePace(tens * 10 + units));
                            break;
                        }
                    case 0x05: Add(new MessagePartyName(Digit(text, ref i, at, code, "0123456"))); _drawn = true; break;
                    case 0x0A: Add(new MessageCharacterName(Digit(text, ref i, at, code, "0123456789ABC"))); _drawn = true; break;
                    case 0x0B: Add(new MessageButton(Digit(text, ref i, at, code, "0123456789ab"))); _drawn = true; break;
                    case 0x11: Add(new MessageColour(Digit(text, ref i, at, code, "0123456789"))); break;
                    case 0x06: Add(new MessageItemName(Digit(text, ref i, at, code, "0123456789"))); _drawn = true; break;
                    case 0x07: Add(new MessageItemIcon(Digit(text, ref i, at, code, "0123456789"))); _drawn = true; break;
                    case 0x08: Add(new MessageToolName(Digit(text, ref i, at, code, "0123456789"))); _drawn = true; break;
                    case 0x09:
                        // One retail line has a stray 09 inside its words ("completely\t searched", slot 52 +0x5A3C).
                        // What the game draws for it is not established; here it draws nothing and the next byte is kept.
                        if (i < text.Length && text[i] is >= (byte)'0' and <= (byte)'9') { Add(new MessageToolIcon(text[i++] - '0')); _drawn = true; }
                        break;
                    case 0x01:
                    case 0x02:
                        {
                            if (nested) throw Bad(at, code, "draws a parameter inside a parameter or option");
                            int index = ArgumentKinds.Count;
                            ArgumentKinds.Add(code == 0x01 ? MessageArgumentKind.Text : MessageArgumentKind.Number);
                            if (arguments == null) break;
                            if (index >= arguments.Length) throw Bad(at, code, $"draws parameter {index + 1} but only {arguments.Length} were pushed");
                            if (code == 0x02) { Add(new MessageNumber(arguments[index].Number)); _drawn = true; }
                            else Walk(arguments[index].Text.Span, nested: true);
                            break;
                        }
                    default: throw Bad(at, code, "is not a text code");
                }
            }
        }

        public MessagePage[] Finish()
        {
            EndPage(MessagePageAdvance.End);
            return _pages.ToArray();
        }

        private void End(MessageEnding ending) { Ending = ending; _ended = true; }

        private void Add(MessageRun run)
        {
            Flush();
            _runs.Add(run);
        }

        private void Flush()
        {
            if (_glyphs.Length == 0) return;
            _runs.Add(new MessageGlyphs(_glyphs.ToString()));
            _glyphs.Clear();
        }

        private void EndLine()
        {
            Flush();
            _lines.Add(new MessageLine(_runs.ToArray(), _centred));
            _runs.Clear(); _centred = false; _drawn = false;
        }

        private void EndPage(MessagePageAdvance advance)
        {
            if (Option && advance != MessagePageAdvance.End) throw new InvalidDataException("a menu option breaks a page");
            EndLine();
            // A page that only cleared (nothing drawn after the previous break) holds no lines.
            if (_lines.Count == 1 && _lines[0].Runs.Length == 0 && !_lines[0].Centred) _lines.Clear();
            _pages.Add(new MessagePage(_lines.ToArray(), advance));
            _lines.Clear();
        }

        private static int Digit(ReadOnlySpan<byte> text, ref int i, int at, byte code, string allowed)
        {
            int value = i < text.Length ? allowed.IndexOf((char)text[i]) : -1;
            if (value < 0) throw Bad(at, code, $"needs one of \"{allowed}\" after it");
            i++;
            return value;
        }

        private static InvalidDataException Bad(int at, byte code, string reason) => new($"text code {code:X2} at +{at} {reason}");
    }
}
