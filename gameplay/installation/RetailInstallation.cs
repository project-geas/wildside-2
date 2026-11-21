// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Wol.Engine.Install;

namespace Wol.Games.Wild2.Installation;

/// <summary>
/// The one installation: every file of both of the player's retail discs, verified against the retail digests and
/// kept byte for byte as each disc holds it (<c>disc1/</c>, <c>disc2/</c>), with each disc's own record of where its
/// files start (<c>install.json</c>, for game tables that address files by sector). Nothing is converted here; the
/// game decodes what it needs from these files as it plays, keeping what is slow to decode in <c>cache/</c>, which
/// it can always make again. A new installation is staged beside the old and replaces it only once both discs have
/// verified, so a rejected disc leaves the installation as it was.
/// </summary>
public sealed class RetailInstallation
{
    public const string RecordName = "install.json";

    public string Root { get; }

    public RetailInstallation(string root) => Root = Path.GetFullPath(root);

    public string RecordPath => Path.Combine(Root, RecordName);
    public string CachePath => Path.Combine(Root, "cache");
    public string DiscPath(RetailDiscs.Disc disc) => Path.Combine(Root, disc.Folder);

    /// <summary>
    /// Installs from the images of disc 1 and disc 2 (BIN or CUE each), in that order. Throws with a player-facing
    /// message on rejection.
    /// </summary>
    public void Install(IReadOnlyList<string> discPaths, Action<string> progress)
    {
        if (discPaths.Count != RetailDiscs.All.Count) throw new InvalidDataException("Choose an image for each of your two Wild Arms 2 discs.");
        Directory.CreateDirectory(Root);
        string stage = Path.Combine(Root, "staging");
        if (Directory.Exists(stage)) Directory.Delete(stage, true);
        Directory.CreateDirectory(stage);
        try
        {
            var record = new JsonObject();
            for (int i = 0; i < RetailDiscs.All.Count; i++)
            {
                var retail = RetailDiscs.All[i];
                progress($"Verifying and copying Wild Arms 2 disc {retail.Number}…");
                var sectors = new JsonObject();
                using (var disc = Open(discPaths[i], retail))
                {
                    var located = disc.Sectors;
                    foreach (string path in retail.Catalog.FileDigests.Keys)
                    {
                        string file = Path.Combine(stage, retail.Folder, path);
                        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                        File.WriteAllBytes(file, disc.ReadFile(path));
                        sectors[path] = located[path];
                    }
                    // Streamed files (movies: video and XA audio) are kept as their raw sectors.
                    foreach (string path in retail.Catalog.StreamDigests.Keys)
                    {
                        string file = Path.Combine(stage, retail.Folder, path);
                        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                        using (var output = File.Create(file)) disc.CopyStream(path, output);
                        sectors[path] = located[path];
                    }
                }
                record[retail.Folder] = new JsonObject { ["volume"] = retail.Catalog.VolumeIdentifier, ["sectors"] = sectors };
            }
            File.WriteAllText(Path.Combine(stage, RecordName), record.ToJsonString());

            // Both discs verified: they replace the installation, and what was decoded from the old one goes with it.
            foreach (var retail in RetailDiscs.All)
                if (Directory.Exists(DiscPath(retail))) Directory.Delete(DiscPath(retail), true);
            if (Directory.Exists(CachePath)) Directory.Delete(CachePath, true);
            if (File.Exists(RecordPath)) File.Delete(RecordPath);
            foreach (var retail in RetailDiscs.All) Directory.Move(Path.Combine(stage, retail.Folder), DiscPath(retail));
            File.Move(Path.Combine(stage, RecordName), RecordPath);
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
        }
    }

    /// <summary>
    /// Opens <paramref name="path"/> as <paramref name="retail"/>. The two discs share a volume identifier and differ
    /// in their boot line, so an image the engine rejects is tried as the other disc: a genuine disc chosen in the
    /// wrong place is named as such rather than reported as modified.
    /// </summary>
    private static PlayStationDisc Open(string path, RetailDiscs.Disc retail)
    {
        try { return PlayStationDisc.Open(path, retail.Catalog); }
        catch (InvalidDataException)
        {
            foreach (var other in RetailDiscs.All)
            {
                if (other == retail) continue;
                try { PlayStationDisc.Open(path, other.Catalog).Dispose(); }
                catch (InvalidDataException) { continue; }
                throw new InvalidDataException($"This is Wild Arms 2 disc {other.Number}. Choose it as disc {other.Number}, and disc {retail.Number} as disc {retail.Number}.");
            }
            throw;
        }
    }

    /// <summary>Empty when a complete installation is present; otherwise the player-facing reason it is not.</summary>
    public string Check()
    {
        if (!File.Exists(RecordPath)) return "Wild Arms 2 has not been installed from your discs yet.";
        JsonObject record;
        try { record = JsonNode.Parse(File.ReadAllText(RecordPath))!.AsObject(); }
        catch (System.Text.Json.JsonException) { return "The installation record is damaged. Install again from your discs."; }
        foreach (var retail in RetailDiscs.All)
        {
            if (record[retail.Folder]?["volume"]?.GetValue<string>() != retail.Catalog.VolumeIdentifier)
                return $"The installation is missing disc {retail.Number}. Install again from your discs.";
            foreach (string path in retail.Catalog.FileDigests.Keys)
                if (!File.Exists(Path.Combine(DiscPath(retail), path)))
                    return $"The installation is missing {path} from disc {retail.Number}. Install again from your discs.";
            foreach (string path in retail.Catalog.StreamDigests.Keys)
                if (!File.Exists(Path.Combine(DiscPath(retail), path)))
                    return $"The installation is missing {path} from disc {retail.Number}. Install again from your discs.";
        }
        return "";
    }
}
