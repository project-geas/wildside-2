// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// A battle that stopped the field: a scripted one (opcode 0x1E, <see cref="Scripted"/>) or a random encounter
/// (<see cref="Random"/>), in field <see cref="Field"/>, with its formation decoded. <see cref="Description"/> says all of
/// it in one line.
/// </summary>
public sealed record FieldBattle(BattleRequest? Scripted, EncounterBattle? Random, int Field, int Stage, EnemyFormation Formation, string Description);

/// <summary>
/// Battles on the field: opcode 0x1E and the random encounters (<see cref="EncounterState"/>). A battle stops the field
/// while it is fought: <see cref="Battle"/> is set, the field no longer steps and <c>FIELD_BATTLE</c> is printed with the
/// slot, the offset, the field, the stage, the formation and its enemies; <see cref="EndBattle"/> lets it go on.
/// </summary>
/// <remarks>
/// <para><b>Random encounters.</b> Once a game frame, after the player's control: the leader's step under control (the
/// executable's step bit) and its dash feed <see cref="EncounterState.Frame"/> with the room's record
/// (<see cref="EncounterTable.RecordFor"/>), the party and the game's rand() (<see cref="FieldWorld.NextRandom"/>). Retail
/// only counts while its encounter switch (bit 31 of 0x800F5FA4) is on: the room load turns it on unless game flag 1107
/// is set (<see cref="FieldWorld.EncountersOffFlag"/>), and the event handlers turn it off while scripts run; here the
/// count follows the player's control, which no event holds. While the "!" shows, the player has no control: the
/// footage's leader stops on the spot (528.9 s).</para>
/// <para>rand() is the game's one generator (<see cref="FieldWorld.NextRandom"/>), not the retail sequence: which
/// check hits differs from the footage's (its first "!" is at 528.9 s, after the fall into field 13; the route through
/// fields 12 and 16 before it has no hit there either).</para>
/// </remarks>
public partial class FieldHost
{
    /// <summary>The battle that stopped the field, or null.</summary>
    public FieldBattle? Battle { get; private set; }

    /// <summary>Raised when a battle stops the field (after <see cref="Battle"/> is set).</summary>
    public event Action<FieldBattle>? BattleStarted;

    /// <summary>Game flag 1107 was set when the room loaded: its encounters stay off.</summary>
    private bool _encountersOff;
    /// <summary>The leader stepped under the player's control this game frame (the executable's step bit 0x20000).</summary>
    private bool _stepped;

    /// <summary>Opcode 0x1E: the battle stops the field.</summary>
    public void RequestBattle(in BattleRequest request)
    {
        BattleRequested?.Invoke(request);
        var formation = Content.Formations[request.Formation];
        Stop(new FieldBattle(request, null, _room.Room?.Index ?? -1, request.Stage, formation,
            $"scripted battle (opcode 0x1E at STGEVT slot {request.Slot} +0x{request.Offset:X5}) in field {_room.Room?.Index ?? -1}: stage {request.Stage}, " +
            $"{Describe(formation)}, mode {request.Mode}"));
    }

    private bool _cancelWasHeld;
    /// <summary>A Cancel press handed in by a check (the pad's own is read each frame).</summary>
    public bool CancelPressed { get; set; }
    /// <summary>The sound a cancelled encounter plays (0x80075758: 0x10002A).</summary>
    public const int EncounterCancelSound = 0x2A;

    /// <summary>The room's encounter record now (null when the room has none).</summary>
    private EncounterRecord? EncounterRecord => _room.Room?.Encounters.RecordFor(World.SecondEncounterRecord);

    /// <summary>A room was entered: its record sets the chance when none is set, and flag 1107 keeps its encounters off.</summary>
    private void EnterEncounterRoom()
    {
        _encountersOff = World.Flags[FieldWorld.EncountersOffFlag] != 0;
        World.Encounters.EnterRoom(EncounterRecord);
    }

