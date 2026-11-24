// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>The player's dash, which scripts start and then wait on (<c>natives/EventCompiler.PlayerDash.cs</c>).</summary>
public sealed partial class FieldWorld
{
    public readonly PlayerDash Dash = new();
}

/// <summary>
/// The player's dash: while <see cref="Mode"/> is non-zero the player runs on its own in <see cref="Direction"/>
/// instead of following the pad.
/// </summary>
/// <remarks>
/// Established from the executable's field code (the user's allowed last resort): the player's movement takes its
/// direction from the first active override in a fixed order, and this record's mode/direction pair is one of them; the
/// game's own dash sets the same record (mode 1, speed 8, the pad's direction), and the run animation is used while
/// <see cref="Speed"/> is at least 8. The field runtime moves the player and clears <see cref="Mode"/> when the dash
/// ends; scripts poll it (slot 23 +0x2474 waits for it after starting a dash as Ashley enters the Withered Ruins).
/// </remarks>
public sealed class PlayerDash
{
    /// <summary>0 when no dash is running; 1 while one is (the game's own code also uses 2).</summary>
    public int Mode;

    /// <summary>A pad direction 0..15 relative to the camera; the retail scripts use 0, 4, 8 and 12.</summary>
    public int Direction;

    /// <summary>4096 when a script starts the dash, 0 when the player does. Its meaning is not established.</summary>
    public int Length;

    /// <summary>The dash speed; 8 for every retail dash.</summary>
    public int Speed;

    /// <summary>A phase byte that a start clears. Its meaning is not established.</summary>
    public int Phase;

    /// <summary>Starts a scripted dash in <paramref name="direction"/>: mode 1, length 4096, speed 8, phase 0.</summary>
    public void Start(int direction)
    {
        Mode = 1;
        Direction = direction;
        Length = 4096;
        Speed = 8;
        Phase = 0;
    }
}
