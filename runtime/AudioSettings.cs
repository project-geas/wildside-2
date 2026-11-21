// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Engine.Display;

namespace Wol.Games.Wild2.Runtime;

/// <summary>The game's master volume, a saved preference applied to the Master bus.</summary>
public partial class AudioSettings : Node
{
    private float _volume = 1f;

    public float Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0f, 1f);
            int bus = AudioServer.GetBusIndex("Master");
            AudioServer.SetBusVolumeDb(bus, _volume <= 0f ? -80f : Mathf.LinearToDb(_volume));
            AudioServer.SetBusMute(bus, _volume <= 0f);
        }
    }

    public override void _Ready() => Volume = DisplaySettings.Preference("audio", "volume", 1f);

    public void SavePreferences() => DisplaySettings.SetPreference("audio", "volume", _volume);
}
