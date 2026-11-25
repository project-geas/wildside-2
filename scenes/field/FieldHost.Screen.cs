// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>Screen presentation: the full-screen fade, the field tint, the display shake, screen captures and the task draws.</summary>
public partial class FieldHost
{
    private ScreenFade? _fadeCommand;
    private int _fadeRed, _fadeGreen, _fadeBlue;
    private FieldTint _tintCommand = new(new ScreenColor(FieldTint.Neutral, FieldTint.Neutral, FieldTint.Neutral), -1, 0);
    private int _tintRed = FieldTint.Neutral, _tintGreen = FieldTint.Neutral, _tintBlue = FieldTint.Neutral, _tintHold;
    private Rect2I? _captureDestination;

    /// <summary>The fade overlay's colour now, or null when there is none.</summary>
    public ScreenColor? FadeColour => _fadeCommand == null ? null : new ScreenColor((byte)_fadeRed, (byte)_fadeGreen, (byte)_fadeBlue);
    /// <summary>The fade in force (its blend and target), or null.</summary>
    public ScreenFade? FadeCommand => _fadeCommand;
    /// <summary>True while a fade's overlay has not reached its target.</summary>
    public bool FadeRunning => _fadeCommand is { } fade && (_fadeRed != fade.To.Red || _fadeGreen != fade.To.Green || _fadeBlue != fade.To.Blue);
    /// <summary>The field tint now (0x80 neutral per channel).</summary>
    public ScreenColor TintColour => new((byte)_tintRed, (byte)_tintGreen, (byte)_tintBlue);

    /// <summary>Opcode 0x15 0xFF: a step of 0 removes the overlay, 255 jumps to the target, any other moves every channel by the step each frame.</summary>
    public void Fade(in ScreenFade fade)
    {
        if (fade.Step == 0) { _fadeCommand = null; return; }
        _fadeCommand = fade;
        (_fadeRed, _fadeGreen, _fadeBlue) = fade.Step == 255 ? (fade.To.Red, fade.To.Green, fade.To.Blue) : (fade.From.Red, fade.From.Green, fade.From.Blue);
    }

    /// <summary>Opcode 0x15 0xF4 (see <see cref="FieldTint"/>).</summary>
    public void Tint(in FieldTint tint)
    {
        _tintCommand = tint;
        _tintHold = tint.HoldFrames;
        if (tint.HoldFrames == 0) (_tintRed, _tintGreen, _tintBlue) = (tint.Target.Red, tint.Target.Green, tint.Target.Blue);
    }

    /// <summary>Opcode 0x26: the source area of the field picture is held and shown at the destination (the mode is not established and not used).</summary>
    public void CaptureScreen(in ScreenCapture capture)
    {
        var picture = _view.GetTexture().GetImage();
        if (picture == null) return;
        var source = new Rect2I(capture.Source.X * 2, capture.Source.Y * 2, capture.Source.Width * 2, capture.Source.Height * 2);
        _capture.Texture = ImageTexture.CreateFromImage(picture.GetRegion(source));
        _captureDestination = new Rect2I(capture.Destination.X * 2, capture.Destination.Y * 2, capture.Destination.Width * 2, capture.Destination.Height * 2);
        _capture.Position = _captureDestination.Value.Position;
        _capture.Size = _captureDestination.Value.Size;
        _capture.Visible = true;
    }

    public void StopScreenCapture()
    {
        _captureDestination = null;
        _capture.Visible = false;
        _capture.Texture = null;
    }

    /// <summary>One frame of the fade and the tint, and the display offset the scripts and tasks left.</summary>
    private void ScreenFrame()
    {
        if (_fadeCommand is { } fade)
        {
            _fadeRed = Toward(_fadeRed, fade.To.Red, fade.Step);
            _fadeGreen = Toward(_fadeGreen, fade.To.Green, fade.Step);
            _fadeBlue = Toward(_fadeBlue, fade.To.Blue, fade.Step);
            var material = (CanvasItemMaterial)_fade.Material;
            material.BlendMode = fade.Blend switch
            {
                ScreenBlend.Average => CanvasItemMaterial.BlendModeEnum.Mix,
                ScreenBlend.Subtract => CanvasItemMaterial.BlendModeEnum.Sub,
                _ => CanvasItemMaterial.BlendModeEnum.Add,
            };
            float scale = fade.Blend == ScreenBlend.AddQuarter ? 0.25f : 1f;
            _fade.Color = new Color(_fadeRed / 255f * scale, _fadeGreen / 255f * scale, _fadeBlue / 255f * scale, fade.Blend == ScreenBlend.Average ? 0.5f : 1f);
        }
        _fade.Visible = _fadeCommand != null;

        if (_tintHold > 0 && --_tintHold == 0)
            _tintCommand = _tintCommand with { Target = new ScreenColor(FieldTint.Neutral, FieldTint.Neutral, FieldTint.Neutral) };
        if (_tintCommand.HoldFrames != 0)
        {
            _tintRed = Toward(_tintRed, _tintCommand.Target.Red, _tintCommand.Step);
            _tintGreen = Toward(_tintGreen, _tintCommand.Target.Green, _tintCommand.Step);
            _tintBlue = Toward(_tintBlue, _tintCommand.Target.Blue, _tintCommand.Step);
        }
        _field.Modulate = new Color(_tintRed / 128f, _tintGreen / 128f, _tintBlue / 128f);
        var offset = new Vector2(World.DisplayX * 2, World.DisplayY * 2);
        _field.Position = offset;  // the room's picture and the actor sprites
        _draws.Position = offset;
    }

    private static int Toward(int value, int target, int step)
    {
        if (step <= 0) return value;
        return value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
    }

    /// <summary>
    /// The layer the frame's task draws (<see cref="FieldOverlay.Draws"/>) are drawn on, over the field and under the fade.
    /// Flat primitives are drawn here; quads, glows, sprites and objects need the field's texture pages and the camera's
    /// projection, which no node supplies yet, and are counted in <see cref="Undrawn"/>.
    /// </summary>
    private sealed partial class TaskDrawLayer(FieldHost host) : Node2D
    {
        public int Undrawn;

        public override void _Ready()
        {
            Scale = new Vector2(2, 2);
            TextureFilter = TextureFilterEnum.Nearest;
        }

        public override void _Draw()
        {
            if (host.World == null) return;
            Undrawn = 0;
            foreach (var draw in host.World.Overlay.Draws)
            {
                if (draw is not TaskPrimitive primitive) { Undrawn++; continue; }
                var colour = new Color(primitive.Colour.Red / 255f, primitive.Colour.Green / 255f, primitive.Colour.Blue / 255f, primitive.Blend == ScreenBlend.Average ? 0.5f : 1f);
                if (primitive.Kind == TaskPrimitiveKind.Rectangle) DrawRect(new Rect2(primitive.X0, primitive.Y0, primitive.X1, primitive.Y1), colour);
                else DrawLine(new Vector2(primitive.X0, primitive.Y0), new Vector2(primitive.X1, primitive.Y1), colour, 1);
            }
        }
    }
}
