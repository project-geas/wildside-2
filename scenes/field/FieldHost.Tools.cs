// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The leader's field tools, as far as built: the wand family (tools 6–8, Lilka's wand first). The tool button takes the
/// leader's current tool (<see cref="FieldCharacter.CurrentTool"/>) into the tool block
/// (<see cref="FieldWorld.FieldBlock78Word00"/>, +0x02); a wand fires a shot that flies until it meets a wall, leaves the
/// screen or strikes an object, whose program it starts with flag <see cref="ToolFlag"/> and var[11] = the tool (slot
/// 25's switch blocks test exactly that). Other tools do nothing yet.
/// </summary>
/// <remarks>
/// <para>Established from the executable's code (the user's allowed last resort): the tool button 0x8004D564 (only while
/// no tool is out, flag 971 is clear and field-mode bits 0x3000 are clear), the launch 0x80071DF4 (the leader's facing
/// made even, the shot at the leader's place 20 units up), the flight 0x8006BFCC (from its 8th frame the shot moves
/// 3/4 of a unit-circle step, 12 map units, along its facing a frame; the ground under it is probed 32 units deep —
/// tool 8 probes upwards — and ground above the shot, or none, ends it in a burst; outside the screen's −36..360 by
/// −36..260 it ends quietly) and the hit 0x80065DB8 (the shot inside an actor's box).</para>
/// <para><b>Not established.</b> The physical button of the executable's pad bit 0x40 (Square here); an object's box
/// (the executable reads the actor's box bytes, here an object's room model bounds, or 16 units each way); the
/// shot's sprites, burst effect and sounds (drawn here as a glowing head and a trail of six puffs 12 units apart, the
/// spacing of the executable's table at 0x800115CC); the leader's swing pose.</para>
/// </remarks>
public partial class FieldHost
{
    /// <summary>The flag a tool hit sets for the struck record's program (cleared again when an event starts).</summary>
    public const int ToolFlag = 963;
    /// <summary>The variable a tool hit sets to the tool.</summary>
    public const int ToolVariable = 11;
    public const int WandFirst = 6, WandLast = 8, ShotRealign = 7, ShotFlight = 8, ShotStep = 3072, ShotLift = 0x1400, ShotProbe = 32;
    private const int NoTool = 0xFF, ToolBlockedFlag = 971;

    /// <summary>The record the last tool shot struck, for the checks.</summary>
    public int? LastToolHit { get; private set; }
    /// <summary>How many objects shots have struck (for the checks).</summary>
    public int ToolHits { get; private set; }
    /// <summary>How and where the last shot ended (map units), for the checks.</summary>
    public string? LastShotEnd { get; private set; }

    /// <summary>The tool button (see the remarks).</summary>
    private void UseTool()
    {
        if (World.FieldBlock78Word04 != 0 || World.Flags[ToolBlockedFlag] != 0 || (World.FieldMode & 0x3000) != 0) return;
        int leader = World.PartyLeaders[World.Scenario];
        if (leader < 0 || leader >= World.Characters.Length) return;
        int tool = World.Characters[leader].CurrentTool;
        if (tool == NoTool) return;
        World.FieldBlock78Word00 = 1;
        World.FieldBlock78Word02 = (short)tool;
        if (tool is < WandFirst or > WandLast) { World.FieldBlock78Word00 = 0; return; }
        World.FieldBlock78Word04 = 1;
        World.FieldBlock78Word06 = 1;
        if (Movement.Facing % 2 == 1) Movement.Facing--;
        var shot = World.Shot;
        shot.Facing = Movement.Facing;
        shot.Frames = 0;
        PlaceShot();
        shot.State = 3;
    }

    private void PlaceShot()
    {
        var leader = World.Leader.Position;
        World.Shot.Position.Set(leader.X, leader.Y - ShotLift, leader.Z);
    }

    /// <summary>One game frame of the shot in flight (see the remarks).</summary>
    private void ToolFrame()
    {
        var shot = World.Shot;
        if (shot.State != 3 || World.FieldBlock78Word02 is < WandFirst or > WandLast) return;
        shot.Frames++;
        if (shot.Frames == ShotRealign) PlaceShot();
        if (shot.Frames < ShotFlight) return;
        int angle = shot.Facing << 8;
        var at = shot.Position;
        int x = at.X + (FieldOverlay.Sine(angle) * ShotStep >> 12), z = at.Z + (FieldOverlay.Cosine(angle) * ShotStep >> 12);
        int probe = World.FieldBlock78Word02 == WandLast ? -ShotProbe : ShotProbe;
        int? ground = _room.Room?.Collision?.Ground(x >> 8, at.Y >> 8, z >> 8, probe, out _, out _, objects: false);
        if (ground is not int floor || floor < at.Y >> 8) { EndShot($"wall: ground {ground?.ToString() ?? "none"} under ({x >> 8}, {at.Y >> 8}, {z >> 8})"); return; }
        at.X = x; at.Z = z;
        if (Struck() is var (record, actor))
        {
            LastToolHit = record; ToolHits++;
            World.Variables[ToolVariable] = World.FieldBlock78Word02;
            World.RequestEvent(Slot.Records[record].Entry, ToolFlag, actor, Slot.Records[record]);
            EndShot($"struck record {record}");
            return;
        }
        if (_camera.Project(at.X, at.Y, at.Z) is not { } screen || screen.X < -36 || screen.X >= 360 || screen.Y < -36 || screen.Y >= 260) { EndShot($"off screen at ({at.X >> 8}, {at.Y >> 8}, {at.Z >> 8})"); return; }
        DrawShot();
    }

