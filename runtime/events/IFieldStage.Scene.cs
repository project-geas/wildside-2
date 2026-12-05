// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Engine.Flow;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Opcode 0x1F: <paramref name="Actor"/> starts the guided move to the field point (X, Y, Z) that 0x0E -16 waits for
/// (<see cref="IFieldStage.WaitForGuidedMove"/>). An axis can keep the actor's own coordinate or take the leader's.
/// </summary>
public readonly record struct GuidedMove(EventActor Actor, ActorCoordinate X, ActorCoordinate Y, ActorCoordinate Z);

/// <summary>
/// Opcode 0x1E at STGEVT slot <paramref name="Slot"/> +<paramref name="Offset"/>: a battle on stage
/// <paramref name="Stage"/> (the battle setup's +0x08, where a random encounter puts its room's stage) with enemy formation
/// <paramref name="Formation"/> (<see cref="Battle.FormationTable"/>). <paramref name="Mode"/> (0 or 1, the setup's
/// +0x0A) is not established. No battle system exists yet: the field host stops the field there
/// (<see cref="IFieldStage.RequestBattle"/>).
/// </summary>
public readonly record struct BattleRequest(int Stage, int Formation, int Mode, int Slot, int Offset);

/// <summary>
/// Opcode 0x16: a game screen that takes over from the field (var[0] = <paramref name="Kind"/>, var[1..3] = its
/// parameters). Established kinds: <see cref="SpellGuild"/>, <see cref="MemoryService"/>; the rest are named by number.
/// </summary>
public readonly record struct SystemScreen(int Kind, int First, int Second, int Third)
{
    /// <summary>"Pick the level of spell to create" leads to it; var[2] is the chosen level (slot 1 +0x15AB).</summary>
    public const int SpellGuild = 3;
    /// <summary>The Memory Service's "Save my game." (slot 1 +0x16B7).</summary>
    public const int MemoryService = 7;
    /// <summary>The item shop (<c>Wol.Games.Wild2.Field.ItemShop</c>): <see cref="First"/> the script address of its lines,
    /// <see cref="Third"/> that of its goods. Kind 1 is the ARM Upgrade Shop and 2 the Personal Skill Shop (slot 1's
    /// entries 59 and 53, called with those shops' lines).</summary>
    public const int ItemShop = 4, ArmUpgradeShop = 1, PersonalSkillShop = 2;
    /// <summary>The Monster Album screen (UTIL.OVR module 8).</summary>
    public const int Album = 8;
    /// <summary>Not a screen: the request <see cref="IFieldStage.RequestChapterSave"/> (see opcode 0x16).</summary>
    public const int ChapterSave = 9;
    /// <summary>The Communicator call screen (UTIL.OVR module 10).</summary>
    public const int Communicator = 10;
    /// <summary>FMV movie playback (UTIL.OVR module 11, 0x8017a2a0): plays movie <c>var[52]</c> (0–5: WA2OP1..WA2ED2).</summary>
    public const int Movie = 11;
}

/// <summary>How opcode 0x20 uses a map marker.</summary>
public enum FieldMarkerUse : byte
{
    /// <summary>Sets the field's point request to the marker's position with the value var[20].</summary>
    Point,
    /// <summary>Sets the field's point request to the player's own position with the value 32.</summary>
    PlayerPoint,
    /// <summary>Moves the camera's focus to the marker's position.</summary>
    Camera,
}

/// <summary>Opcode 0x20: marker <paramref name="Marker"/> of the room's marker table (resource 203) used as <paramref name="Use"/> says.</summary>
public readonly record struct FieldMarker(int Marker, FieldMarkerUse Use, int Value);

/// <summary>Opcode 0x23: the animation rate of scene object <paramref name="Object"/> (0x800 in every retail use).</summary>
public readonly record struct SceneObjectRate(int Object, int Rate);

/// <summary>
/// Opcode 0x24: scene object <paramref name="Object"/> plays clip <paramref name="Clip"/>, from its own clips or, when
/// <paramref name="Shared"/>, from the shared animation set opcode 0x25 loaded; <paramref name="Repeat"/> is the
/// player's repeat setting (0 or 1). 0x0E -19 waits for it (<see cref="IFieldStage.WaitForSceneObject"/>).
/// </summary>
public readonly record struct SceneObjectAnimation(int Object, int Clip, bool Shared, int Repeat);

/// <summary>
/// Opcode 0x29: world object <paramref name="Index"/> (0..2) is shown at (X, Y, Z) facing
/// <paramref name="Heading"/> × 256 (4096 per turn), or hidden. An axis can keep its value or take the leader's;
/// a heading of <see cref="KeepHeading"/> keeps the heading.
/// </summary>
public readonly record struct WorldObject(int Index, bool Shown, ActorCoordinate X, ActorCoordinate Y, ActorCoordinate Z, int Heading)
{
    public const int KeepHeading = -1;
}

/// <summary>Field scene control: actors, rooms, game screens and modes, markers, scene objects and world objects.</summary>
public partial interface IFieldStage
{
    /// <summary>0x17 / 0x18: shows <paramref name="actor"/> (adding it to the field when no actor has its id) or hides it.</summary>
    void ShowActor(EventActor actor, bool shown);
    void StartGuidedMove(in GuidedMove move);
    /// <summary>0x1E: a battle is requested (<see cref="BattleRequest"/>); the field stops until a battle system serves it.</summary>
    void RequestBattle(in BattleRequest request);
    /// <summary>Opens <paramref name="screen"/> and completes <paramref name="receipt"/> when it closes and the field resumes.</summary>
    void OpenSystemScreen(in SystemScreen screen, in PresentationReceipt receipt);
    /// <summary>Requests the save screen that ends a chapter; the field leaves when it is served.</summary>
    void RequestChapterSave();
    /// <summary>Requests game mode <paramref name="mode"/> (for example 1000, the title screen); the field leaves.</summary>
    void RequestGameMode(int mode);
    /// <summary>The story switches to scenario <paramref name="scenario"/> (<see cref="FieldWorld.Scenario"/>).</summary>
    void SwitchScenario(int scenario);
    void UseMarker(in FieldMarker marker);
    void SetSceneObjectRate(in SceneObjectRate rate);
    void PlaySceneObjectAnimation(in SceneObjectAnimation animation);
    /// <summary>
    /// 0x25: requests shared animation set <paramref name="set"/> (game resource 1255 + set) for opcode 0x24; 0x0E -20
    /// waits for it (<see cref="IFieldStage.WaitForRequestedResource"/>).
    /// </summary>
    void RequestSharedAnimations(int set);
    void PlaceWorldObject(in WorldObject placement);
}