    /// <summary>One game frame of the random encounters (see the remarks).</summary>
    private void EncounterFrame()
    {
        var encounters = World.Encounters;
        bool stepped = _stepped && !_encountersOff;
        _stepped = false;
        // The Cancel button's press this game frame (the circle), for a cancellable sign; always track edge state.
        bool held = Input.IsActionPressed("ps_circle") || CancelPressed, pressed = held && !_cancelWasHeld;
        _cancelWasHeld = Input.IsActionPressed("ps_circle"); CancelPressed = false;
        if (encounters.Sign == EncounterSign.None && !stepped) return;
        var record = EncounterRecord;
        var step = encounters.Frame(record, number => Content.Formations[number], World.EncounterParty(), stepped, Movement.Dashing,
            World.LeaderState.Air != 0, World.FieldState54 != 0, () => World.NextRandom(EncounterState.RandomRange),
            pressed, World.Settings[FieldWorld.EncounterSetting] != 0);
        if (step == EncounterStep.Cancelled)
        {
            PlaySound(EncounterCancelSound, LeaderEffectOptions);
            HasControl = true;
            GD.Print($"FIELD_ENCOUNTER: field {_room.Room?.Index} frame {Frames}: the white \"!\" ends without a battle");
            return;
        }
        if (step == EncounterStep.SignShown)
        {
            Movement.Stop();
            HasControl = false;
            GD.Print($"FIELD_ENCOUNTER: field {_room.Room?.Index} frame {Frames}: check {encounters.Checks} hit; " +
                $"{(encounters.Sign == EncounterSign.Forced ? "red (forced)" : "white (cancellable)")} \"!\" for formation {encounters.Pending?.Formation.Number}");
        }
        if (step != EncounterStep.Battle || encounters.Pending is not { } battle) return;
        // The encounter's battle start (0x80075030..0x8007504C): the battle's sounds are image 0's effects with the
        // field's music bank, and its music command 1.
        World.BattleEffectsImage = 0; World.BattleMusicImage = -1;
        World.Variables[FieldWorld.BattleLoadMusicVariable] = 0; World.Variables[FieldWorld.BattleMusicVariable] = 1;
        string sign = battle.Sign == EncounterSign.Forced
            ? "red \"!\" (forced), 2 game frames"
            : $"white \"!\" (cancellable), {EncounterState.CancelFrames} game frames";
        Stop(new FieldBattle(null, battle, _room.Room?.Index ?? -1, battle.Stage, battle.Formation,
            $"random encounter in field {_room.Room?.Index} (stage {battle.Stage}, check {encounters.Checks}, {encounters.Hits} hit): " +
            $"group {battle.Group} slot {battle.Slot}, {Describe(battle.Formation)}; {sign}"));
    }

    private void Stop(FieldBattle battle)
    {
        if (Battle != null) return;
        Battle = battle;
        Movement.Stop();
        HasControl = false;
        GD.Print($"FIELD_BATTLE: slot {Slot?.Index} frame {Frames}: {battle.Description}.");
        BattleStarted?.Invoke(battle);
    }

    /// <summary>
    /// The battle is over. The executable's after-battle step (0x80055098, read as the user's allowed last resort)
    /// clears the battle flags (<see cref="BattleFlags"/>) and the battle parameters (<see cref="FieldWorld.BattleEffectsImage"/>
    /// = 0, <see cref="FieldWorld.BattleMusicImage"/> = -1), and reads the current scenario's progress words
    /// (<see cref="FieldWorld.ScenarioProgress"/>), clearing bit 15 of each: with bit 15 of the first word it chooses
    /// the room load that starts afresh from them (its reload bits 0x0F, bit 2 of which the room load, 0x80075790, takes
    /// as "from the progress words"), so the game goes on in slot <c>first</c>, field <c>second</c>, and the stopped
    /// script is gone. Otherwise the field goes on where it stopped: a scripted battle's script carries on after its
    /// opcode 0x1E, and after a random encounter the player has control again (the encounter state already counts
    /// from the after-battle threshold).
    /// </summary>
    /// <remarks>Data: slot 72 marks (0x8000 | 70, 253) before Kalivos, and the footage goes from the battle's result
    /// straight to slot 70's explosion (longplay 26:56), which slot 70's field entry plays when flag 115 is set (slot 72
    /// sets it before the battle); slot 24 marks (24, 0x8000 | 70) before Gremalkin, and its script goes on after the
    /// battle with the posse leader's scene, as the footage does.</remarks>
    public void EndBattle()
    {
        if (Battle is null) return;
        GD.Print($"FIELD_BATTLE_END: slot {Slot?.Index} frame {Frames}: {Battle.Description}.");
        if (Battle.Random != null) World.Encounters.EndBattle();
        Battle = null;
        foreach (int flag in BattleFlags) World.Flags[flag] = 0;
        World.BattleEffectsImage = 0; World.BattleMusicImage = -1;
        var progress = World.ScenarioProgress[World.Scenario];
        progress.Second &= 0x7FFF;
        if ((progress.First & 0x8000) == 0) return;
        progress.First &= 0x7FFF;
        int slot = progress.First, field = progress.Second;
        GD.Print($"FIELD_BATTLE_RESTART: slot {slot}, field {field}");
        Enter(EventSlot.Read(new RetailInstallation(Content.GlobalRoot), slot), field);
    }

    /// <summary>The flags the after-battle step clears (0x3F3, 0x3FB..0x3FE): scripts set them around their battles.</summary>
    private static readonly int[] BattleFlags = [1011, 1019, 1020, 1021, 1022];

    /// <summary>"formation n (level l): c × name (unit u), …".</summary>
    private string Describe(EnemyFormation formation) =>
        $"formation {formation.Number} (level {formation.Level}): " +
        string.Join(", ", formation.Enemies.Select(enemy => $"{enemy.Count} × {Content.EnemyName(enemy.Unit)} (unit {enemy.Unit})"));

    private RetailContent Content => GetNode<RetailContent>("/root/RetailContent");
}
