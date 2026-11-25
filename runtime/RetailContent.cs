// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Formats;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Sound;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// The installation made from the player's own discs. Without a verified installation nothing from Wild Arms 2 is
/// available and the game stays on its installer screen. <c>--install-root=DIR</c> selects another installation.
/// </summary>
public partial class RetailContent : Node
{
    // Register the separately compiled engine before Godot creates its autoloads.
    static RetailContent() => Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(Wol.Engine.SceneManager).Assembly);

    public const string DefaultRoot = "user://wild-arms-2";

    public string Root { get; private set; } = DefaultRoot;
    public string GlobalRoot => ProjectSettings.GlobalizePath(Root);

    /// <summary>Empty when a complete installation is present; otherwise the reason the game cannot start.</summary>
    public string Failure { get; private set; } = "";
    public bool Installed => Failure.Length == 0;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--install-root=", StringComparison.Ordinal)) Root = argument["--install-root=".Length..];
        Reload();
    }

    public void Reload()
    {
        Failure = new RetailInstallation(GlobalRoot).Check();
        _title = null;
        _menuSkin = null;
        _menuText = null;
        _stage = null;
        _titleSound = null;
    }

    private TitleArt? _title;

    /// <summary>The title screen's pictures, decoded from the installed disc 1 the first time they are asked for.</summary>
    public TitleArt Title => _title ??= TitleArt.Decode(System.IO.File.ReadAllBytes(
        System.IO.Path.Combine(new RetailInstallation(GlobalRoot).DiscPath(RetailDiscs.First), TitleArt.File)));

    private WindowSkin? _menuSkin;
    private MenuText? _menuText;

    /// <summary>The start menu's window skin, decoded from the installed WICON.BIN on first use.</summary>
    public WindowSkin MenuSkin => _menuSkin ??= WindowSkin.Decode(System.IO.File.ReadAllBytes(
        System.IO.Path.Combine(new RetailInstallation(GlobalRoot).DiscPath(RetailDiscs.First), WindowSkin.File)), WindowSkin.StartMenu);

    /// <summary>The start menu's words, read from the installed WILDARM2.EXE on first use.</summary>
    public MenuText MenuText => _menuText ??= MenuText.Decode(System.IO.File.ReadAllBytes(
        System.IO.Path.Combine(new RetailInstallation(GlobalRoot).DiscPath(RetailDiscs.First), MenuText.File)));

    private StageArchive? _stage;
    private SoundImage? _titleSound, _residentSound;
    private byte[]? _executable;

    /// <summary>The installed WILDARM2.EXE, the game's executable (its tables, and the sound driver that runs in the
    /// engine's audio sandbox).</summary>
    public byte[] Executable => _executable ??= System.IO.File.ReadAllBytes(System.IO.Path.Combine(DiscOne, StageArchive.Executable));

    /// <summary>The installed STGMAP.BIN's numbered entries (rooms and the field's sound), indexed from WILDARM2.EXE.</summary>
    public StageArchive Stage => _stage ??= StageArchive.Open(Executable, System.IO.Path.Combine(DiscOne, StageArchive.File));

    /// <summary>The title's sound image (SYS/TIT.BIN): the title theme, its bank and the menu's sound effects.</summary>
    public SoundImage TitleSound => _titleSound ??= SoundImage.Decode(System.IO.File.ReadAllBytes(System.IO.Path.Combine(DiscOne, TitleSoundFile)));

    /// <summary>The resident sound image (SYS/SYSSND.BIN): the sound effects and music the game keeps loaded.</summary>
    public SoundImage ResidentSound => _residentSound ??= SoundImage.Decode(System.IO.File.ReadAllBytes(System.IO.Path.Combine(DiscOne, ResidentSoundFile)));

    public const string TitleSoundFile = "SYS/TIT.BIN", ResidentSoundFile = "SYS/SYSSND.BIN";

    private string DiscOne => new RetailInstallation(GlobalRoot).DiscPath(RetailDiscs.First);

    /// <summary>A decoded picture as a Godot image.</summary>
    public static Image ImageOf(Wol.Engine.Imaging.RasterImage picture) =>
        Image.CreateFromData(picture.Width, picture.Height, false, Image.Format.Rgba8, picture.Pixels);

    /// <summary>Installs both discs' verified files (disc 1 first). Throws with a player-facing message on rejection.</summary>
    public void Install(IReadOnlyList<string> discs, Action<string> progress)
    {
        new RetailInstallation(GlobalRoot).Install(discs, progress);
        progress("Installation complete.");
    }
}
