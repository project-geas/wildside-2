// SPDX-License-Identifier: AGPL-3.0-only
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The field transition: how the screen changes when opcode 0x0D loads a field (<see cref="LoadField"/>).
/// </summary>
/// <remarks>
/// <para><b>Footage</b> (longplay, Withered Ruins, 30 pictures a second, one per game frame; the brightest luma of each
/// picture, 29 room changes between 303 s and 686 s): walking into a way out, the picture darkens to black in 8 game
/// frames, stays black for 21 to 31 frames, and brightens again in 8 frames (field 7 to 11 at 303.77 s: brightest luma
/// 219, 193, 166, 140, 120, 86, 61, 32, then black from 304.03 s to 304.70 s, then 38, 65, 92, 115, 132, 159, 196, 215).
/// The darkening is a subtraction, not a scaling: the mean luma falls from 34 to 23 in the first frame, where scaling
/// by 7/8 would leave 32. So the screen is darkened by a black overlay subtracted from it, whose level moves by
/// <see cref="TransitionStep"/> a game frame (255 in 8 frames). The music plays on through the change (the footage's
/// sound level is unchanged from 302.5 s to 306.5 s); a change that keeps the running slot leaves the sound alone
/// (<see cref="IFieldSound.EnterRoom"/>).</para>
/// <para><b>Order.</b> The script that ran 0x0D waits (see EventCompiler.Actors.cs) while the screen darkens; at black the
/// field loads (the room, the leader at the entry, the record actors, the slot's init script again), the script goes on,
/// and the screen stays black for <see cref="TransitionHoldFrames"/>, then brightens. The player has no control until
/// it has brightened. The footage's leader stands where the way out's script left it while the picture darkens and
/// stands at the entry point, turned as it entered, while it brightens (field 11 at 304.73 s). The black hold is the
/// disc read in retail and varies (21 to 31 frames); the shortest one is kept.</para>
/// <para><b>Already black.</b> When the script's own fade (opcode 0x15) holds the screen black, the field loads at
/// once and nothing more happens: cut scenes darken the screen themselves before they change field (slot 70 +0x1818
/// before +0x1851), and the screen is not shown before the first field of a slot loads.</para>
/// </remarks>
public partial class FieldHost
{
    /// <summary>The transition overlay's change a game frame (255 in 8 frames).</summary>
    public const int TransitionStep = 32;
    /// <summary>
    /// Game frames the screen stays black after the frame that reached black, in which the field loaded: 21 black
    /// pictures in all, the footage's shortest disc read.
    /// </summary>
    public const int TransitionHoldFrames = 20;

    private enum TransitionPhase { Darken, Hold, Brighten }

    private sealed class Transition
    {
        public TransitionPhase Phase;
        public int Level, Hold;
        public FieldEntry Entry;
        public PresentationReceipt Receipt;
    }

    private Transition? _transition;
    private ColorRect _transitionFade = null!;

    /// <summary>True while a field transition runs (the screen darkens, holds black or brightens).</summary>
    public bool Transitioning => _transition != null;
    /// <summary>The transition overlay's level now (0 none, 255 black).</summary>
    public int TransitionLevel => _transition?.Level ?? 0;
    /// <summary>Raised when a field has loaded (after <see cref="LoadField"/>), with the field number.</summary>
    public event System.Action<int>? FieldLoaded;

    /// <summary>
    /// Loads field <paramref name="field"/> of the running slot with the leader at (<paramref name="x"/>,
    /// <paramref name="y"/>, <paramref name="z"/>) map units, as a 0x0D entry does but at once and without a script
    /// waiting on it: for checks that start play in a room the story reaches later.
    /// </summary>
    public void Warp(int field, int x, int y, int z)
    {
        LoadField(new FieldEntry(null, field, new ActorCoordinate(ActorCoordinateKind.Value, x), new ActorCoordinate(ActorCoordinateKind.Value, y),
            new ActorCoordinate(ActorCoordinateKind.Value, z), ActorFacing.Keep));
        FieldLoaded?.Invoke(field);
    }

    /// <summary>
    /// 0x0D (see the remarks): a field on a shown screen darkens it first; otherwise the entry applies at once. The
    /// receipt completes once the field has loaded.
    /// </summary>
    public void EnterField(in FieldEntry entry, in PresentationReceipt receipt)
    {
        if (entry.Field == null || _room.Room == null || ScreenBlack)
        {
            LoadField(entry);
            if (entry.Field is int field) FieldLoaded?.Invoke(field);
            Runtime.Complete(receipt);
            return;
        }
        _transition = new Transition { Phase = TransitionPhase.Darken, Entry = entry, Receipt = receipt };
    }

    /// <summary>True when the script's fade overlay (0x15) holds the screen black: a subtraction of white at its target.</summary>
    private bool ScreenBlack => _fadeCommand is { Blend: ScreenBlend.Subtract } fade && !FadeRunning
        && fade.To.Red == 255 && fade.To.Green == 255 && fade.To.Blue == 255;

    /// <summary>One game frame of the transition (see the remarks).</summary>
    private void TransitionFrame()
    {
        if (_transition is not { } transition) { _transitionFade.Visible = false; return; }
        switch (transition.Phase)
        {
            case TransitionPhase.Darken:
                transition.Level = System.Math.Min(255, transition.Level + TransitionStep);
                if (transition.Level == 255)
                {
                    transition.Phase = TransitionPhase.Hold;
                    transition.Hold = TransitionHoldFrames;
                    LoadField(transition.Entry);
                    if (transition.Entry.Field is int field) FieldLoaded?.Invoke(field);
                    Runtime.Complete(transition.Receipt);
                }
                break;
            case TransitionPhase.Hold:
                if (--transition.Hold <= 0) transition.Phase = TransitionPhase.Brighten;
                break;
            case TransitionPhase.Brighten:
                transition.Level = System.Math.Max(0, transition.Level - TransitionStep);
                if (transition.Level == 0) _transition = null;
                break;
        }
        float level = (_transition?.Level ?? 0) / 255f;
        _transitionFade.Color = new Color(level, level, level);
        _transitionFade.Visible = _transition != null;
    }
}
