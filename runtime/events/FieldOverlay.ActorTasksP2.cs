// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-2 actor task handlers. Each was established by reading the handler's code and, where it is a slot
/// routine, its launcher's (the user's allowed last resort), and is written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    // ---- animation end (39 slots) --------------------------------------------------------------------------------------

    /// <summary>
    /// The animation-end handler: the actor whose id is the record's parameter (<see cref="RecordWord4"/>) is watched
    /// until its model's frame byte (<see cref="FieldActor.AnimationByte21"/>) equals its frame count less one
    /// (<see cref="FieldActor.AnimationByte22"/>), compared as bytes against an int; then var[63] = 0 and the task ends.
    /// So a script that sets var[63] and starts the task can wait for the animation's last frame. The launcher that
    /// fills the parameter has not been found among the script-called natives (no call passes its id as a constant).
    /// </summary>
    [FieldTaskHandler("actor.animation_end", 0xd60433e40f7e558bul)]
    internal bool AnimationEndHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(RecordWord4[record]);
        if (actor.AnimationByte21 != actor.AnimationByte22 - 1) return true;
        world.Variables[63] = 0;
        Tasks[record] = 0;
        return false;
    }

    // ---- actor fade (7 slots) ------------------------------------------------------------------------------------------

    /// <summary>
    /// The fade handler, started by task_start_param(id, actor) (slot 20 +0x707A and seventeen more sites): the record's
    /// <see cref="RecordWord6"/> grows by 91 a frame; at 4096 or more it is held at 4096, the task ends and the actor's
    /// <see cref="FieldActor.Word1E"/> is cleared. Every frame, the end frame included, the actor's three
    /// <see cref="FieldActor.FadeRed"/> bytes become (4096 - progress) * 255 / 4096 (toward zero) and bits 0x21 are set
    /// in <see cref="FieldActor.FadeFlags"/>. So the actor fades from 255 to 0 over 46 frames.
    /// </summary>
    [FieldTaskHandler("actor.fade", 0xcbb0663ce75a148cul)]
    internal bool FadeHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(RecordWord4[record]);
        RecordWord6[record] = (short)(RecordWord6[record] + 91);
        bool done = RecordWord6[record] >= 4096;
        if (done) { Tasks[record] = 0; actor.Word1E = 0; RecordWord6[record] = 4096; }
        byte level = (byte)((4096 - RecordWord6[record]) * 255 / 4096);
        actor.FadeRed = actor.FadeGreen = actor.FadeBlue = level;
        actor.FadeFlags |= 0x21;
        return !done;
    }

    // ---- actor hops (8 slots) ------------------------------------------------------------------------------------------

    /// <summary>One of the five 16-byte hop entries (overlay globals).</summary>
    public sealed class Hop
    {
        public bool Active;
        public short Actor, Count, Step, Angle, Amplitude;
        public int BaseY;
    }

    public readonly Hop[] Hops = [new(), new(), new(), new(), new()];

    /// <summary>
    /// The hop launcher's behaviour (its fingerprint, 0x7c03ad199a587c84 in slot 6, is bound outside partition 2; this
    /// is the state it leaves): starts the task unless it runs (freeing the five entries), then the first free entry
    /// takes the actor, the count, an amplitude of -height &lt;&lt; 8 (up is negative y), a step of 2048 / frames, angle 0
    /// and the actor's y as base; the actor's flag 0x200 of <see cref="FieldActor.Flags50"/> is set. None free: no hop.
    /// </summary>
    public void StartHop(FieldWorld world, int task, int actor, int height, int count, int frames)
    {
        if (FindTask(task) < 0 && StartTask(task) >= 0)
            foreach (var entry in Hops) entry.Active = false;
        var hop = Array.Find(Hops, entry => !entry.Active);
        if (hop is null) return;
        if (frames == 0) throw new InvalidOperationException("a hop of 0 frames divides by zero");
        var body = world.Actor(actor);
        hop.Active = true; hop.Actor = (short)actor; hop.Count = (short)count; hop.Amplitude = (short)(-height << 8);
        hop.Angle = 0; hop.Step = (short)(2048 / frames); hop.BaseY = body.Position.Y;
        body.Flags50 |= 0x200;
    }

    /// <summary>
    /// The hop handler. For each active entry: while its angle is below 2048 (no bit of 0xF800 set) the actor's y is
    /// base + (amplitude * sin(angle)) &gt;&gt; 12, with sin of a 4096-unit turn scaled by 4096 (computed exactly and
    /// rounded), and the angle grows by the step; once the angle has passed half a turn the count falls by one, and
    /// either the angle restarts at 0 for another hop, or (count 0) the entry is freed, the actor's flag 0x200 is
    /// toggled and its y returns to the base. When a frame finds no hop still going, the task ends with var[0] = 0.
    /// </summary>
    [FieldTaskHandler("actor.hop", 0x17be78bd22b7282bul)]
    internal bool HopHandler(FieldWorld world, int record)
    {
        int going = 0;
        foreach (var hop in Hops)
        {
            if (!hop.Active) continue;
            var body = world.Actor(hop.Actor);
            if ((hop.Angle & 0xF800) != 0)
            {
                hop.Count--;
                if (hop.Count > 0) { hop.Angle = 0; going++; continue; }
                hop.Active = false;
                body.Flags50 ^= 0x200;
                body.Position.Y = hop.BaseY;
                continue;
            }
            going++;
            int sine = (int)Math.Round(Math.Sin(hop.Angle * Math.PI / 2048) * 4096);
            body.Position.Y = hop.BaseY + ((hop.Amplitude * sine) >> 12);
            hop.Angle = (short)(hop.Angle + hop.Step);
        }
        if (going > 0) return true;
        Tasks[record] = 0;
        world.Variables[0] = 0;
        return false;
    }
}
