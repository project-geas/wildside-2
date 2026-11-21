// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Godot;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Plays every installed movie through the engine's STR player in an ordinary <see cref="VideoStreamPlayer"/>:
/// the picture has the retail size, the stream lasts its sectors at double speed, frames change, and playback ends.
/// Arguments: <c>--install-root=</c> an installation; <c>--movie=disc1/STR/WA2OP1.STR</c> checks one movie;
/// <c>--capture=DIR</c> saves the sampled pictures (on a rendering display).
/// </summary>
public partial class MovieContracts : Node
{
    private static readonly (string Path, int Width, int Height)[] Movies =
    {
        ("disc1/STR/WA2OP1.STR", 320, 176), ("disc1/STR/WA2IM1.STR", 320, 240), ("disc1/STR/WA2ED1.STR", 320, 176),
        ("disc2/STR/WA2OP2.STR", 320, 176), ("disc2/STR/WA2IM2.STR", 320, 240), ("disc2/STR/WA2ED2.STR", 320, 208),
    };

    private readonly System.Collections.Generic.Queue<(string File, int Width, int Height)> _pending = new();
    private VideoStreamPlayer? _player;
    private (string File, int Width, int Height) _movie;
    private bool _finished;
    private int _frame, _changes, _lit;
    private byte[] _previous = Array.Empty<byte>();
    private string _capture = "";

    public override void _Ready()
    {
        string only = "";
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            if (argument.StartsWith("--movie=", StringComparison.Ordinal)) only = argument["--movie=".Length..];
            if (argument.StartsWith("--capture=", StringComparison.Ordinal)) _capture = argument["--capture=".Length..];
        }
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (!content.Installed) { Fail(content.Failure); return; }
        foreach (var (path, width, height) in Movies)
            if (only.Length == 0 || only == path) _pending.Enqueue((Path.Combine(content.GlobalRoot, path), width, height));
    }

    private void Fail(string message)
    {
        GD.PrintErr("MOVIE_CONTRACTS_FAILED: " + message);
        GetTree().Quit(1);
        SetProcess(false);
    }

    /// <summary>Starts the next movie, or ends the check. Run with <c>--fixed-fps 60</c> so each frame is 1/60 s.</summary>
    private void Next()
    {
        if (_pending.Count == 0)
        {
            GD.Print("MOVIE_CONTRACTS_OK: installed STR movies play in a VideoStreamPlayer at their retail size and length, with changing frames, to the end");
            GetTree().Quit(0);
            SetProcess(false);
            return;
        }
        _movie = _pending.Dequeue();
        var stream = (VideoStream)ClassDB.Instantiate("VideoStreamSTR");
        stream.File = _movie.File;
        _player = new VideoStreamPlayer { Stream = stream };
        AddChild(_player);
        _finished = false;
        _frame = _changes = _lit = 0;
        _previous = Array.Empty<byte>();
        _player.Finished += () => _finished = true;
        _player.Play();
        double length = _player.GetStreamLength(), expected = new FileInfo(_movie.File).Length / 2352.0 / 150.0;
        if (Math.Abs(length - expected) > 0.01) { Fail($"{_movie.File}: length {length} s, expected {expected} s"); return; }
        var texture = _player.GetVideoTexture();
        if (texture == null || texture.GetWidth() != _movie.Width || texture.GetHeight() != _movie.Height)
            Fail($"{_movie.File}: picture {texture?.GetWidth()}x{texture?.GetHeight()}, expected {_movie.Width}x{_movie.Height}");
    }

    public override void _Process(double delta)
    {
        if (_player == null) { Next(); return; }
        _frame++;
        if (_frame % 120 == 60)
        {
            var image = _player.GetVideoTexture().GetImage();
            if (_capture.Length != 0)
            {
                Directory.CreateDirectory(_capture);
                image.SavePng(Path.Combine(_capture, $"{Path.GetFileNameWithoutExtension(_movie.File)}_{_frame / 60:D3}s.png"));
            }
            byte[] pixels = image.GetData();
            if (!pixels.AsSpan().SequenceEqual(_previous)) _changes++;
            foreach (byte value in pixels) if (value > 24) { _lit++; break; }
            _previous = pixels;
        }
        double length = _player.GetStreamLength();
        if (!_finished && _frame <= (int)(length * 60) + 120) return;
        if (!_finished || _player.IsPlaying()) { Fail($"{_movie.File}: playback did not finish by {_frame / 60.0:F1} s (position {_player.StreamPosition:F2} of {length:F2})"); return; }
        if (Math.Abs(_frame / 60.0 - length) > 0.5) { Fail($"{_movie.File}: finished after {_frame / 60.0:F2} s of a {length:F2} s stream"); return; }
        if (_changes < 3 || _lit < 3) { Fail($"{_movie.File}: the picture did not change ({_changes} changes, {_lit} lit samples)"); return; }
        GD.Print($"{Path.GetFileName(_movie.File)}: {_movie.Width}x{_movie.Height}, {length:F2} s, finished at {_frame / 60.0:F2} s, {_changes} distinct samples");
        RemoveChild(_player);
        _player.Free();
        _player = null;
        Next();
    }
}
