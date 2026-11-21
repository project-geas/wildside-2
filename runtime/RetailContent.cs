// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Installation;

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

    public void Reload() => Failure = new RetailInstallation(GlobalRoot).Check();

    /// <summary>Installs both discs' verified files (disc 1 first). Throws with a player-facing message on rejection.</summary>
    public void Install(IReadOnlyList<string> discs, Action<string> progress)
    {
        new RetailInstallation(GlobalRoot).Install(discs, progress);
        progress("Installation complete.");
    }
}
