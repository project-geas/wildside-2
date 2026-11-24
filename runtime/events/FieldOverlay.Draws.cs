// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// One thing a task handler drew this frame: <see cref="OverlayQuad"/> and <see cref="TaskPrimitive"/> in screen pixels
/// over the field; <see cref="FieldGlow"/>, <see cref="TaskActorSprite"/> and <see cref="TaskObject"/> anchored at field
/// points that the field scene projects with its camera. Each kind's documentation says where the retail routine puts
/// it in the frame's ordering table.
/// </summary>
public abstract record TaskDraw;

/// <summary>The task handlers' presentation: the one owner of what they draw each frame.</summary>
/// <remarks>
/// <para>The retail handlers build GPU primitives (or call the executable's object service) while they run, and the
/// frame's ordering table draws them with the field. Here a handler adds a typed <see cref="TaskDraw"/> to
/// <see cref="Draws"/> instead and keeps no list of its own, so every handler's output reaches the field scene the same
/// way.</para>
/// <para>The field scene's frame, in order: it runs the event programs (the flow runtime, presenting their
/// <see cref="EventCommand"/>s on its <see cref="IFieldStage"/>); sets <see cref="FieldWorld.HandlerPhase"/>; calls
/// <see cref="RunTasks"/>, which clears <see cref="Draws"/> and runs each running record's handler in record order; then
/// draws the field with the camera's applied values and the display offset (<see cref="FieldWorld.DisplayX"/>,
/// <see cref="FieldWorld.DisplayY"/>) the scripts and handlers left, and this frame's <see cref="Draws"/> in their
/// ordering-table places. Whether retail steps the scripts before or after the tasks within a frame is not
/// established; this order keeps a task's draws from the same frame's state.</para>
/// </remarks>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The draws the task handlers made this frame, in the order they made them. <see cref="RunTasks"/> clears it before
    /// the first record runs, so after it returns the list holds exactly that frame's draws.
    /// </summary>
    public readonly List<TaskDraw> Draws = new();
}
