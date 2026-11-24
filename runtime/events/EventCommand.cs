// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// The scene side of compiled events. Each family declares the stage members its commands call in its own partial
/// file; the field scene implements them by calling the engine's owners directly.
/// </summary>
public partial interface IFieldStage
{
}

/// <summary>What a presented command does on the stage, bound when the program is compiled.</summary>
public delegate void EventCommandAction(IFieldStage stage, FieldWorld world, in PresentationReceipt receipt);

/// <summary>
/// The presentation payload of compiled event programs (<c>TPresentation</c> of <see cref="FlowProgram{TWorld,TPresentation}"/>).
/// When <paramref name="OwnsCompletion"/> is false the host completes an awaited receipt as soon as
/// <paramref name="Execute"/> returns; otherwise the stage completes it when the command finishes.
/// </summary>
public readonly record struct EventCommand(EventCommandAction Execute, bool OwnsCompletion = false);
