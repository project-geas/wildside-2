// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Godot;
using Wol.Engine.Install;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// Checks that only the player's two genuine retail discs install. Arguments: <c>--disc1=</c> and <c>--disc2=</c>
/// (BIN or CUE), <c>--scratch=DIR</c> (receives modified copies of disc 1), plus a disposable <c>--install-root=</c>
/// that this check creates and deletes.
/// </summary>
public partial class InstallContracts : Node
{
    public override void _Ready()
    {
        string first = "", second = "", scratch = "";
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            if (argument.StartsWith("--disc1=", StringComparison.Ordinal)) first = argument["--disc1=".Length..];
            if (argument.StartsWith("--disc2=", StringComparison.Ordinal)) second = argument["--disc2=".Length..];
            if (argument.StartsWith("--scratch=", StringComparison.Ordinal)) scratch = argument["--scratch=".Length..];
        }
        try
        {
            if (first.Length == 0 || second.Length == 0 || scratch.Length == 0) throw new InvalidOperationException("pass --disc1=, --disc2= and --scratch=");
            Run(first, second, Path.GetFullPath(scratch));
            GD.Print("INSTALL_CONTRACTS_OK: non-disc, CHD, swapped and modified images rejected; both retail discs install byte for byte; rejection keeps the previous installation");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PrintErr("INSTALL_CONTRACTS_FAILED: " + error.Message);
            GetTree().Quit(1);
        }
    }

    private static void Rejects(RetailInstallation installation, string first, string second, string expected)
    {
        try
        {
            installation.Install(new[] { first, second }, _ => { });
        }
        catch (Exception error) when (error is IOException or InvalidDataException)
        {
            if (!error.Message.Contains(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{Path.GetFileName(first)} + {Path.GetFileName(second)} was rejected for the wrong reason: {error.Message}");
            GD.Print($"rejected {Path.GetFileName(first)} + {Path.GetFileName(second)}: {error.Message}");
            return;
        }
        throw new InvalidOperationException($"{Path.GetFileName(first)} + {Path.GetFileName(second)} was accepted.");
    }

    /// <summary>A copy of <paramref name="source"/> (a BIN) with one byte changed at <paramref name="offset"/>.</summary>
    private static string Modified(string source, string target, long offset)
    {
        File.Copy(source, target, true);
        using var image = File.Open(target, FileMode.Open, System.IO.FileAccess.ReadWrite);
        image.Position = offset;
        int value = image.ReadByte();
        image.Position = offset;
        image.WriteByte((byte)(value ^ 0x01));
        return target;
    }

    private void Run(string first, string second, string scratch)
    {
        Directory.CreateDirectory(scratch);
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (content.Root == RetailContent.DefaultRoot) throw new InvalidOperationException("pass a disposable --install-root=");
        string root = content.GlobalRoot;
        if (Directory.Exists(root)) Directory.Delete(root, true);
        var installation = new RetailInstallation(root);

        string blank = Path.Combine(scratch, "blank.bin");
        File.WriteAllBytes(blank, new byte[PlayStationDisc.RawSectorSize * 32]);
        Rejects(installation, blank, second, "ISO 9660");
        string chd = Path.Combine(scratch, "disc.chd");
        File.WriteAllBytes(chd, new byte[16]);
        Rejects(installation, chd, second, "chdman");
        Rejects(installation, second, first, "This is Wild Arms 2 disc 2");
        if (installation.Check().Length == 0) throw new InvalidOperationException("a rejected first install left an installation behind");

        content.Install(new[] { first, second }, _ => { });
        content.Reload();
        if (!content.Installed) throw new InvalidOperationException("the installed discs do not load: " + content.Failure);
        foreach (var disc in RetailDiscs.All)
        {
            foreach (var (path, digest) in disc.Catalog.FileDigests)
                if (Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(installation.DiscPath(disc), path)))) != digest)
                    throw new InvalidOperationException($"disc {disc.Number}'s installed {path} is not the disc's file byte for byte");
            foreach (string path in disc.Catalog.StreamDigests.Keys)
                if (new FileInfo(Path.Combine(installation.DiscPath(disc), path)).Length % PlayStationDisc.RawSectorSize != 0)
                    throw new InvalidOperationException($"disc {disc.Number}'s installed stream {path} is not whole raw sectors");
        }
        foreach (string entry in Directory.GetFileSystemEntries(root))
            if (Path.GetFileName(entry) is not ("disc1" or "disc2" or "cache" or RetailInstallation.RecordName))
                throw new InvalidOperationException($"the installation holds {Path.GetFileName(entry)} besides the discs' files and the cache");
        string before = File.ReadAllText(installation.RecordPath);

        // One changed byte in a Form 1 file's data, and one in a streamed movie sector, are each rejected.
        var sectors = JsonNode.Parse(before)!["disc1"]!["sectors"]!;
        string bin = Path.ChangeExtension(first, ".bin");
        long data = (long)sectors["SYS/TIT.BIN"]!.GetValue<int>() * PlayStationDisc.RawSectorSize + 24 + 100;
        Rejects(installation, Modified(bin, Path.Combine(scratch, "modified-file.bin"), data), second, "SYS/TIT.BIN");
        long stream = (long)sectors["STR/WA2OP1.STR"]!.GetValue<int>() * PlayStationDisc.RawSectorSize + 24 + 100;
        Rejects(installation, Modified(bin, Path.Combine(scratch, "modified-stream.bin"), stream), second, "WA2OP1.STR");
        File.Delete(Path.Combine(scratch, "modified-file.bin"));
        File.Delete(Path.Combine(scratch, "modified-stream.bin"));

        if (File.ReadAllText(installation.RecordPath) != before || installation.Check().Length != 0)
            throw new InvalidOperationException("a rejected install changed the previous installation");
        Directory.Delete(root, true);
    }
}
