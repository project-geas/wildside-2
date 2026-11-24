// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Events;

/// <summary>The message window. Both commands own their completion: the stage completes the receipt.</summary>
public partial interface IFieldStage
{
    /// <summary>
    /// Opcode 0x06. When no window is open (or one is closing, after it has closed) a window opens at
    /// <see cref="FieldMessage.Placement"/>: the outline grows from the anchor's screen point over
    /// <see cref="FieldMessage.OpenFrames"/> (at once for <see cref="MessageWindowStyle.Instant"/>, no window for
    /// <see cref="MessageWindowStyle.Borderless"/>), the fill appears, and the first page follows
    /// <see cref="FieldMessage.FirstPageDelay"/> frames later. When a window is open (kept by the previous message) the
    /// text starts on a fresh page in it. Each page's lines appear <see cref="FieldMessage.LineInterval"/> frames apart,
    /// a <see cref="MessageWait"/> holds the rest of its page, and each page is left as its
    /// <see cref="MessagePage.Advance"/> says, the next one appearing <see cref="FieldMessage.PageAdvanceDelay"/> frames
    /// after a button. The receipt completes, by <see cref="MessageText.Ending"/>, when:
    /// <list type="bullet">
    /// <item><see cref="MessageEnding.Close"/>: the button is pressed at the end marker; the window then starts closing
    /// (over <see cref="FieldMessage.CloseFrames"/>) on its own.</item>
    /// <item><see cref="MessageEnding.CloseWithoutButton"/>: the last page is drawn; the window then starts closing.</item>
    /// <item><see cref="MessageEnding.KeepAfterButton"/>: the button is pressed; the window stays open.</item>
    /// <item><see cref="MessageEnding.Keep"/>: the last page is drawn; the window stays open.</item>
    /// <item><see cref="MessageEnding.Menu"/> and <see cref="MessageEnding.Choice"/>: the player picks an option, with
    /// <c>Complete(receipt, index, FieldMessage.StoreChoice)</c>; the window stays open.</item>
    /// </list>
    /// </summary>
    void ShowMessage(PresentationReceipt receipt, FieldMessage message);

    /// <summary>
    /// Opcode 0x04: an open window starts closing (over <see cref="FieldMessage.CloseFrames"/>); the receipt completes
    /// when no window is open or closing, at once when there is none.
    /// </summary>
    void CloseMessage(PresentationReceipt receipt);
}
