// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Runtime.Field;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// A battle on screen: the battle stage with the party and the enemies standing in it, each playing its first motion,
/// seen from the camera that best matches the footage's first battle, and the rounds of its <see cref="BattleState"/>:
/// each living member's command (Fight, then a target; or Flee), the round's attacks with their damage numbers, and
/// at the end the result lines (<see cref="BattleText"/>) before <see cref="Finished"/> is raised. The 3D picture is
/// drawn on the original 320 by 224 screen and stretched to the window's lines, as the field's picture is, and fills
/// it whatever its aspect ratio; the windows keep the original 320 by 240 layout in a centred 4:3 area.
/// </summary>
/// <remarks>
/// <para><b>Camera and places.</b> Stage 60 matches the footage (longplay 536.5 s) from pitch 128, yaw 1536 and distance
/// 2000 about (0, 0, 0) (<see cref="BattleStage"/>); everyone stands at its place of the formation's arrangement
/// (<see cref="EnemyFormation.PlacesOf"/>: the Kobold's formation 50 puts it at (0, −270) and Ashley at (0, 450), within
/// a few dozen units of where the footage was first fitted), facing each other (enemies yaw 0, the party yaw 2048).</para>
/// <para><b>The opening and an action's camera.</b> The footage's first battle begins at 531.4 s and the three and a
/// half seconds before the command menu (535.0 s, Ashley 80/80 and FP 1, the same state this screen opens in) are a
/// transition of their own: the picture comes in as a horizontal band that grows to the whole screen (532.6 s) while
/// the camera looks straight down at the stage's floor and moves across it (533.4 s), the same floor the arena is laid
/// on; the footage then plays an intro camera pan with the party's panel (536.4–537.6 s). This screen opens
/// straight on the command menu, with neither the transition nor the pan. Which camera an action gets is a draw of
/// the game's random numbers (the choice table 0x800ECA48: the effect group's byte at 0x800EC974 × 10 + rand() % 10),
/// so it differs from run to run, as it does from the footage's: the footage's second attack (554.0 s) stands in front
/// of the Kobold it hits, with the damage number over it.</para>
/// <para><b>Input.</b> The command cross's five icons: the direction buttons name them (left Auto, right Flee, up
/// Equip, down Form) and the cursor returns to the middle when the direction is let go, as the executable's cross does
/// (0x80091DF0: the direction bits 0x1 up, 0x2 down, 0x4 left, 0x8 right pick the codes 0 = Fight, 1 = Auto, 2 = Equip,
/// 3 = Form, 4 = Escape); Auto turns the game's Auto Battle byte on and off, Equip and Form open the executable's own
/// command screens (<see cref="EquipScreen"/> and <see cref="FormScreen"/>, the same screens the field menu opens).
/// Left and right also move along the Fight cross (Items, Attack, Defend, named by the
/// executable's command words), through the usable items, the allies and the living enemies; the cross confirms and the
/// circle goes back. The Fight cross and the item list are shown in the target window (their own windows and icons are
/// not built). Each result line waits for the cross. The action phase plays an attack in <see cref="EventSeconds"/>; the
/// action's camera move (<see cref="ActionCamera"/>) and the skill's name window are built, and a fallen enemy is simply
/// no longer drawn.</para>
/// <para><b>The executable's refusals.</b> Confirming a command (the key bit 0x10) shows the command's legend (the table
/// at 0x8001E0F0) in the help strip, or refuses the command: the battle's flags, a byte at gp+0x564 (0x800F6258), hold
/// 0x01 "Time is halted", 0x02 "Cannot change places", 0x04 "Cannot change equipment" and 0x10 "Can't escape!"
/// (0x80091F48), so Equip is refused with the third, Form with the second or the first, and Escape with the first or the
/// fourth, and with "Can't run from this battle" when the escape check fails. The other key (0x200000) opens the command's
/// own screen: Auto, Equip and Form have their records (0x80123BE8, 0x80123BB8, 0x80123C48), whose handlers are the
/// function pointers of the executable's table at 0x800EBCF4 (0x80086A94, 0x80088BF4 and 0x8008A4FC). The Equip and
/// Form screens are built to the executable's own rules (their windows, the item list's per-slot rules and the
/// Optimize command); Auto's screen is not built.</para>
/// <para><b>The command records.</b> The cross's cursor is a halfword at the battle state +0x18 (0x80092090), and the
/// codes pick the records: 1 Auto (0x80123BE8), 2 Equip (0x80123BB8), 3 Form (0x80123C48) (0x80092098-0x800920E8). The
/// record's +4 is the screen's handler, called with the number 1 and the record (0x800920F4), and its +0x27 counts the
/// windows the command shows, whose slots (0x18 bytes each: the Y at +0x02, the width and height 0x10 at +0x04 and
/// +0x06, the X at +0x10) are copied into the record's own array (0x80092130). The records are 0x30 bytes each, the
/// templates at 0x80123B58 and the ones in use at 0x80123B88 (0x8008DB40).</para>
/// <para><b>Where the records' handlers and windows come from.</b> One routine builds all seventeen records
/// (0x80085280): it takes each record's handler from the executable's table at 0x800EBCF4 (a handler and the number of
/// windows, eight bytes each) and its windows from the table at 0x80011750 (eleven window lists), and writes the
/// handler into the record's +4 (0x8007D888), the number of windows into +0x27, the record's own number into +0x26 and
/// the first window into +0x2C. The first ten records get the first ten lists; the last seven share the eleventh. The
/// three command screens are Auto (the record at 0x80123BE8, the handler 0x80086A94, which opens the real one
/// 0x80085D4C), Equip (the record at 0x80123BB8, the handler 0x80088BF4, opening 0x800873FC) and Form (the record at
/// 0x80123C48, the handler 0x8008A4FC, opening 0x8008939C, the same function the field menu's Form command runs).
/// Auto's screen is the whole area under the two top bars, (0,4,320,24), (0,28,320,24) and (0,52,320,172); Equip's
/// holds a frame (0,52,212,166) with a panel on the left (0,52,160,166) and one on the right (212,52,108,166), and a
/// list over the right (160,76,160,142) under a header (160,52,160,24); Form's holds two panels (0,52,160,172) and
/// (160,52,160,172), two small boxes along the bottom (22,199,116,21) and (182,199,116,21) and a box in the middle
/// (40,86,240,52). The executable's data is written little-endian (its code is big-endian), so the tables are read as
/// they lie. Two of the table's entries lie in SYS/UTIL.OVR's range (the records numbered 4 and 7, 0x8018FF3C and
/// 0x8019252C), though what stands at those addresses in the overlay was not established. What the three screens hold
/// is not established.</para>
/// <para><b>Motion.</b> Each unit loops its first motion (part 1) one key a 30 Hz game frame: Ashley's 31 keys then loop
/// in about a second, the period the footage shows for her (547.9–548.9 s). Neither the key timing nor that part 1 is the
/// standing motion is established.</para>
/// </remarks>
public partial class BattleScreen : Control
{
    /// <summary>The preset distance's factor that matches the footage at the field's projection (fitted; see Begin).</summary>
    public const double EyeScale = 1;
    private (int X, int Z)[] _places = new (int, int)[EnemyFormation.Places];

    /// <summary>Enemy <paramref name="i"/>'s place (place 6 + i; past the arrangement's last, the last place again).</summary>
    private (int X, int Z) EnemyAt(int i) => _places[Math.Min(EnemyFormation.FirstEnemyPlace + i, EnemyFormation.Places - 1)];
    public const int EnemyYaw = 0, PartyYaw = 2048, MotionPart = 1;
    public const double KeyRate = 30, EventSeconds = 1.0;
    /// <summary>
    /// The seconds an action's name banner stands, measured on the footage of the Kalivos fight: the banner is up
    /// from 1450.33 to 1452.33 s over Kalivos's Blade Claw L and from 1460.72 to 1462.72 s over the player's
    /// ShotWeapon, two seconds each. The camera moves to the action's shot while the banner stands and the
    /// action's effect lands after it.
    /// </summary>
    public const double ActionBannerSeconds = 2.0;

    private enum Phase { Opening, Command, Fight, Target, Items, Ally, Spells, Force, Equip, Form, Playing, Result, Defeated, Done }

    /// <summary>The second cross under Fight, as the footage shows it: Items left, Attack in the middle, Defend right
    /// (Force above and the star below are not built).</summary>
    /// <summary>The Fight cross: Items, Attack, Defend and, for a member with spells, Original Powers (the spell window;
    /// the battle line at 0x8001E2E2 names it).</summary>
    public enum FightChoice { Items, Attack, Defend, Powers, Force }

    /// <summary>The picture as shown (the screen's texture over the whole host).</summary>
    private TextureRect _shown = null!;
    private BattleBackdrop _backdrop = null!;
    private BattleRain _rain = null!;
    private const int RainFlag = 123;

    /// <summary>
    /// System's ScreenLocation (G+0x998, G+0x99A: −8..8 each, in the 320 × 240 screen's pixels; the executable moves the
    /// display by them, 0x8008093C): the picture is shifted by that much of the host's size.
    /// </summary>
    public Vector2I ScreenOffset
    {
        set
        {
            if (_shown == null) return;
            var shift = new Vector2(value.X * Size.X / 320f, value.Y * Size.Y / 240f);
            _shown.OffsetLeft = _shown.OffsetRight = shift.X;
            _shown.OffsetTop = _shown.OffsetBottom = shift.Y;
        }
    }

    private SubViewport _screen = null!;
    private Control _hud = null!;
    /// <summary>The battle's opening: the seconds since the battle began.</summary>
    private double _opening;
    /// <summary>The phase the battle takes when the opening ends (the command menu's).</summary>
    private Phase _menu;
    /// <summary>The band the picture comes in as: the fraction of the picture's height it covers (0.5 is all of it).</summary>
    private float _band;
    /// <summary>The black above and below the band, hiding the picture outside it.</summary>
    private ColorRect _bandTop = null!, _bandBottom = null!;
    private FieldRoomView _view = null!;
    private FieldCameraRig _camera = null!;
    private readonly List<(Combatant Fighter, BattleUnit Unit, BattleMotion Motion, int X, int Z, int Yaw)> _units = new();
    private BattleStage _stage = null!;
    private int _key;
    private double _time;
    private RetailContent _content = null!;
    private BattleText _text = null!;
    private Func<int> _random = null!;
    private Phase _phase;
    private Combatant? _member;
    private int _target;
    private FightChoice _fight = FightChoice.Attack;
    private int _spellAt;
    private BattleArm? _arm;
    /// <summary>The force ability chosen for the command being built (−1 for none) and the force list's cursor.</summary>
    private int _force = -1, _forceAt;
    /// <summary>ARM x 2's or DualCast's first pick, while the second is asked for.</summary>
    private (BattleArm? Arm, BattleSpell? Spell, Combatant Target)? _firstPick;

    /// <summary>The command with a two-pick ability's first pick ahead of it (the force entry dropped, 0x80094EC8).</summary>
    private BattleCommand Picked(BattleCommand second)
    {
        if (_firstPick is not { } first || !BattleState.ForcePicksTwice(_force)) return second;
        return second with { Force = -1, Arm = first.Arm ?? second.Arm, Spell = first.Spell ?? second.Spell, Target = first.Target,
            Arm2 = first.Arm != null ? second.Arm : null, Spell2 = first.Spell != null ? second.Spell : null, Target2 = second.Target };
    }
    /// <summary>The force list is up, and the ability under its cursor.</summary>
    public bool ChoosingForce => _phase == Phase.Force;
    public int ForceCursor => _forceAt;

    /// <summary>Whether the member has original powers: Lilka's spells or Ashley's and Brad's ARMs.</summary>
    /// <summary>Whether the member's original powers are offered: it has some and no ability block (0x8008FC7C).</summary>
    /// <summary>A status's name: its resistance skill's (Poison, Disease, Forgetful, Blocking, Downhearted, Confusion,
    /// Sleep, Paralysis, Petrify; 0x8001962C).</summary>
    private string StatusName(BattleStatus status) => status switch
    {
        BattleStatus.Poison or BattleStatus.VilePoison => _content.PersonalSkills.Names[17],
        BattleStatus.Disease => _content.PersonalSkills.Names[18], BattleStatus.Forgetful => _content.PersonalSkills.Names[19],
        BattleStatus.Blocked => _content.PersonalSkills.Names[20], BattleStatus.Downhearted => _content.PersonalSkills.Names[21],
        BattleStatus.Confused => _content.PersonalSkills.Names[22], BattleStatus.Asleep or BattleStatus.Nightmare => _content.PersonalSkills.Names[23],
        BattleStatus.Paralysed => _content.PersonalSkills.Names[24], BattleStatus.Petrified => _content.PersonalSkills.Names[25],
        _ => "",
    };

    private static bool UsesArms(Combatant member) => member.Arms.Count > 0 && !member.Transformed;
    private static bool HasPowers(Combatant member) => (member.Spells.Count > 0 || member.Arms.Count > 0) && !BattleState.PowersBlocked(member);
    private static int PowerCount(Combatant member) => UsesArms(member) ? member.Arms.Count : member.Spells.Count;

    /// <summary>The ARM under the cursor while the ARM window is open, null otherwise.</summary>
    public BattleArm? ArmCursor => _phase == Phase.Spells && UsesArms(_member!) ? _member!.Arms[_spellAt] : null;
    private BattleSpell? _spell;
    private List<int> _usable = new();
    private int _itemAt, _ally, _attackItem = -1;
    private readonly Queue<BattleEvent> _events = new();
    private readonly Queue<IReadOnlyList<BattleTextRun>> _results = new();
    private double _eventTime;
    /// <summary>The seconds the action's name banner has left to stand, and the action's strike that waits for it.</summary>
    private double _banner;
    private Action? _pendingStrike;
    /// <summary>Whether an action is still playing (its banner, its strike and its effect): the round's next event
    /// waits for it, as the footage's actions play one after the other.</summary>
    private bool _actionPlaying;
    private int _actionFrames;
    /// <summary>Whether the closing camera is due: the action has ended, and it takes over once the camera has
    /// arrived (the retail's step 22, after step 26).</summary>
    private bool _closingPending;
    /// <summary>The effects started when the last action's strike happened, and what waits for that effect to end.</summary>
    private int _effectBefore;
    private readonly List<Action> _afterEffect = new();

    /// <summary>The stage shown.</summary>
    public int StageIndex => _stage.Index;
    /// <summary>The units shown, the party first.</summary>
    public int UnitCount => _units.Count;
    /// <summary>The command window.</summary>
    public BattleWindow Window { get; private set; } = null!;
    /// <summary>The message, target and damage layer.</summary>
    public BattleOverlay Overlay { get; private set; } = null!;
    /// <summary>The battle's 3D picture at its current size (the windows are drawn over it, outside it).</summary>
    public Texture2D Picture => _screen.GetTexture();
    /// <summary>The key the units show now (counted from the battle's start).</summary>
    public int Key => _key;
    /// <summary>The rules this screen plays.</summary>
    public BattleState State { get; private set; } = null!;
    /// <summary>Whether the screen waits for the player's choice (a command, a target, an item or an ally).</summary>
    /// <summary>The command cross is up (Fight, Flee …), before Fight's choices.</summary>
    public bool ChoosingCommand => _phase == Phase.Command;
    /// <summary>A fighter is on a run (an attack's step 3).</summary>
    public bool Running => _runTo.Any(goal => goal != null);
    public bool AwaitingCommand => _phase is Phase.Command or Phase.Fight or Phase.Target or Phase.Items or Phase.Ally or Phase.Spells or Phase.Force or Phase.Equip or Phase.Form;
    /// <summary>Whether the spell window is open, and the spell under the cursor.</summary>
    public bool ChoosingSpell => _phase == Phase.Spells;
    public BattleSpell? SpellCursor => _phase == Phase.Spells && !UsesArms(_member!) ? _member!.Spells[_spellAt] : null;
    /// <summary>The choice the cursor is on in the Fight cross (while it is open).</summary>
    public FightChoice? FightCursor => _phase == Phase.Fight ? _fight : null;
    /// <summary>Whether the item list or the ally choice is open.</summary>
    public bool ChoosingItem => _phase == Phase.Items;
    /// <summary>Whether the executable's own Equip screen is open.</summary>
    public bool ChoosingEquip => _phase == Phase.Equip;
    /// <summary>Whether the executable's own Form screen is open.</summary>
    public bool ChoosingForm => _phase == Phase.Form;
    public bool ChoosingAlly => _phase == Phase.Ally;
    /// <summary>The member choosing now (null while the round plays).</summary>
    public Combatant? Commander => _member;
    /// <summary>Whether a result line waits for the cross.</summary>
    public bool AwaitingResult => _phase == Phase.Result;
    /// <summary>The levels the win gave.</summary>
    public IReadOnlyList<LevelGain> LevelGains { get; private set; } = [];

    /// <summary>Raised once the battle is over and its last line has been read.</summary>
    public event Action<BattleOutcome>? Finished;

