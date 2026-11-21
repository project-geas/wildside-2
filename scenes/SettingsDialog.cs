// SPDX-License-Identifier: AGPL-3.0-only
using Godot;
using Wol.Engine.Display;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes;

/// <summary>
/// The settings window the title's added Settings item opens: the shared engine's display and graphics panel and the
/// master volume. Both are saved when it closes.
/// </summary>
public sealed partial class SettingsDialog : AcceptDialog
{
    private AudioSettings _audio = null!;
    private DisplaySettings _display = null!;

    public HSlider Volume { get; private set; } = null!;

    public override void _Ready()
    {
        _audio = GetNode<AudioSettings>("/root/AudioSettings");
        _display = GetNode<DisplaySettings>("/root/DisplaySettings");
        Title = "Settings";
        OkButtonText = "Close";
        Exclusive = true;
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(780, 520), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddChild(scroll);
        var options = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        options.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(options);
        options.AddChild(new Label { Text = "Display and graphics" });
        var graphics = GD.Load<PackedScene>("res://addons/wol_engine/runtime/display/graphics_settings.tscn").Instantiate<GraphicsSettings>();
        graphics.Name = "Graphics";
        graphics.OriginalFrameRate = 60;
        options.AddChild(graphics);
        options.AddChild(new Label { Text = "Master volume" });
        Volume = new HSlider { Name = "Volume", MinValue = 0, MaxValue = 100, Step = 1, Value = _audio.Volume * 100, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        Volume.ValueChanged += value => _audio.Volume = (float)value / 100f;
        options.AddChild(Volume);
        VisibilityChanged += () =>
        {
            if (Visible) { Volume.Value = _audio.Volume * 100; return; }
            _display.SavePreferences();
            _audio.SavePreferences();
        };
    }
}
