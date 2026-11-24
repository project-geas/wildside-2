// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;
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
        _characters = null;
        _roomStarts = null;
        _rooms.Clear();
        _characterSelect = null;
        _prologues = null;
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

    private CharacterRecord?[]? _characters;
    private int[]? _roomStarts;
    private readonly Dictionary<int, StageMapRoom> _rooms = new();

    private string DiscFile(string file) => System.IO.Path.Combine(new RetailInstallation(GlobalRoot).DiscPath(RetailDiscs.First), file);

    /// <summary>Record <paramref name="index"/> of the installed CH0.BIN (a playable character's field sprites), decoded on first use.</summary>
    public CharacterRecord Character(int index)
    {
        _characters ??= new CharacterRecord?[CharacterRecord.Count];
        return _characters[index] ??= CharacterRecord.Decode(System.IO.File.ReadAllBytes(DiscFile(CharacterRecord.File)), index);
    }

    /// <summary>Room <paramref name="index"/> of the installed STGMAP.BIN, read on first use.</summary>
    public StageMapRoom Room(int index)
    {
        if (_rooms.TryGetValue(index, out var room)) return room;
        using var file = System.IO.File.OpenRead(DiscFile(StageMapRoom.File));
        _roomStarts ??= StageMapRoom.Starts(file);
        return _rooms[index] = StageMapRoom.Read(file, _roomStarts, index);
    }

    /// <summary>The number of rooms in the installed STGMAP.BIN (1,159 on the retail disc).</summary>
    public int RoomCount
    {
        get
        {
            if (_roomStarts is null) { using var file = System.IO.File.OpenRead(DiscFile(StageMapRoom.File)); _roomStarts = StageMapRoom.Starts(file); }
            return _roomStarts.Length;
        }
    }

    private CharacterSelectArt? _characterSelect;
    private IReadOnlyList<PrologueStart>? _prologues;

    /// <summary>The CHARACTER SELECT pictures, decoded from the installed UTIL.OVR on first use.</summary>
    public CharacterSelectArt CharacterSelect => _characterSelect ??= CharacterSelectArt.Decode(System.IO.File.ReadAllBytes(DiscFile(CharacterSelectArt.File)));

    /// <summary>The three prologue starts, read from the installed WILDARM2.EXE on first use.</summary>
    public IReadOnlyList<PrologueStart> Prologues => _prologues ??= PrologueStart.Decode(System.IO.File.ReadAllBytes(DiscFile(PrologueStart.File)));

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