    /// <summary>Shows a battle on stage <paramref name="stage"/> playing <paramref name="state"/>; <paramref name="random"/>
    /// draws the game's generator.</summary>
    public void Begin(RetailContent content, int stage, BattleState state, Func<int> random)
    {
        _content = content; State = state; _random = random;
        _text = BattleText.Read(content.Executable);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _backdrop = new BattleBackdrop { Name = "Backdrop", AnchorRight = 1, AnchorBottom = 1 };
        _backdrop.Configure(stage, BattleStage.SkyOf(content.Battle, stage));
        AddChild(_backdrop);
        // The 3D picture is drawn on the original 320 by 224 screen and stretched to the window's lines (see Resize),
        // as the field's picture is; the camera keeps the original screen's height, so a wider window sees more of the
        // stage at the sides.
        _screen = new SubViewport { Size = new Vector2I(640, 448), OwnWorld3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_screen);
        _shown = new TextureRect
        {
            Texture = _screen.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, AnchorRight = 1, AnchorBottom = 1,
            StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Linear,
        };
        AddChild(_shown);
        // The opening's bands: the black that hides the picture outside the band it comes in as (see OpeningGap).
        _bandTop = new ColorRect { Name = "BandTop", Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_bandTop);
        _bandBottom = new ColorRect { Name = "BandBottom", Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_bandBottom);
        // The windows keep the original 320 by 240 layout in a 4:3 area centred in the window.
        var frame = new AspectRatioContainer { Ratio = 4f / 3f, StretchMode = AspectRatioContainer.StretchModeEnum.Fit, AnchorRight = 1, AnchorBottom = 1 };
        AddChild(frame);
        _hud = new Control();
        frame.AddChild(_hud);
        _rain = new BattleRain { Name = "Rain", Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
        _hud.AddChild(_rain);
        _view = new FieldRoomView();
        _screen.AddChild(_view);
        _camera = new FieldCameraRig();
        _screen.AddChild(_camera);
        _camera.UseProjection(256f, FieldCameraRig.CentreY);
        // The battle's picture is drawn on the original 320 by 224 screen (the screen the retail's draw-area
        // rectangles are in, 0x800CF6A4, and the one the projection is centred on: 0x8002E0E4 puts the geometry
        // offset at x + w / 2, y + h / 2 of the area, which is (160, 112) of the whole screen) and is stretched to the
        // window's lines, as the field's picture is. The footage's battle arena stands 8% taller about the middle
        // line than a 240-line draw of the same camera, which is the field's 240/224 = 15/14 stretch.
        _camera.PictureLines = FieldCameraRig.FieldPictureLines;
        _camera.Current = true;
        // The overview camera (camera routine 5) from the formation's preset, using the battle's own GTE projection
        // distance H = 256 (0x8002E3A8) at the preset's exact distance (EyeScale = 1).
        _shots = BattleCamera.Read(content.Executable);
        _cameraRandom = random;
        _shots.Overview(content.Executable, state.CameraPreset, state.Layout, 100);
        _shots.Snap();
        PlaceCamera();

        _stage = BattleStage.Decode(content.Battle, stage);
        _light = BattleLighting.ForStage(BattleStage.LightingOf(content.Battle, stage));
        var vram = _stage.Vram();
        foreach (var (ux, uy, width, height, pixels) in content.Battle.CommonUnitPages()) vram.Upload(ux, uy, width, height, pixels);
        int slot = 0;
        void Add(Combatant fighter, int x, int z, int yaw)
        {
            var unit = BattleUnit.Decode(content.Battle, fighter.Unit).InSlot(slot++);
            foreach (var (ux, uy, width, height, pixels) in unit.Uploads) vram.Upload(ux, uy, width, height, pixels);
            var stance = BattleMotion.Decode(content.Battle.Part(BattleUnit.Entry(fighter.Unit), MotionPart));
            _units.Add((fighter, unit, stance, x, z, yaw));
            _facing.Add(yaw & 0xFFF); _facingGoal.Add(yaw & 0xFFF);
            _at.Add((x, z)); _runTo.Add(null); _runHome.Add(false); _hold.Add(0); _onStrike.Add(null);
            _stance.Add(stance);
            _playing.Add(new UnitMotion(stance, 0, -1, MotionPart));
        }
        // The formation's arrangement places everyone (EnemyFormation.PlacesOf): the party by its size, the enemies from
        // place 6 on.
        _places = EnemyFormation.PlacesOf(content.Executable, state.Layout);
        var partyPlaces = EnemyFormation.PartyPlaces(state.Party.Count);
        for (int i = 0; i < state.Party.Count; i++) Add(state.Party[i], _places[partyPlaces[Math.Min(i, partyPlaces.Length - 1)]].X, _places[partyPlaces[Math.Min(i, partyPlaces.Length - 1)]].Z, PartyYaw);
        // A linked part has no model of its own: it is drawn with its body (0x800A0E00) and marked there.
        var bodies = state.Enemies.Where(enemy => enemy.Body == null).ToList();
        for (int i = 0; i < bodies.Count; i++) { var at = EnemyAt(i); Add(bodies[i], at.X, at.Z, EnemyYaw); }
        _view.Show(vram, _stage.Vertices, _stage.Primitives);
        _rain.Configure(World != null && World.Flags[RainFlag] != 0, (x, y, z) => _camera.Project(x, y, z));
        Pose();
        _hud.AddChild(Effects);
        Effects.Setup((x, y, z) => _camera.Project(x, y, z), (x, y, z) => _camera.ScaleAt(x, y, z),
            data => { foreach (var (ux, uy, w, h, pixels) in data.Uploads()) _view.Upload(ux, uy, w, h, pixels); },
            () => _random(), _light, () => (_camera.Eye.X, _camera.Eye.Y, _camera.Eye.Z));
        Window = new BattleWindow { Name = "Window" };
        _hud.AddChild(Window);
        var first = state.Party[0];
        Window.Setup(content, first.Name, first.Record.Hp, first.Record.MaxHp, first.Record.Fp / 10);
        Overlay = new BattleOverlay { Name = "Overlay" };
        _hud.AddChild(Overlay);
        Overlay.Setup(content);
        // The executable's own command screens (the records at 0x80123BB8 and 0x80123C48, the handlers 0x80088BF4 and
        // 0x8008A4FC): the field menu's screens, which the battle shares, so they work on the world's party and bag.
        var art = new WindowArt(content.Title, content.MenuSkin);
        _equip = new EquipScreen { Name = "Equip", Visible = false };
        _hud.AddChild(_equip);
        _equip.Setup(art, content.MenuWords, content.ItemStats, content.ItemNames, content.ItemIcon, content.Face, content.Arrow, content.CommandIcon);
        _equip.Sound = Sound;
        _equip.Closed += CloseScreens;
        _form = new FormScreen { Name = "Form", Visible = false };
        _hud.AddChild(_form);
        _form.Setup(art, content.MenuWords);
        _form.Sound = Sound;
        _form.Closed += CloseScreens;
        Resize();
        NextCommand();
        // The battle's opening: the command menu is ready, but the picture comes in as a band over the stage's floor
        // and the player waits for it (the footage: 531.4-535.0 s).
        _menu = _phase;
        _phase = Phase.Opening;
        _opening = 0;
        _hud.Visible = false;
    }

    /// <summary>Whether the battle's opening is still running (the picture comes in as a band over the floor).</summary>
    public bool Opening => _phase == Phase.Opening;

    /// <summary>The seconds since the battle began, while the opening runs.</summary>
    public double OpeningTime => _opening;

    /// <summary>Ends the opening at once: the picture whole and the camera at the arena's angle.</summary>
    public void SkipOpening()
    {
        if (_phase != Phase.Opening) return;
        _opening = OpeningMenu;
        StepOpening(0);
    }

    public override void _Process(double delta)
    {
        if (_units.Count == 0) return;
        Resize();
        bool stepped = false;
        for (_time += delta; _time >= 1 / KeyRate; _time -= 1 / KeyRate) { _key++; stepped = true; }
        if (stepped)
        {
            for (int s = _spins.Count - 1; s >= 0; s--)
            {
                var (u, step, left) = _spins[s];
                if (u < _facingGoal.Count) _facingGoal[u] = (_facingGoal[u] + step) & 0xFFF;
                if (left <= 1) _spins.RemoveAt(s); else _spins[s] = (u, step, left - 1);
            }
        }
        if (stepped)
            for (int c = _casts.Count - 1; c >= 0; c--)
            {
                var (u, key, start) = _casts[c];
                if (u < _units.Count && KeyOf(u) < key) continue;
                _casts.RemoveAt(c);
                start();
            }
        if (stepped) { StepArea(); _light?.Step(); StepScreenColour(); _backdrop.Step(); _rain.Step(); Run(); Turn(); for (int k = _dodges.Count - 1; k >= 0; k--) { if (_dodges[k].Frame + 1 >= 8) _dodges.RemoveAt(k); else _dodges[k] = (_dodges[k].Unit, _dodges[k].Frame + 1); } Effects.Frame(); AfterEffect(); _shots.Frame(); PlaceCamera(); Pose(); Continue?.Step1(); }
        // The opening holds the camera on its own path: over the stage's floor, then to the arena's angle.
        if (_phase == Phase.Opening) StepOpening(delta);
        if (_phase == Phase.Playing)
        {
            _eventTime -= delta;
            // The round's next event waits for the action that is playing (its banner, its strike and its effect).
            if (_eventTime <= 0 && !_actionPlaying) PlayNext();
        }
        // The action's name banner stands for its two seconds and the action's strike waits for it to end.
        if (_banner > 0)
        {
            _banner -= delta;
            if (_banner <= 0)
            {
                _banner = 0;
                Overlay.ShowMessage(null);
                if (_pendingStrike is { } strike) { _pendingStrike = null; strike(); }
            }
        }
        // An action that has gone on far longer than any of the retail's ends all the same.
        if (_actionPlaying && ++_actionFrames > 600)
        {
            _actionPlaying = false;
            if (_afterEffect.Count > 0)
            {
                var after = _afterEffect[0];
                _afterEffect.RemoveAt(0);
                after();
            }
            if (_pendingStrike is { } late) { _pendingStrike = null; late(); }
        }
    }

    /// <summary>
    /// One frame of the battle's opening: the band grows and the camera moves (see the remarks on the opening).
    /// </summary>
    private void StepOpening(double delta)
    {
        _opening += delta;
        // The band: nothing for the black gap, then it grows to the whole picture.
        _band = (float)Math.Clamp((_opening - OpeningShatter - OpeningGap) / OpeningBand, 0, 1) * 0.5f;
        // The camera: over the floor while the band grows, then it moves to the arena's angle.
        var (eye, focus) = (_shots.Eye, _shots.Focus);
        var (from, fromFocus) = (OpeningEye(), OpeningFocus);
        if (_opening > OpeningShatter + OpeningGap + OpeningBand)
        {
            double t = Math.Clamp((_opening - OpeningShatter - OpeningGap - OpeningBand) / OpeningMove, 0, 1);
            t = t * t * (3 - 2 * t);
            eye = (from.X + (eye.X - from.X) * t, from.Y + (eye.Y - from.Y) * t, from.Z + (eye.Z - from.Z) * t);
            focus = (fromFocus.X + (focus.X - fromFocus.X) * t, fromFocus.Y + (focus.Y - fromFocus.Y) * t, fromFocus.Z + (focus.Z - fromFocus.Z) * t);
        }
        PlaceCamera(eye, focus);
        if (_opening < OpeningMenu) return;
        // The command menu stands.
        _band = 0.5f;
        _hud.Visible = true;
        _phase = _menu;
    }

    /// <summary>The opening camera's eye: its focus, pitch, yaw and distance put together as the rig does.</summary>
    private static (double X, double Y, double Z) OpeningEye()
    {
        double p = OpeningPitch * Math.Tau / 4096, w = OpeningYaw * Math.Tau / 4096;
        double forwardX = -Math.Sin(w) * Math.Cos(p), forwardY = Math.Sin(p), forwardZ = Math.Cos(w) * Math.Cos(p);
        return (OpeningFocus.X - forwardX * OpeningDistance, OpeningFocus.Y - forwardY * OpeningDistance, OpeningFocus.Z - forwardZ * OpeningDistance);
    }

    /// <summary>
    /// System's BattleCommand (G+0x997, 0x80091E38): Neutral (false), the command cross's cursor is on a side's icon only
    /// while that direction is held and returns to the centre (Fight) when it is let go; Fixed (true), a direction moves
    /// it there and it stays until the opposite direction brings it back. Of the sides only Flee (right) is built.
    /// </summary>
    public bool FixedCommand { get; set; }
    /// <summary>System's CursorLocation (Remember): keeps the last Fight menu cursor choice between turns.</summary>
    public bool RememberCursor { get; set; }

    /// <summary>System's MotionView (G+0x991, 1 Yes): an action's own camera (<see cref="BattleCamera"/>); off, the
    /// overview the whole battle.</summary>
    public bool MotionView { get; set; }

    private BattleCamera _shots = null!;

    /// <summary>Whether the battle camera has come to where it heads (the retail's battle flag 0x23).</summary>
    public bool CameraArrived => _shots.Arrived;
    private Func<int> _cameraRandom = () => 0;

    /// <summary>
    /// The battle's opening, as the footage's first battle shows it (longplay 529.0-535.0 s): the field's picture
    /// shatters away over the first 2.4 s (529.0-531.4 s), the screen is black for 0.95 s more (531.4-532.35 s),
    /// then the picture comes in as a horizontal band that grows to the whole screen over 0.6 s (532.35-532.95 s)
    /// while the camera looks down at the stage's floor, and the camera moves to the arena's angle over the next
    /// 1.5 s (532.95-534.45 s); the command menu stands half a second later (535.0 s). The band grows at a line
    /// (the footage's band is 41 rows of 480 at 532.4 s, 121 at 532.5, 200 at 532.6, 283 at 532.7, 364 at 532.8
    /// and 439 at 532.9, the whole 480 at 533.0), its middle on the picture's middle line.
    /// </summary>
    /// <remarks>
    /// <para>The transition's clock is this screen's: the field's shatter (its own half of it, the BattleShatter in
    /// scenes/field/FieldScene.cs) reads it, so the field's picture is gone before the band comes in. Not
    /// established: the retail's shard count, their paths and the effect that draws them; the shatter's pieces are
    /// fitted on the footage's fragments (about five by five pixels of the 320 by 240 screen) and on how much of the
    /// picture is left at every moment.</para>
    /// <para>Not established: the retail's opening camera. The executable's battle-camera records lie
    /// outside the installed executable (0x800FB37C is past the file's end at 0x800F6124, the header's load
    /// address being 0x80011124), so the opening's camera is fitted on the footage's band alone: the floor's tiles
    /// and their slope.</para>
    /// </remarks>
    public const double OpeningShatter = 2.4;
    /// <summary>The black gap between the shatter and the band (the footage: 531.4-532.35 s).</summary>
    public const double OpeningGap = 0.95;
    /// <summary>The seconds the band takes to grow to the whole picture (the footage: 532.35-532.95 s).</summary>
    public const double OpeningBand = 0.6;
    /// <summary>The seconds the camera takes to move to the arena's angle (the footage: 532.95-534.45 s).</summary>
    public const double OpeningMove = 1.5;
    /// <summary>The seconds from the battle's start to the command menu (the footage: 529.0-535.0 s).</summary>
    public const double OpeningMenu = 6.0;
    /// <summary>
    /// The opening camera, fitted on the footage's band (the stage's floor tiles and their slope): pitch 640, yaw 512,
    /// distance 2100, focused on (0, 0, 90), the middle of the arena's floor. Not established: where the retail's
    /// camera stands exactly; the tiles' size and their slope are what the footage gives.
    /// </summary>
    private const int OpeningPitch = 640, OpeningYaw = 512, OpeningDistance = 2100;
    private static readonly (double X, double Y, double Z) OpeningFocus = (0, 0, 90);

    /// <summary>The camera as it is now, placed on the rig (the preset's distance taken × <see cref="EyeScale"/>).</summary>
    private void PlaceCamera() => PlaceCamera(_shots.Eye, _shots.Focus);

    /// <summary>
    /// <summary>
    /// The screen colour the effect's program sets (0x8009D33C): the window's own band is drawn toward it.
    /// </summary>
    /// <remarks>
    /// <para>The effect's program sets the colour once its own counter reaches zero (0x801CC6EC: the red 128, the
    /// green 128 and the blue 32). The retail's fade (0x8009D440) moves the colour from the one before toward this
    /// one, one step each frame, while its position climbs to its target (the routine at 0x8009D33C sets the position
    /// to 1 and the target to 1, or to 2 when the position is already 1); when the fade is done the colour goes back
    /// to the neutral 128, 128, 128 (0x8009D3FC), so the band is its own again.
    ///
    /// The footage's own picture shows how little the colour reaches over the room: the floor away from the burst
    /// reads (24, 24, 24) before the strike and (26, 26, 26) under it, so the flood over the room is the burst's
    /// own pictures and not the area's colour. The colour is the window's own band, which the footage's HUD shows at
    /// (183, 65, 29) at the strike and back to (35, 36, 31) thirty frames later.</para>
    /// </remarks>
    private void SetScreenColour(byte red, byte green, byte blue)
    {
        // The fade's own rule (0x8009D440): the colour steps from the one before toward the new one over the fade's
        // frames, the position climbing to its target. The effect's own handler asks for one (0x8009D33C: the position
        // 1, the target 1), so the colour is at its height at once and the fade's own frames carry it down again.
        _screenColourOld = _screenColourNow;
        _screenColourNow = (red, green, blue);
        _screenColourFrames = 0;
        _screenColourTotal = ScreenColourFrames;
    }

    /// <summary>The screen colour the window's own band is drawn toward, under the battle's light.</summary>
    private void StepScreenColour()
    {
        if (_screenColourFrames < 0) return;
        if (_screenColourFrames >= _screenColourTotal)
        {
            // The fade is done: the colour goes back to the neutral 128, 128, 128 (0x8009D3FC), so the band is its
            // own again.
            _screenColourFrames = -1;
            Window.BandColour = null;
            return;
        }
        var (r, g, b) = _screenColourNow;
        // The strike's light tints the colour the way the GTE tints a primitive's own colour: the light's colour
        // times the light matrix (0xE200), which the retail builds from each light's colour and its direction.
        // The light 1 of the strike is four times red and once green (0x800C9880), so the colour's red rises and
        // its green and blue fall, and the wash is the red-orange the footage holds over the window.
        float lr = 1, lg = 1, lb = 1;
        if (_light is { } light)
        {
            // The picture faces the camera, so the light's own direction is the normal the GTE's matrix takes.
            var (lx, ly, lz) = light.Direction(1);
            double length = Math.Sqrt(lx * lx + ly * ly + lz * lz);
            var (mr, mg, mb) = length > 0 ? light.Matrix((lx / length, ly / length, lz / length)) : (0.0, 0.0, 0.0);
            lr = 1 + (float)mr * 0.65f; lg = 1 + (float)mg - 0.6f; lb = 1 + (float)mb - 0.8f;
        }
        // The fade's own step (0x8009D440): the colour moves from the one before toward this one over the fade's
        // frames, so the wash rises and falls as the footage holds it.
        float step = _screenColourTotal > 0 ? Math.Min(1f, (float)++_screenColourFrames / _screenColourTotal) : 1f;
        float Mix(byte from, byte to) => from + (to - from) * step;
        // The drawing area colour is the band's own colour: the footage's black band reads (0, 0, 0) before the
        // strike and (200, 40, 0) under it, while the band's own lettering keeps its colour over it ((225, 223, 217)
        // before, (228, 226, 227) under), so the colour is the band's fill and not a tint over the window.
        Window.BandColour = new Color(Mix(_screenColourOld.R, r) * lr / 255f, Mix(_screenColourOld.G, g) * lg / 255f,
            Mix(_screenColourOld.B, b) * lb / 255f);
    }

    /// <summary>The fade's own frames: the wash's own decay on the footage runs about thirty frames.</summary>
    private const int ScreenColourFrames = 30;

    private (byte R, byte G, byte B) _screenColourOld;
    private (byte R, byte G, byte B) _screenColourNow;
    private int _screenColourFrames = -1;
    private int _screenColourTotal;

    /// <summary>Places the camera from an eye and a focus (the distance taken × <see cref="EyeScale"/>).</summary>
    private void PlaceCamera((double X, double Y, double Z) eye, (double X, double Y, double Z) focus)
    {
        double dx = eye.X - focus.X, dy = eye.Y - focus.Y, dz = eye.Z - focus.Z, reach = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (reach < 1) return;
        int yaw = (int)Math.Round(Math.Atan2(dx, -dz) * 4096 / Math.Tau) & 0xFFF;
        int pitch = (int)Math.Round(Math.Asin(-dy / reach) * 4096 / Math.Tau);
        _camera.Place((float)focus.X, (float)focus.Y, (float)focus.Z, pitch, yaw, (int)Math.Round(reach * EyeScale));
    }

    /// <summary>What the camera knows of a fighter (its unit, place, facing and model point 6, scaled by the unit's scale).</summary>
    /// <summary>The last effect number an action started, and how many have started (for checks and captures).</summary>
    public int LastEffect { get; private set; } = -1;
    public int EffectsStarted { get; private set; }

    /// <summary>The battle's effects (<see cref="BattleEffects"/>).</summary>
    public BattleEffects Effects { get; } = new() { Name = "Effects" };

    /// <summary>Unit <paramref name="i"/>'s point <paramref name="n"/> now (its record +0x78 node, 0x800A2358); its middle when it has none.</summary>
    private (int X, int Y, int Z) PointOf(int i, int n)
    {
        var unit = _units[i].Unit;
        int x = (int)_at[i].X, z = (int)_at[i].Z;
        int scale = unit.Scale == 0 ? 4096 : unit.Scale;
        int node = unit.Points.Count > n ? unit.Points[n] : 255;
        int modelYaw = (_facing[i] + 2048) & 0xFFF;
        // Retail 0x800BB4DC–0x800BB574: unit model scale is unit_record[+0x02] / 4096 on all three axes.
        double unitScale = scale / 4096.0 * BattleMotion.BattleScale * unit.ModelScale;
        var at = node == 255 ? null : _playing[i].Motion.PointOf(node, x, 0, z, modelYaw, unitScale, KeyOf(i));
        return at is { } found ? ((int)found.X, (int)found.Y, (int)found.Z) : (x, -unit.Height * scale / 4096 / 2, z);
    }

    /// <summary>
    /// Shows an action's name banner (the message window over the action's camera) and holds the action's strike
    /// until the banner's window ends: the footage shows the banner up while the camera moves to the action's shot
    /// and the action's effect landing after it (the Kalivos fight at 1450.33-1452.33 s and 1460.72-1462.72 s).
    /// </summary>
    private void Banner(IReadOnlyList<BattleTextRun>? message)
    {
        Overlay.ShowMessage(message);
        _banner = message is { Count: > 0 } ? ActionBannerSeconds : 0;
        _pendingStrike = null;
        _actionPlaying = true;
        _actionFrames = 0;
    }

    /// <summary>
    /// An action's strike: it waits for the banner's window to end, and the damage numbers pop when the effect it
    /// starts has ended (the retail's step 20 waits for the effect to end, 0x800B8038: the actor's +0x7D4 bit 0x200).
    /// </summary>
    private void StrikeNow(Action strike, IReadOnlyList<(int Damage, Vector2 At, bool Heal)>? numbers = null)
    {
        void Run()
        {
            _effectBefore = EffectsStarted;
            strike();
            _afterEffect.Add(() =>
            {
                if (numbers != null) foreach (var (damage, at, heal) in numbers) Overlay.AddNumber(damage, at, heal);
                _actionPlaying = false;
                _closingPending = true;
                _eventTime = EventSeconds;
            });
        }
        if (_banner > 0) _pendingStrike = Run;
        else Run();
    }

    /// <summary>The waiting that ends when the effect has started and ended again.</summary>
    private void AfterEffect()
    {
        if (_afterEffect.Count == 0) return;
        if (EffectsStarted > _effectBefore && Effects.Running == 0)
        {
            var after = _afterEffect[0];
            _afterEffect.RemoveAt(0);
            after();
        }
    }

    /// <summary>What an action does when it lands (its effect, <see cref="BattleEffects"/>; the target's flinch): when the
    /// actor's run reaches the target, or at once when there is no run. Effects not built yet show nothing.</summary>
    private void Land(Combatant actor, Combatant target, int action, IReadOnlyList<Combatant>? spread = null,
        IReadOnlyList<(int Damage, Vector2 At, bool Heal)>? numbers = null)
    {
        void Strike()
        {
            StrikeNow(() =>
            {
                Act(actor, target);
                Effect(actor, target, action, spread);
            }, numbers);
        }
        int i = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
        if (i >= 0 && _runTo[i] != null && !_runHome[i]) _onStrike[i] = Strike;
        else Strike();
    }

    /// <summary>Starts action <paramref name="action"/>'s effect (its record's +0x0E; <see cref="BattleEffects"/>) on
    /// <paramref name="target"/>. Effects not built yet show nothing.</summary>
    private void Effect(Combatant actor, Combatant target, int action, IReadOnlyList<Combatant>? spread = null)
    {
        int effect = _content.BattleActions[action].Effect;
        int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
        if (a >= 0 && CastOf(effect / 100, actor) is { } cast)
        {
            // The effect's start plays its own motion (section 2 + index) on the caster (0x800B153C) and waits for the
            // caster's key to reach the cast's signal key (+0x7E) before it goes on.
            PlayEffectMotion(a, _content.EffectData(effect / 100), cast.Index);
            _casts.Add((a, cast.Key, () => StartEffect(actor, target, action, spread)));
            return;
        }
        if (a >= 0 && effect / 100 == 10 && actor.Side == BattleSide.Party) PlayMotion(actor, HealPart, 1);
        StartEffect(actor, target, action, spread);
    }

    /// <summary>Effect starts waiting for their caster's signal key (see <see cref="CastOf"/>).</summary>
    private readonly List<(int Unit, int Key, Action Start)> _casts = new();

    /// <summary>The unit indices of a cast's targets: <paramref name="target"/>, then the rest of <paramref name="spread"/>.</summary>
    private List<int> TargetsOf(Combatant target, IReadOnlyList<Combatant>? spread)
    {
        var aims = new List<int>();
        foreach (var fighter in spread ?? [target])
        {
            int k = _units.FindIndex(u => ReferenceEquals(u.Fighter, fighter.Body ?? fighter));
            if (k >= 0 && !aims.Contains(k)) aims.Add(k);
        }
        return aims;
    }

    /// <summary>Heal's act motion for a party member not in its table (0x801CC690: 0x800B12D4 with 13).</summary>
    public const int HealPart = 13;

    /// <summary>
    /// A spell's cast (read as the user's allowed last resort): the effect's start routine looks the caster's unit (+0x70)
    /// up in its own table, unless battle flag 14 is set, and on a match plays the effect's motion section 2 + the entry's
    /// index (0x800B153C) and sets the caster's signal key (+0x7E) to the entry's; otherwise the act motion stands (a party
    /// member's, or 0x8009E124's for an enemy). Tables: Break (group 3, 0x801CBB7C/8C/9C) units 2, 77, 413 index 0, units
    /// 3, 86, 415 index 2, unit 281 index 1; Flame (group 4, 0x801CB9DC/9EC/9FC) units 2, 77, 413 index 0, units
    /// 3, 86, 415 index 2, unit 281 index 1; Vortex (5, 0x801CC274/27C) unit 2 index 0, 281 index 1; Freeze (8,
    /// 0x801CC2B8/2C4/2D0) units 2, 77, 413 index 0, 281 index 1; Heal (10, 0x801CC7D8) units 2, 77, 413 index 0, 414
    /// index 1; every key 20.
    /// <para>Kalivos's claws: the same program (its table at 0x801CCB1C, the unit 331 and the key) for Blade Claw R
    /// (group 37, effect 3700, key 14) and Blade Claw L (group 59, effect 5900, key 19). The effect's section 2 is
    /// the claw motion itself (36 keys), so the Kalivos swings his claw and the effect waits for his key 19 before
    /// it strikes: with the banner's two seconds over at 1452.33 s the strike falls at 1452.96 s and the shock
    /// ring's sixteen frames put the flash at 1453.5 s, as the footage has it.</para>
    /// </summary>
    private static (int Index, int Key)? CastOf(int group, Combatant caster)
    {
        int unit = caster.Unit;
        (int Unit, int Index, int Key)[] table = group switch
        {
            3 => [(2, 0, 20), (77, 0, 20), (413, 0, 20), (3, 2, 20), (86, 2, 20), (415, 2, 20), (281, 1, 20)],
            4 => [(2, 0, 20), (77, 0, 20), (413, 0, 20), (3, 2, 20), (86, 2, 20), (415, 2, 20), (281, 1, 20)],
            5 => [(2, 0, 20), (281, 1, 20)],
            8 => [(2, 0, 20), (77, 0, 20), (413, 0, 20), (281, 1, 20)],
            10 => [(2, 0, 20), (77, 0, 20), (413, 0, 20), (414, 1, 20)],
            37 => [(331, 0, 14)],
            59 => [(331, 0, 19)],
            _ => [],
        };
        foreach (var (u, index, key) in table) if (u == unit) return (index, key);
        return null;
    }

    private void PlayEffectMotion(int i, BattleEffectData data, int index)
    {
        var section = data.Section(2 + index);
        if (section.Length <= BattleMotion.HeaderSize) return;
        _playing[i] = new UnitMotion(BattleMotion.Decode(section), _key, 1, -1);
    }

    /// <param name="spread">Every target of one cast (Extend's spread, the target first); the effect covers them all, as
    /// the game's effect instance holds its targets (0x800B0F38 / 0x800B0F1C).</param>
    private void StartEffect(Combatant actor, Combatant target, int action, IReadOnlyList<Combatant>? spread = null)
    {
        // Flame and Vortex draw over the whole list; the other effects are drawn here once per target.
        if (spread is { Count: > 1 } && _content.BattleActions[action].Effect / 100 is not (4 or 5))
        {
            foreach (var each in spread) StartEffect(actor, each, action);
            return;
        }
        int t = _units.FindIndex(u => ReferenceEquals(u.Fighter, target.Body ?? target));
        if (t < 0) return;
        int effect = _content.BattleActions[action].Effect;
        LastEffect = effect;
        EffectsStarted++;
        // The effect's CD-XA sound (option 0x08, the second music: XA track = file ÷ 8, channel % 8 of IXA/Exx.IXA), as
        // its overlay sends it: groups 2 0x74, 4 0x58, 5 0x32, 8 0x23, 10 0x6F, 23 0x73, 28 and 35 0x5E, 30
        // 0x5F, 40 0x2E, 41 0x3D, 48 0x45, 54 0x5B. Sent here as the effect starts; most overlays send it from their
        // start routine at the act's key, some (1, 2, 4) a little later, as the shot or the throw leaves.
        int stream = (effect / 100) switch
        {
            2 => 0x74, 3 => 0x2D, 4 => 0x58, 5 => 0x32, 8 => 0x23, 10 => 0x6F, 23 => 0x73, 28 or 35 => 0x5E, 30 => 0x5F,
            40 => 0x2E, 41 => 0x3D, 48 => 0x45, 54 => 0x5B, _ => -1,
        };
        if (stream >= 0) PlaySound(0x080000 | stream);
        switch (effect)
        {
            case 0: Hurt(t); PlaySound(HitSound(actor)); Effects.Hit(() => t < _units.Count ? PointOf(t, 1) : (0, 0, 0), BattleEffects.Strike); break;
            // The claws, shots and 11400 hurt the target at once (their act-key routines call 0x800B270C); the bites at
            // their frame 24, with their camera (see BiteCamera).
            case 3300: Bite(actor, t); Effects.Bite(_content.EffectData(33), PointOf(t, 1)); break;
            // Kalivos's 3800 (group 38, BATLOVR record 93): the same bite library as group 33's, constants and all.
            case 3800: Bite(actor, t); Effects.Bite(_content.EffectData(38), PointOf(t, 1)); break;
            // Olivier's 5800 (group 58, BATLOVR record 113): the bite again, with its own sprite.
            case 5800: Bite(actor, t); Effects.Bite(_content.EffectData(58), PointOf(t, 1)); break;
            case 3400:
                LightAbout(actor, partC: false);
                break;
            case 5500:
                // Group 55 (BATLOVR record 110; past 0x88C its code is group 54's): 0x801CB2B8 waits 40 frames, then
                // 0x801CB0D8 sets light 1's colour to black in one frame (0x8009CCEC).
                Effects.Over(41, f => { if (f == 40) _light?.Ease(1, 1, 0, 0, 0); });
                break;
            case 2700:
            {
                // The flee (group 27, BATLOVR record 82: the handler 0x801CB314, the per-target routine 0x801CB2C8 and
                // the library 0x801CB1C4): forty frames later the effect's own sound plays (the variant's word of the
                // table at 0x801CB3A4, 0x40011 + the variant mod 6) and light 1 is eased to black in one frame
                // (0x801CB0D8, 0x8009CCEC). Nothing is drawn: the object the library makes (type 12) has a draw
                // routine of no account (0x801CB140).
                Effects.Over(41, f =>
                {
                    if (f != 40) return;
                    PlaySound(0x40011 + (effect % 100) % 6);
                    _light?.Ease(1, 1, 0, 0, 0);
                });
                break;
            }
            case 5200:
            {
                var unit = _units[t].Unit;
                int scale = unit.Scale == 0 ? 4096 : unit.Scale;
                Effects.Glimmer(_content.EffectData(52), ((int)_at[t].X, 0, (int)_at[t].Z), unit.Radius * scale / 4096, unit.Height * scale / 4096);
                LightAbout(actor, partC: true);
                break;
            }
            case 11400: Hurt(t); Effects.Hit(() => t < _units.Count ? PointOf(t, 1) : (0, 0, 0), BattleEffects.Blow); break;
            case 3700 or 5900:
                // The claw's flash is the effect's own pictures (the burst and the shock ring as sprites), not the
                // ring of primitives (BattleEffects.Claw), and the arena washes red under the strike (the effect's
                // own handler sets light 1 to the target's point and eases it to four times red).
                //
                // The retail's own handler (0x801CC76C) turns the screen colour on (0x800CF17C) and puts the
                // sprite on the target's point 1.
                Hurt(t); PlaySound(0x40002);
                Effects.Claw(_content.EffectData(effect / 100), () => t < _units.Count ? PointOf(t, 1) : (0, 0, 0),
                    _light, () => SetScreenColour(128, 128, 32));
                break;
            case 4000:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a >= 0) Effects.Swarm(_content.EffectData(40), PointOf(a, 0), PointOf(t, 1), () => { Hurt(t); PlaySound(0x40006); });
                break;
            }
            case 3500 or 2800:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                var user = _units[a].Unit;
                int scale = user.Scale == 0 ? 4096 : user.Scale;
                if (effect == 3500)
                    Effects.Charge(_content.EffectData(35), ((int)_at[a].X, 0, (int)_at[a].Z), user.Radius * scale / 4096, user.Height * scale / 4096, PointOf(a, 1), PointOf(t, 1), hurt: () => { Hurt(t); PlaySound(0x4000D); });
                else
                {
                    var six = PointOf(a, 6);
                    Effects.Charge(_content.EffectData(28), ((int)_at[a].X, 0, (int)_at[a].Z), user.Radius * scale / 4096, user.Height * scale / 4096 / 2, six, PointOf(t, 1), six.Y, () => { Hurt(t); PlaySound(0x4000D); });
                }
                break;
            }
            case 2302:
            {
                // The camera task (0x801CB358 through 0x800C59BC, routine 4): the eye at the user's point 6, looking at
                // the target's point 1.
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                // 0x800C5A1C(1, 4): switched to whatever MotionView says.
                if (a >= 0)
                {
                    var (eye, focus) = (PointOf(a, 6), PointOf(t, 1));
                    _shots.Steer((eye.X, eye.Y, eye.Z), (focus.X, focus.Y, focus.Z), 100, 100);
                    _shots.Snap();
                }
                // The user's targets (0x800B0F38 / 0x800B0F1C): here the one the event names, so a lock ends the search.
                Effects.LockOn(() => _shots.Eye, _content.Battle.HeadUpPage(), effect % 100, () => _shots.Arrived, () => PlaySound(0x080075), () => _key);
                break;
            }
            case 300:
            {
                // Break (group 3, BATLOVR record 58): the rock is thrown from the caster's feet (the caster's own place
                // less the height of its model, 0x801CB6F0) and lands on the target's point 1.
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                var from = ((int)_at[a].X, 0, (int)_at[a].Z);
                Effects.Break(_content.EffectData(3), from, () => PointOf(t, 1), () => { Hurt(t); PlaySound(0x40001); });
                break;
            }
            case 800:
                if (MotionView) FreezeCamera(t);
                Effects.Freeze(_content.EffectData(8), PointOf(t, 1) with { Y = 0 }, frozen => { if (frozen) _frozen.Add(t); else _frozen.Remove(t); }, () => Hurt(t));
                break;
            case 500:
            {
                // Every target of the spell (the overlay lists up to 64): the one the funnel is on turns 0x180 a frame.
                var aims = TargetsOf(target, spread);
                var places = aims.Select(k => ((int)_at[k].X, (int)_at[k].Z)).ToList();
                Effects.Vortex(_content.EffectData(5), places, k => { int u = aims[k]; if (u < _facingGoal.Count) _facingGoal[u] = (_facingGoal[u] - 0x180) & 0xFFF; }, k => Hurt(aims[k]));
                break;
            }
            case 600:
            {
                PlaySound(0x280045);
                var data = _content.EffectData(6);
                foreach (int u in TargetsOf(target, spread))
                {
                    int idx = u;
                    var unit = _units[idx].Unit;
                    int scale = unit.Scale == 0 ? 4096 : unit.Scale;
                    Effects.Aqua(data, ((int)_at[idx].X, (int)_at[idx].Z), unit.Radius * scale / 4096, unit.Height * scale / 4096,
                        () => { if (idx < _facingGoal.Count) _facingGoal[idx] = (_facingGoal[idx] + 0xCC) & 0xFFF; },
                        () => Hurt(idx));
                }
                break;
            }
            case 700:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                var data = _content.EffectData(7);
                var from = PointOf(a, 1);
                foreach (int u in TargetsOf(target, spread))
                {
                    int idx = u;
                    Effects.SparkSpell(data, from, PointOf(idx, 1), () => { Hurt(idx); PlaySound(0x40008); });
                }
                break;
            }
            case 900 or 1100 or 1200 or 1201 or 1202 or 1205 or 1206 or 1600 or 1800 or 17800 or 17804 or 17805 or 17900 or 17905:
            {
                int group = effect / 100;
                var data = _content.EffectData(group);
                bool debuff = group is 9 or 178;
                var tint = group switch
                {
                    11 => (128, 128, 64),
                    12 => (64, 128, 96),
                    16 or 18 => (64, 128, 128),
                    178 => (128, 48, 96),
                    179 => (96, 96, 128),
                    _ => (112, 112, 128),
                };
                foreach (int u in TargetsOf(target, spread))
                {
                    var unit = _units[u].Unit;
                    int scale = unit.Scale == 0 ? 4096 : unit.Scale;
                    Effects.SupportAura(data, ((int)_at[u].X, (int)_at[u].Z), unit.Height * scale / 4096, unit.Radius * scale / 4096, tint, rising: !debuff);
                }
                break;
            }
            case 7800 or 8100 or 8300 or 8500 or 8800 or 9800 or 11600 or 11900 or 12100 or 14700 or 15400 or 15600 or 18800 or 18810 or 19100 or 19400 or 20400:
            {
                int group = effect / 100;
                var data = _content.EffectData(group);
                int spriteSet = group switch { 121 => -1, 98 or 188 or 191 or 194 => 1, _ => 0 };
                bool hasModel = group is 78 or 83 or 85 or 98 or 116 or 121 or 154 or 194;
                var tint = group switch
                {
                    78 or 116 => (128, 112, 80),
                    81 or 188 => (128, 72, 40),
                    83 or 156 => (80, 128, 96),
                    85 or 98 or 154 => (64, 112, 128),
                    88 or 147 => (128, 128, 64),
                    119 or 191 => (112, 64, 128),
                    _ => (128, 128, 128),
                };
                foreach (int u in TargetsOf(target, spread))
                {
                    int idx = u;
                    Effects.SpellImpact(data, PointOf(idx, 1), spriteSet, hasModel, tint, () => { Hurt(idx); PlaySound(0x40001); });
                }
                break;
            }
            case 5100:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                PlaySound(0x40006);
                Effects.Lightning(_content.EffectData(51), PointOf(a, 6), PointOf(t, 1), () => { Hurt(t); PlaySound(0x40008); });
                break;
            }
            case 3900:
                Bite(actor, t);
                Effects.Over(0x3D - 0x32 + 1, f => { if (f == 0x3D - 0x32) Bite(actor, t); });
                Effects.Bite(_content.EffectData(39), PointOf(t, 1), 2, 0x3D - 0x32);
                break;
            case 400:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                var aims = TargetsOf(target, spread);
                var thrown = aims.Select(k =>
                {
                    var unit = _units[k].Unit;
                    int radius = unit.Radius * (unit.Scale == 0 ? 4096 : unit.Scale) / 4096;
                    return (PointOf(k, 1), ((int)_at[k].X, (int)_at[k].Z), radius);
                }).ToList();
                Effects.Flame(_content.EffectData(4), ((int)_at[a].X, 0, (int)_at[a].Z), thrown, n => { Hurt(aims[n]); PlaySound(0x40001); });
                break;
            }
            case 200:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                var (mx, my, mz) = PointOf(a, 1);
                double face = (_facing[a] + 0x9C0) * Math.Tau / 4096;
                var camera = MotionView ? BazookaCamera(a, t) : null;
                Effects.Bazooka(_content.EffectData(2), ((int)(mx + Math.Sin(face) * 30), my - 40, (int)(mz + Math.Cos(face) * 30)), PointOf(t, 1), () => { Hurt(t); PlaySound(0x40009); },
                    shot => { BazookaLight(shot); camera?.Invoke(shot); });
                BazookaFlash();
                break;
            }
            case >= 6400 and <= 7799:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                int group = effect / 100;
                var data = _content.EffectData(group);
                bool hasModel = group is not (64 or 66 or 75);
                int trailSet = group == 75 ? -1 : 0;
                int burstSet = group switch { 75 => -1, 64 or 76 => 0, _ => 1 };
                var (mx, my, mz) = PointOf(a, 1);
                double face = (_facing[a] + 0x9C0) * Math.Tau / 4096;
                var muzzle = ((int)(mx + Math.Sin(face) * 30), my - 40, (int)(mz + Math.Cos(face) * 30));
                foreach (int u in TargetsOf(target, spread))
                {
                    int idx = u;
                    Effects.ArmShot(data, muzzle, PointOf(idx, 1), hasModel, trailSet, burstSet, () => { Hurt(idx); PlaySound(0x40009); });
                }
                BazookaFlash();
                break;
            }
            case 3000:
            {
                var unit = _units[t].Unit;
                int scale = unit.Scale == 0 ? 4096 : unit.Scale;
                Effects.Whirl(_content.EffectData(30), ((int)_at[t].X, -unit.Height * scale / 4096 / 2, (int)_at[t].Z));
                break;
            }
            case 4800:
            {
                var unit = _units[t].Unit;
                int scale = unit.Scale == 0 ? 4096 : unit.Scale;
                int frames = Effects.Column(_content.EffectData(48), ((int)_at[t].X, (int)_at[t].Z), unit.Radius * scale / 4096, unit.Height * scale / 4096, () => Hurt(t));
                _spins.Add((t, 0x66, frames));
                break;
            }
            case 4100 or 4200 or 4600 or 5400:
            {
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                if (a < 0) break;
                // The fighters' points at their homes (the setups put their +0x80 and +0x88 in): Gremalkin's spores go
                // from its point 6 to the target's point 1, Stirge's drain from the target's point 1 to its own.
                var user = _units[a].Unit;
                var unit = _units[t].Unit;
                (int, int, int) Home(int i, int n) { var p = PointOf(i, n); return ((int)_at[i].X, p.Y, (int)_at[i].Z); }
                if (effect == 4100)
                    Effects.Stream(_content.EffectData(41), 0, 1, Home(a, 6), Home(t, 1), unit.Radius, (user.Radius, user.Height), BattleEffects.Spores, () => Hurt(t));
                else if (effect == 5400)
                    Effects.Stream(_content.EffectData(54), 0, 1, Home(a, actor.Unit == 0x123 ? 6 : 1), Home(t, 1), unit.Radius, (user.Radius, user.Height), BattleEffects.Motes, () => Hurt(t));
                else if (effect == 4200)
                    Effects.Stream(_content.EffectData(42), 0, 1, Home(a, 1), Home(t, 1), unit.Radius, (user.Radius, user.Height), BattleEffects.Wisps, () => { Hurt(t); PlaySound(0x40021); });
                else
                {
                    PlaySound(0x4000D);
                    Effects.Stream(_content.EffectData(46), 0, 0, Home(t, 1), Home(a, 1), unit.Radius, (user.Radius, user.Height), BattleEffects.Drain);
                }
                break;
            }
            case 100:
            {
                // Group 1's start (0x801CC1F4) gives the shooter its signal key, 28 (0x1C; for unit 0 and 0x19B; another
                // shooter's comes from its act motion, 0x800B12D4, taken as 28 too) and sets up its first camera; the
                // shot (0x801CBD88) waits for that key.
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                int record = MotionView && a >= 0 ? ShotCamera(a, t) : -1;
                Effects.Over(ShotKey + 1, f =>
                {
                    if (f != ShotKey) return;
                    // The fire routine sends the shot's CD-XA sound, track 0x72 (0x801CBE3C).
                    PlaySound(0x080072);
                    Hurt(t);
                    Effects.Shot(_content.EffectData(1), PointOf(t, 1));
                    if (record == 4 && a >= 0) FireCamera(a, t);
                });
                break;
            }
            case 1000:
            {
                if (MotionView) HealCamera(t);
                var unit = _units[t].Unit;
                int scale = unit.Scale == 0 ? 4096 : unit.Scale;
                Effects.Heal(_content.EffectData(10), ((int)_at[t].X, (int)_at[t].Z), unit.Height * scale / 4096, unit.Radius * scale / 4096);
                HealLight(t);
                break;
            }
            case 3600:
            case 3601:
            {
                // Kalivos's 3600 and 3601 (group 36, BATLOVR record 91: the handler 0x801CC9F8, the actor setup
                // 0x801CC498, the actor's per-frame routine 0x801CBEB4 and the per-target routine 0x801CC86C).
                var data = _content.EffectData(36);
                // The struck unit's own motion (0x801CC86C): the effect's motion section 2 for Kalivos (unit 331) and
                // section 3 for Kuiper Core (453); any other unit takes the hurt path.
                if (_units[t].Unit.Index == 331) PlayEffectMotion(t, data, 0);
                else if (_units[t].Unit.Index == 453) PlayEffectMotion(t, data, 1);
                int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
                Effects.Beam(data, a >= 0 ? PointOf(a, 1) : PointOf(t, 1), PointOf(t, 1), frame =>
                {
                    // The light (0x801CC24C): light 1's direction is the actor's point and its colour eases to blue
                    // (0, 0, 0x4000) over 8 frames at the first frame and to black from the next (0x8009CCEC).
                    if (frame == 0) BeamLight(a);
                    else _light?.Ease(1, 8, 0, 0, 0);
                    if (frame == 13) PlaySound(0x4000D);
                    if (frame is 20 or 24 or 28) { PlaySound(0x40002); Hurt(t); }
                    if (frame == 30) PlaySound(0x6000D);
                });
                break;
            }
            default:
            {
                int group = effect / 100;
                if (group is >= 1 and <= BattleEffectData.MaxGroup)
                {
                    var data = _content.EffectData(group);
                    int spriteSet = data.HasSpriteSet(0) ? 0 : data.HasSpriteSet(1) ? 1 : -1;
                    bool hasModel = data.HasModel(16);
                    foreach (int u in TargetsOf(target, spread))
                    {
                        int idx = u;
                        Effects.SpellImpact(data, PointOf(idx, 1), spriteSet, hasModel, (128, 128, 128), () => { Hurt(idx); PlaySound(0x40001); });
                    }
                }
                break;
            }
        }
    }

    /// <summary>
    /// A fighter's place on the screen, in the battle picture's own 320 by 224 grid: where its model point 6 stands,
    /// as the camera sees it. The footage's first battle has the Kobold at the column 117 and Ashley at 260.
    /// </summary>
    public int ScreenColumnOf(Combatant fighter) => Subject(fighter).ScreenX;

    private CameraSubject Subject(Combatant fighter)
    {
        var shown = fighter.Body ?? fighter;
        int i = _units.FindIndex(u => ReferenceEquals(u.Fighter, shown));
        if (i < 0) return default;
        var unit = _units[i].Unit;
        int x = (int)_at[i].X, z = (int)_at[i].Z;
        int yaw = _facing[i];
        int scale = unit.Scale == 0 ? 4096 : unit.Scale;
        var p = PointOf(i, 6);
        int screenX = _camera.Project(x * 256, 0, z * 256) is { } at ? (int)at.X : 0;
        return new CameraSubject(x, z, yaw, unit.Radius * scale / 4096, unit.Height * scale / 4096, p, unit.Speed, shown.Side == BattleSide.Party, screenX, unit.CameraYaw);
    }

    /// <summary>Draws for what is only shown or heard (an effect's sound or camera): they come from the game's one
    /// generator, like every other draw, so the battle's whole sequence is the retail's.</summary>
    private int _presentation() => _random();

    /// <summary>The field's sound, which holds the battle's banks while it lasts (the field scene loads them).</summary>
    public Wol.Games.Wild2.Runtime.FieldSound? Sound { get; set; }

    /// <summary>
    /// The world the battle is fought in: the Equip and Form screens are the executable's own screens, which work on
    /// the world's party and bag (the field menu's screens, which the battle shares). The screens cannot be opened
    /// without it.
    /// </summary>
    public FieldWorld? World { get; set; }
    /// <summary>The Equip screen (the executable's own, 0x80088BF4).</summary>
    public EquipScreen Equip => _equip!;
    /// <summary>The Form screen (the executable's own, 0x8008A4FC).</summary>
    public FormScreen Form => _form!;
    private EquipScreen _equip = null!;
    private FormScreen _form = null!;

    /// <summary>Effect 0's hit sound (0x800C9568): a party member's from its character's word of 0x800ED39C, an enemy's
    /// 0x40000 + rand % 3.</summary>
    private int HitSound(Combatant actor)
    {
        if (actor.Side != BattleSide.Party) return 0x40000 + _presentation() % 3;
        int character = Math.Clamp(actor.Character, 0, 7);
        return BitConverter.ToInt32(Wol.Games.Wild2.Installation.GameExecutable.At(_content.Executable, 0x800ED39C + 4u * (uint)character, 4));
    }

    /// <summary>A sound effect as the effects ask for one (0x8009DAC4, 0x8009DBAC, 0x8009DBCC: <c>sound | options &lt;&lt;
    /// 16</c>, played by 0x80034EBC as opcode 0x1C's are): option 0x04 the battle's effects bank (BATLSND image 0).</summary>
    private void PlaySound(int code) => Sound?.PlaySound(code & 0xFFFF, code >> 16);

    /// <summary>
    /// An action begins: with MotionView, its camera (step 24, 0x800B301C). The shot is the retail's own draw (its
    /// routine 0x800B388C: the row of the effect group or of the enemy's unit record, and one of the row's ten
    /// choices), taken from the game's one generator, so it is the retail's shot when the run's numbers are.
    /// </summary>
    private void ActionCamera(Combatant actor, Combatant? target, int action)
    {
        Face(actor, target);
        _cameraEpoch++;
        // Without MotionView the overview holds; an effect that moved the camera anyway (Lock On) gives it back as the
        // overview returns at an action's end (step 22: record 2, routine 5, 25%).
        if (!MotionView) { _shots.Overview(_content.Executable, State.CameraPreset, State.Layout, 25); return; }
        if (target == null) return;
        int row = actor.Side == BattleSide.Party
            ? (action >= 0 ? _shots.RowOf(_content.BattleActions[action].EffectGroup) : 0)
            : actor.Source?.CameraRow ?? 0;
        _shots.Action(_shots.Choice(row, _cameraRandom), () => Subject(actor), () => [Subject(target)], _cameraRandom);
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Echo: true }) return;
        bool handled = true;
        if (_phase == Phase.Command && !FixedCommand && DirectionReleased(input)) Window.Selected = BattleWindow.FightIcon;
        else if (_phase == Phase.Fight && !FixedCommand && DirectionReleased(input)) MoveCommand(-1);
        else if (_phase == Phase.Fight && input.IsActionPressed("ps_up")) MoveCommand(0);
        else if (_phase == Phase.Fight && input.IsActionPressed("ps_down")) MoveCommand(1);
        else if (_phase == Phase.Fight && input.IsActionPressed("ps_left")) MoveCommand(2);
        else if (_phase == Phase.Fight && input.IsActionPressed("ps_right")) MoveCommand(3);
        else if (_phase == Phase.Command && input.IsActionPressed("ps_left"))
        {
            Window.Selected = FixedCommand && Window.Selected == BattleWindow.FleeIcon ? BattleWindow.FightIcon : BattleWindow.AutoIcon;
            PlaySound(0);
        }
        else if (_phase == Phase.Command && input.IsActionPressed("ps_right"))
        {
            Window.Selected = FixedCommand && Window.Selected == BattleWindow.AutoIcon ? BattleWindow.FightIcon : BattleWindow.FleeIcon;
            PlaySound(0);
        }
        else if (_phase == Phase.Command && input.IsActionPressed("ps_up"))
        {
            Window.Selected = FixedCommand && Window.Selected == BattleWindow.FormIcon ? BattleWindow.FightIcon : BattleWindow.EquipIcon;
            PlaySound(0);
        }
        else if (_phase == Phase.Command && input.IsActionPressed("ps_down"))
        {
            Window.Selected = FixedCommand && Window.Selected == BattleWindow.EquipIcon ? BattleWindow.FightIcon : BattleWindow.FormIcon;
            PlaySound(0);
        }
        else if (_phase is Phase.Equip or Phase.Form && input.IsActionPressed("ps_left")) MoveRank(-1);
        else if (_phase is Phase.Equip or Phase.Form && input.IsActionPressed("ps_right")) MoveRank(1);
        else if (_phase == Phase.Equip && input.IsActionPressed("ps_l1")) _equip.SwitchMember(-1);
        else if (_phase == Phase.Equip && input.IsActionPressed("ps_r1")) _equip.SwitchMember(1);
        else if (input.IsActionPressed("ps_up") || input.IsActionPressed("ps_left")) Move(-1);
        else if (input.IsActionPressed("ps_down") || input.IsActionPressed("ps_right")) Move(1);
        else if (input.IsActionPressed("ps_cross")) Confirm();
        else if (input.IsActionPressed("ps_circle")) Back();
        else handled = false;
        if (handled) GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// Whether a direction button was let go: the retail's cross returns to the middle (Fight) when the direction is
    /// released, and the icon the direction points at is held only while it is down (0x80091E98).
    /// </summary>
    private static bool DirectionReleased(InputEvent input) => input.IsActionReleased("ps_up") || input.IsActionReleased("ps_down")
        || input.IsActionReleased("ps_left") || input.IsActionReleased("ps_right");

    /// <summary>Moves the cursor: on the command cross to the icon its direction names, along the Fight cross, the
    /// items, the allies, or the living enemies.</summary>
    public void Move(int step)
    {
        if (_phase == Phase.Defeated)
        {
            if (Continue != null) { int next = step < 0 ? 0 : 1; if (Continue.Cursor != next) PlaySound(0); Continue.Choose(next); }
            return;
        }
        if (_phase == Phase.Command)
        {
            Window.Selected = step > 0 ? BattleWindow.FleeIcon : BattleWindow.AutoIcon;
            PlaySound(0);
        }
        else if (_phase == Phase.Fight)
        {
            // The Fight command's list: the executable's order (the names at 0x8001E2D5 on), the cursor moving along it.
            var list = FightList();
            int at = Math.Max(0, list.IndexOf(_fight));
            _fight = list[(at + step + list.Count) % list.Count];
            ShowFight();
            PlaySound(0);
        }
        else if (_phase == Phase.Force) { _forceAt = (_forceAt + step + BattleState.ForceAbilities) % BattleState.ForceAbilities; ShowForce(); PlaySound(0); }
        else if (_phase == Phase.Spells) { int count = PowerCount(_member!); if (count == 0) return; _spellAt = (_spellAt + step + count) % count; ShowSpell(); PlaySound(0); }
        else if (_phase == Phase.Items) { if (_usable.Count == 0) return; _itemAt = (_itemAt + step + _usable.Count) % _usable.Count; ShowItem(); PlaySound(0); }
        else if (_phase == Phase.Ally)
        {
            var allies = AllyTargets();
            if (allies.Count == 0) return;
            _ally = (_ally + step + allies.Count) % allies.Count;
            ShowAlly();
            PlaySound(0);
        }
        else if (_phase == Phase.Target)
        {
            var living = LivingEnemies();
            if (living.Count == 0) return;
            int at = Math.Max(0, living.IndexOf(State.Enemies[_target]));
            _target = State.Enemies.ToList().IndexOf(living[(at + step + living.Count) % living.Count]);
            ShowTarget();
            PlaySound(0);
        }
        else if (_phase == Phase.Equip) _equip.Move(step);
        else if (_phase == Phase.Form) _form.Move(step);
    }

    /// <summary>Moves the cursor between the ranks of the open screen (the left and right directions).</summary>
    public void MoveRank(int step)
    {
        if (_phase == Phase.Equip) _equip.MoveRank(step);
        else if (_phase == Phase.Form) _form.MoveRank(step);
    }

    /// <summary>
    /// The cross's Equip command opens the executable's own Equip screen (the record at 0x80123BB8, the handler
    /// 0x80088BF4, which opens 0x800873FC), the same screen the field menu's Equip command opens. The battle's flags
    /// refuse it: the bit 0x04 of the byte at gp+0x564 gives "Cannot change equipment" (0x80091F48).
    /// </summary>
    private void OpenEquip()
    {
        if ((State.CommandFlags & 0x04) != 0) { PlaySound(3); Overlay.ShowMessage(_text.Format(BattleText.CannotChangeEquipment)); return; }
        if (World is not { } world) return;
        PlaySound(1);
        Overlay.ShowMessage(null);
        _equip.Open(world, _member?.Character ?? -1);
        _equip.Visible = true;
        Window.Visible = false;
        _phase = Phase.Equip;
    }

    /// <summary>
    /// The cross's Form command opens the executable's own Form screen (the record at 0x80123C48, the handler
    /// 0x8008A4FC, which opens 0x8008939C), the same screen the field menu's Form command opens. The screen opens on
    /// the party's places and the circle reaches the command choice (Change Places, Change Party). The battle's flags
    /// refuse it: the bit 0x02 of the byte at gp+0x564 gives "Cannot change places" and the bit 0x01 "Time is halted"
    /// (0x80091F48).
    /// </summary>
    private void OpenForm()
    {
        if ((State.CommandFlags & 0x02) != 0) { PlaySound(3); Overlay.ShowMessage(_text.Format(BattleText.CannotChangePlaces)); return; }
        if ((State.CommandFlags & 0x01) != 0) { PlaySound(3); Overlay.ShowMessage(_text.Format(BattleText.TimeIsHalted)); return; }
        if (World is not { } world) return;
        PlaySound(1);
        Overlay.ShowMessage(null);
        _form.Open(world);
        _form.Visible = true;
        Window.Visible = false;
        _phase = Phase.Form;
    }

    /// <summary>The screen closes itself: the command cross comes back.</summary>
    private void CloseScreens()
    {
        bool fromEquip = _equip.Visible;
        _equip.Visible = false;
        _form.Visible = false;
        Window.Visible = true;
        _phase = Phase.Command;
        if (fromEquip)
        {
            foreach (var member in State.Party)
            {
                if (member.Character != 3) continue;
                int medium = member.Record.Words[BattleState.MediumPlace] - BattleState.FirstMedium;
                member.Spells = (uint)medium < BattleState.Mediums
                    ? [_content.Spells[32 + 2 * medium], _content.Spells[33 + 2 * medium]] : [];
            }
        }
    }

    /// <summary>The cross: Fight opens the target choice, Flee flees, a target attacks it, a result line goes on.</summary>
    public void Confirm()
    {
        switch (_phase)
        {
            case Phase.Defeated:
                PlaySound(1);
                if (Continue is { Cursor: 0 }) State.ContinueChosen();
                Finish();
                break;
            case Phase.Command when Window.Selected == BattleWindow.FleeIcon:
                if (!State.CanFlee) { PlaySound(3); Overlay.ShowMessage(_text.Format(BattleText.CannotEscape)); return; }
                PlaySound(1);
                State.Command(_member!, new BattleCommand(BattleCommandKind.Flee));
                NextCommand();
                break;
            case Phase.Command when Window.Selected == BattleWindow.AutoIcon:
                // Auto Battle (G+0x9B6): the game's byte, which the cross's Auto command turns on and off (0x80091DFC).
                // The member then takes no command when it has an auto style, and the round plays without it.
                PlaySound(1);
                State.ToggleAuto();
                NextCommand();
                break;
            case Phase.Command when Window.Selected == BattleWindow.EquipIcon:
                OpenEquip();
                break;
            case Phase.Command when Window.Selected == BattleWindow.FormIcon:
                OpenForm();
                break;
            case Phase.Command:
                PlaySound(1);
                _phase = Phase.Fight;
                if (!RememberCursor) _fight = FightChoice.Attack;
                ShowFight();
                break;
            case Phase.Fight when _fight == FightChoice.Force:
                PlaySound(1);
                _phase = Phase.Force;
                _forceAt = 0;
                ShowForce();
                break;
            case Phase.Force:
            {
                // Built: the ARM-shot abilities (Lock On, Boost, Full Clip), whose command goes on to the ARM list.
                int skill = State.ForceSkills(_member!.Character)[_forceAt];
                if (!State.CanForce(_member, _forceAt) || !BattleState.ForceBuilt(skill)) { PlaySound(3); return; }
                if (BattleState.ForceShoots(skill) || skill == BattleState.ArmTwiceSkill)
                {
                    if (!_member.Arms.Any(arm => arm.Bullets > 0)) { PlaySound(3); return; }
                    PlaySound(1);
                    _force = skill;
                    _phase = Phase.Spells;
                    _spellAt = 0;
                    ShowSpell();
                }
                else if (skill is BattleState.ExtendSkill or BattleState.DualCastSkill)
                {
                    // Extend and DualCast go on to the spell list.
                    if (!_member.Spells.Any(spell => BattleState.CanCast(_member, spell))) { PlaySound(3); return; }
                    PlaySound(1);
                    _force = skill;
                    _phase = Phase.Spells;
                    _spellAt = 0;
                    ShowSpell();
                }
                else if (BattleState.IsCombine(skill) || skill is BattleState.HiComboSkill or (>= BattleState.GatLv1Skill and <= BattleState.GatLv4Skill))
                {
                    // Combine, Hi-Combo and Kanon's Gatling pick an enemy target.
                    PlaySound(1);
                    _force = skill;
                    _spell = null; _arm = null;
                    _phase = Phase.Target;
                    _target = State.Enemies.ToList().IndexOf(LivingEnemies()[0]);
                    ShowTarget();
                }
                else if (skill == BattleState.FpShiftSkill)
                {
                    // FP Shift picks a living ally to receive Tim's FP.
                    PlaySound(1);
                    _force = skill;
                    _spell = null; _arm = null;
                    _phase = Phase.Ally;
                    var allies = AllyTargets();
                    int other = allies.FindIndex(p => p != _member);
                    _ally = other >= 0 ? other : 0;
                    ShowAlly();
                }
                else if (skill is BattleState.AccessSkill or BattleState.DivideSkill
                    or (>= BattleState.QubeleySkill and <= BattleState.Asgard2Skill))
                {
                    // Self-contained Force abilities (Access, Divide, Marivel's Electel summons) commit immediately.
                    PlaySound(1);
                    Overlay.ShowTarget(null, null);
                    State.Command(_member!, new BattleCommand(BattleCommandKind.Attack, Force: skill));
                    NextCommand();
                }
                else if (skill == BattleState.MysticSkill)
                {
                    // Mystic goes on to the item list (mode 1).
                    _usable = State.UsableItems.ToList();
                    if (_usable.Count == 0) { PlaySound(3); return; }
                    PlaySound(1);
                    _force = skill;
                    _spell = null;
                    _attackItem = -1;
                    _phase = Phase.Items;
                    _itemAt = 0;
                    ShowItem();
                }
                else
                {
                    // Accelerator: back to the Fight cross for any command (mode 0).
                    PlaySound(1);
                    _force = skill;
                    _phase = Phase.Fight;
                    if (!RememberCursor) _fight = FightChoice.Attack;
                    ShowFight();
                }
                break;
            }
            case Phase.Fight when _fight == FightChoice.Powers:
                PlaySound(1);
                _phase = Phase.Spells;
                _spellAt = 0;
                ShowSpell();
                break;
            case Phase.Spells when UsesArms(_member!):
            {
                var arm = _member!.Arms[_spellAt];
                if (arm.Bullets <= 0) { PlaySound(3); return; }
                PlaySound(1);
                _spell = null; _arm = arm;
                _phase = Phase.Target; _target = State.Enemies.ToList().IndexOf(LivingEnemies()[0]); ShowTarget();
                break;
            }
            case Phase.Spells:
            {
                _arm = null;
                var spell = _member!.Spells[_spellAt];
                if (!BattleState.CanCast(_member, spell)) { PlaySound(3); return; }
                PlaySound(1);
                if (spell.IsSelf && !BattleState.ForcePicksTwice(_force))
                {
                    Overlay.ShowTarget(null, null);
                    State.Command(_member, new BattleCommand(BattleCommandKind.Cast, _member, Spell: spell, Force: _force));
                    NextCommand();
                    break;
                }
                _spell = spell;
                if (spell.OnEnemy) { _phase = Phase.Target; _target = State.Enemies.ToList().IndexOf(LivingEnemies()[0]); ShowTarget(); }
                else { _phase = Phase.Ally; _ally = Math.Max(0, State.Party.Where(member => member.Alive).ToList().IndexOf(_member)); ShowAlly(); }
                break;
            }
            case Phase.Fight when _fight == FightChoice.Attack:
                PlaySound(1);
                _spell = null; _arm = null;
                _phase = Phase.Target;
                _target = State.Enemies.ToList().IndexOf(LivingEnemies()[0]);
                ShowTarget();
                break;
            case Phase.Fight when _fight == FightChoice.Defend:
                PlaySound(1);
                Overlay.ShowTarget(null, null);
                State.Command(_member!, new BattleCommand(BattleCommandKind.Defend, Force: _force));
                NextCommand();
                break;
            case Phase.Fight:
                _spell = null;
                _attackItem = -1;
                _usable = State.UsableItems.ToList();
                if (_usable.Count == 0) { PlaySound(3); return; }
                PlaySound(1);
                _phase = Phase.Items;
                _itemAt = 0;
                ShowItem();
                break;
            case Phase.Items:
            {
                PlaySound(1);
                int chosen = _usable[_itemAt];
                if (ItemStats.IsAttackItem(chosen))
                {
                    _attackItem = chosen;
                    _spell = null; _arm = null;
                    _phase = Phase.Target;
                    _target = State.Enemies.ToList().IndexOf(LivingEnemies()[0]);
                    ShowTarget();
                    break;
                }
                _attackItem = -1;
                _phase = Phase.Ally;
                _ally = Math.Max(0, AllyTargets().IndexOf(_member!));
                ShowAlly();
                break;
            }
            case Phase.Ally or Phase.Target when BattleState.ForcePicksTwice(_force) && _firstPick == null:
                // ARM x 2, DualCast: the first pick is kept and the list asked again (the second-pick flag 0x1000).
                PlaySound(1);
                _firstPick = (_arm, _spell, _phase == Phase.Ally ? AllyTargets()[_ally] : State.Enemies[_target]);
                _phase = Phase.Spells;
                ShowSpell();
                break;
            case Phase.Ally:
            {
                PlaySound(1);
                Overlay.ShowTarget(null, null);
                var ally = AllyTargets()[_ally];
                State.Command(_member!, _force == BattleState.FpShiftSkill
                    ? new BattleCommand(BattleCommandKind.Attack, ally, Force: _force)
                    : _spell is { } healing ? Picked(new BattleCommand(BattleCommandKind.Cast, ally, Spell: healing, Force: _force))
                    : new BattleCommand(BattleCommandKind.Item, ally, _usable[_itemAt], Force: _force));
                NextCommand();
                break;
            }
            case Phase.Target:
                PlaySound(1);
                Overlay.ShowTarget(null, null);
                State.Command(_member!, _attackItem >= 0
                    ? new BattleCommand(BattleCommandKind.Item, State.Enemies[_target], _attackItem, Force: _force)
                    : Picked(_spell is { } cast ? new BattleCommand(BattleCommandKind.Cast, State.Enemies[_target], Spell: cast, Force: _force)
                    : _arm is { } shot ? new BattleCommand(BattleCommandKind.Shoot, State.Enemies[_target], Arm: shot, Force: _force)
                    : new BattleCommand(BattleCommandKind.Attack, State.Enemies[_target], Force: _force)));
                _attackItem = -1;
                NextCommand();
                break;
            case Phase.Result:
                PlaySound(1);
                NextResult();
                break;
        }
    }

    /// <summary>The circle: one step back (the target, the items to the Fight cross; the ally to the items; the Fight
    /// cross to the commands).</summary>
    public void Back()
    {
        switch (_phase)
        {
            case Phase.Target or Phase.Ally when _spell != null || _arm != null: PlaySound(2); _phase = Phase.Spells; ShowSpell(); break;
            case Phase.Target when _attackItem >= 0: PlaySound(2); _attackItem = -1; _phase = Phase.Items; ShowItem(); break;
            case Phase.Target when BattleState.IsCombine(_force) || _force is BattleState.HiComboSkill or (>= BattleState.GatLv1Skill and <= BattleState.GatLv4Skill): PlaySound(2); _force = -1; _phase = Phase.Force; ShowForce(); break;
            case Phase.Ally when _force == BattleState.FpShiftSkill: PlaySound(2); _force = -1; _phase = Phase.Force; ShowForce(); break;
            case Phase.Spells or Phase.Items when _force >= 0: PlaySound(2); _force = -1; _firstPick = null; _phase = Phase.Force; ShowForce(); break;
            case Phase.Fight when _force >= 0: PlaySound(2); _force = -1; _phase = Phase.Force; ShowForce(); break;
            case Phase.Force or Phase.Target or Phase.Items or Phase.Spells: PlaySound(2); _phase = Phase.Fight; ShowFight(); break;
            case Phase.Ally: PlaySound(2); _phase = Phase.Items; ShowItem(); break;
            case Phase.Equip: _equip.Back(); break;
            case Phase.Form: _form.Back(); break;
            case Phase.Fight: PlaySound(2); Overlay.ShowTarget(null, null); Overlay.ShowList(null); Overlay.ShowHelp(null); _force = -1; _phase = Phase.Command; break;
            case Phase.Command when State.CancelLastCommand(): PlaySound(2); NextCommand(); break;
        }
    }

    /// <summary>The member's four force abilities with their FP, those it may use now (and built here) bright.</summary>
    private void ShowForce()
    {
        Overlay.ShowTarget(null, null);
        Overlay.ShowList(null);
        Window.CommandMode = false;
        Window.StatusPanel = false;
        var skills = State.ForceSkills(_member!.Character);
        Overlay.ShowSpells(Enumerable.Range(0, BattleState.ForceAbilities).Select(k => (skills[k] < 0 ? "--------" : _content.BattleActions.SkillName(skills[k]),
            BattleState.ForceCost(k), skills[k] >= 0 && State.CanForce(_member, k) && BattleState.ForceBuilt(skills[k]))).ToList(), _forceAt, forceList: true);
    }

    private void ShowFight()
    {
        Overlay.ShowSpells(null);
        Overlay.ShowTarget(null, null);
        Overlay.ShowList(null);
        Overlay.ShowHelp(null);
        Window.StatusPanel = false;
        // The commands are chosen on the command cross, the five icons of the sheet's second five cells; the footage
        // shows that cross in place of the Fight cross while they are chosen (longplay 536.0 s and 4604.1 s), and no
        // list of names and no help line with it.
        var list = FightList();
        int cursor = Math.Max(0, list.IndexOf(_fight));
        Window.CommandMode = true;
        Window.CommandCursor = cursor;
    }

    /// <summary>The commands of the list with the executable's names and help lines (the plain names at 0x8001E2D5
    /// on, the help lines at 0x8001E1F4 on).</summary>
    public IReadOnlyList<(string Name, string Help)> FightCommandLines =>
        FightList().Select(choice => (Name: _text.Raw(FightName(choice)), Help: _text.Raw(FightHelp(choice)))).ToList();

    /// <summary>The place the command cursor stands on: the middle (Attack) or one of the four sides (up, down, left,
    /// right: the powers, the custom command, the items and the defend).</summary>
    private static int PlaceOf(FightChoice choice) => choice switch
    {
        FightChoice.Powers => 0,
        FightChoice.Force => 1,
        FightChoice.Items => 2,
        FightChoice.Defend => 3,
        _ => -1
    };

    /// <summary>Moves the command cursor on the command cross: the direction names the command it stands on, and from
    /// a command off the middle the direction that leads back to the middle returns to it.</summary>
    public void MoveCommand(int direction)
    {
        var list = FightList();
        int place = PlaceOf(_fight);
        int wanted = place < 0 ? direction : (place ^ 1) == direction ? -1 : direction;
        FightChoice command = wanted < 0 ? FightChoice.Attack : wanted switch
        {
            0 => FightChoice.Powers,
            1 => FightChoice.Force,
            2 => FightChoice.Items,
            _ => FightChoice.Defend
        };
        if (!list.Contains(command)) return;
        _fight = command;
        ShowFight();
    }

    /// <summary>The commands the Fight list holds, in the executable's order (its command names at 0x8001E2D5 on): the
    /// Fight command opens the executable's list window, which the command cross's table gives the frame (132, 160,
    /// 166, 63). A member with no powers has no Original Powers.</summary>
    public List<FightChoice> FightCommands => FightList();

    private List<FightChoice> FightList()
    {
        var list = new List<FightChoice> { FightChoice.Attack, FightChoice.Items };
        if (_member is { } member && HasPowers(member)) list.Add(FightChoice.Powers);
        list.Add(FightChoice.Force);
        list.Add(FightChoice.Defend);
        return list;
    }

    /// <summary>The executable's name of a command of the Fight list.</summary>
    private static uint FightName(FightChoice choice) => choice switch
    {
        FightChoice.Items => BattleText.Items,
        FightChoice.Defend => BattleText.Defend,
        FightChoice.Powers => BattleText.OriginalPowers,
        FightChoice.Force => BattleText.CustomCommand,
        _ => BattleText.Attack
    };

    /// <summary>The executable's help line of a command of the Fight list.</summary>
    private static uint FightHelp(FightChoice choice) => choice switch
    {
        FightChoice.Items => BattleText.ItemsHelp,
        FightChoice.Defend => BattleText.DefendHelp,
        FightChoice.Powers => BattleText.OriginalPowersHelp,
        FightChoice.Force => BattleText.CustomCommandHelp,
        _ => BattleText.AttackHelp
    };

    /// <summary>Opens the spell window with the cursor on the chosen spell (<see cref="BattleOverlay.ShowSpells"/>).</summary>
    private void ShowSpell()
    {
        Overlay.ShowTarget(null, null);
        Overlay.ShowList(null);
        Overlay.ShowHelp(null);
        Window.CommandMode = false;
        Window.StatusPanel = false;
        var member = _member!;
        // A member with ARMs (Ashley before Access, Brad) lists them with their bullet count (cur/max) and FP cost; casters and Knight Blazer list their spells/powers.
        if (UsesArms(member))
        {
            Overlay.ShowSpells(
                member.Arms.Select(arm => (arm.Name, _content.BattleActions.SkillCost(arm.Record) / 10, arm.Bullets > 0)).ToList(),
                _spellAt,
                member.Arms.Select(arm => $"{arm.Bullets}/{(arm.MaxBullets > 0 ? arm.MaxBullets : arm.Bullets)}").ToList());
        }
        else
        {
            Overlay.ShowSpells(member.Spells.Select(spell => (spell.Name, BattleState.SpellCost(member, spell) / 10, BattleState.CanCast(member, spell))).ToList(), _spellAt);
        }
        // The retail lists the targets beside the power list while the power is chosen (the footage at 1443.0 s).
        var living = LivingEnemies();
        if (living.Count > 0 && PowerTargetsEnemy(member)) Overlay.ShowTargets(TargetNames(living), 0, Mark(living[0]), null, BattleOverlay.TargetAreaPower);
        else Overlay.ShowTargets(null, 0, null);
    }

    private void ShowItem()
    {
        Overlay.ShowSpells(null);
        Overlay.ShowTarget(null, null);
        Overlay.ShowHelp(null);
        Window.CommandMode = false;
        // The item list stands in the command window's left part and the member's status on its right (the footage at
        // 1423.75 s); the retail shows no help line above them.
        Window.StatusPanel = true;
        Overlay.ShowList(_usable.Select(item => (Name: ItemName(item), Help: "")).ToList(), _itemAt,
            _usable.Select(item => _content.ItemIcon(item)).ToList(),
            _usable.Select(item => State.Carried(item).ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList());
    }

    /// <summary>An item's name in the item list; how many are carried stands in the list's own column.</summary>
    private string ItemName(int item) => new((_content.ItemNames[item] ?? $"Item {item}").Where(c => c >= ' ').ToArray());

    /// <summary>Party targets selectable in Phase.Ally: includes KO'd allies for Revive/Hi-Revive spells and Down-curing items.</summary>
    private List<Combatant> AllyTargets()
    {
        bool revives = _spell?.Number is 8 or 24
            || (_spell == null && _force != BattleState.FpShiftSkill && _itemAt >= 0 && _itemAt < _usable.Count && (_content.ItemStats.Cures(_usable[_itemAt]) & (int)BattleStatus.Down) != 0);
        return revives ? State.Party.ToList() : State.Party.Where(member => member.Alive).ToList();
    }

    private void ShowAlly()
    {
        Overlay.ShowSpells(null);
        Overlay.ShowList(null);
        Overlay.ShowHelp(null);
        Window.StatusPanel = false;
        var allies = AllyTargets();
        if (allies.Count == 0) return;
        _ally = Math.Clamp(_ally, 0, allies.Count - 1);
        bool megaBerry = _spell == null && _force != BattleState.FpShiftSkill && _itemAt >= 0 && _itemAt < _usable.Count && _usable[_itemAt] == BattleState.MegaBerryItem;
        if ((_spell?.IsMultiTarget == true || _force is BattleState.ExtendSkill or BattleState.MysticSkill || megaBerry) && allies.Count > 1)
        {
            var marks = allies.Select(Mark).Where(m => m.HasValue).Select(m => m!.Value).ToList();
            Overlay.ShowTarget("All Allies", marks.Count > 0 ? marks[0] : null, marks.Count > 1 ? marks.Skip(1).ToList() : null, null, TargetWindow());
            return;
        }
        var ally = allies[_ally];
        Overlay.ShowTargets(allies.Select(member => (Name: member.Name, Letter: "")).ToList(), _ally, Mark(ally), null, TargetWindow());
    }

    private static string BattleStatusTag(Combatant fighter)
    {
        var s = BattleState.StatusOf(fighter);
        if ((s & BattleStatus.Petrified) != 0) return "PTR";
        if ((s & BattleStatus.Paralysed) != 0) return "PAR";
        if ((s & BattleStatus.Nightmare) != 0) return "NGT";
        if ((s & BattleStatus.Asleep) != 0) return "SLP";
        if ((s & BattleStatus.Confused) != 0) return "CNF";
        if ((s & BattleStatus.VilePoison) != 0) return "VPS";
        if ((s & BattleStatus.Poison) != 0) return "PSN";
        if ((s & BattleStatus.Disease) != 0) return "DIS";
        if ((s & BattleStatus.Blocked) != 0) return "BLK";
        if ((s & BattleStatus.Forgetful) != 0) return "FRG";
        if ((s & BattleStatus.Downhearted) != 0) return "DNH";
        return fighter.Reflecting ? "RFL" : "";
    }

    private List<Combatant> LivingEnemies() => State.Enemies.Where(enemy => enemy.Alive).ToList();

    private void ShowTarget()
    {
        Overlay.ShowList(null);
        Overlay.ShowHelp(null);
        Window.CommandMode = false;
        Window.StatusPanel = false;
        // A power's list stays up while its target is chosen: the retail shows the two side by side (the footage at
        // 1443.0 s: the power on the left and the targets on the right).
        bool power = _spell != null || _arm != null || _force >= 0;
        if (!power) Overlay.ShowSpells(null);
        var living = LivingEnemies();
        if ((_spell?.IsMultiTarget == true || _force is BattleState.ExtendSkill or BattleState.MysticSkill) && living.Count > 1)
        {
            var marks = living.Select(Mark).Where(m => m.HasValue).Select(m => m!.Value).ToList();
            Overlay.ShowTarget("All Enemies", marks.Count > 0 ? marks[0] : null, marks.Count > 1 ? marks.Skip(1).ToList() : null, null, TargetWindow());
            return;
        }
        var enemy = State.Enemies[_target];
        Overlay.ShowTargets(TargetNames(living), living.IndexOf(enemy), Mark(enemy), null, TargetWindow());
    }

    /// <summary>The targets' names and letters, in the order the retail lists them.</summary>
    private static List<(string Name, string Letter)> TargetNames(List<Combatant> enemies) =>
        enemies.Select(enemy => (Name: enemy.Name, Letter: enemy.Letter.ToString())).ToList();

    /// <summary>Whether the power under the cursor is aimed at an enemy, and so the retail shows the targets beside
    /// the power list (the footage at 1443.0 s).</summary>
    private bool PowerTargetsEnemy(Combatant member) => UsesArms(member) || member.Spells.Count > 0 &&
        _spellAt >= 0 && _spellAt < member.Spells.Count && member.Spells[_spellAt].OnEnemy;

    /// <summary>The window the target list stands in: over the command cross the retail draws it at columns 132-297 and
    /// over a power list at 154-319 (the footage at 1440.75 s and 1443.0 s of the longplay).</summary>
    private Rect2I TargetWindow() => _spell != null || _arm != null || _force >= 0
        ? BattleOverlay.TargetAreaPower : BattleOverlay.TargetArea;

    /// <summary>The next member without a command takes one; when all have, the round plays.</summary>
    private void NextCommand()
    {
        _force = -1;
        _firstPick = null;
        Overlay.ShowMessage(null);
        // The command's own panels close when the command is given: the round plays with no list over the picture
        // (the footage: Kalivos's Blade Claw L at 1450.33 s has no window over the arena, and the player's own
        // weapon window is gone before the enemy's action plays).
        Overlay.ShowSpells(null);
        Overlay.ShowTarget(null, null);
        Overlay.ShowList(null);
        Overlay.ShowHelp(null);
        if (State.NextCommander is { } member)
        {
            _member = member;
            _phase = Phase.Command;
            // The camera goes back to the overview as the command menu stands: the footage shows the arena from
            // there with the command window over it (longplay 535.5 s and 1457.5 s), and an action's own camera
            // would still be standing where the last action left it.
            _shots.Overview(_content.Executable, State.CameraPreset, State.Layout, 25);
            Window.CommandMode = false;
            Window.StatusPanel = false;
            Window.Selected = BattleWindow.FightIcon;
            Window.Show(member.Name, member.Record.Hp, member.Record.MaxHp, member.Record.Fp / 10, BattleStatusTag(member));
            return;
        }
        _member = null;
        Window.Selected = -1;
        foreach (var happened in State.PlayRound(_random)) _events.Enqueue(happened);
        _phase = Phase.Playing;
        _eventTime = 0;
    }

    /// <summary>Shows the next thing the round did, or what follows the round.</summary>
    private void PlayNext()
    {
        if (_events.TryDequeue(out var happened))
        {
            _eventTime = EventSeconds;
            switch (happened.Kind)
            {
                case BattleEventKind.Attack:
                {
                    int atkAction = happened.Ability >= 0 ? _content.BattleActions.SkillAction(happened.Ability) : BattleActions.Attack;
                    ActionCamera(happened.Actor, happened.Target, atkAction);
                    Banner(happened.Ability >= 0 ? [new BattleTextRun(_content.BattleActions.SkillName(happened.Ability), 0)] : null);
                    // The action's motion starts with its banner (0x800C98C0 starts the action's motion and its
                    // camera together, and the banner is the message over them). Ours started it with the strike,
                    // so the actor was still in its stance while the banner stood -- and the footage holds him
                    // in the action's own first pose (the Kalivos standing, his claw still back).
                    PlayMotion(happened.Actor, ActMotion, 1);
                    var spread = new List<Combatant>();
                    if (happened.Target != null) spread.Add(happened.Target);
                    var numbers = new List<(int Damage, Vector2 At, bool Heal)>();
                    if (Mark(happened.Target!) is { } at) numbers.Add((happened.Damage, at, false));
                    if (happened.Ability >= 0)
                    {
                        while (_events.TryPeek(out var next) && next.Kind == BattleEventKind.Attack && ReferenceEquals(next.Actor, happened.Actor)
                            && next.Ability == happened.Ability && next.Target is { } other && !spread.Contains(other))
                        {
                            _events.Dequeue();
                            spread.Add(other);
                            if (Mark(other) is { } alsoAt) numbers.Add((next.Damage, alsoAt, false));
                        }
                    }
                    if (spread.Count > 1)
                    {
                        StrikeNow(() =>
                        {
                            foreach (var foe in spread)
                            {
                                int ti = _units.FindIndex(u => ReferenceEquals(u.Fighter, foe.Body ?? foe));
                                if (ti >= 0) Hurt(ti);
                            }
                            Effect(happened.Actor, happened.Target!, atkAction, spread);
                        }, numbers);
                    }
                    else
                    {
                        RunAt(happened.Actor, happened.Target!);
                        Land(happened.Actor, happened.Target!, atkAction, null, numbers);
                    }
                    break;
                }
                case BattleEventKind.Missed:
                    Overlay.ShowMessage(null);
                    if (happened.Target != null && Mark(happened.Target) is { } missedAt) Overlay.AddMiss(missedAt);
                    PlayMotion(happened.Actor, ActMotion, 1);
                    if (happened.Target is { } missed) Dodge(_units.FindIndex(u => ReferenceEquals(u.Fighter, missed.Body ?? missed)));
                    break;
                case BattleEventKind.Ability:
                {
                    ActionCamera(happened.Actor, happened.Target ?? happened.Actor, _content.BattleActions.SkillAction(happened.Ability));
                    var result = (BattleAbilityResult)happened.Item;
                    Banner(result switch
                    {
                        BattleAbilityResult.Fled => _text.Format(BattleText.RanAway, happened.Actor.Name),
                        BattleAbilityResult.Joined => _text.Format(BattleText.AllyAppeared),
                        _ => [new BattleTextRun(_content.BattleActions.SkillName(happened.Ability), 0)],
                    });
                    if (happened.Ability == BattleState.AccessSkill && happened.Actor.Transformed)
                    {
                        int u = _units.FindIndex(entry => ReferenceEquals(entry.Fighter, happened.Actor));
                        if (u >= 0)
                        {
                            const int KnightBlazerUnit = 8;
                            var kb = BattleUnit.Decode(_content.Battle, KnightBlazerUnit).InSlot(u);
                            foreach (var (ux, uy, width, height, pixels) in kb.Uploads) _view.Upload(ux, uy, width, height, pixels);
                            var kbStance = BattleMotion.Decode(_content.Battle.Part(BattleUnit.Entry(KnightBlazerUnit), MotionPart));
                            var old = _units[u];
                            _units[u] = (old.Fighter, kb, kbStance, old.X, old.Z, old.Yaw);
                        }
                    }
                    if (result == BattleAbilityResult.Joined && _units.FindIndex(u => u.Fighter.Unit == happened.Target!.Unit) is var kin and >= 0)
                    {
                        var (_, unit, stance, _, z, yaw) = _units[kin];
                        var joinedAt = EnemyAt(State.Enemies.Where(enemy => enemy.Body == null).ToList().IndexOf(happened.Target!));
                        _units.Add((happened.Target!, unit, stance, joinedAt.X, joinedAt.Z, yaw));
                        _facing.Add(yaw & 0xFFF); _facingGoal.Add(yaw & 0xFFF);
                        _at.Add((joinedAt.X, joinedAt.Z)); _runTo.Add(null); _runHome.Add(false); _hold.Add(0); _onStrike.Add(null);
                        _stance.Add(stance);
                        _playing.Add(new UnitMotion(stance, 0, -1, MotionPart));
                    }
                    int abilityAction = happened.Ability >= 0 ? _content.BattleActions.SkillAction(happened.Ability) : -1;
                    bool showAbilityNumber = abilityAction < 0 || !BattleState.IsStatShiftFormula(_content.BattleActions[abilityAction].Formula);
                    var numbers = new List<(int Damage, Vector2 At, bool Heal)>();
                    if (showAbilityNumber && result is BattleAbilityResult.Drained or BattleAbilityResult.Raised or BattleAbilityResult.Lowered && happened.Damage > 0
                        && Mark(happened.Target!) is { } over) numbers.Add((happened.Damage, over, result == BattleAbilityResult.Raised));
                    var spread = new List<Combatant>();
                    if (happened.Target != null) spread.Add(happened.Target);
                    if (result != BattleAbilityResult.Joined && happened.Ability >= 0)
                    {
                        while (_events.TryPeek(out var next) && next.Kind == BattleEventKind.Ability && ReferenceEquals(next.Actor, happened.Actor)
                            && next.Ability == happened.Ability && (BattleAbilityResult)next.Item != BattleAbilityResult.Joined
                            && next.Target is { } other && !spread.Contains(other))
                        {
                            _events.Dequeue();
                            spread.Add(other);
                            var nextResult = (BattleAbilityResult)next.Item;
                            if (showAbilityNumber && nextResult is BattleAbilityResult.Drained or BattleAbilityResult.Raised or BattleAbilityResult.Lowered && next.Damage > 0
                                && Mark(other) is { } alsoOver) numbers.Add((next.Damage, alsoOver, nextResult == BattleAbilityResult.Raised));
                        }
                    }
                    StrikeNow(() =>
                    {
                        PlayMotion(happened.Actor, ActMotion, 1);
                        if (happened.Target != null && result != BattleAbilityResult.Joined) Effect(happened.Actor, happened.Target, _content.BattleActions.SkillAction(happened.Ability), spread);
                    }, numbers);
                    Pose();
                    break;
                }
                case BattleEventKind.Status or BattleEventKind.Recovered:
                {
                    var names = Enum.GetValues<BattleStatus>().Where(s => s is not (BattleStatus.None or BattleStatus.Down) && (happened.Damage & (int)s) != 0)
                        .Select(StatusName).Where(n => n.Length > 0);
                    Overlay.ShowMessage([new BattleTextRun(string.Join(" ", names), 0)]);
                    break;
                }
                case BattleEventKind.Tick:
                    Overlay.ShowMessage(null);
                    if (Mark(happened.Target!) is { } ticked) Overlay.AddNumber(Math.Abs(happened.Damage), ticked, heal: happened.Damage > 0);
                    break;
                case BattleEventKind.Guarded:
                    Overlay.ShowMessage([new BattleTextRun(_content.BattleActions.SkillName(happened.Ability), 0)]);
                    PlayMotion(happened.Actor, ActMotion, 1);
                    break;
                case BattleEventKind.Defend:
                    Overlay.ShowMessage(_text.Format(BattleText.Defend));
                    break;
                case BattleEventKind.Spell:
                {
                    int skillId = BattleSpells.FirstSkill + happened.Item;
                    int spellAction = (uint)happened.Item < BattleSpells.Count ? _content.Spells[happened.Item].Action : _content.BattleActions.SkillAction(skillId);
                    string spellName = (uint)happened.Item < BattleSpells.Count ? _content.Spells[happened.Item].Name : _content.BattleActions.SkillName(skillId);
                    ActionCamera(happened.Actor, happened.Target, spellAction);
                    Banner([new BattleTextRun(spellName, 0)]);
                    bool showSpellNumber = happened.Item is not (6 or 13) && BattleState.IsHpFormula(_content.BattleActions[spellAction].Formula);
                    bool healSpell = happened.Target!.Side == happened.Actor.Side || happened.Damage < 0;
                    var numbers = new List<(int Damage, Vector2 At, bool Heal)>();
                    if (showSpellNumber && (!healSpell || happened.Damage != 0) && Mark(happened.Target!) is { } struck) numbers.Add((Math.Abs(happened.Damage), struck, healSpell));
                    // A spread cast (Extend) is one effect over all its targets: its other targets' events follow at once.
                    var spread = new List<Combatant> { happened.Target! };
                    while (_events.TryPeek(out var next) && next.Kind == BattleEventKind.Spell && ReferenceEquals(next.Actor, happened.Actor)
                        && next.Item == happened.Item && next.Target is { } other && !spread.Contains(other))
                    {
                        _events.Dequeue();
                        spread.Add(other);
                        bool nextHeal = other.Side == happened.Actor.Side || next.Damage < 0;
                        if (showSpellNumber && (!nextHeal || next.Damage != 0) && Mark(other) is { } alsoStruck) numbers.Add((Math.Abs(next.Damage), alsoStruck, nextHeal));
                    }
                    if (happened.Target!.Side == happened.Actor.Side)
                    {
                        StrikeNow(() => { PlayMotion(happened.Actor, ActMotion, 1); Effect(happened.Actor, happened.Target!, spellAction, spread); }, numbers);
                    }
                    else Land(happened.Actor, happened.Target!, spellAction, spread, numbers);
                    break;
                }
                case BattleEventKind.Shot:
                    ActionCamera(happened.Actor, happened.Target, _content.Arms.Action(happened.Item));
                    Banner([new BattleTextRun(_content.Arms.Name(happened.Item), 0)]);
                    var shotNumbers = new List<(int Damage, Vector2 At, bool Heal)>();
                    if (Mark(happened.Target!) is { } shotAt) shotNumbers.Add((happened.Damage, shotAt, false));
                    Land(happened.Actor, happened.Target!, _content.Arms.Action(happened.Item), null, shotNumbers);
                    break;
                case BattleEventKind.Item:
                {
                    Overlay.ShowMessage([new BattleTextRun(new string((_content.ItemNames[happened.Item] ?? "").Where(c => c >= ' ').ToArray()), 0)]);
                    bool attackItem = ItemStats.IsAttackItem(happened.Item);
                    void ApplyItemTarget(Combatant? target, int damage)
                    {
                        if (target == null) return;
                        if (attackItem)
                        {
                            int ti = _units.FindIndex(u => ReferenceEquals(u.Fighter, target.Body ?? target));
                            if (ti >= 0) Hurt(ti);
                        }
                        if (damage != 0 && Mark(target) is { } mark) Overlay.AddNumber(Math.Abs(damage), mark, heal: target.Side == happened.Actor.Side || damage < 0);
                    }
                    if (attackItem) PlaySound(0x40001);
                    ApplyItemTarget(happened.Target, happened.Damage);
                    // Group consecutive AoE item events (Mega Berry / Mystic) from the same actor and item.
                    var seen = new List<Combatant>();
                    if (happened.Target != null) seen.Add(happened.Target);
                    while (_events.TryPeek(out var next) && next.Kind == BattleEventKind.Item && ReferenceEquals(next.Actor, happened.Actor)
                        && next.Item == happened.Item && next.Target is { } other && !seen.Contains(other))
                    {
                        _events.Dequeue();
                        seen.Add(other);
                        ApplyItemTarget(other, next.Damage);
                    }
                    break;
                }
                case BattleEventKind.FleeFailed:
                    Overlay.ShowMessage(_text.Format(BattleText.FailedToEscape));
                    break;
                case BattleEventKind.Escaped:
                    Overlay.ShowMessage(_text.Format(State.Party.Count(member => member.Alive) > 1 ? BattleText.PartyRanAway : BattleText.RanAway, happened.Actor.Name));
                    break;
                case BattleEventKind.Defeated:
                    if (happened.Actor.Side == BattleSide.Party) PlayMotion(happened.Actor, FallMotion, 1, holds: true);
                    _eventTime = EventSeconds / 2;
                    Pose();
                    break;
            }
            Window.ShowParty(State.Party.Select(m => (m.Name, m.Record.Hp, m.Record.MaxHp, m.Record.Fp / 10, BattleStatusTag(m))).ToList());
            return;
        }
        switch (State.Outcome)
        {
            case BattleOutcome.None:
                NextCommand();
                break;
            case BattleOutcome.Victory:
                Window.Visible = false;
                int victor = _units.FindIndex(u => u.Fighter.Side == BattleSide.Party && u.Fighter.Alive);
                if (victor >= 0)
                {
                    ++_cameraEpoch;
                    double r = _facingGoal[victor] * Math.Tau / 4096;
                    var (vx, vz) = (_at[victor].X, _at[victor].Z);
                    var focus = PointOf(victor, 1);
                    _shots.Steer((vx + Math.Sin(r) * 280, -62, vz + Math.Cos(r) * 280), (vx, focus.Y, vz), 100, 100);
                    _shots.Snap();
                    PlaceCamera();
                }
                var rewards = State.Rewards;
                LevelGains = State.Win(_content.Growth, _content.ItemStats, _random);
                DroppedItems = State.RollDrops(_random);
                _results.Enqueue(_text.Format(BattleText.GotExp, numbers: [rewards.Exp]));
                _results.Enqueue(_text.Format(BattleText.AcquiredGella, numbers: [rewards.Gella]));
                var dropOrder = new List<int>();
                var dropCounts = new Dictionary<int, int>();
                foreach (int drop in DroppedItems)
                {
                    if (!dropCounts.TryGetValue(drop, out int n)) dropOrder.Add(drop);
                    dropCounts[drop] = n + 1;
                }
                foreach (int drop in dropOrder)
                    if (_content.ItemNames[drop] is { Length: > 0 } dropName)
                        _results.Enqueue(dropCounts[drop] > 1
                            ? _text.Format(BattleText.AcquiredItems, numbers: [dropCounts[drop]], words: [dropName])
                            : _text.Format(BattleText.AcquiredItem, words: [dropName]));
                foreach (var gain in LevelGains) _results.Enqueue(_text.Format(BattleText.AchievedLevel, gain.Member.Name, [gain.Level]));
                _phase = Phase.Result;
                NextResult();
                break;
            case BattleOutcome.Defeat:
                StartDefeat();
                break;
            default:
                Finish();
                break;
        }
    }

    /// <summary>
    /// The party has fallen (the executable's defeat, 0x800D39F4, read as the user's allowed last resort): with no Gimel
    /// Coin the screen waits for the cross and the battle ends in defeat; with coins the defeat screen
    /// (<see cref="ContinueScreen"/>) shows over the battle with the line "&lt;icon&gt; Gimel Coin X n" (n the coins
    /// carried) and the cursor on Continue. The cross on Continue ends the battle as <see cref="BattleOutcome.Continued"/>,
    /// on the other choice as a defeat. Not modelled: the defeat's sound (0x15) and the fade before the game ends.
    /// </summary>
    private void StartDefeat()
    {
        Window.Visible = false;
        PlaySound(0x15);
        _phase = Phase.Defeated;
        int coins = State.Carried(BattleState.GimelCoin);
        if (coins == 0)
        {
            if (State.Party.Count > 0)
                Overlay.ShowMessage(_text.Format(State.Party.Count > 1 ? BattleText.PartyExhausted : BattleText.Exhausted, State.Party[0].Name));
            return;
        }
        Overlay.ShowMessage(_text.Format(BattleText.CoinCount, numbers: [coins], words: [_content.ItemNames[BattleState.GimelCoin] ?? ""]));
        Continue = new ContinueScreen { Name = "Continue" };
        _hud.AddChild(Continue);
        Continue.Setup(_content.BattleDefeat);
        Resize();
    }

    /// <summary>The defeat screen while it shows (the party fell with Gimel Coins carried), null otherwise.</summary>
    public ContinueScreen? Continue { get; private set; }
    /// <summary>Item ids dropped by beaten enemies on Victory.</summary>
    public IReadOnlyList<int> DroppedItems { get; private set; } = [];

    /// <summary>Whether the party has fallen and the screen waits for the cross (the defeat screen when coins are carried).</summary>
    public bool AwaitingDefeat => _phase == Phase.Defeated;


    private void NextResult()
    {
        if (_results.TryDequeue(out var line)) { Overlay.ShowMessage(line); return; }
        Finish();
    }

    private void Finish()
    {
        if (_phase == Phase.Done) return;
        _phase = Phase.Done;
        Overlay.ShowMessage(null);
        Finished?.Invoke(State.Outcome);
    }

    /// <summary>Where over <paramref name="fighter"/> its marks show, in the screen layout (null when behind the camera).</summary>
    private Vector2? Mark(Combatant fighter)
    {
        var shown = fighter.Body ?? fighter;
        int i = _units.FindIndex(u => ReferenceEquals(u.Fighter, shown));
        if (i < 0) return null;
        var (_, unit, _, x, z, _) = _units[i];
        int scale = unit.Scale == 0 ? 4096 : unit.Scale;
        // The mark stands over the fighter's head, at the top of its sprite: the footage's damage number stands just
        // over the struck fighter (longplay 554.0 s, "38" over the Kobold) and the target's arrow hangs over its
        // head as well (1440.75 s).
        int height = unit.Height * scale / 4096;
        return _camera.Project(x << 8, -height << 8, z << 8);
    }

    /// <summary>
    /// The 3D picture on the 320 by 224 screen the retail draws it on, at the window's width and the render scale the
    /// player chose (DisplaySettings), stretched to the window's lines by the display; and the windows scaled to their
    /// 4:3 area.
    /// </summary>
    private void Resize()
    {
        // The screen covers its viewport whatever its parent is (the field scene is not a Control).
        var area = GetViewportRect().Size;
        if (Position != Vector2.Zero) Position = Vector2.Zero;
        if (Size != area) Size = area;
        var window = GetWindow().Size;
        float renderScale = GetNodeOrNull<Wol.Engine.Display.DisplaySettings>("/root/DisplaySettings")?.RenderScale ?? 1f;
        var size = new Vector2I(Math.Max(1, (int)(window.X * renderScale)), Math.Max(1, (int)(window.Y * renderScale)));
        // The picture is drawn on its own lines and stretched to the window's (the field's picture is too), so the
        // stage is that much shorter than the window and the display stretches it.
        var picture = new Vector2I(size.X, Math.Max(1, (int)(size.Y / _camera.PictureStretch)));
        if (_screen.Size != picture) _screen.Size = picture;
        float scale = _hud.Size.Y / BattleWindow.Screen.Y;
        Window.Scale = new Vector2(scale, scale);
        Overlay.Scale = new Vector2(scale, scale);
        Effects.Scale = Overlay.Scale;
        Effects.Position = Overlay.Position + _areaShift * Overlay.Scale;
        _rain.Scale = Overlay.Scale;
        _rain.Position = Overlay.Position;
        if (Continue != null) Continue.Scale = new Vector2(scale, scale);
        _equip.Scale = new Vector2(scale, scale);
        _form.Scale = new Vector2(scale, scale);
        // The opening's bands: the picture's black above and below the band it comes in as.
        float half = _band * Size.Y;
        _bandTop.Position = Vector2.Zero;
        _bandTop.Size = new Vector2(Size.X, Math.Max(0, Size.Y / 2 - half));
        _bandBottom.Position = new Vector2(0, Size.Y / 2 + half);
        _bandBottom.Size = new Vector2(Size.X, Math.Max(0, Size.Y / 2 - half));
        _bandTop.Visible = _band < 0.5f;
        _bandBottom.Visible = _band < 0.5f;
    }

    /// <summary>Unit <paramref name="i"/>'s motion key now.</summary>
    private int KeyOf(int i)
    {
        var playing = _playing[i];
        int key = _key - playing.Start;
        return playing.Loops < 0 ? key % playing.Motion.Keys : key >= playing.Motion.Keys * playing.Loops ? playing.Motion.Keys - 1 : key % playing.Motion.Keys;
    }

    /// <summary>The stage and every standing unit at the current key (a fallen enemy is no longer drawn: the disc's
    /// enemy units hold no fall motion, so the executable cannot fall them either).</summary>
    /// <summary>Units Freeze holds in ice, and the texture window it draws them with: the target's +0xEC..+0xF4 words
    /// 0x7A000808, 0x002D0847 and 0x4708 (0x801CB950: colour table 0x7A00, page 0x2D, corners (8, 8), (0x47, 8), (8, 0x47);
    /// every unit primitive is a triangle (kinds 0–3), so these three corners cover them all).</summary>
    private readonly HashSet<int> _frozen = new();
    private const ushort FrozenClut = 0x7A00, FrozenPage = 0x2D;
    private static readonly (byte, byte)[] FrozenWindow = [(8, 8), (0x47, 8), (8, 0x47), (0x47, 0x47)];

    /// <summary>The battle's model lighting (its stage's, <see cref="BattleLighting.ForStage"/>).</summary>
    private BattleLighting? _light;

    /// <summary>
    /// Light 1 for an effect (read as the user's allowed last resort). Daphne's 3400 (group 34, 0x801CBA48 then 0x801CB898
    /// for 32 frames): on its first frame light 1's direction is set from its object's place (+0x68..+0x70, cleared by
    /// the allocator's 0x8009E528) less the sine and cosine of an angle times +0x5C, which the overlay never writes and
    /// a pool slot keeps zero from boot: (0, 0, 0); and its colour eases to (0, 0, 0x4000) over 8 frames; from frame 12
    /// on, every frame starts an 8-frame ease to black again. 5200's part C (0x801CCBC0 then 0x801CCA8C for 48 frames):
    /// its object holds the user's place (the model's +0x44..+0x4C), its radius + 200 (+0x5C) and its facing (+0x62,
    /// 0x100 more each frame); on its first frame (count 1) light 1's direction is that place less sin and cos of the
    /// angle times the reach, at the place's height, and its colour eases to blue over 8 frames; from frame 29 on, every
    /// frame starts the ease to black. The direction is the point as it is (0x8009CE20 stores the vector unscaled).
    /// </summary>
    private void LightAbout(Combatant user, bool partC)
    {
        int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, user.Body ?? user));
        if (a < 0 || _light == null) return;
        var unit = _units[a].Unit;
        int scale = unit.Scale == 0 ? 4096 : unit.Scale, reach = unit.Radius * scale / 4096 + 200, angle = _facing[a];
        int frames = partC ? 48 : 32, back = partC ? 29 : 12;
        Effects.Over(frames, f =>
        {
            if (!partC)
            {
                if (f == 0) { _light.Direct(1, 0, 0, 0); _light.Ease(1, 8, 0, 0, 0x4000); }
                else if (f >= back) _light.Ease(1, 8, 0, 0, 0);
                return;
            }
            angle += 0x100;
            int count = f + 1;
            if (count == 1)
            {
                double r = angle * Math.Tau / 4096;
                _light.Direct(1, _at[a].X - Math.Sin(r) * reach, 0, _at[a].Z - Math.Cos(r) * reach);
                _light.Ease(1, 8, 0, 0, 0x4000);
            }
            else if (count >= back) _light.Ease(1, 8, 0, 0, 0);
        });
    }

    /// <summary>
    /// The Bazooka's flash (group 2's act key, 0x801CBEB0): at the firing key light 1's colour eases to red (0x4000, 0, 0)
    /// in one frame (0x8009CCEC). The global flag 35 (0x23) holds the flash back when it is set; the battle does not read
    /// the field's flags.
    /// </summary>
    private void BazookaFlash() => _light?.Ease(1, 1, 0x4000, 0, 0);

    /// <summary>
    /// The Bazooka's light on the shot (the shot's own per-frame routine, 0x801CBA08): light 1's direction is the shot's
    /// place (the shot object's +0x68..+0x70, 0x8009CE20), which the shot keeps as it flies.
    /// </summary>
    private void BazookaLight((double X, double Y, double Z) shot) => _light?.Direct(1, shot.X, shot.Y, shot.Z);

    /// <summary>
    /// The Heal's light (group 10's per-target routine, 0x801CC1BC): light 1's direction is the target's place — the
    /// unit's home (its record +0x80 and +0x88) and, for its height, the negative of the height the camera measures (its
    /// record +0x76 taken × the scale, 0x8009E0F8), which the per-target setup puts in (0x801CC3DC) — and its colour
    /// eases to the curve 0x801CB550(0x2000, 0x10, frame) over one frame (0x8009CCEC): 0x2000 × frame ÷ 8 while the
    /// frame is under eight, 0x2000 from the eighth to the twentieth, then 0x2000 × (24 − frame) ÷ 4 down to the frame
    /// before the twenty-fourth; the frame is the effect object's own counter, which starts at one. When the effect ends
    /// the colour eases to black in one frame.
    /// </summary>
    private void HealLight(int t)
    {
        if (_light == null || t < 0 || t >= _units.Count) return;
        var unit = _units[t].Unit;
        int scale = unit.Scale == 0 ? 4096 : unit.Scale;
        double x = _at[t].X, y = -unit.Height * scale / 4096.0, z = _at[t].Z;
        Effects.Over(24, f =>
        {
            int frame = f + 1;
            int value = frame < 8 ? 0x2000 * frame / 8 : frame <= 20 ? 0x2000 : 0x2000 * (24 - frame) / 4;
            _light!.Direct(1, x, y, z);
            _light.Ease(1, 1, value, value, value);
        });
        Effects.Over(25, f => { if (f == 24) _light!.Ease(1, 1, 0, 0, 0); });
    }

    /// <summary>
    /// The beam's light (group 36's actor, 0x801CC24C): light 1's direction is the actor's point, drawn back along its
    /// facing by (the sine or the cosine × the unit's radius) ÷ 4096 (0x800DBE70 and 0x800DBF40, the model's +0x3E and
    /// the radius the actor holds at +0x5C), and its colour eases to blue (0, 0, 0x4000) over 8 frames (0x8009CCEC).
    /// </summary>
    private void BeamLight(int a)
    {
        if (_light == null || a < 0 || a >= _units.Count) return;
        var (x, y, z) = PointOf(a, 1);
        double face = _facing[a] * Math.Tau / 4096;
        int radius = _units[a].Unit.Radius;
        int dx = ((int)(Math.Sin(face) * 4096) * radius) >> 12;
        int dz = ((int)(Math.Cos(face) * 4096) * radius) >> 12;
        _light.Direct(1, x - dx, y, z - dz);
        _light.Ease(1, 8, 0, 0, 0x4000);
    }

    /// <summary>
    /// The drawn area (0x800CF6A4(frames, from, to), stepped each frame by 0x800CF54C): the screen rectangle (x, y, width,
    /// height, on the original 320 by 224 screen) the 3D picture is drawn into, eased from one to the other over the
    /// frames. 0x800CF6A4 sets flags 0x300000 at 0x800F5F1C: 0x200000 makes the area the drawing's and centres the
    /// projection on it (0x8002E0E4: the geometry offset at x + w ÷ 2, y + h ÷ 2), and 0x100000 has the display step
    /// (0x80033000) copy the area's picture to the other display buffer once (0x800D8208), so outside the area the last
    /// picture stays on both buffers.
    /// Here the live picture is shown inside the area and a held copy outside, the held copy taking the old area's part
    /// of the picture whenever the area is set anew.
    /// </summary>
    public void DrawArea(int frames, (int X, int Y, int W, int H) from, (int X, int Y, int W, int H) to)
    {
        // A picture to keep is needed (a headless run draws none: the area is left alone there).
        if (DisplayServer.GetName() == "headless") return;
        var live = _screen.GetTexture().GetImage();
        if (live == null || live.IsEmpty()) return;
        _areaShader ??= new ShaderMaterial { Shader = new Shader { Code = AreaShader } };
        if (_area == null || _held == null) _held = live;
        else
        {
            var (x, y, w, h) = AreaPixels(_area.Value, live.GetWidth(), live.GetHeight());
            if (w > 0 && h > 0) _held.BlitRect(live, new Rect2I(x, y, w, h), new Vector2I(x, y));
        }
        (_areaFrom, _areaTo, _areaFrames, _areaFrame) = (from, to, Math.Max(1, frames), 0);
        _areaShader.SetShaderParameter("held", ImageTexture.CreateFromImage(_held));
        StepArea();
        _shown.Material = _areaShader;
    }

    private (int X, int Y, int W, int H)? _area;
    private Vector2 _areaShift;
    private (int X, int Y, int W, int H) _areaFrom, _areaTo;
    private int _areaFrames, _areaFrame;
    private Image? _held;
    private ShaderMaterial? _areaShader;

    private const string AreaShader = @"shader_type canvas_item;
