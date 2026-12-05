// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// One saved game: where the player was (the event slot, the field, the leader's place in 1/256 map units and facing),
/// what the Save screen shows of it (the leader, its name and level, the play time), whether loading it goes to CHARACTER
/// SELECT, and the world's kept state (<see cref="FieldWorld.WriteSaved"/>).
/// </summary>
public sealed record SavedGame(int Slot, int Field, int X, int Y, int Z, int Facing, int Leader, string Name, int Level, long PlayFrames, bool ResumeAtSelect, byte[] World)
{
    /// <summary>A saved game of <paramref name="world"/> at the given place.</summary>
    public static SavedGame Of(FieldWorld world, int slot, int field, bool resumeAtSelect = false)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream)) world.WriteSaved(writer);
        var at = world.Leader.Position;
        int leader = world.PartyLeaders[world.Scenario];
        int level = leader >= 0 && leader < world.Characters.Length ? world.Characters[leader].Level + 1 : 1;
        int facing = world.Leader.Facing.Kind == ActorFacingKind.Direction ? world.Leader.Facing.Direction : -1;
        string name = leader >= 0 && leader < world.CharacterNames.Length ? FieldWorld.NameText(world.CharacterNames[leader]) : "";
        return new SavedGame(slot, field, at.X, at.Y, at.Z, facing, leader, name, level, world.PlayFrames, resumeAtSelect, stream.ToArray());
    }

    /// <summary>Puts the saved state into <paramref name="world"/>, the leader where it stood.</summary>
    public void Restore(FieldWorld world)
    {
        using (var reader = new BinaryReader(new MemoryStream(World))) world.ReadSaved(reader);
        world.Leader.Position.Set(X, Y, Z);
        world.Leader.Facing = Facing >= 0 ? new ActorFacing(ActorFacingKind.Direction, Facing) : ActorFacing.Clear;
    }
}

/// <summary>
/// The MEMORY CARD in slot 1: fifteen blocks, each a file of the game's own in <see cref="Directory"/>, holding one
/// saved game or nothing. Slot 2 has no card (the Save screen shows it as not inserted, as the footage's does).
/// </summary>
public sealed class MemoryCard(string directory)
{
    public const int Blocks = 15;
    private const uint Magic = 0x32415757;  // "WWA2"
    private const int Version = 11;

    public string Directory { get; } = directory;

    /// <summary>The card in slot 1: user://memory-card/slot1, or the directory <c>--memory-card=DIR</c> names.</summary>
    public static MemoryCard InSlot1()
    {
        foreach (string argument in Godot.OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--memory-card=", StringComparison.Ordinal)) return new MemoryCard(argument["--memory-card=".Length..]);
        return new MemoryCard(Godot.ProjectSettings.GlobalizePath("user://memory-card/slot1"));
    }

    private string BlockFile(int block) => (uint)block < Blocks ? Path.Combine(Directory, $"block{block + 1:D2}.sav")
        : throw new ArgumentOutOfRangeException(nameof(block));

    /// <summary>The saved game in <paramref name="block"/>, or null when the block is empty or not one of this game's.</summary>
    public SavedGame? Read(int block)
    {
        string file = BlockFile(block);
        if (!File.Exists(file)) return null;
        try
        {
            using var reader = new BinaryReader(File.OpenRead(file));
            if (reader.ReadUInt32() != Magic || reader.ReadInt32() != Version) return null;
            int slot = reader.ReadInt32(), field = reader.ReadInt32(), x = reader.ReadInt32(), y = reader.ReadInt32(), z = reader.ReadInt32();
            int facing = reader.ReadInt32(), leader = reader.ReadInt32();
            string name = reader.ReadString();
            int level = reader.ReadInt32();
            long play = reader.ReadInt64();
            bool select = reader.ReadBoolean();
            var world = reader.ReadBytes(reader.ReadInt32());
            return new SavedGame(slot, field, x, y, z, facing, leader, name, level, play, select, world);
        }
        catch (Exception exception) when (exception is IOException or EndOfStreamException) { return null; }
    }

    /// <summary>Writes <paramref name="game"/> to <paramref name="block"/> (through a new file, so a failed write leaves the old one).</summary>
    public void Write(int block, SavedGame game)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string file = BlockFile(block), written = file + ".new";
        using (var writer = new BinaryWriter(File.Create(written)))
        {
            writer.Write(Magic); writer.Write(Version);
            foreach (int value in (ReadOnlySpan<int>)[game.Slot, game.Field, game.X, game.Y, game.Z, game.Facing, game.Leader]) writer.Write(value);
            writer.Write(game.Name);
            writer.Write(game.Level);
            writer.Write(game.PlayFrames);
            writer.Write(game.ResumeAtSelect);
            writer.Write(game.World.Length);
            writer.Write(game.World);
        }
        File.Move(written, file, overwrite: true);
    }

    /// <summary>Deletes the saved game in <paramref name="block"/> if one exists.</summary>
    public void Delete(int block)
    {
        string file = BlockFile(block);
        if (File.Exists(file)) File.Delete(file);
    }
}
