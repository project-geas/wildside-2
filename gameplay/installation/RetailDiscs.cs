// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Text.Json;
using Wol.Engine.Install;

namespace Wol.Games.Wild2.Installation;

/// <summary>
/// Wild Arms 2's two retail US discs: the identity and per-file digests the shared engine's
/// <see cref="PlayStationDisc"/> verifies, so only genuine, unmodified retail discs can be installed.
/// </summary>
public static class RetailDiscs
{
    /// <summary>One retail disc: its number (1 or 2) and the catalog the engine verifies it against.</summary>
    public sealed record Disc(int Number, PlayStationDisc.Catalog Catalog)
    {
        /// <summary>The installation folder that keeps this disc's files byte for byte.</summary>
        public string Folder => "disc" + Number;
    }

    /// <summary>
    /// SHA-256 of every Form 1 file (<c>files</c>) and, for streamed XA/MDEC files, of bytes 16..2352 of each raw
    /// sector (<c>streams</c>), per disc (gameplay/installation/retail_digests.json).
    /// </summary>
    private sealed record DiscDigests(Dictionary<string, string> Files, Dictionary<string, string> Streams);

    private static readonly Dictionary<string, DiscDigests> Digests = LoadDigests();

    private static Dictionary<string, DiscDigests> LoadDigests()
    {
        using var source = typeof(RetailDiscs).Assembly.GetManifestResourceStream("Wol.Games.Wild2.Installation.RetailDigests")
            ?? throw new InvalidOperationException("The retail digest catalog is missing.");
        var digests = JsonSerializer.Deserialize<Dictionary<string, DiscDigests>>(source, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (digests is not { Count: 2 } || !digests.ContainsKey("1") || !digests.ContainsKey("2"))
            throw new InvalidOperationException("The retail digest catalog is incomplete.");
        return digests;
    }

    private static Disc Make(int number, string volume, string boot) => new(number, new PlayStationDisc.Catalog(
        $"Wild Arms 2 (US, disc {number})", volume, boot, Digests[number.ToString()].Files, Digests[number.ToString()].Streams));

    public static readonly Disc First = Make(1, "WILDARMS2", "BOOT = cdrom:\\SCUS_944.84;1");
    public static readonly Disc Second = Make(2, "WILDARMS2", "BOOT = cdrom:\\SCUS_944.98;1");

    public static readonly IReadOnlyList<Disc> All = new[] { First, Second };
}