uniform sampler2D held;
uniform vec4 area;
uniform vec2 shift;
void fragment() {
    bool inside = UV.x >= area.x && UV.y >= area.y && UV.x < area.z && UV.y < area.w;
    COLOR = inside ? texture(TEXTURE, UV - shift) : texture(held, UV);
}";

    /// <summary>The area's place in the picture's UV: the area is a rectangle of the 320 by 224 screen the picture is
    /// drawn on, so its lines are the picture's own and its columns the screen's centred part.</summary>
    private Vector4 AreaUv((int X, int Y, int W, int H) a)
    {
        float aspect = _shown.Size.Y > 0 ? _shown.Size.X / _shown.Size.Y : 4f / 3f, across = 4f / 3f / aspect;
        float U(float x) => 0.5f + (x / 320f - 0.5f) * across;
        return new Vector4(a.W >= 320 ? 0 : U(a.X), a.Y / 224f, a.W >= 320 ? 1 : U(a.X + a.W), (a.Y + a.H) / 224f);
    }

    private (int X, int Y, int W, int H) AreaPixels((int X, int Y, int W, int H) a, int width, int height)
    {
        var uv = AreaUv(a);
        int x0 = (int)(uv.X * width), y0 = (int)(uv.Y * height), x1 = (int)(uv.Z * width), y1 = (int)(uv.W * height);
        x0 = Math.Clamp(x0, 0, width); x1 = Math.Clamp(x1, 0, width); y0 = Math.Clamp(y0, 0, height); y1 = Math.Clamp(y1, 0, height);
        return (x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>One frame of the drawn area: k frames in, from + (to − from) × k ÷ frames; at the full screen the held
    /// copy is let go.</summary>
    private void StepArea()
    {
        if (_held == null || _areaShader == null) return;
        if (_areaFrame < _areaFrames) _areaFrame++;
        int Mix(int a, int b) => a + (b - a) * _areaFrame / _areaFrames;
        var a = (Mix(_areaFrom.X, _areaTo.X), Mix(_areaFrom.Y, _areaTo.Y), Mix(_areaFrom.W, _areaTo.W), Mix(_areaFrom.H, _areaTo.H));
        _area = a;
        if (a is (0, 0, 320, 224) && _areaFrame >= _areaFrames)
        {
            _area = null; _held = null; _shown.Material = null;
            Effects.Clip(null);
            _areaShift = Vector2.Zero;
            Resize();
            return;
        }
        Effects.Clip(a);
        _areaShader.SetShaderParameter("area", AreaUv(a));
        // The area's centre becomes the projection's (0x8002E0E4: the geometry offset at x + w ÷ 2, y + h ÷ 2 instead of
        // (160, 112)): the picture and the effects move by the difference.
        _areaShift = new Vector2(a.Item1 + a.Item3 / 2 - 160, a.Item2 + a.Item4 / 2 - 112);
        float aspect = _shown.Size.Y > 0 ? _shown.Size.X / _shown.Size.Y : 4f / 3f;
        var uvPer = new Vector2(4f / 3f / aspect / 320f, 1f / 224f);
        _areaShader.SetShaderParameter("shift", _areaShift * uvPer);
        Resize();
    }

    /// <summary>
    /// The bite library's camera (groups 33, 38, 39 and 58: 0x801CB0A0 with the effect's frame count, under MotionView;
    /// constants from its tables at 0x801CBA60): at frames 0, 6, 12 and 18 a quarter of the screen, (0, 0), (160, 112),
    /// (0, 112) and (160, 0), each 160 by 112, with routine 3 beside the user at angles 3072, 1024, 3584 and 512, 700
    /// out, looking at the target (motion 0); at frame 24 the area (40, 28, 240, 168) and the camera beside the target
    /// at angle 2304 looking at the user (motion 1), and the target is hurt; at frame 30 the area opens to the whole
    /// screen over 5 frames and the camera stands 450 out (motion 0).
    /// </summary>
    private void Bite(Combatant actor, int t)
    {
        int a = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
        Effects.Over(25, f => { if (f == 24) { Hurt(t); PlaySound(0x40006); } });
        if (a >= 0 && MotionView) BiteCamera(a, t);
    }

    /// <summary>
    /// Freeze's camera (group 8: 0x801CBCE0 each frame from the cast until its objects are gone, under MotionView; record
    /// 4 with motion 3 at 25%): the eye at the target's place plus the sine and cosine of its facing goal (+0x36) + an
    /// angle × (its radius + a distance), at half its height above its feet plus a lift; the focus at its middle. The
    /// angle starts at −0x200 turning 0x10 a frame, the distance at 256 shrinking by 1 (0x801CC204); when the ice breaks
    /// (0x801CBB9C) the angle turns 0x20 a frame, the distance grows by 3 and the lift rises by 4 a frame.
    /// </summary>
    /// <summary>Counts the cameras actions start, so an effect's own camera stops once a later action has its own.</summary>
    private int _cameraEpoch;

    /// <summary>
    /// Heal's camera (group 10: 0x801CB43C sets record 4 with the hook 0x801CB008 at +0x1C, under MotionView; 0x801CB2EC
    /// starts it from the camera as it is): each frame the focus goes a sixth of the way to the target's middle; the
    /// angle about it (from the eye's present bearing, 0x800DDC40) turns a seventh of the way, the shorter way round, to the
    /// target's facing goal + 0xC00, the distance across a seventh of the way to 4 × its radius, and the eye's height a
    /// seventh of the way to the middle's. It holds until the next action's camera.
    /// </summary>
    private void HealCamera(int t)
    {
        var unit = _units[t].Unit;
        int scale = unit.Scale == 0 ? 4096 : unit.Scale, radius = unit.Radius * scale / 4096, height = unit.Height * scale / 4096;
        var (ex, ey, ez) = _shots.Eye;
        var (fx, fy, fz) = _shots.Focus;
        double angle = Math.Atan2(ex - fx, ez - fz) * 4096 / Math.Tau, reach = Math.Sqrt((ex - fx) * (ex - fx) + (ez - fz) * (ez - fz)), lift = ey;
        int epoch = ++_cameraEpoch;
        Effects.Over(600, _ =>
        {
            if (t >= _units.Count || epoch != _cameraEpoch) return;
            var goal = (X: _at[t].X, Y: -height / 2.0, Z: _at[t].Z);
            (fx, fy, fz) = (fx + (goal.X - fx) / 6, fy + (goal.Y - fy) / 6, fz + (goal.Z - fz) / 6);
            double turn = ((_facingGoal[t] + 0xC00 - angle) % 4096 + 4096 + 2048) % 4096 - 2048;
            angle += turn / 7;
            reach += (radius * 4 - reach) / 7;
            lift += (goal.Y - lift) / 7;
            double a = angle * Math.Tau / 4096;
            _shots.Steer((fx + Math.Sin(a) * reach, lift, fz + Math.Cos(a) * reach), (fx, fy, fz), 100, 100);
            _shots.Snap();
        });
    }

    /// <summary>
    /// Bazooka's camera (group 2, 0x801CC1E8, under MotionView): three records set up, one of them drawn at random
    /// (0x800C5A1C with record 4 + rand % 3), all motion 3 at 15% and 30%. Record 4 in front of the user, at its facing
    /// goal + 0x800, its radius + 0x80 out, at half its height, looking at its middle; record 5 beside the target, at its
    /// facing goal + 0x200, its radius + 0x100 out, at half the target's height, looking at the user's place at that
    /// height; record 6 the hook 0x801CB000: beside the user at its facing + 0x600, its radius + 256 out (10 more a
    /// frame once the rocket flies), at the focus's height (at most −50), looking at the user's point 6 and, once the
    /// rocket flies, at the rocket. Returns the rocket's report for record 6, which follows it.
    /// </summary>
    private Action<(double X, double Y, double Z)>? BazookaCamera(int a, int t)
    {
        int epoch = ++_cameraEpoch, record = _presentation() % 3;
        (int Radius, int Height) Size(int i) { var u = _units[i].Unit; int s = u.Scale == 0 ? 4096 : u.Scale; return (u.Radius * s / 4096, u.Height * s / 4096); }
        (double, double, double) Beside(int i, int turn, int reach, double y)
        {
            double r = (_facingGoal[i] + turn) * Math.Tau / 4096;
            return (_at[i].X + Math.Sin(r) * reach, y, _at[i].Z + Math.Cos(r) * reach);
        }
        var (ur, uh) = Size(a);
        var (tr, th) = Size(t);
        if (record == 0) { _shots.Steer(Beside(a, 0x800, ur + 0x80, -uh / 2), (_at[a].X, -uh / 2, _at[a].Z), 15, 30); return null; }
        if (record == 1) { _shots.Steer(Beside(t, 0x200, tr + 0x100, -th / 2), (_at[a].X, -th / 2, _at[a].Z), 15, 30); return null; }
        int reach = 0x100;
        (double X, double Y, double Z) focus = PointOf(a, 6) is var six ? (six.X, six.Y, six.Z) : default;
        void Aim()
        {
            if (epoch != _cameraEpoch || a >= _units.Count) return;
            var eye = Beside(a, 0x600, ur + reach, Math.Min(focus.Y, -50));
            _shots.Steer(eye, focus, 15, 30);
        }
        Aim();
        return rocket => { focus = rocket; reach += 10; Aim(); };
    }

    /// <summary>The ARM shot's signal key (group 1, 0x801CC24C).</summary>
    private const int ShotKey = 0x1C;

    /// <summary>
    /// The ARM shot's first camera (group 1, 0x801CC290, under MotionView): one of two records drawn at random (0x800C5A1C
    /// with record 4 + rand % 2). Record 4: motion 3 at 15% and 30%, the eye in front of the shooter at its facing goal +
    /// an angle drawn from the table at 0x801CC518 (1536 three times, −1536 four, 1024, −1024 twice), its radius + 0x80
    /// out, at half its height, looking at its middle. Record 5: routine 3 beside the shooter looking at the target, at
    /// angle 0x182, 250 out, motion 0; the shot's wait turns its angle by −8 a frame (0x801CBDD0).
    /// </summary>
    private int ShotCamera(int a, int t)
    {
        int epoch = ++_cameraEpoch;
        var unit = _units[a].Unit;
        int scale = unit.Scale == 0 ? 4096 : unit.Scale, radius = unit.Radius * scale / 4096, height = unit.Height * scale / 4096;
        if (_presentation() % 2 == 0)
        {
            int[] angles = [1536, 1536, 1536, -1536, -1536, -1536, -1536, 1024, -1024, -1024];
            double r = (_facingGoal[a] + angles[_presentation() % 10]) * Math.Tau / 4096;
            var (x, z) = (_at[a].X, _at[a].Z);
            _shots.Steer((x + Math.Sin(r) * (radius + 0x80), -height / 2.0, z + Math.Cos(r) * (radius + 0x80)), (x, -height / 2.0, z), 15, 30);
            return 4;
        }
        int angle = 0x182;
        // The wait and the fire's frames (0x801CBDD0, 0x801CBBB4) both turn record 5's angle by −8 a frame, until a later
        // camera takes over.
        Effects.Over(600, _ =>
        {
            if (epoch != _cameraEpoch || a >= _units.Count || t >= _units.Count) return;
            _shots.Beside(() => Subject(_units[a].Fighter), PointOf(t, 6), angle, 250, 0);
            angle -= 8;
        });
        return 5;
    }

    /// <summary>
    /// The ARM's fire (group 1, 0x801CBE5C): record 4 is put, eye and focus at once, behind the target along the
    /// shooter's facing goal (+0x36), the target's radius + 256 out and 50 above the floor, looking at the target at its
    /// point 1's height. The fire's per-frame routine (0x801CBB6C) moves record 5's eye about the target (±0x30 a frame,
    /// 5 farther), but the battle's frame runs the camera step (0x800C5650) after the effects (0x8009BE74, 0x8009BE94),
    /// so record 5's routine 3 sets its eye again: only when record 4 is the one in use (the first camera's draw) does the
    /// view change, to that fixed place.
    /// </summary>
    private void FireCamera(int a, int t)
    {
        ++_cameraEpoch;
        var unit = _units[t].Unit;
        int scale = unit.Scale == 0 ? 4096 : unit.Scale, reach = unit.Radius * scale / 4096 + 0x100;
        double r = _facingGoal[a] * Math.Tau / 4096;
        var point = PointOf(t, 1);
        var (x, z) = (_at[t].X, _at[t].Z);
        _shots.Steer((x + (int)(Math.Sin(r) * 4096) * reach / 4096, -50, z + (int)(Math.Cos(r) * 4096) * reach / 4096), (x, point.Y, z), 100, 100);
        _shots.Snap();
    }

    private void FreezeCamera(int t)
    {
        int angle = -0x200, turn = 0x10, reach = 0x100, grow = -1, lift = 0, rise = 0, epoch = ++_cameraEpoch;
        Effects.Over(64 + 15 + 22, frame =>
        {
            if (t >= _units.Count || epoch != _cameraEpoch) return;
            if (frame == 64 + 15) (turn, grow, rise) = (0x20, 3, -4);
            var unit = _units[t].Unit;
            int scale = unit.Scale == 0 ? 4096 : unit.Scale, radius = unit.Radius * scale / 4096, height = unit.Height * scale / 4096;
            double a = (_facingGoal[t] + angle) * Math.Tau / 4096;
            var (x, z) = (_at[t].X, _at[t].Z);
            _shots.Steer((x + Math.Sin(a) * (radius + reach), -height / 2 + lift, z + Math.Cos(a) * (radius + reach)), (x, -height / 2, z), 25, 25);
            angle += turn; reach += grow; lift += rise;
        });
    }

    private void BiteCamera(int a, int t)
    {
        (int, int, int, int)[] areas = [(0, 0, 160, 112), (160, 112, 160, 112), (0, 112, 160, 112), (160, 0, 160, 112)];
        int[] angles = [3072, 1024, 3584, 512];
        int epoch = ++_cameraEpoch;
        Effects.Over(31, frame =>
        {
            if (a >= _units.Count || t >= _units.Count || epoch != _cameraEpoch) return;
            if (frame % 6 == 0 && frame < 24)
            {
                DrawArea(1, areas[frame / 6], areas[frame / 6]);
                _shots.Beside(() => Subject(_units[a].Fighter), PointOf(t, 6), angles[frame / 6], 700, 0);
            }
            else if (frame == 24)
            {
                DrawArea(1, (40, 28, 240, 168), (40, 28, 240, 168));
                _shots.Beside(() => Subject(_units[t].Fighter), PointOf(a, 6), 2304, 700, 1);
            }
            else if (frame == 30)
            {
                DrawArea(5, (40, 28, 240, 168), (0, 0, 320, 224));
                _shots.Beside(() => Subject(_units[t].Fighter), PointOf(a, 6), 2304, 450, 0);
            }
        });
    }

    /// <summary>A placed vertex's screen depth for the depth cue (the GTE's: the battle's view is scaled × 2, 0x800BA454).
    /// The posed vertices are the battle's scaled units; the camera takes 256ths of them.</summary>
    private double ScreenDepth(double x, double y, double z) => 2 * _camera.DepthAt((int)(x * 256), (int)(y * 256), (int)(z * 256));

    private void Pose()
    {
        var vertices = new List<RoomVertex>(_stage.Vertices);
        var primitives = new List<RoomPrimitive>(_stage.Primitives);
        for (int i = 0; i < _units.Count; i++)
        {
            var (fighter, unit, _, x, z, yaw) = _units[i];
            if (fighter.Side != BattleSide.Party && !fighter.Alive) continue;
            var playing = _playing[i];
            int key = _key - playing.Start;
            int at = KeyOf(i);
            // A finished motion returns to the stance (part 1, looping), as a turn's end does (0x800B1FB0), unless it is a
            // fall, which holds its last key.
            if (playing.Loops >= 0 && key >= playing.Motion.Keys * playing.Loops && !playing.Holds)
            {
                _playing[i] = playing = playing with { Motion = _stance[i], Start = _key, Loops = -1, Part = MotionPart };
                at = 0;
            }
            int first = primitives.Count;
            var (ox, oz) = DodgeOffset(i);
            int modelYaw = (_facing[i] + 2048) & 0xFFF;
            double unitScale = (unit.Scale == 0 ? 4096 : unit.Scale) / 4096.0 * BattleMotion.BattleScale * unit.ModelScale;
            playing.Motion.Pose(unit, (int)(_at[i].X + ox), 0, (int)(_at[i].Z + oz), modelYaw, vertices, primitives, unitScale, at,
                _light, ScreenDepth);
            unit.AddShadow((int)(_at[i].X + ox), (int)(_at[i].Z + oz), modelYaw, vertices, primitives);
            if (_frozen.Contains(i))
                for (int k = first; k < primitives.Count; k++) primitives[k] = primitives[k].Retextured(FrozenClut, FrozenPage, FrozenWindow);
        }
        Effects.AddModels(vertices, primitives, BattleMotion.BattleScale, _light);
        _view.Redraw(vertices, primitives);
    }

    /// <summary>
    /// The motion parts a turn plays. <see cref="ActMotion"/>: the act, the default the executable gives a unit's act
    /// motion (0x800C98C0 with 0x8009E124: part 18 unless a special action, id 330 or more, names another); here it is
    /// also a spell's (inferred: a spell's own motion comes from its effect script, not decoded). <see cref="HitMotion"/>:
    /// a struck fighter's: the hurt step (step 7, 0x800B6B50) plays part 27 (0x800B147C), and the motion starter falls
    /// back to part 22 for a unit without it. <see cref="FallMotion"/>: a fallen member's, held (the turn's end,
    /// 0x800B1FB0, plays it once on status bit 1).
    /// </summary>
    /// <remarks>
    /// The enemies hold no fall motion: in BATL.BIN every enemy unit's entry (314 + 2 × the unit id, from unit 12 on)
    /// has an empty part 22 and part 23, where the party's hold both. The executable's motion starter gives an empty
    /// part back part 22 (0x800B147C) and the enemy's is empty too, so a fallen enemy has no motion to draw and is not
    /// drawn at all (the party's fall, part 23, is what <see cref="FallMotion"/> plays).
    /// </remarks>
    /// <remarks>
    /// The unusual attack motion, part 31 (0x1F), which the action's step 12 plays (0x800B88CC), is not built: it
    /// needs a fighter of the kind +0x6E = 1 — one built from the party's own characters but fighting on the other
    /// side — whose unit is Lilka (2) and whose skill in play (0x80120504) is one of her own and not the plain attack
    /// (0xE8); or a fighter of the unit 77 ("Fake Lilka 2") or 413 ("Fake Lilka") whose record holds a zero among the
    /// halfwords at +0x52 to +0x5E (the word at 0x80110504, which nothing in the executable writes, is zero). Neither
    /// happens in an ordinary battle.
    /// </remarks>
    public const int ActMotion = 18, HitMotion = 27, FallMotion = 23;

    /// <summary>An act: the actor's act motion (the target's reaction comes from the effect, <see cref="Hurt"/>).</summary>
    private void Act(Combatant actor, Combatant target) => PlayMotion(actor, ActMotion, 1);

    /// <summary>
    /// The struck unit's reaction, which the effects ask for at their moment of impact: 0x800B2704 and 0x800B270C(unit,
    /// 8, …) then (unit, −1) put a one-entry command list of kind 8 on it and start it (0x800B1FB0), whose step list
    /// (0x800ECB54) is step 7, the hurt step (0x800B6B50): part 27 played once.
    /// </summary>
    /// <remarks>
    /// The step plays part 25 (0x19) instead of part 27 (0x1B) only for a fighter of the kind +0x6E = 1 — one built
    /// from the party's own characters but fighting on the other side (0x800AE540) — and with the bits 0x100020 of its
    /// +0x7D4 (the guard command or the auto-guard). The window's shake (0x800B11C8, the magnitudes from the runtime
    /// tables at 0x800FCB8C) is for that kind alone: it needs +0x6E = 1 and the battle flag 0x68BC clear. A party
    /// member (kind 2) and an enemy (kind 0) both play part 27, and the window does not shake.
    /// </remarks>
    private void Hurt(int i)
    {
        if (i < 0 || i >= _units.Count || !_units[i].Fighter.Alive) return;
        PlayMotion(_units[i].Fighter, HitMotion, 1);
    }

    /// <summary>Units dodging and the frame each is at (see <see cref="Dodge"/>).</summary>
    private readonly List<(int Unit, int Frame)> _dodges = new();

    /// <summary>
    /// A blow that misses (effect 0, 0x800C9690: the attacker's +0x7D4 bit 0x10000000 clear, eight keys before the
    /// blow): a command list of kind 12 on the target, step list 0x800ECB5C, step 25 (0x800B6AAC/0x800B697C): for 8
    /// frames the unit stands sin(0x100 × frame) × 75 along its facing (+0x3E) from its place, x by the sine and z by the
    /// cosine, then back.
    /// </summary>
    private void Dodge(int i)
    {
        if (i < 0 || i >= _units.Count) return;
        _dodges.RemoveAll(d => d.Unit == i);
        _dodges.Add((i, 0));
    }

    /// <summary>Where a dodging unit stands now, away from its place (0, 0 when not dodging).</summary>
    private (double X, double Z) DodgeOffset(int i)
    {
        foreach (var (unit, frame) in _dodges)
        {
            if (unit != i) continue;
            double d = Math.Sin(0x100 * frame * Math.Tau / 4096) * 75, f = _facing[i] * Math.Tau / 4096;
            return (Math.Sin(f) * d, Math.Cos(f) * d);
        }
        return (0, 0);
    }

    /// <summary>A unit's motion now: its part, the key it started at, and how many times it plays (-1: for ever).</summary>
    private readonly record struct UnitMotion(BattleMotion Motion, int Start, int Loops, int Part, bool Holds = false);

    private readonly List<UnitMotion> _playing = new();

    /// <summary>Each unit's facing now and where it turns (the model's +0x3E and +0x36): an action's step 2 (0x800B6DA4)
    /// turns the actor to its target, the target to the actor and everyone else to the nearest standing opponent
    /// (0x800AC0AC); the model turns 0x80 a frame toward it (0x800CA128).</summary>
    private readonly List<int> _facing = new(), _facingGoal = new();

    /// <summary>
    /// Each unit's place now (the model's +0x44, +0x4C), its home (the fighter's +0x80, +0x88) and a run under way: an
    /// attack's step 3 (0x800B77F0) sends an actor standing at home toward its target (0x800B72AC), unit record +0x73 a
    /// frame toward the target's place, facing the way it runs, until within that step plus its reach (unit record +0x62,
    /// scaled; 0x800B1358); it then strikes and, once the strike's effect has ended, three frames have passed and the camera
    /// has arrived (the attack's steps 20, 26 and 22: see <see cref="Run"/>), runs home the same way (step 6).
    /// </summary>
    private readonly List<(double X, double Z)> _at = new();
    private readonly List<(double X, double Z)?> _runTo = new();
    private readonly List<bool> _runHome = new();
    private readonly List<int> _hold = new();
    /// <summary>Units an effect is turning: by a step a frame (to their facing's goal) for some frames.</summary>
    private readonly List<(int Unit, int Step, int Frames)> _spins = new();

    /// <summary>What a run does when it reaches its target (<see cref="Land"/>).</summary>
    private readonly List<Action?> _onStrike = new();
    private const int AwaitEffect = -1, AwaitCamera = -2, EffectEndFrames = 3;
    public const int TurnStep = 0x80;

    private static int Toward(int x, int z, int tx, int tz) => (int)Math.Round(Math.Atan2(tx - x, tz - z) * 4096 / Math.Tau) & 0xFFF;

    /// <summary>Step 2's facings for an action of <paramref name="actor"/> on <paramref name="target"/>.</summary>
    private void Face(Combatant actor, Combatant? target)
    {
        var shownActor = actor.Body ?? actor;
        var shownTarget = target?.Body ?? target;
        for (int i = 0; i < _units.Count; i++)
        {
            var (fighter, _, _, x, z, _) = _units[i];
            if (fighter.Side != BattleSide.Party && !fighter.Alive) continue;
            (int X, int Z)? look = null;
            if (ReferenceEquals(fighter, shownActor) && shownTarget != null) look = PlaceOf(shownTarget);
            else if (ReferenceEquals(fighter, shownTarget)) look = PlaceOf(shownActor);
            else
            {
                double best = double.MaxValue;
                foreach (var (other, _, _, ox, oz, _) in _units)
                    if (other.Side != fighter.Side && other.Alive && Math.Pow(ox - x, 2) + Math.Pow(oz - z, 2) is var d && d < best) { best = d; look = (ox, oz); }
            }
            if (look is { } at) _facingGoal[i] = Toward(x, z, at.X, at.Z);
        }
    }

    private (int X, int Z)? PlaceOf(Combatant fighter)
    {
        int i = _units.FindIndex(u => ReferenceEquals(u.Fighter, fighter));
        return i < 0 ? null : ((int)_at[i].X, (int)_at[i].Z);
    }

    /// <summary>An attack's run toward its target (step 3).</summary>
    private void RunAt(Combatant actor, Combatant target)
    {
        int i = _units.FindIndex(u => ReferenceEquals(u.Fighter, actor.Body ?? actor));
        int t = _units.FindIndex(u => ReferenceEquals(u.Fighter, target.Body ?? target));
        if (i < 0 || t < 0 || i == t || _runTo[i] != null) return;
        _runTo[i] = _at[t]; _runHome[i] = false;
    }

    /// <summary>A frame of running (see <see cref="_at"/>).</summary>
    private void Run()
    {
        // Step 22: the closing camera — the overview again, eased at 25 % (0x800A7298: camera record 2, routine 5,
        // motion 3 and the rates 25 and 25). The retail waits for the camera to arrive (step 26) before it takes
        // over, and the record it puts is the one in use, so the effect's own camera stops with it.
        if (_closingPending && _shots.Arrived)
        {
            ++_cameraEpoch;
            _shots.Overview(_content.Executable, State.CameraPreset, State.Layout, 25);
            _closingPending = false;
        }
        for (int i = 0; i < _units.Count; i++)
        {
            if (_runTo[i] is not { } goal) continue;
            if (_hold[i] != 0)
            {
                // After the strike: step 20 waits for its effect to end (0x800B8038: the actor's +0x7D4 bit 0x200), counts
                // 3 frames (0x800B7F78), step 26 waits for the camera to arrive (0x800B2FA8: flag 0x23), step 22 sets the
                // closing camera and step 6 runs home.
                if (_hold[i] == AwaitEffect) { if (_pendingStrike is null && Effects.Running == 0) _hold[i] = EffectEndFrames; }
                else if (_hold[i] == AwaitCamera)
                {
                    if (_shots.Arrived) { _hold[i] = 0; _runTo[i] = (_units[i].X, _units[i].Z); _runHome[i] = true; }
                }
                else if (--_hold[i] == 0) _hold[i] = AwaitCamera;
                continue;
            }
            var unit = _units[i].Unit;
            int scale = unit.Scale == 0 ? 4096 : unit.Scale;
            double speed = Math.Max(1, unit.Speed), stop = _runHome[i] ? speed : speed + unit.Reach * scale / 4096.0;
            double dx = goal.X - _at[i].X, dz = goal.Z - _at[i].Z, away = Math.Sqrt(dx * dx + dz * dz);
            if (away <= stop)
            {
                if (_runHome[i]) { _at[i] = goal; _runTo[i] = null; _runHome[i] = false; }
                else
                {
                    _hold[i] = AwaitEffect;
                    var strike = _onStrike[i];
                    _onStrike[i] = null;
                    strike?.Invoke();
                }
                continue;
            }
            _at[i] = (_at[i].X + dx / away * speed, _at[i].Z + dz / away * speed);
            if (!_runHome[i]) _facingGoal[i] = Toward((int)_at[i].X, (int)_at[i].Z, (int)goal.X, (int)goal.Z);
        }
    }

    /// <summary>A frame of turning: each facing 0x80 nearer its goal, the shorter way.</summary>
    private void Turn()
    {
        for (int i = 0; i < _facing.Count; i++)
        {
            int difference = ((_facingGoal[i] - _facing[i] + 2048) & 0xFFF) - 2048;
            _facing[i] = (_facing[i] + Math.Clamp(difference, -TurnStep, TurnStep)) & 0xFFF;
        }
    }
    private readonly List<BattleMotion> _stance = new();

    /// <summary>The motion part <paramref name="fighter"/> plays now.</summary>
    public int MotionOf(Combatant fighter) => _playing[_units.FindIndex(u => ReferenceEquals(u.Fighter, fighter))].Part;

    /// <summary>
    /// Starts motion part <paramref name="part"/> on <paramref name="fighter"/>, <paramref name="loops"/> times (-1: for
    /// ever); a part the unit lacks plays part 22 instead, as the executable's motion starter does (0x800B147C: a part
    /// shorter than 5 bytes is replaced by 22). With <paramref name="holds"/> the last key stays when it ends (a fall).
    /// </summary>
    public void PlayMotion(Combatant fighter, int part, int loops, bool holds = false)
    {
        // A linked part moves with its body; a part's fall is not the body's.
        if (fighter.Body is { } body) { if (part == FallMotion) return; fighter = body; }
        int i = _units.FindIndex(u => ReferenceEquals(u.Fighter, fighter));
        if (i < 0) return;
        int entry = BattleUnit.Entry(fighter.Unit);
        var stream = _content.Battle.Part(entry, part);
        if (stream.Length < 5 || stream.Length <= BattleMotion.HeaderSize || stream[BattleMotion.HeaderSize + 1] != 0x48) { part = 22; stream = _content.Battle.Part(entry, part); }
        if (stream.Length <= BattleMotion.HeaderSize || stream[BattleMotion.HeaderSize + 1] != 0x48) return;
        _playing[i] = new UnitMotion(BattleMotion.Decode(stream), _key, loops, part, holds);
    }

    /// <summary>
    /// The battle stage's sky backdrop behind the transparent 3D viewport: the three-band vertical gradient from stage
    /// scenery part 0x22 (0x800BFD34), or the animated four-corner olive-gold gradient on stages 62 and 100 (Millennium
    /// Puzzle, 0x800AEA04 / 0x800C82F8), or solid black when a stage has no sky.
    /// </summary>
    private sealed partial class BattleBackdrop : Control
    {
        private ((byte R, byte G, byte B) Top, (byte R, byte G, byte B) Mid, (byte R, byte G, byte B) Bottom)? _gradient;
        private bool _puzzleSky;
        private readonly int[] _phases = new int[4];

        public void Configure(int stage, ((byte R, byte G, byte B) Top, (byte R, byte G, byte B) Mid, (byte R, byte G, byte B) Bottom)? gradient)
        {
            _gradient = gradient;
            _puzzleSky = stage is 62 or 100;
            Array.Clear(_phases);
            QueueRedraw();
        }

        public void Step()
        {
            if (!_puzzleSky) return;
            _phases[0] = (_phases[0] + 32) & 0xFFF;
            _phases[1] = (_phases[1] + 64) & 0xFFF;
            _phases[2] = (_phases[2] + 48) & 0xFFF;
            _phases[3] = (_phases[3] + 70) & 0xFFF;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var size = Size;
            if (size.X <= 0 || size.Y <= 0) return;
            if (_puzzleSky)
            {
                static byte Channel(int value) => (uint)value < 256 ? (byte)value : (byte)255;
                var corners = new Color[4];
                int red = 0, green = 0;
                for (int k = 0; k < 4; k++)
                {
                    int phase = _phases[k];
                    red = (FieldOverlay.Sine(k == 0 ? phase : phase + red) >> 6) + 64;
                    green = (FieldOverlay.Sine(k == 0 ? phase + 512 : phase + green) >> 6) + 64;
                    corners[k] = new Color(Channel(red) / 255f, Channel(green) / 255f, 0f);
                }
                DrawPolygon([new(0, 0), new(size.X, 0), new(size.X, size.Y), new(0, size.Y)], [corners[0], corners[1], corners[3], corners[2]]);
                return;
            }
            if (_gradient is { } sky)
            {
                static Color C((byte R, byte G, byte B) c) => new(c.R / 255f, c.G / 255f, c.B / 255f);
                Color top = C(sky.Top), mid = C(sky.Mid), bottom = C(sky.Bottom);
                float half = size.Y * 0.5f;
                DrawPolygon([new(0, 0), new(size.X, 0), new(size.X, half), new(0, half)], [top, top, mid, mid]);
                DrawPolygon([new(0, half), new(size.X, half), new(size.X, size.Y), new(0, size.Y)], [mid, mid, bottom, bottom]);
                return;
            }
            DrawRect(new Rect2(Vector2.Zero, size), Colors.Black);
        }
    }

    /// <summary>
    /// Battle rain (0x800AE9C0 / 0x800C7DA0): when story flag 123 (RainFlag) is set, draws 64 world-space rain streaks
    /// per frame across X/Z in [-800..799], Y in [-504..0] (top 96 units above bottom), projected through the battle
    /// camera as semi-transparent lines from (0x40, 0x40, 0x40) to (0x00, 0x00, 0x40).
    /// </summary>
    private sealed partial class BattleRain : Node2D
    {
        private const int StreakCount = 64, StreakHeight = 96;
        private static readonly Color BottomColour = new(0x40 / 255f, 0x40 / 255f, 0x40 / 255f);
        private static readonly Color TopColour = new(0f, 0f, 0x40 / 255f);
        private bool _active;
        private Func<int, int, int, Vector2?>? _project;
        private readonly Random _rng = new(123);
        private readonly (int X, int Y, int Z)[] _drops = new (int, int, int)[StreakCount];

        public void Configure(bool active, Func<int, int, int, Vector2?> project)
        {
            _active = active;
            _project = project;
            Visible = active;
            if (active) Step();
        }

        public void Step()
        {
            if (!_active) return;
            for (int i = 0; i < StreakCount; i++)
                _drops[i] = (_rng.Next(1600) - 800, -(_rng.Next(0x200) & 0x1F8), _rng.Next(1600) - 800);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!_active || _project == null) return;
            for (int i = 0; i < StreakCount; i++)
            {
                var (x, y, z) = _drops[i];
                if (_project(x << 8, y << 8, z << 8) is not { } from || _project(x << 8, (y - StreakHeight) << 8, z << 8) is not { } to) continue;
                var along = to - from;
                var across = (along.LengthSquared() > 0 ? new Vector2(-along.Y, along.X).Normalized() : new Vector2(1, 0)) * 0.5f;
                DrawPolygon([from - across, to - across, to + across, from + across], [BottomColour, TopColour, TopColour, BottomColour]);
            }
        }
    }
}
