// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition R3 task handlers (fingerprints ≡ 3 mod 5) over state that other partitions' launchers fill. Each was
/// established by reading the handler's code (the user's allowed last resort) and is written independently.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The actor move handler (fingerprint 0xaaa9dab0d4e00815, 14 slots; launcher <see cref="StartMove"/>). Each frame,
    /// for each active <see cref="Moves"/> entry, the looked-up actor's position becomes
    /// <c>((4096 - c) × start + c × end) / 4096</c> map units per axis (32-bit products, rounding towards zero) shifted
    /// left by 8, with c the entry's counter; then the counter grows by the speed (16 bits). A counter of 4096 or more
    /// frees the entry (after that frame's position, so the last placed position is short of the end unless a step lands
    /// on it); the counter is clamped to 0..4096. When no entry was active at the start of the frame, var[0] becomes 0 and
    /// the task ends.
    /// </summary>
    [FieldTaskHandler("actor.move", 0xaaa9dab0d4e00815ul)]
    internal bool MoveHandler(FieldWorld world, int record)
    {
        int active = 0;
        foreach (var move in Moves)
        {
            if (move.Active == 0) continue;
            var body = world.Actor(move.Actor);
            int c = move.Counter;
            body.Position.Set(Lerp(move.FromX, move.ToX, c) << 8, Lerp(move.FromY, move.ToY, c) << 8, Lerp(move.FromZ, move.ToZ, c) << 8);
            move.Counter = (short)(move.Counter + move.Speed);
            if (move.Counter >= 4096) move.Active = 2;
            move.Counter = (short)System.Math.Clamp((int)move.Counter, 0, 4096);
            if (move.Active == 2) move.Active = 0;
            active++;
        }
        if (active != 0) return true;
        world.Variables[0] = 0;
        return false;

        static int Lerp(int from, int to, int c) => unchecked((4096 - c) * from + c * to) / 4096;
    }
}
