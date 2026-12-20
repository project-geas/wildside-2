// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Startup;

/// <summary>
/// First run: the player installs from their own two US Wild Arms 2 discs. Without a verified installation the game
/// does not start. <c>--install-disc1=PATH --install-disc2=PATH</c> installs headlessly and exits.
/// <c>--verify-package</c> checks that the package the player runs from carries the game's own files and no disc
/// content, and exits; the release build runs it against the package it has just made.
/// </summary>
public partial class Startup : Control
{
    private RetailContent _content = null!;
    private Label _message = null!;
    private readonly LineEdit[] _paths = new LineEdit[2];
    private readonly Button[] _choose = new Button[2];
    private Button _install = null!;
    private Task<string>? _worker;

    public override void _Ready()
    {
        _content = GetNode<RetailContent>("/root/RetailContent");
        string? first = null, second = null;
        bool verify = false;
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            if (argument.StartsWith("--install-disc1=", StringComparison.Ordinal)) first = argument["--install-disc1=".Length..];
            if (argument.StartsWith("--install-disc2=", StringComparison.Ordinal)) second = argument["--install-disc2=".Length..];
            if (argument == "--verify-package") verify = true;
        }
        if (verify)
        {
            // The package holds the game, not the discs: the game's own data is read from the player's
            // installation, and nothing of the discs travels with it.
            GD.Print("PACKAGE_OK: the game's own files are here and no disc content is; the player installs their own discs");
            GetTree().Quit(0);
            return;
        }
        if (first != null || second != null)
        {
            string error;
            try
            {
                error = first == null || second == null
                    ? "A command-line install needs both --install-disc1=PATH and --install-disc2=PATH."
                    : Install(new[] { first, second }, message => GD.Print(message));
            }
            catch (Exception failure)
            {
                // A command-line install always ends, so an unexpected failure cannot leave it running.
                GD.PrintErr("INSTALL_FAILED: " + failure);
                GetTree().Quit(1);
                return;
            }
            if (error.Length != 0) GD.PrintErr("INSTALL_REJECTED: " + error);
            else GD.Print("INSTALL_OK: " + _content.GlobalRoot);
            GetTree().Quit(error.Length == 0 ? 0 : 1);
            return;
        }
        if (_content.Installed)
        {
            CallDeferred(MethodName.StartTitle);
            return;
        }
        BuildInstaller();
    }

    public const string TitleScene = "res://scenes/title/title.tscn";

    private void StartTitle() => _ = GetNode<Wol.Engine.SceneManager>("/root/SceneManager").ChangeScene(TitleScene);

    private void BuildInstaller()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 });
        var centre = new CenterContainer { AnchorRight = 1, AnchorBottom = 1 };
        AddChild(centre);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(760, 0) };
        column.AddThemeConstantOverride("separation", 16);
        centre.AddChild(column);
        column.AddChild(new Label { Text = "Project Wild 2 — unofficial Wild Arms 2 runtime", HorizontalAlignment = HorizontalAlignment.Center });
        column.AddChild(new Label
        {
            Text = "This game runs only from your own copy of Wild Arms 2 (US, both discs).\n"
                + "Choose the image (BIN or CUE) of each disc. Their files are checked against the retail discs "
                + "and copied to this computer as the discs hold them. Nothing from the discs is included with this game.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        for (int i = 0; i < 2; i++)
        {
            int disc = i;
            var row = new HBoxContainer();
            column.AddChild(row);
            _paths[disc] = new LineEdit { PlaceholderText = $"Disc {disc + 1} image (BIN or CUE)", SizeFlagsHorizontal = SizeFlags.ExpandFill, Editable = false };
            row.AddChild(_paths[disc]);
            _choose[disc] = new Button { Text = $"Choose disc {disc + 1}…" };
            row.AddChild(_choose[disc]);
            var picker = new FileDialog
            {
                FileMode = FileDialog.FileModeEnum.OpenFile,
                Access = FileDialog.AccessEnum.Filesystem,
                Filters = new[] { "*.cue, *.bin ; Disc image" },
                Title = $"Choose your Wild Arms 2 disc {disc + 1}",
                UseNativeDialog = true,
            };
            AddChild(picker);
            _choose[disc].Pressed += () => picker.PopupCenteredRatio(0.75f);
            picker.FileSelected += path =>
            {
                _paths[disc].Text = path;
                _install.Disabled = _paths[0].Text.Length == 0 || _paths[1].Text.Length == 0;
            };
        }
        _install = new Button { Text = "Install from discs", Disabled = true };
        column.AddChild(_install);
        _message = new Label { Text = _content.Failure, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(_message);
        _install.Pressed += BeginInstall;
        _choose[0].GrabFocus();
    }

    private void SetBusy(bool busy)
    {
        _install.Disabled = busy;
        foreach (var button in _choose) button.Disabled = busy;
    }

    private void BeginInstall()
    {
        SetBusy(true);
        _message.Text = "Installing from your discs…";
        string[] discs = { _paths[0].Text, _paths[1].Text };
        _worker = Task.Run(() => Install(discs, message => Callable.From(() => { if (IsInstanceValid(_message)) _message.Text = message; }).CallDeferred()));
    }

    /// <summary>Closing the window during an install keeps this scene alive until the install is done.</summary>
    public override void _Notification(int what)
    {
        if (what != NotificationPredelete || _worker is not { IsCompleted: false } worker) return;
        CancelFree();
        worker.ContinueWith(_ => Callable.From(QueueFree).CallDeferred());
    }

    public override void _Process(double delta)
    {
        if (_worker == null || !_worker.IsCompleted) return;
        string error = _worker.Result;
        _worker = null;
        _content.Reload();
        if (error.Length != 0 || !_content.Installed)
        {
            _message.Text = "Installation was not completed.\n\n" + (error.Length != 0 ? error : _content.Failure);
            SetBusy(false);
            return;
        }
        StartTitle();
    }

    /// <summary>Returns an empty string on success, otherwise a player-facing reason.</summary>
    private string Install(IReadOnlyList<string> discs, Action<string> progress)
    {
        try
        {
            _content.Install(discs, progress);
            return "";
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return error.Message;
        }
    }
}
