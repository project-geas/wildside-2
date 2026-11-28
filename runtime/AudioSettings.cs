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

    /// <summary>
    /// The game's Sound setting (System, G+0x990): Monaural folds the Master bus to one channel with a stereo effect
    /// whose pan pull-out is 0, Stereo leaves it as mixed.
    /// </summary>
    public bool Monaural
    {
        get => _mono != null;
        set
        {
            if (value == Monaural) return;
            int bus = AudioServer.GetBusIndex("Master");
            if (value)
            {
                _mono = new AudioEffectStereoEnhance { PanPullout = 0f };
                AudioServer.AddBusEffect(bus, _mono);
            }
            else
            {
                for (int i = AudioServer.GetBusEffectCount(bus) - 1; i >= 0; i--)
                    if (AudioServer.GetBusEffect(bus, i) == _mono) AudioServer.RemoveBusEffect(bus, i);
                _mono = null;
            }
        }
    }

    private AudioEffectStereoEnhance? _mono;

    public override void _Ready() => Volume = DisplaySettings.Preference("audio", "volume", 1f);

    public void SavePreferences() => DisplaySettings.SetPreference("audio", "volume", _volume);
}
