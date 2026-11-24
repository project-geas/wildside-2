// SPDX-License-Identifier: AGPL-3.0-only
namespace Wol.Games.Wild2.Events;

/// <summary>Scripted dashes of the player (<see cref="PlayerDash"/>).</summary>
public sealed partial class EventCompiler
{
    /// <summary>
    /// <c>dash_forward()</c>: starts a scripted dash in direction 0 (<see cref="PlayerDash.Start"/>). Established from
    /// the routine's code (the user's allowed last resort). Script context: slot 23 +0x2460 calls it as the Withered
    /// Ruins entrance fades in, waits two frames and then polls <see cref="DashMode"/> until the dash has ended; the
    /// footage shows the player gets control about a second after the fade-in (277.5 s against 276.55 s).
    /// </summary>
    [EventNative("player.dash_forward", 0xc651db68fa36cbd9)]
    private void DashForward(EventNativeCall call)
    {
        NativeArguments(call, 0);
        Effect(static world => world.Dash.Start(0));
    }

    /// <summary>
    /// <c>dash(direction)</c>: starts a scripted dash in the given pad direction. Established from the routine's code
    /// (the user's allowed last resort). Script context: in the Millennium Puzzle (slot 25 +0x299A, +0x3EC3, +0x40E9,
    /// +0x442F) each room change fades the screen and dashes Lilka in with direction 8, 0, 4 or 12, one per side.
    /// </summary>
    [EventNative("player.dash", 0x125fb878a3772fc8)]
    private void Dash(EventNativeCall call)
    {
        NativeArguments(call, 1);
        var direction = call.Arguments[0];
        Effect(world => world.Dash.Start(direction(world)));
    }

    /// <summary>
    /// <c>dash_mode()</c>: the dash mode, 0 once the dash has ended. Established from the routine's code (the user's
    /// allowed last resort): it returns the half-word that the dash routines set to 1. Script context: slot 23 +0x2474
    /// loops on it after the entrance dash.
    /// </summary>
    [EventNative("player.dash_mode", 0x45e0f227e18261cf)]
    private void DashMode(EventNativeCall call)
    {
        NativeArguments(call, 0);
        Effect(static world => world.Result = world.Dash.Mode);
    }
}
