// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using Wol.Games.Wild2.Battle;
using Godot;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Runtime.Field;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The field as the game runs it: the <see cref="FieldHost"/> with its seams plugged in (the room view, the camera rig,
/// the actor layer and the field's sound, <see cref="FieldSound"/> on the game's own driver, <see cref="SoundDriver"/>) and the game screens the scripts open over it (opcode 0x16: the name entry). The title
/// sequence hands a new game over to it with <see cref="Begin"/>.
/// </summary>
public partial class FieldScene : Control
{
    private RetailContent _content = null!;
    private WindowArt _art = null!;

    public FieldHost Host { get; private set; } = null!;
    public FieldRoomView Room { get; private set; } = null!;
    public FieldCameraRig Camera { get; private set; } = null!;
    public FieldActors Actors { get; private set; } = null!;
    public NameEntryScreen NameEntry { get; private set; } = null!;
    /// <summary>The Save screen (opcode 0x16, screen 7): the start menu's window in its Save form.</summary>
    public Wol.Games.Wild2.Scenes.Title.StartMenu SaveScreen { get; private set; } = null!;
    /// <summary>CHARACTER SELECT after a prologue's chapter end, offering the prologues not played yet.</summary>
    public Wol.Games.Wild2.Scenes.Title.CharacterSelect Select { get; private set; } = null!;
    /// <summary>WILDARM2.EXE's sound driver, started as the game starts it at boot; it streams its own output.</summary>
    public SoundDriver Driver { get; private set; } = null!;
    public FieldSound Sound { get; private set; } = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _content = GetNode<RetailContent>("/root/RetailContent");
        _art = new WindowArt(_content.Title, _content.MenuSkin);
        Host = new FieldHost();
        AddChild(Host);
        Room = new FieldRoomView { Content = _content };
        Host.Stage.AddChild(Room);
        Camera = new FieldCameraRig();
        // The field draws its 3D picture on 224 of the screen's 240 lines and stretches it to the screen, as the
        // executable's GTE screen offset (160, 120) says: the picture's centre line is 112, eight lines down the
        // screen (see FieldCameraRig's remarks, and the footage of the field's rooms).
        Camera.PictureLines = FieldCameraRig.FieldPictureLines;
        Host.Stage.AddChild(Camera);
        Camera.Current = true;
        Actors = new FieldActors { RoomDepth = Room.Depth };
        Actors.RoomPicture = () => (Host.ViewOrigin, Host.ViewSize);
        Host.ActorLayer.AddChild(Actors);
        NameEntry = new NameEntryScreen();
        Host.Windows.AddChild(NameEntry);
        Driver = new SoundDriver { Name = "Sound" };
        AddChild(Driver);
        Driver.Boot(_content.Executable);
        Sound = new FieldSound(Driver, _content.StageMap, _content.ResidentSound) { StreamFile = _content.StreamFile };
        NameEntry.Sound = Sound;
        Host.Attach(Room, Actors, Camera, Sound);
        SaveScreen = new Wol.Games.Wild2.Scenes.Title.StartMenu { Visible = false, PlaySound = effect => Sound.PlaySound(effect, 0) };
        SaveScreen.Setup(_content.Title, _content.MenuSkin, _content.MenuText, "");
        Host.Windows.AddChild(SaveScreen);
        SaveScreen.Closed += Host.CloseSystemScreen;
        SaveScreen.Card = _card;
        SaveScreen.GameToSave = () => SavedGame.Of(Host.World, Host.Slot.Index, Room.Room?.Index ?? 0);
        SaveScreen.Pictures = _content.SystemPictures;
        SaveScreen.Saved += block => _savedBlock = block;
        Menu = new FieldMenu { Visible = false, Name = "Menu", Sound = Sound };
        Menu.Setup(_art, _content.MenuWords, _content.ItemStats, _content.ItemNames, _content.ItemIcon, _content.Growth);
        Menu.ControllerDefaults = _content.ControllerDefaults;
        Menu.Pictures = _content.SystemPictures;
        Menu.Monsters = _content.EnemyNames;
        Menu.PersonalSkills = _content.PersonalSkills;
        Menu.Arms = _content.Arms;
        Menu.Spells = _content.Spells;
        Menu.Actions = _content.BattleActions;
        Menu.UseItemOnSpot = Host.UseItemOnSpot;
        Host.Windows.AddChild(Menu);
        Menu.Closed += () =>
        {
            if (_albumSystemScreen) { _albumSystemScreen = false; Host.CloseSystemScreen(); return; }
            Host.ControlEnabled = true;
        };
        Menu.CallRequested += () =>
        {
            while (Menu.At != FieldMenu.Stage.Closed) Menu.Back();
            Host.StartCall();
        };
        Screensaver = new ScreensaverView { Name = "Screensaver" };
        var saverLayer = new CanvasLayer { Layer = 100 };
        AddChild(saverLayer);
        saverLayer.AddChild(Screensaver);
        LoadScreen = new Wol.Games.Wild2.Scenes.Title.StartMenu { Visible = false, Name = "Load", PlaySound = effect => Sound.PlaySound(effect, 0) };
        LoadScreen.Setup(_content.Title, _content.MenuSkin, _content.MenuText, "");
        Host.Windows.AddChild(LoadScreen);
        LoadScreen.Card = _card;
        LoadScreen.Pictures = _content.SystemPictures;
        Menu.LoadChosen += () => LoadScreen.Open(Wol.Games.Wild2.Scenes.Title.StartMenu.Form.Load);
        LoadScreen.Closed += Menu.QueueRedraw;
        LoadScreen.LoadChosen += game => { LoadScreen.Visible = false; Menu.Close(); Resume(game); };
        Shop = new ShopScreen { Visible = false, Name = "Shop", Sound = Sound };
        Shop.Setup(_art, _content.MenuWords, _content.MenuText, _content.ItemStats, _content.ItemNames, _content.ItemIcon);
        Host.Windows.AddChild(Shop);
        Shop.Closed += Host.CloseSystemScreen;
        ArmShop = new ArmShopScreen { Visible = false, Name = "ArmShop", Sound = Sound };
        ArmShop.Setup(_art, _content.MenuWords, _content.MenuText, _content.Arms);
        Host.Windows.AddChild(ArmShop);
        ArmShop.Closed += Host.CloseSystemScreen;
        SkillShop = new SkillShopScreen { Visible = false, Name = "SkillShop", Sound = Sound };
        SkillShop.Setup(_art, _content.MenuWords, _content.MenuText, _content.PersonalSkills);
        Host.Windows.AddChild(SkillShop);
        SkillShop.Closed += Host.CloseSystemScreen;
        SpellGuild = new SpellGuildScreen { Visible = false, Name = "SpellGuild", Sound = Sound };
        SpellGuild.Setup(_art, _content.Spells, _content.MenuText);
        Host.Windows.AddChild(SpellGuild);
        SpellGuild.Closed += Host.CloseSystemScreen;
        var toolToast = new ToolToast(_art) { Name = "ToolToast" };
        Host.Windows.AddChild(toolToast);
        Host.ToolChanged += (character, tool) =>
        {
            string label = tool >= 0 ? _content.ItemNames.Tool(tool) : FieldWorld.NameText(Host.World.CharacterNames[character]);
            toolToast.Show(tool >= 0 ? _content.ToolIcon(tool) : null, label);
        };
        Host.Framed += () => { SaveScreen.Tick(); LoadScreen.Tick(); toolToast.Tick(); if (Host.HasControl) _savedBlock = null; };
        Select = new Wol.Games.Wild2.Scenes.Title.CharacterSelect { Visible = false, PlaySound = effect => Sound.PlaySound(effect, 0) };
        Select.Setup(_content.CharacterSelect);
        Host.Windows.AddChild(Select);
        Select.Chosen += BeginNextPrologue;
        Host.ChapterSaveRequested += EndChapter;
        Host.GameModeRequested += HandleGameMode;
        Host.SystemScreenOpened += OpenScreen;
        Host.BattleStarted += OpenBattle;
        NameEntry.Closed += CloseNameEntry;
        Host.Framed += NameEntry.Frame;
    }

    /// <summary>
    /// Starts a new game on the prologue CHARACTER SELECT chose: the world begins the prologue
    /// (<see cref="FieldWorld.BeginPrologue"/>) with the retail default names, and the host loads the prologue's slot.
    /// </summary>
    public void Begin(PrologueStart start)
    {
        var world = new FieldWorld();
        world.BeginNewGame(_content.NewGame, _content.Growth, _content.ItemStats, _content.Arms);
        world.BeginPrologue(start);
        world.ResetNames(_content.DefaultNames);
        world.ItemNames = _content.ItemNames;
        Host.Load(EventSlot.Read(new RetailInstallation(_content.GlobalRoot), start.Slot), world, _art, start.Field);
    }

    private readonly MemoryCard _card = MemoryCard.InSlot1();

    /// <summary>The block the Save screen last wrote, until the player has control again (see <see cref="EndChapter"/>).</summary>
    private int? _savedBlock;

    /// <summary>
    /// Goes on with a saved game (the start menu's Load): a new game's world takes the saved state
    /// (<see cref="SavedGame.Restore"/>) and the host loads the saved slot and field with the leader where it stood, the
    /// slot's init running as on any start. A game saved just before a prologue's chapter end goes on at CHARACTER
    /// SELECT on the prologues left (see <see cref="EndChapter"/>).
    /// </summary>
    public void Resume(SavedGame game)
    {
        var world = new FieldWorld();
        world.BeginNewGame(_content.NewGame, _content.Growth, _content.ItemStats, _content.Arms);
        world.ResetNames(_content.DefaultNames);
        game.Restore(world);
        world.ItemNames = _content.ItemNames;
        GD.Print($"FIELD_RESUME: slot {game.Slot} field {game.Field} at ({game.X >> 8}, {game.Y >> 8}, {game.Z >> 8}){(game.ResumeAtSelect ? ", at CHARACTER SELECT" : "")}");
        if (game.ResumeAtSelect)
        {
            _resumed = world;
            Select.Open(PrologueStart.Remaining(_content.Prologues, flag => world.Flags[flag] != 0));
            return;
        }
        Host.Load(EventSlot.Read(new RetailInstallation(_content.GlobalRoot), game.Slot), world, _art, game.Field);
    }

    /// <summary>A resumed world waiting at CHARACTER SELECT for its next prologue (the host has loaded nothing yet).</summary>
    private FieldWorld? _resumed;

    /// <summary>The battle screen while a battle shows, null otherwise.</summary>
    public Wol.Games.Wild2.Scenes.Battle.BattleScreen? Battle { get; private set; }

    /// <summary>
    /// A battle stopped the field: the battle screen takes the screen with the current scenario's party (each member's
    /// character record and name; battle unit ids 0–11 are the characters by number; the leader when the party is empty)
    /// against the formation's enemies, each counted as often as the formation holds it. Only a random encounter can be
    /// fled (whether a scripted battle's mode allows it is not established). When it is over (<see cref="EndBattle"/>)
    /// the field goes on.
    /// </summary>
    private void OpenBattle(FieldBattle battle)
    {
        var world = Host.World;
        // Continue's snapshot (the battle's start, 0x8009B568, read as the user's allowed last resort): unless flag 983 is
        // set, the game state as the battle begins is kept and no Continue has been chosen; with it set (the battle fought
        // again after a Continue) as many Gimel Coins are taken as Continues have been chosen since that snapshot.
        if (world.Flags[ContinueFlag] == 0)
        {
            using var stream = new System.IO.MemoryStream();
            using (var writer = new System.IO.BinaryWriter(stream)) world.WriteSaved(writer);
            _beforeBattle = stream.ToArray();
            _continues = 0;
        }
        else for (int i = 0; i < _continues; i++) world.RemoveItem(BattleState.GimelCoin);
        _battleRequest = battle;
        var members = new List<int>();
        // The forward rank fights (Form's ranks; the battle's loader copies three records, 0x800B5424).
        for (int i = 0; i < FieldWorld.RankSize; i++)
            if (world.PartyMembers[world.Scenario * FieldWorld.PartySize + i] is var member and >= 0) members.Add(member);
        if (members.Count == 0) members.Add(world.PartyLeaders[world.Scenario]);
        var party = members.Select(member => new Combatant
        {
            Side = BattleSide.Party, Record = world.Characters[member], Name = FieldWorld.NameText(world.CharacterNames[member]),
            Unit = member, Character = member,
            Elements = BattleElements.FromEquipment(world.Characters[member], _content.ItemStats),
            Spells = MemberSpells(world, member),
            Arms = Arms(world, member),
        });
        var enemies = new List<BattleUnit>();
        foreach (var (unit, count) in battle.Formation.Enemies)
            for (int i = 0; i < count; i++) enemies.Add(BattleUnit.Decode(_content.Battle, unit));
        var state = new BattleState(party, enemies, _content.BattleActions, _content.Executable, canFlee: battle.Random != null, world.ItemCounts, _content.ItemStats)
        {
            Auto = world.Settings[FieldWorld.AutoSetting] != 0,
            Skills = _content.PersonalSkills,
            Layout = battle.Formation.Layout,
            CameraPreset = battle.Formation.Low,
            PartyGella = world.Gella,
        };
        // The battle's sounds (BATLSND images G+0x0E and G+0x0C) and its music command.
        Sound.EnterBattle(_content.BattleSound.Image(world.BattleEffectsImage),
            world.BattleMusicImage >= 0 ? _content.BattleSound.Image(world.BattleMusicImage) : null);
        int loadMusic = world.Variables[FieldWorld.BattleLoadMusicVariable];
        Sound.PlayBattleMusic((loadMusic & 0x040000) != 0 ? loadMusic : world.Variables[FieldWorld.BattleMusicVariable]);
        var shatterImage = DisplayServer.GetName() != "headless" ? GetViewport().GetTexture()?.GetImage() : null;
        Battle = new Wol.Games.Wild2.Scenes.Battle.BattleScreen { Name = "Battle", Sound = Sound, World = world };
        AddChild(Battle);
        Battle.Finished += EndBattle;
        Battle.Begin(_content, battle.Stage, state, () => world.NextRandom(0x8000));
        if (shatterImage is { } snap && !snap.IsEmpty()) AddChild(new BattleShatter(snap, Battle));
    }

    /// <summary>
    /// Character <paramref name="member"/>'s Original Powers for battle: Lilka's bound Crest spells (0..31), Tim's
    /// equipped Medium spells (32 + 2·m, 33 + 2·m), Kanon's unlocked Bionic skills (66..73), and Marivel's
    /// Life Drain / Skil Drain (74..75) plus any learned Red Magic.
    /// </summary>
    private List<BattleSpell> MemberSpells(FieldWorld world, int member)
    {
        if (member == FieldWorld.SpellCaster)
            return world.Spells.Where(n => n != 0xFF).Select(n => _content.Spells[n]).ToList();
        var record = world.Characters[member];
        if (member == 3) // Tim: 2 spells per equipped Medium (Words[4], 0x14E..0x15D -> spells 32..63)
        {
            int medium = record.Words[BattleState.MediumPlace] - BattleState.FirstMedium;
            if ((uint)medium < BattleState.Mediums)
                return [_content.Spells[32 + 2 * medium], _content.Spells[33 + 2 * medium]];
            return [];
        }
        if (member == 4) // Kanon: Bionic skills 66..73 (Left Edge..Eagle Claw) unlocked by character level
        {
            int count = Math.Clamp(1 + record.Level / 6, 1, 8);
            var list = new List<BattleSpell>(count);
            for (int i = 0; i < count; i++) list.Add(_content.Spells[66 + i]);
            return list;
        }
        if (member == 5) // Marivel: Life Drain (74), Skil Drain (75), plus any learned Red Magic (76..105)
        {
            var list = new List<BattleSpell> { _content.Spells[74], _content.Spells[75] };
            for (int bit = 2; bit < 32; bit++)
                if ((world.RedMagicMask & 1u << bit) != 0) list.Add(_content.Spells[74 + bit]);
            return list;
        }
        return [];
    }

    /// <summary>
    /// Character <paramref name="member"/>'s ARMs from its roster (Ashley roster 0, Brad roster 1; <see cref="PartyGroup"/>)
    /// with their bullets; the others have none. <see cref="EndBattle"/> writes the bullets back.
    /// </summary>
    private List<BattleArm> Arms(FieldWorld world, int member)
    {
        var arms = new List<BattleArm>();
        if ((uint)member >= (uint)world.PartyGroups.Length) return arms;
        var group = world.PartyGroups[member];
        foreach (var entry in group.Entries)
        {
            if (entry.Member < 0) break;
            int record = group.RecordBase + entry.Member;
            int maxBullets = Math.Max(entry.Charge, group.Maximum(entry));
            arms.Add(new BattleArm { Record = record, Name = _content.Arms.Name(record), Power = _content.Arms.Power(record, entry.Power),
                Action = _content.Arms.Action(record), Bullets = entry.Charge, MaxBullets = maxBullets, Accuracy = _content.Arms.Accuracy(record, entry.Accuracy) });
        }
        return arms;
    }

    /// <summary>The flag a battle fought again after Continue starts with (the executable's 983).</summary>
    public const int ContinueFlag = 983;

    /// <summary>The game state as the battle being fought first began (see <see cref="OpenBattle"/>).</summary>
    private byte[]? _beforeBattle;
    /// <summary>The Continues chosen since <see cref="_beforeBattle"/> (the executable's byte gp+0x614, 0x800F6308).</summary>
    private int _continues;
    private FieldBattle? _battleRequest;

    /// <summary>The Continues chosen since the battle being fought first began, for the checks.</summary>
    public int Continues => _continues;

    /// <summary>
    /// The battle is over: a win adds its Gella (its EXP and levels are already in the records) and the field goes on
    /// where it stopped, as it does after a flight, and flag 983 is cleared (0x80054F38). A Continue (the defeat screen,
    /// 0x800D33A4) puts back the game state the battle began with (the executable copies its whole block G back; the
    /// random generator and the play time, which lie outside it, go on), sets flag 983, counts the Continue and fights
    /// the same battle again, whose start then takes the Gimel Coins. A defeat ends the game: it goes back to the title
    /// (the executable fades out first, which is not modelled).
    /// </summary>
    private void EndBattle(BattleOutcome outcome)
    {
        if (Battle is null) return;
        var world = Host.World;
        // The battle's stat changes to the party end with it (the game's battle records are copies).
        Battle.State.EndBattle();
        // Auto Battle is the game's byte G+0x9B6: the battle's Auto command turned it on or off, and the System menu's
        // Auto choice reads it afterwards.
        world.Settings[FieldWorld.AutoSetting] = Battle.State.Auto ? (byte)1 : (byte)0;
        if (outcome == BattleOutcome.Continued && _beforeBattle is { } before && _battleRequest is { } again)
        {
            Battle.QueueFree();
            Battle = null;
            uint random = world.RandomState;
            long played = world.PlayFrames;
            using (var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(before))) world.ReadSaved(reader);
            world.RandomState = random;
            world.PlayFrames = played;
            world.Flags[ContinueFlag] = 1;
            _continues++;
            GD.Print($"FIELD_BATTLE_OUTCOME: Continue {_continues}; the battle begins again");
            OpenBattle(again);
            return;
        }
        world.Flags[ContinueFlag] = 0;
        // The bullets spent stay spent: each member's ARMs write their bullets back to its roster.
        foreach (var fighter in Battle.State.Party)
            foreach (var arm in fighter.Arms)
                foreach (var entry in world.PartyGroups[fighter.Character].Entries)
                    if (entry.Member >= 0 && world.PartyGroups[fighter.Character].RecordBase + entry.Member == arm.Record) entry.Charge = arm.Bullets;
        foreach (int learned in Battle.State.LearnedRedMagic) world.LearnRedMagic(learned);
        world.Gella = Battle.State.PartyGella;
        if (outcome == BattleOutcome.Victory)
        {
            world.Gella = Math.Min(world.Gella + Battle.State.Rewards.Gella, FieldWorld.MaximumGella);
            world.CollectCards(Battle.State.Cards);
            foreach (int drop in Battle.DroppedItems) world.AddItem(drop);
        }
        GD.Print($"FIELD_BATTLE_OUTCOME: {outcome}; " + string.Join(", ", Battle.State.Party.Select(member => $"{member.Name} {member.Record.Hp}/{member.Record.MaxHp} HP, FP {member.Record.Fp / 10}, EXP {member.Record.Exp}, level {member.Record.Level + 1}")) + $"; {world.Gella} Gella");
        Battle.QueueFree();
        Battle = null;
        Sound.LeaveBattle(new Wol.Games.Wild2.Events.SoundSets(world.MusicBank, world.EffectBank, MusicKept: false, EffectsKept: false));
        if (outcome == BattleOutcome.Defeat) { ReturnToTitle(); return; }
        Host.EndBattle();
    }

    private static readonly string[] Movies =
    [
        "STR/WA2OP1.STR", // 0: Opening 1 (Disc 1)
        "STR/WA2IM1.STR", // 1: Intermission 1 (Disc 1)
        "STR/WA2ED1.STR", // 2: Ending 1 (Disc 1)
        "STR/WA2OP2.STR", // 3: Opening 2 (Disc 2)
        "STR/WA2IM2.STR", // 4: Intermission 2 (Disc 2)
        "STR/WA2ED2.STR", // 5: Ending 2 (Disc 2)
    ];

    private CanvasLayer? _movieLayer;
    private VideoStreamPlayer? _moviePlayer;
    private Action? _movieDone;
    private bool _albumSystemScreen;

    private void HandleGameMode(int mode)
    {
        if (mode is 1000 or 999 or 998) { ReturnToTitle(); return; }
        if (mode == 700) { PlayMovie(Host.World.Variables[52], null); return; }
        GD.Print($"FIELD_MODE: game mode {mode} requested");
    }

    /// <summary>Plays one of the six retail STR movies (UTIL.OVR module 11, 0x8017a2a0) fullscreen and resumes when done.</summary>
    public void PlayMovie(int index, Action? onFinished)
    {
        if ((uint)index >= (uint)Movies.Length || DisplayServer.GetName() == "headless")
        {
            onFinished?.Invoke();
            return;
        }
        string path = _content.MovieFile(Movies[index]);
        if (!System.IO.File.Exists(path)) { onFinished?.Invoke(); return; }
        StopMovie(invokeCallback: false);
        _movieDone = onFinished;
        Sound.ControlMusic(0x020000);
        Host.ProcessMode = ProcessModeEnum.Disabled;
        _movieLayer = new CanvasLayer { Layer = 110, Name = "Movie" };
        AddChild(_movieLayer);
        var backdrop = new ColorRect { Color = Colors.Black };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _movieLayer.AddChild(backdrop);
        var stream = (VideoStream)ClassDB.Instantiate("VideoStreamSTR");
        stream.File = path;
        _moviePlayer = new VideoStreamPlayer { Stream = stream, Expand = true };
        _movieLayer.AddChild(_moviePlayer);
        _moviePlayer.Finished += () => StopMovie(invokeCallback: true);
        _moviePlayer.Play();
        var shown = _moviePlayer.GetVideoTexture();
        if (shown != null)
        {
            var size = new Vector2(640, shown.GetHeight() * 480f / 224f);
            _moviePlayer.Size = size;
            _moviePlayer.Position = new Vector2(0, (480 - size.Y) / 2);
        }
    }

    private void StopMovie(bool invokeCallback)
    {
        var done = _movieDone;
        _movieDone = null;
        if (_moviePlayer != null) { _moviePlayer.Stop(); _moviePlayer = null; }
        if (_movieLayer != null) { _movieLayer.QueueFree(); _movieLayer = null; }
        Host.ProcessMode = ProcessModeEnum.Inherit;
        if (invokeCallback) done?.Invoke();
    }

    private void ReturnToTitle()
    {
        if (DisplayServer.GetName() == "headless")
        {
            _ = GetNode<Wol.Engine.SceneManager>("/root/SceneManager").ChangeScene(Wol.Games.Wild2.Scenes.Startup.Startup.TitleScene);
            return;
        }
        var fade = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 100 };
        fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(fade);
        var tween = CreateTween();
        tween.TweenProperty(fade, "color:a", 1.0f, 0.5f);
        tween.TweenCallback(Callable.From(() => _ = GetNode<Wol.Engine.SceneManager>("/root/SceneManager").ChangeScene(Wol.Games.Wild2.Scenes.Startup.Startup.TitleScene)));
    }

    /// <summary>System's Screensaver (<see cref="ScreensaverView"/>).</summary>
    public ScreensaverView Screensaver { get; private set; } = null!;

    /// <summary>The Screensaver starts once the player has left the pad alone for its time under control (0x8002BC98)
    /// and stops at any button, the field going on where it was; the field waits meanwhile.</summary>
    private void ScreensaverFrame(FieldWorld world)
    {
        if (_movieLayer != null) return;
        if (Screensaver.Running) { Screensaver.Frame(); return; }
        if (world.Settings[FieldWorld.ScreensaverSetting] != 1 || Host.IdleFrames < world.ScreensaverFrames || !Host.HasControl || Menu.At != FieldMenu.Stage.Closed) return;
        Screensaver.Start();
        Host.ProcessMode = ProcessModeEnum.Disabled;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_movieLayer != null)
        {
            if (input.IsActionPressed("ps_start") || input.IsActionPressed("ps_cross") || input.IsActionPressed("ps_circle"))
                StopMovie(invokeCallback: true);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Screensaver.Running)
        {
            if (!input.IsPressed() || input.IsEcho()) return;
            Screensaver.Stop();
            Host.IdleFrames = 0;
            Host.ProcessMode = ProcessModeEnum.Inherit;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (NameEntry.Press(input) || SaveScreen.Visible && SaveScreen.Press(input) || Select.Visible && Select.Press(input) || Shop.Press(input) || ArmShop.Press(input) || SkillShop.Press(input) || SpellGuild.Press(input) || LoadScreen.Visible && LoadScreen.Press(input) || Menu.Press(input))
            GetViewport().SetInputAsHandled();
        else if (input.IsActionPressed("ps_triangle") && OpenMenu()) GetViewport().SetInputAsHandled();
    }

    private string _design = "";

    private static void RedrawWindows(Node node)
    {
        if (node is CanvasItem canvas) canvas.QueueRedraw();
        foreach (var child in node.GetChildren()) RedrawWindows(child);
    }

    /// <summary>System's Sound: Monaural folds the game's output to one channel (checked each frame, menus open or not).</summary>
    public override void _Process(double delta)
    {
        if (Host.World is not { } world) return;
        ScreensaverFrame(world);
        // System's Controller: a world without an assignment takes the defaults; the input map follows it.
        if (world.Controller.All(b => b == 0)) _content.ControllerDefaults.Restore(world.Controller);
        Wol.Games.Wild2.Runtime.PadMap.Apply(world.Controller);
        // System's WindowDesign: every window takes the chosen skin (Custom: the corners' shading).
        Wol.Games.Wild2.Scenes.WindowArt.Skins ??= _content.Skin;
        string design = $"{world.Settings[FieldWorld.WindowDesignSetting]}:{Convert.ToHexString(world.Settings, FieldWorld.CornerSetting, 16)}";
        if (design != _design)
        {
            _design = design;
            Wol.Games.Wild2.Scenes.WindowArt.DesignSkin = world.Settings[FieldWorld.WindowDesignSetting];
            for (int k = 0; k < 4; k++)
            {
                int at = FieldWorld.CornerSetting + 4 * k;
                Wol.Games.Wild2.Scenes.WindowArt.DesignCorners[k] = Color.Color8(world.Settings[at], world.Settings[at + 1], world.Settings[at + 2]);
            }
            // Every window is drawn again in the new design.
            RedrawWindows(Host.Windows);
            if (Battle != null) RedrawWindows(Battle);
        }
        if (GetNodeOrNull<AudioSettings>("/root/AudioSettings") is { } audio) audio.Monaural = world.Settings[FieldWorld.SoundSetting] != 0;
        // System's ScreenLocation moves the picture, the field's and the battle's.
        var offset = world.ScreenLocation;
        Host.ScreenOffset = offset;
        if (Battle != null)
        {
            Battle.ScreenOffset = offset;
            Battle.FixedCommand = world.Settings[FieldWorld.BattleCommandSetting] != 0;
            Battle.RememberCursor = world.Settings[FieldWorld.CursorSetting] != 0;
            Battle.MotionView = world.Settings[FieldWorld.MotionViewSetting] != 0;
        }
    }

    /// <summary>The item shop screen (<see cref="ShopScreen"/>).</summary>
    public ShopScreen Shop { get; private set; } = null!;
    /// <summary>The ARM Upgrade Shop screen (<see cref="ArmShopScreen"/>).</summary>
    public ArmShopScreen ArmShop { get; private set; } = null!;
    /// <summary>The Personal Skill Shop screen (<see cref="SkillShopScreen"/>).</summary>
    public SkillShopScreen SkillShop { get; private set; } = null!;
    /// <summary>The Crest Magic Guild screen (<see cref="SpellGuildScreen"/>).</summary>
    public SpellGuildScreen SpellGuild { get; private set; } = null!;
    /// <summary>System's Load over the field menu (the start menu's Load form).</summary>
    public Wol.Games.Wild2.Scenes.Title.StartMenu LoadScreen { get; private set; } = null!;

    /// <summary>The field menu (<see cref="FieldMenu"/>).</summary>
    public FieldMenu Menu { get; private set; } = null!;

    /// <summary>Opens the field menu while the player has control; the field waits until it closes.</summary>
    public bool OpenMenu()
    {
        if (!Host.HasControl || Battle != null || Menu.At != FieldMenu.Stage.Closed) return false;
        Host.ControlEnabled = false;
        Host.Compass.Visible = false;
        Menu.Open(Host.World);
        return true;
    }

    /// <summary>
    /// The chapter-end request (opcode 0x16 screen 9, or 0x27 with 9999). After a prologue whose script makes it while
    /// another prologue is still unplayed, the game shows CHARACTER SELECT on the characters whose started flag is clear
    /// (<see cref="PrologueStart.Remaining"/>): the footage goes from Ashley's save to CHARACTER SELECT with Brad and
    /// Lilka (longplay 29:25), and from Brad's prologue to it with Lilka. Every prologue's ending makes the request only
    /// when a started flag is clear (slot 70 +0x1709, slot 93 +0x1D72 test flags 1002..1004 and enter slot 94
    /// otherwise). When no prologue is left the game goes on: the ending's script enters slot 94, the main game, and the
    /// field runs it.
    /// </summary>
    private void EndChapter()
    {
        var world = Host.World;
        var remaining = PrologueStart.Remaining(_content.Prologues, flag => world.Flags[flag] != 0);
        if (remaining.Count == 0) { GD.Print("FIELD_CHAPTER_END: no prologue is left; the ending's script goes on to the next slot."); return; }
        // A game saved on this ending's Save screen goes on at CHARACTER SELECT when loaded (inferred: the ending's
        // script makes this request right after its Save screen, and nothing of the ending is left to play).
        if (_savedBlock is int block && _card.Read(block) is { } saved) _card.Write(block, saved with { ResumeAtSelect = true });
        _savedBlock = null;
        GD.Print($"FIELD_CHAPTER_END: CHARACTER SELECT offers {string.Join(", ", remaining.Select(start => start.Character))}");
        Select.Open(remaining);
    }

    /// <summary>A card was chosen after a chapter end: that prologue begins in the same game (<see cref="FieldWorld.BeginPrologue"/>).</summary>
    private void BeginNextPrologue(PrologueStart start)
    {
        Select.Visible = false;
        if (_resumed is { } world)
        {
            _resumed = null;
            world.BeginPrologue(start);
            Host.Load(EventSlot.Read(new RetailInstallation(_content.GlobalRoot), start.Slot), world, _art, start.Field);
            return;
        }
        Host.World.BeginPrologue(start);
        Host.Enter(EventSlot.Read(new RetailInstallation(_content.GlobalRoot), start.Slot), start.Field);
    }

    /// <summary>Opcode 0x16: screen 0 with a character or person request is the name entry; the others are not built yet and leave the field waiting.</summary>
    private void OpenScreen(SystemScreen screen)
    {
        if (screen.Kind == 0 && Wol.Games.Wild2.Field.NameEntry.Decode(screen.Second) is var (bank, index))
        {
            var names = bank == NameBank.Character ? Host.World.CharacterNames : Host.World.Names;
            var defaults = bank == NameBank.Character ? _content.DefaultNames.CharacterNames : _content.DefaultNames.PersonNames;
            string current = FieldWorld.NameText(names[index]);
            string fallback = index < defaults.Count ? Encoding.ASCII.GetString(defaults[index]) : "";
            NameEntry.Open(_art, new NameEntry(bank, index, current, fallback), Prompt(screen.First), _content.SystemPictures);
            return;
        }
        if (screen.Kind == SystemScreen.MemoryService) { SaveScreen.Open(Wol.Games.Wild2.Scenes.Title.StartMenu.Form.Save); return; }
        if (screen.Kind == SystemScreen.ItemShop)
        {
            var image = Host.Slot.Image.Span;
            Shop.Open(Host.World, Wol.Games.Wild2.Field.ItemShop.Read(image, EventSlot.Base,
                EventSlot.OffsetOf((ushort)screen.First), EventSlot.OffsetOf((ushort)screen.Third)));
            return;
        }
        if (screen.Kind == SystemScreen.ArmUpgradeShop)
        {
            ArmShop.Open(Host.World, Wol.Games.Wild2.Field.ArmShop.Read(Host.Slot.Image.Span, EventSlot.Base,
                EventSlot.OffsetOf((ushort)screen.First), _content.ArmUpgradeCosts));
            return;
        }
        if (screen.Kind == SystemScreen.PersonalSkillShop)
        {
            SkillShop.Open(Host.World, Wol.Games.Wild2.Field.ShopLines.Read(Host.Slot.Image.Span, EventSlot.Base,
                EventSlot.OffsetOf((ushort)screen.First), SkillShopScreen.LineCount));
            return;
        }
        if (screen.Kind == SystemScreen.SpellGuild)
        {
            SpellGuild.Open(Host.World, screen.Second);
            return;
        }
        if (screen.Kind == SystemScreen.Album)
        {
            _albumSystemScreen = true;
            Menu.OpenAlbum(Host.World);
            return;
        }
        if (screen.Kind == SystemScreen.Communicator)
        {
            if (!Host.StartCallScreen()) Host.CloseSystemScreen();
            return;
        }
        if (screen.Kind == SystemScreen.Movie)
        {
            PlayMovie(Host.World.Variables[52], Host.CloseSystemScreen);
            return;
        }
        GD.PrintErr($"FIELD_SCREEN: game screen {screen} is not built yet; the field waits for it.");
    }

    /// <summary>OK on the name entry: the name is stored and the field resumes.</summary>
    private void CloseNameEntry(NameEntry entry)
    {
        var names = entry.Bank == NameBank.Character ? Host.World.CharacterNames : Host.World.Names;
        FieldWorld.SetName(names[entry.Index], Encoding.ASCII.GetBytes(entry.Name));
        Host.CloseSystemScreen();
    }

    /// <summary>
    /// The prompt var[1] names: a script address of a pool pointer (a 32-bit address in the slot image) to the text,
    /// whose name codes (05 n, 0A n) print the names as messages do.
    /// </summary>
    private string Prompt(int address)
    {
        var image = Host.Slot.Image.Span;
        int at = EventSlot.OffsetOf((ushort)address);
        int text = (int)(BinaryPrimitives.ReadUInt32LittleEndian(image[at..]) - EventSlot.Base);
        var prompt = new StringBuilder();
        for (int i = text; i < image.Length && image[i] != 0; i++)
        {
            byte b = image[i];
            if (b is 0x05 or 0x0A && i + 1 < image.Length)
            {
                int n = Convert.ToInt32(((char)image[++i]).ToString(), 16);
                prompt.Append(FieldWorld.NameText(b == 0x05 ? Host.World.CharacterNames[n] : Host.World.Names[n]));
            }
            else if (b >= 0x20 && b < 0x7F) prompt.Append((char)b);
        }
        return prompt.ToString();
    }

    /// <summary>
    /// Retail battle-entry transition, the field's half of it: the field's picture breaks into small pieces that fly
    /// apart and fade away (the footage: 529.0-531.4 s), and the screen is black until the battle's band comes in
    /// (532.35 s). The pieces are small (the footage's fragments are about five by five pixels of the 320 by 240
    /// screen) and the picture is mostly gone within a second (the footage: a quarter of it is left at 529.7 s, a
    /// fiftieth at 530.5 s), the last of them drifting on until the screen is black.
    /// </summary>
    /// <remarks>
    /// The clock is the battle screen's (the transition has one clock, and the battle screen owns it): the pieces are
    /// drawn while the battle's opening runs, and the battle's band comes in after the shatter is over.
    /// </remarks>
    private sealed partial class BattleShatter : Node2D
    {
        /// <summary>The picture's cells: 16 by 12, each cut in two triangles (the footage's fragments are about five
        /// by five pixels of the 320 by 240 screen).</summary>
        private const int Columns = 16, Rows = 12;
        /// <summary>How long a piece takes to fade (the picture erodes over about half a second).</summary>
        private const float Fade = 0.35f;

        private readonly ImageTexture _texture;
        private readonly Vector2 _size;
        private readonly (Vector2[] Local, Vector2[] Uvs, Vector2 Center, Vector2 Velocity, float Spin, float End)[] _shards;
        private readonly Wol.Games.Wild2.Scenes.Battle.BattleScreen _battle;

        /// <summary>Draws the field's frozen picture as the pieces that fly apart; the clock is the battle's opening.</summary>
        public BattleShatter(Image snapshot, Wol.Games.Wild2.Scenes.Battle.BattleScreen battle)
        {
            ZIndex = 100;
            _battle = battle;
            _texture = ImageTexture.CreateFromImage(snapshot);
            _size = new Vector2(snapshot.GetWidth(), snapshot.GetHeight());
            _shards = new (Vector2[], Vector2[], Vector2, Vector2, float, float)[Columns * Rows * 2];
            float cw = _size.X / Columns, ch = _size.Y / Rows;
            var mid = _size * 0.5f;
            int idx = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    Vector2 p00 = new(c * cw, r * ch), p10 = new((c + 1) * cw, r * ch), p01 = new(c * cw, (r + 1) * ch), p11 = new((c + 1) * cw, (r + 1) * ch);
                    Vector2 u00 = new((float)c / Columns, (float)r / Rows), u10 = new((float)(c + 1) / Columns, (float)r / Rows),
                        u01 = new((float)c / Columns, (float)(r + 1) / Rows), u11 = new((float)(c + 1) / Columns, (float)(r + 1) / Rows);
                    AddShard(idx++, p00, p10, p01, u00, u10, u01, mid);
                    AddShard(idx++, p10, p11, p01, u10, u11, u01, mid);
                }
        }

        /// <summary>A piece: its triangle, where it flies to, how it turns and when it is gone.</summary>
        private void AddShard(int idx, Vector2 a, Vector2 b, Vector2 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 mid)
        {
            var center = (a + b + c) / 3f;
            var outDir = (center - mid).Normalized();
            uint h = (uint)(idx * 2654435761u);
            // The piece flies out of the picture and turns as it goes; the drift and the fall are small beside it.
            float speed = (0.15f + (h & 7) * 0.02f) * _size.X;
            float drift = ((int)((h >> 4) & 15) - 8) * 0.01f * _size.X;
            float spin = (((h >> 8) & 1) == 0 ? 1f : -1f) * (0.5f + ((h >> 9) & 7) * 0.3f);
            // When the piece is gone: most of the picture is gone within a second, the last of it drifts on.
            float u = ((h >> 16) & 0xFF) / 255f;
            float end = u < 0.5f ? 0.1f + u : u < 0.75f ? 0.6f + (u - 0.5f) * 1.4f : u < 0.9f ? 0.95f + (u - 0.75f) * 4.3f
                : u < 0.97f ? 1.6f + (u - 0.9f) * 7.1f : 2.1f + (u - 0.97f) * 10f;
            _shards[idx] = ([a - center, b - center, c - center], [ua, ub, uc], center,
                outDir * speed + new Vector2(drift, -0.02f * _size.Y), spin, end);
        }

        public override void _Process(double delta)
        {
            if (_battle.OpeningTime >= Wol.Games.Wild2.Scenes.Battle.BattleScreen.OpeningShatter) { QueueFree(); return; }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float t = (float)_battle.OpeningTime;
            var scale = GetViewportRect().Size / _size;
            foreach (var (local, uvs, center, vel, spin, end) in _shards)
            {
                float alpha = Math.Clamp((end - t) / Fade, 0f, 1f);
                if (alpha <= 0f) continue;
                float angle = spin * t;
                float cs = MathF.Cos(angle), sn = MathF.Sin(angle);
                var pos = center + vel * t + new Vector2(0, 0.06f * _size.Y * t * t);
                Vector2[] pts =
                [
                    (pos + new Vector2(local[0].X * cs - local[0].Y * sn, local[0].X * sn + local[0].Y * cs)) * scale,
                    (pos + new Vector2(local[1].X * cs - local[1].Y * sn, local[1].X * sn + local[1].Y * cs)) * scale,
                    (pos + new Vector2(local[2].X * cs - local[2].Y * sn, local[2].X * sn + local[2].Y * cs)) * scale,
                ];
                var tint = new Color(alpha, alpha, alpha, alpha);
                Color[] colors = [tint, tint, tint];
                DrawPolygon(pts, colors, uvs, _texture);
            }
        }
    }

    /// <summary>Compact top-left HUD toast displaying the active tool's icon and name when cycling leader (Start) or tool (L2/R2).</summary>
    private sealed partial class ToolToast(WindowArt art) : Node2D
    {
        private static readonly Rect2I Box = new(8, 8, 136, 24);
        private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f);
        private Texture2D? _icon;
        private string _label = "";
        private int _frames;

        public override void _Ready()
        {
            Scale = new Vector2(2, 2);
            TextureFilter = TextureFilterEnum.Nearest;
            Visible = false;
        }

        public void Show(Texture2D? icon, string label)
        {
            _icon = icon;
            _label = label;
            _frames = 45;
            Visible = true;
            QueueRedraw();
        }

        public void Tick()
        {
            if (_frames <= 0) return;
            if (--_frames == 0) Visible = false;
        }

        public override void _Draw()
        {
            if (!Visible) return;
            art.DrawWindow(this, Box);
            int x = Box.Position.X + 8;
            if (_icon != null)
            {
                DrawTexture(_icon, new Vector2(x, Box.Position.Y + 4));
                x += 20;
            }
            art.Write(this, _label, x, Box.Position.Y + 6, White);
        }
    }
}