    /// <summary>The object record the shot is inside, with its actor's table index.</summary>
    private (int Record, int Actor)? Struck()
    {
        var at = World.Shot.Position;
        for (int i = 0; i < World.Actors.Count; i++)
        {
            var actor = World.Actors[i];
            if (ReferenceEquals(actor, World.Leader) || actor.Id < 0 || actor.Id >= Slot.Records.Length) continue;
            var record = Slot.Records[actor.Id];
            if ((record.Kind & 0x80) == 0) continue;
            // The executable's test (0x80066F08): |dx| and |dz| within the half sizes, the point from the base up to the top.
            var (halfX, halfZ, height) = ObjectBox(actor, record);
            int dx = Math.Abs((at.X >> 8) - (actor.Position.X >> 8)), dz = Math.Abs((at.Z >> 8) - (actor.Position.Z >> 8));
            int dy = (actor.Position.Y >> 8) - (at.Y >> 8);
            if (dx <= halfX && dz <= halfZ && dy >= 0 && dy <= height) return (actor.Id, i);
        }
        return null;
    }

    /// <summary>An object's half sizes along x and z and its height: its actor's box bytes when set, else the bounds of
    /// the room model it shows (a door, slot 1's model 2, is 32 wide and 4 deep), else 16, 16 and 32.</summary>
    /// <remarks>With <paramref name="body"/> the model's bounds come first: an object's box bytes (its record shape,
    /// <see cref="RecordShape"/>) are what the executable tests contact and strikes against, and a door's is larger than
    /// the door (slot 1's field 32 puts Lilka inside door 48's box as she comes out of field 51).</remarks>
    private (int HalfX, int HalfZ, int Height) ObjectBox(FieldActor actor, EventRecord record, bool body = false)
    {
        if (actor.BoxSizeX != 0 && !body) return (actor.BoxSizeX >> 1, actor.BoxSizeZ >> 1, actor.BoxSizeY);
        int model = record.StateFlag >= 0 && World.Flags[record.StateFlag] != 0 ? record.AltModel : record.Model;
        if (World.RoomModels is { } models && model >= 0 && model < models.Count && models.Vertices(model) is { Length: > 0 } vertices)
        {
            int halfX = 0, halfZ = 0, top = 0;
            foreach (var v in vertices) { halfX = Math.Max(halfX, Math.Abs((int)v.X)); halfZ = Math.Max(halfZ, Math.Abs((int)v.Z)); top = Math.Max(top, -v.Y); }
            return (Math.Max(halfX, 2), Math.Max(halfZ, 2), Math.Max(top, 16));
        }
        return (16, 16, 32);
    }

    private void EndShot(string how)
    {
        LastShotEnd = how;
        World.Shot.State = 0;
        World.Shot.Frames = 0;
        World.FieldBlock78Word00 = 0; World.FieldBlock78Word04 = 0; World.FieldBlock78Word06 = 0;
    }

    /// <summary>
    /// The shown objects as solids of the room's collision (<see cref="RoomCollision.SetSolids"/>): each object actor
    /// whose record shows a model, its box (<see cref="ObjectBox"/>) from its base up. The leader stands on them and
    /// walks into them: Lilka starts the Millennium Puzzle on block 55 (top -304), as the footage shows her on a block.
    /// The executable's actor box handling in its ground query was not read; this is inferred from the data and footage.
    /// </summary>
    private void UpdateSolids()
    {
        if (_room.Room?.Collision is not { } collision || Slot == null) return;
        var solids = new System.Collections.Generic.List<RoomCollision.Solid>();
        foreach (var actor in World.Actors)
        {
            if (ReferenceEquals(actor, World.Leader) || actor.Id >= Slot.Records.Length || actor.Word1E == 0) continue;
            var record = Slot.Records[actor.Id];
            if ((record.Kind & 0x80) == 0 || record.HideFlag >= 0 && World.Flags[record.HideFlag] != 0) continue;
            // A world map place is walked into, not around (FieldHost.WorldMap.cs).
            if (record.IsPlace) continue;
            int model = record.StateFlag >= 0 && World.Flags[record.StateFlag] != 0 ? record.AltModel : record.Model;
            if (model < 0) continue;
            var (halfX, halfZ, height) = ObjectBox(actor, record, body: true);
            int baseY = actor.Position.Y >> 8;
            solids.Add(new RoomCollision.Solid(actor.Position.X >> 8, actor.Position.Z >> 8, halfX, halfZ, baseY, baseY - height));
        }
        collision.SetSolids(solids);
    }

    /// <summary>The shot's head and the trail behind it (see the remarks), as glowing puffs.</summary>
    private void DrawShot()
    {
        var shot = World.Shot;
        int angle = shot.Facing << 8;
        var colour = new ScreenColor(255, 160, 64);
        for (int i = 0; i < 7 && i <= shot.Frames - ShotFlight; i++)
        {
            int back = 12 * i * 256;
            int x = shot.Position.X - (FieldOverlay.Sine(angle) * back >> 12), z = shot.Position.Z - (FieldOverlay.Cosine(angle) * back >> 12);
            byte fade = (byte)(255 - 32 * i);
            World.Overlay.Draws.Add(new TaskDustPuff(x >> 8, shot.Position.Y >> 8, z >> 8, new ScreenColor(fade, (byte)(colour.Green * fade / 255), (byte)(colour.Blue * fade / 255)), i == 0 ? 0x10000 : 0xC000));
        }
    }
}
