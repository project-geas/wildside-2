// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;

namespace Wol.Games.Wild2.Events;

/// <summary>One corner of an <see cref="OverlayQuad"/>: screen position, texture coordinate and colour (0x80 neutral).</summary>
public readonly record struct OverlayVertex(short X, short Y, byte U, byte V, byte Red, byte Green, byte Blue);

/// <summary>
/// A textured four-cornered primitive a slot's task handler draws over the field: corners in the GPU's order (top
/// left, top right, bottom left, bottom right), <paramref name="TexturePage"/> and <paramref name="Clut"/> as the GPU's
/// raw 16-bit attributes (page x in 64-pixel units in bits 0–3, page y in bit 4, blend rule in bits 5–6, colour depth
/// in bits 7–8; palette x / 16 in bits 0–5 and y in bits 6–14), always semi-transparent. <paramref name="Gouraud"/>
/// is false when one colour (corner A's) modulates the whole primitive.
/// </summary>
public readonly record struct OverlayQuad(OverlayVertex A, OverlayVertex B, OverlayVertex C, OverlayVertex D, ushort TexturePage, ushort Clut, bool Gouraud);

/// <summary>
/// Partition-2 overlay state and task handlers. Each behaviour was established by reading the launcher's and the
/// handler's code (the user's allowed last resort) and is written independently; offsets are the overlay's own, for
/// cross-reference.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- drawn primitives ----------------------------------------------------------------------------------------------

    /// <summary>
    /// The primitives the handlers drew this frame, in the order the GPU draws them. The retail handlers link them into
    /// entry 1 of the frame's ordering table, so they lie over the field. The field scene draws them after
    /// <see cref="RunTasks"/> and clears the list before the next frame's.
    /// </summary>
    public readonly List<OverlayQuad> Quads = new();

    // ---- record words --------------------------------------------------------------------------------------------------

    /// <summary>
    /// Halfwords +0x04 and +0x06 of each task record as the parameter launchers write them (task_start_param and the
    /// toggle that clears its parameter). The pattern shake's <see cref="ShakeX"/>/<see cref="ShakeY"/> are its own
    /// reading of the same two halfwords.
    /// </summary>
    public readonly short[] RecordWord4 = new short[TaskCount], RecordWord6 = new short[TaskCount];

    /// <summary>
    /// task_toggle_clear(id): stops the record running <paramref name="id"/>, otherwise starts it in the first free
    /// record with <see cref="RecordWord4"/> = 0.
    /// </summary>
    public void ToggleTaskClearing(int id)
    {
        if (ToggleTask(id) is var record and >= 0) RecordWord4[record] = 0;
    }

    /// <summary>
    /// task_start_param(id, parameter): starts <paramref name="id"/> in the first free record with
    /// <see cref="RecordWord4"/> = parameter and <see cref="RecordWord6"/> = 0 (a running copy does not stop it; a second
    /// record starts). With no free record the retail routine writes the two halfwords through a null pointer; here
    /// nothing happens. Returns the record, or -1.
    /// </summary>
    public int StartTaskWithParameter(int id, int parameter)
    {
        int record = StartTask(id);
        if (record < 0) return -1;
        RecordWord4[record] = (short)parameter; RecordWord6[record] = 0;
        return record;
    }

    // ---- actor turn (slot 26, slot 118) --------------------------------------------------------------------------------

    /// <summary>The actor id the turn task turns (an overlay halfword).</summary>
    public short TurnActor;

    /// <summary>
    /// actor_turn_start(task, actor, direction): <see cref="StartTaskWithParameter"/>(task, direction) and stores the
    /// actor for <see cref="TurnHandler"/>, whether or not a record was free. 28 sites in slots 26 and 118, every one
    /// with direction 1.
    /// </summary>
    public void StartTurn(int task, int actor, int direction)
    {
        StartTaskWithParameter(task, direction);
        TurnActor = (short)actor;
    }

    /// <summary>
    /// The turn handler: while the record's count (<see cref="RecordWord6"/>) is below 9, the actor's
    /// <see cref="FieldActor.RotationY"/> moves by 128 (direction 0) or -128 (direction 1) and the count grows; at 9 the
    /// task ends and the actor's <see cref="FieldActor.Word1E"/> is cleared. So a turn is 9 frames of an eighth of a
    /// turn's 128/4096 steps, 1,152 in all. Another direction reads stale stack in retail and is rejected.
    /// </summary>
    [FieldTaskHandler("actor.turn_steps", 0xc7995b7520a3d61cul)]
    internal bool TurnHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(TurnActor);
        if (RecordWord6[record] >= 9) { actor.Word1E = 0; Tasks[record] = 0; return false; }
        int step = RecordWord4[record] switch
        {
            0 => 1,
            1 => -1,
            var other => throw new InvalidOperationException($"the turn task's direction {other} is not 0 or 1"),
        };
        actor.RotationY = (short)(actor.RotationY + step * 128);
        RecordWord6[record]++;
        return true;
    }

    // ---- actor position stack ------------------------------------------------------------------------------------------

    /// <summary>The six-entry actor position stack, in whole field units; <see cref="PositionCount"/> entries are used.</summary>
    public readonly (short X, short Y, short Z)[] Positions = new (short, short, short)[PositionCapacity];
    public int PositionCount;

    /// <summary>
    /// The stack's room: in the slots read (7 and 49) the array is 0x30 bytes, 8 per entry, before the next overlay
    /// global. Retail does not check it; a push past it or a pop from empty would overwrite or read other globals, and
    /// faults here.
    /// </summary>
    public const int PositionCapacity = 6;

    /// <summary>
    /// actor_push_position(actor): pushes the actor's position divided by 256 (rounded toward zero) as three halfwords.
    /// </summary>
    public void PushPosition(FieldActor actor)
    {
        if (PositionCount >= PositionCapacity) throw new InvalidOperationException($"the actor position stack is full ({PositionCapacity})");
        Positions[PositionCount++] = ((short)(actor.Position.X / 256), (short)(actor.Position.Y / 256), (short)(actor.Position.Z / 256));
    }

    /// <summary>
    /// actor_pop_position(actor), the push's counterpart (fingerprint 0xf6e88b314388d021, bound outside partition 2):
    /// pops the top entry into the actor's position, each value shifted left by 8.
    /// </summary>
    public void PopPosition(FieldActor actor)
    {
        if (PositionCount <= 0) throw new InvalidOperationException("the actor position stack is empty");
        var (x, y, z) = Positions[--PositionCount];
        actor.Position.Set(x << 8, y << 8, z << 8);
    }

    // ---- jumps ---------------------------------------------------------------------------------------------------------

    /// <summary>actor_arc_clear(): frees all four <see cref="Jumps"/> (their actor to 0); the task and the actors' marks stay.</summary>
    public void ClearJumps()
    {
        foreach (var jump in Jumps) jump.Actor = 0;
    }

    // ---- actor sequences (the launcher of the handler with fingerprint 0xbdf6350e425fd797) ------------------------------

    /// <summary>
    /// One of three channels of an <see cref="ActorSequence"/>: three words the launcher sets to the same script value
    /// and a byte it clears. The words are read as a sequence's start, cursor and loop mark, and the byte as its counter,
    /// by analogy with <see cref="ShakeChannel"/>, whose launcher fills its channels the same way; the handler that
    /// reads them is bound outside partition 2.
    /// </summary>
    public sealed class SequenceChannel
    {
        public int Start, Cursor, Mark;
        public byte Counter;
    }

    /// <summary>One of four 40-byte entries: the actor (byte +0x27; 0 is free) and its three channels.</summary>
    public sealed class ActorSequence
    {
        public byte Actor;
        public readonly SequenceChannel[] Channels = [new(), new(), new()];
    }

    public readonly ActorSequence[] Sequences = [new(), new(), new(), new()];

    /// <summary>
    /// actor_sequence(task, actor, a, b, c), 56 sites in 11 slots: starts the task unless it runs (freeing all four
    /// entries when it starts); then the entry of <paramref name="actor"/>, or else the first free entry (taking the
    /// actor; none free: nothing), gets each of a, b and c that is not -1 in its channel, with the counter cleared.
    /// The values are script addresses (expression 0x15) or 0, kept raw. The actor is compared as a byte against the
    /// whole argument, so an id above 255 never finds its entry.
    /// </summary>
    public void StartActorSequence(int task, int actor, int a, int b, int c)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Sequences) entry.Actor = 0;
        var target = Array.Find(Sequences, entry => entry.Actor == actor);
        if (target is null)
        {
            target = Array.Find(Sequences, entry => entry.Actor == 0);
            if (target is null) return;
            target.Actor = (byte)actor;
        }
        Set(target.Channels[0], a); Set(target.Channels[1], b); Set(target.Channels[2], c);

        static void Set(SequenceChannel channel, int value)
        {
            if (value == -1) return;
            channel.Start = channel.Cursor = channel.Mark = value;
            channel.Counter = 0;
        }
    }

    // ---- name card -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// The name card's overlay globals: <see cref="Phase"/> (0 revealing, 1 hiding), <see cref="Hold"/> frames, the
    /// strip's <see cref="Left"/> and <see cref="Right"/> texture columns, its <see cref="Top"/> and <see cref="X"/>
    /// screen offset, and the <see cref="Picture"/> that selects its texture page and palette.
    /// </summary>
    public sealed class NameCardState
    {
        public short Phase, Hold, Left, Right, Top, X, Picture;
    }

    public readonly NameCardState NameCard = new();

    /// <summary>The story flag that, when set, keeps the name card from starting.</summary>
    public const int NameCardFlag = 1017;

    /// <summary>
    /// The name card launcher's behaviour (its own fingerprint, 0x6fcc76795a40639c in slot 6, is bound outside
    /// partition 2; this is the state it leaves): unless flag 1017 is set or the task runs, starts the task with phase 0,
    /// hold 0, columns 0..1, top 88, x 32 and the picture.
    /// </summary>
    public void StartNameCard(FieldWorld world, int task, int picture)
    {
        if (world.Flags[NameCardFlag] != 0 || FindTask(task) >= 0 || StartTask(task) < 0) return;
        NameCard.Phase = 0; NameCard.Hold = 0; NameCard.Left = 0; NameCard.Right = 1; NameCard.Top = 88; NameCard.X = 32;
        NameCard.Picture = (short)picture;
    }

    /// <summary>
    /// The name card handler, in 76 slots: a 4-bit texture strip 48 rows high, columns <see cref="NameCardState.Left"/>
    /// to <see cref="NameCardState.Right"/> of texture page x = (picture + 5) &amp; 15 (page y 0), palette row 480 +
    /// picture, drawn at (X + column, Top) with additive blending (rule 1) and colour 0x80. A 24-column gouraud strip
    /// fades its moving edge: from 0x80 to black past the right edge while revealing, from black to 0x80 before the
    /// left edge while hiding. Each frame after drawing: revealing, the right column grows by 3 until it reaches 225,
    /// then 31 frames hold, then phase 1 starts with the left column at 30; hiding, the left column grows by 6 until it
    /// reaches 251, and then the task ends.
    /// </summary>
    /// <remarks>Script context: slot 6 +0x9DFB and +0x9EA3 start it with picture 6 as a room is entered; the strip
    /// appearing left to right, holding about a second and wiping away matches an area-name caption.</remarks>
    [FieldTaskHandler("display.name_card", 0x5d5b1e1019f17ccful)]
    internal bool NameCardHandler(FieldWorld world, int record)
    {
        var card = NameCard;
        ushort page = (ushort)(((card.Picture + 5) & 0xF) | 0x20);
        ushort clut = (ushort)((ushort)(card.Picture + 480) << 6);
        short left = (short)(card.Left + card.X), right = (short)(card.Right + card.X), top = card.Top, bottom = (short)(card.Top + 48);
        byte u0 = (byte)card.Left, u1 = (byte)card.Right;
        const byte Lit = 0x80;
        OverlayQuad edge = card.Phase == 0
            ? new(new(right, top, u1, 0, Lit, Lit, Lit), new((short)(right + 24), top, (byte)(u1 + 24), 0, 0, 0, 0),
                  new(right, bottom, u1, 48, Lit, Lit, Lit), new((short)(right + 24), bottom, (byte)(u1 + 24), 48, 0, 0, 0), page, clut, true)
            : new(new((short)(left - 24), top, (byte)(u0 - 24), 0, 0, 0, 0), new(left, top, u0, 0, Lit, Lit, Lit),
                  new((short)(left - 24), bottom, (byte)(u0 - 24), 48, 0, 0, 0), new(left, bottom, u0, 48, Lit, Lit, Lit), page, clut, true);
        Quads.Add(edge);
        Quads.Add(new(new(left, top, u0, 0, Lit, Lit, Lit), new(right, top, u1, 0, Lit, Lit, Lit),
            new(left, bottom, u0, 48, Lit, Lit, Lit), new(right, bottom, u1, 48, Lit, Lit, Lit), page, clut, false));

        if (card.Phase == 0)
        {
            if (card.Right < 225) card.Right += 3;
            else if (card.Hold < 31) card.Hold++;
            else { card.Phase = 1; card.Hold = 0; card.Left = 30; }
        }
        else if (card.Phase == 1)
        {
            if (card.Left < 251) card.Left += 6;
            else { card.Phase = 2; Tasks[record] = 0; return false; }
        }
        return true;
    }
}
