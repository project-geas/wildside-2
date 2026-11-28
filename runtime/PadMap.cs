// SPDX-License-Identifier: AGPL-3.0-only
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// The input map as System's Controller assigns it (<see cref="ControllerAssignment"/>): each field action's input
/// action takes the events of the pad buttons assigned to it, the buttons' own events as the project defines them.
/// </summary>
public static class PadMap
{
    private static Dictionary<string, InputEvent[]>? _physical;
    private static string _applied = "";

    /// <summary>The project's events of each pad button, taken before any assignment changes them (a cache of the
    /// project settings, not game state).</summary>
    private static Dictionary<string, InputEvent[]> Physical()
    {
        if (_physical != null) return _physical;
        _physical = new();
        foreach (int bit in ControllerAssignment.Buttons)
        {
            string name = ControllerAssignment.ButtonAction(bit);
            _physical[name] = InputMap.HasAction(name) ? InputMap.ActionGetEvents(name).ToArray() : [];
        }
        if (!InputMap.HasAction("wa2_dash"))
        {
            InputMap.AddAction("wa2_dash");
            foreach (var e in _physical["ps_cross"]) InputMap.ActionAddEvent("wa2_dash", e);
        }
        return _physical;
    }

    /// <summary>Makes sure the actions exist (the Dash action with its default button).</summary>
    public static void Ensure() => Physical();

    /// <summary>The assignment applied to the input map (nothing when it is what was applied last).</summary>
    public static void Apply(byte[] assignment)
    {
        string key = string.Join(",", assignment);
        if (key == _applied) return;
        var physical = Physical();
        for (int action = 0; action < ControllerAssignment.Actions; action++)
        {
            string name = ControllerAssignment.ActionName(action);
            if (!InputMap.HasAction(name)) InputMap.AddAction(name);
            InputMap.ActionEraseEvents(name);
            for (int slot = 0; slot < ControllerAssignment.Slots; slot++)
            {
                int button = assignment[action * ControllerAssignment.Slots + slot];
                if (button == 0) continue;
                foreach (var e in physical[ControllerAssignment.ButtonAction(button - 1)]) InputMap.ActionAddEvent(name, e);
            }
        }
        _applied = key;
    }
}
