// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Runtime;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The field host: the scene that runs a slot's compiled event programs (<see cref="EventCompiler"/>) on the engine's
/// <see cref="FlowRuntime{TWorld,TPresentation}"/> at the game's 30 Hz script tick and presents what they command
/// (<see cref="IFieldStage"/>). It owns the event loop, the stage, the message window, fades, the field tint, the
/// display shake and screen captures; the room, the actor models, the camera rig and the sound driver plug in through
/// <see cref="IFieldRoom"/>, <see cref="IFieldActors"/>, <see cref="IFieldCamera"/> and <see cref="IFieldSound"/>, and
/// their nodes live under <see cref="Stage"/>.
/// </summary>
/// <remarks>
/// <para><b>Frame.</b> One call of <see cref="Frame"/> is one 60 Hz frame (run with <c>--fixed-fps 60</c>). Every second
/// frame is a game frame and a script tick, in the order FieldOverlay.Draws.cs gives: step lists advance one tick,
/// condition waits that now hold complete, the runtime advances (<see cref="FlowRuntime{TWorld,TPresentation}.AdvanceTick"/>),
/// <see cref="FieldWorld.HandlerPhase"/> is set to the tick's parity, the slot's tasks run (<see cref="FieldOverlay.RunTasks"/>)
/// and the fade and tint take their step, and the actors follow the world. Every frame the message window advances first
/// (its timings are measured in 60 Hz frames, and a window a script opens in a tick starts counting on the next frame),
/// the camera follows the world, and the frame is drawn. Evidence for the 30 Hz game frame: the
/// footage's picture changes every second 60 Hz frame (the truck briefing's window shrink and growth move in pairs of
/// frames), and slot 70's truck drive needs it: its entry waits (+0x00E69) for the truck's movement sequence (a task) to
/// clear var[0], which it does only if the sequence's x channel, one step per task frame, ends after the wait has begun
/// (with tasks at 60 Hz it ends first and the drive never ends). Opcode 0x0E counts 60 Hz frames (EventCompiler.Timing.cs).</para>
/// <para><b>Start rules</b> (<see cref="EventRecord.Trigger"/> has the evidence). Loading a slot runs its init script (the
/// u16 at P3, the last program of <see cref="EventScript.Programs"/>); when it has ended, entry 0, the field's own
/// program, starts. A record's program whose trigger is <see cref="EventTrigger.Talk"/> starts when the actor nodes
/// report that the player talked to it (<see cref="Talk"/>), and one whose trigger is <see cref="EventTrigger.Touch"/>
/// when the room reports the leader walked into it (<see cref="Touch"/>). Every other entry is started only by
/// scripts and natives. The init script running to its end before entry 0 is a reading of the data: inits set flags,
/// place actors and call into entry code (slot 23's calls +0x2430 when flag 966 and var[12] = 12), which entry 0's
/// tests then read; that retail runs it first is not observed in footage.</para>
/// <para><b>Layers</b> (the screen is 640 by 480, the PlayStation's 320 by 240 doubled): the 3D field (<see cref="Stage"/>,
/// shifted by the display offset and multiplied by the field tint), the task draws, the full-screen fade, a held screen
/// capture, and the message window on top. Messages above the fade is a choice: Ashley's monologue (slot 70 +0x2A11)
/// is borderless text over black.</para>
/// </remarks>
public partial class FieldHost : Control, IFieldStage, IFlowPresentation<EventCommand>
{
    /// <summary>The picture as shown (the screen's texture over the whole host).</summary>
    private TextureRect _shown = null!;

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

    private SubViewport _screen = null!, _view = null!;
    private Node2D _field = null!, _actorLayer = null!, _world = null!, _hud = null!, _windows = null!;
    private ColorRect _backdrop = null!;
    private TextureRect _viewRect = null!;
    private TaskDrawLayer _fieldDraws = null!, _draws = null!, _backdrops = null!;
    private ColorRect _fade = null!;
    private TextureRect _capture = null!;
    private IFieldRoom _room = null!;
    private IFieldActors _actors = null!;
    private IFieldCamera _camera = null!;
    private IFieldSound? _sound;
    private int _initProgram;
    private bool _fieldStarted;
    private WindowArt _art = null!;
    private int? _handOver;
    private bool _roomInit;
    private readonly FieldPoint _entered = new();
    /// <summary>Where and how turned the leader entered the room (a fall out of it puts the leader back there).</summary>
    private (int X, int Y, int Z) _roomEntry;
    private ActorFacing _roomFacing = ActorFacing.Keep;

    /// <summary>The 3D field view: the room and camera nodes are added here.</summary>
    public SubViewport Stage => _view;
    /// <summary>
    /// The actors' layer: field actors are 2D sprites (ActorSprite), drawn over the room at their projected foot points on
    /// the 320 by 240 grid (the layer is drawn at twice its size), shifted by the display offset and multiplied by the
    /// field tint together with the room.
    /// </summary>
    public Node2D ActorLayer => _actorLayer;
    /// <summary>The screen layer of the task draws (over the field, under the fade); hidden, the field shows without them.</summary>
    internal TaskDrawLayer TaskDraws => _draws;
    /// <summary>The gem under the field picture while the player has control (over the task draws, under the fade).</summary>
    public ControlGem Gem { get; private set; } = null!;
    /// <summary>The encounter sign over the leader.</summary>
    public EncounterSignView Sign { get; private set; } = null!;

    /// <summary>The flag that leaves the room's north out of the Compass (0x8003BAA0), and the setting byte (G+0x9B2) that
    /// hides it on the world map.</summary>
    public const int CompassNorthlessFlag = 1023, MapCompassSetting = 0x22;

    private void CompassFrame()
    {
        var header = _room.Room?.Header;
        bool map = header?.Kind == Wol.Games.Wild2.Field.FieldRoomHeader.WorldMapKind;
        bool shown = HasControl && World.Settings[FieldWorld.CompassSetting] == 0 && !(map && World.Settings[MapCompassSetting] == 1);
        int north = World.Flags[CompassNorthlessFlag] != 0 ? 0 : header?.North ?? 0;
        Compass.Frame(shown, north, World.Camera.YawApplied, World.ScreenLocation, Sign.Sign != EncounterSign.None);
    }
    /// <summary>System's Call on screen (<see cref="CommunicatorView"/>).</summary>
    public CommunicatorView Communicator { get; private set; } = null!;

    /// <summary>System's Compass (<see cref="CompassView"/>).</summary>
    public CompassView Compass { get; private set; } = null!;
    /// <summary>The composed 640 by 480 screen.</summary>
    public SubViewport Screen => _screen;
    /// <summary>The windows' layer, in the original screen's 640 by 480 layout (the name entry screen goes here).</summary>
    public Node2D Windows => _windows;
    public MessageWindow Messages { get; private set; } = null!;
    public FieldWorld World { get; private set; } = null!;
    public EventSlot Slot { get; private set; } = null!;
    public EventScript Script { get; private set; } = null!;
    public FlowRuntime<FieldWorld, EventCommand> Runtime { get; private set; } = null!;
    /// <summary>60 Hz frames since the slot was loaded.</summary>
    public long Frames { get; private set; }
    /// <summary>The fault that stopped the field, or null.</summary>
    public Exception? Fault { get; private set; }
    /// <summary>When set, <see cref="_Process"/> does not step the field; the caller calls <see cref="Frame"/>.</summary>
    public bool Manual { get; set; }

    /// <summary>Opcode 0x16: a game screen takes over; <see cref="CloseSystemScreen"/> resumes the field.</summary>
    public event Action<SystemScreen>? SystemScreenOpened;
    /// <summary>The field leaves for the chapter's save screen.</summary>
    public event Action? ChapterSaveRequested;
    /// <summary>The field leaves for game mode n (1000: the title screen).</summary>
    public event Action<int>? GameModeRequested;
    /// <summary>The story switched to a scenario (<see cref="FieldWorld.Scenario"/> is already set).</summary>
    public event Action<int>? ScenarioSwitched;
    /// <summary>Opcode 0x1E asked for a battle (raised before the battle stops the field, see <see cref="Battle"/>).</summary>
    public event Action<BattleRequest>? BattleRequested;
    /// <summary>Raised at the end of every 60 Hz frame, for the game screens that open over the field.</summary>
    public event Action? Framed;
    /// <summary>A slot's programs took over (opcode 0x0D with a slot).</summary>
    public event Action<int>? SlotEntered;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 });
        // The picture is rendered at the output's resolution (Layout) and fills the host whatever its aspect ratio.
        _screen = new SubViewport { Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_screen);
        _shown = new TextureRect
        {
            Texture = _screen.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, AnchorRight = 1, AnchorBottom = 1,
            StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Linear,
        };
        AddChild(_shown);
        _backdrop = new ColorRect { Color = Colors.Black };
        _screen.AddChild(_backdrop);
        // The 3D picture clears to transparent: the backdrops a slot links at the back of its ordering table (skies)
        // show through where the room draws nothing, and black where none is drawn either.
        _view = new SubViewport { Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, OwnWorld3D = true, TransparentBg = true };
        _screen.AddChild(_view);
        // The field: the 3D picture over the whole output, and the 2D placed in it (task draws, sprites, the encounter
        // sign) in the original screen's layout (_world), all shifted by the display offset and tinted with the room.
        _field = new Node2D();
        _screen.AddChild(_field);
        _backdrops = new TaskDrawLayer(this, projected: false, backdrop: true);
        _field.AddChild(_backdrops);
        // The stage is drawn on the picture's lines and stretched to the screen, so its picture is drawn nearest, as
        // the retail's own framebuffer is (the PlayStation's picture has no filtering).
        _viewRect = new TextureRect { Texture = _view.GetTexture(), TextureFilter = TextureFilterEnum.Nearest };
        _field.AddChild(_viewRect);
        _world = new Node2D();
        _field.AddChild(_world);
        _fieldDraws = new TaskDrawLayer(this, projected: true);
        _world.AddChild(_fieldDraws);
        _actorLayer = new Node2D { Scale = new Vector2(2, 2), TextureFilter = TextureFilterEnum.Nearest };
        _world.AddChild(_actorLayer);
        Sign = new EncounterSignView();
        _world.AddChild(Sign);
        // Over the field: the screen draws, the gem, the captured picture and the windows in the original layout (_hud),
        // and the fades over the whole output.
        _hud = new Node2D();
        _screen.AddChild(_hud);
        _draws = new TaskDrawLayer(this, projected: false);
        _hud.AddChild(_draws);
        Gem = new ControlGem();
        Compass = new CompassView();
        _hud.AddChild(Compass);
        Communicator = new CommunicatorView();
        _hud.AddChild(Communicator);
        _fade = new ColorRect { Visible = false, Material = new CanvasItemMaterial() };
        _screen.AddChild(_fade);
        _capture = new TextureRect { Visible = false, TextureFilter = TextureFilterEnum.Nearest };
        _hud.AddChild(_capture);
        _transitionFade = new ColorRect { Visible = false, Color = Colors.Black,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Sub } };
        _screen.AddChild(_transitionFade);
        _windows = new Node2D();
        _screen.AddChild(_windows);
        Messages = new MessageWindow();
        _windows.AddChild(Messages);
        Layout();
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(Gem)) Gem.Free();
        base._ExitTree();
    }

    /// <summary>
    /// The output's size: <see cref="OutputSize"/> when set (the pixel checks pin 640 by 480), otherwise the window's
    /// pixel size times the render scale the player chose (DisplaySettings).
    /// </summary>
    public Vector2I Output
    {
        get
        {
            if (OutputSize is { } fixedSize) return fixedSize;
            var window = GetWindow().Size;
            float scale = GetNodeOrNull<Wol.Engine.Display.DisplaySettings>("/root/DisplaySettings")?.RenderScale ?? 1f;
            return new Vector2I(Math.Max(1, (int)(window.X * scale)), Math.Max(1, (int)(window.Y * scale)));
        }
    }

    /// <summary>A fixed output size instead of the window's (null: follow the window).</summary>
    public Vector2I? OutputSize { get; set; }

    /// <summary>The original screen's 640 by 480 area in the output: its top-left and its scale (a 4:3 area as large as
    /// fits, centred).</summary>
    public Vector2 LayoutOrigin { get; private set; }
    public float LayoutScale { get; private set; } = 1;

    /// <summary>Sizes the picture to the output and places the original screen's layout in it.</summary>
    private void Layout()
    {
        var output = Output;
        // The 3D picture is drawn on the picture's lines and stretched to the screen's (the field draws it on 224 of
        // the 240 lines), so the stage is that much shorter than the screen and the display stretches it.
        var stage = new Vector2I(output.X, Math.Max(1, (int)(output.Y / (_camera?.PictureStretch ?? 1f))));
        if (_screen.Size != output) _screen.Size = output;
        if (_view.Size != stage) _view.Size = stage;
        var size = new Vector2(output.X, output.Y);
        _backdrop.Size = size; _viewRect.Size = size; _fade.Size = size; _transitionFade.Size = size;
        LayoutScale = Math.Min(output.X / 640f, output.Y / 480f);
        LayoutOrigin = (size - new Vector2(640, 480) * LayoutScale) / 2;
        _world.Position = LayoutOrigin; _world.Scale = new Vector2(LayoutScale, LayoutScale);
        _hud.Position = LayoutOrigin; _hud.Scale = new Vector2(LayoutScale, LayoutScale);
        _windows.Position = LayoutOrigin; _windows.Scale = new Vector2(LayoutScale, LayoutScale);
    }

    /// <summary>The original screen's 640 by 480 area of the picture as an image (for the checks).</summary>
    public Image Picture()
    {
        var image = _screen.GetTexture().GetImage();
        var area = new Rect2I((Vector2I)LayoutOrigin.Round(), (Vector2I)(new Vector2(640, 480) * LayoutScale).Round());
        if (area.Position != Vector2I.Zero || area.Size != image.GetSize()) image = image.GetRegion(area);
        if (image.GetSize() != new Vector2I(640, 480)) image.Resize(640, 480, Image.Interpolation.Bilinear);
        return image;
    }

    /// <summary>The 3D picture's top-left in the output (it moves with the display offset) and its size.</summary>
    public Vector2 ViewOrigin => _field.Position;
    public Vector2 ViewSize => _viewRect.Size;

    /// <summary>Plugs in the room, actor, camera and (optional) sound nodes' seams. Call before <see cref="Load"/>.</summary>
    public void Attach(IFieldRoom room, IFieldActors actors, IFieldCamera camera, IFieldSound? sound)
    {
        _room = room; _actors = actors; _camera = camera; _sound = sound;
        // The camera knows how tall the 3D picture is drawn (and so how far the stage is shorter than the screen).
        Layout();
    }

    /// <summary>
    /// Compiles <paramref name="slot"/> and starts it on <paramref name="world"/>: a fresh overlay state, the leader as
    /// the table's entry 0, and the init script. <paramref name="art"/> draws the message window. A
    /// <paramref name="field"/> is loaded first, as a new game loads the prologue's field.
    /// </summary>
    public void Load(EventSlot slot, FieldWorld world, WindowArt art, int? field = null)
    {
        if (_room == null || _actors == null || _camera == null) throw new InvalidOperationException("Attach the room, actor and camera seams before loading a slot.");
        World = world; _art = art;
        Frames = 0; Fault = null; Battle = null;
        if (world.Actors.Count == 0) world.Actors.Add(world.Leader);
        // A new game loads the prologue's field with its slot, before the slot's init script runs (slot 70 opens on the
        // truck's exterior, field 252, and never enters it itself). The leader stays where it is.
        Guard(() => Start(slot, field));
    }

    /// <summary>The game goes on in <paramref name="slot"/> at <paramref name="field"/>, started afresh as a new game starts its prologue's (the frame count goes on).</summary>
    public void Enter(EventSlot slot, int field) => Guard(() =>
    {
        Left = false;
        try { Start(slot, field); }
        finally { SlotEntered?.Invoke(slot.Index); }
    });

    /// <summary>Loads <paramref name="field"/>, when given, with the leader where it is, and starts <paramref name="slot"/> on it.</summary>
    private void Start(EventSlot slot, int? field)
    {
        // The field's record actors are the new slot's: the slot that ran before has no say in this field.
        Slot = slot;
        if (field is int start)
        {
            LoadField(new FieldEntry(null, start, ActorCoordinate.Keep, ActorCoordinate.Keep, ActorCoordinate.Keep, ActorFacing.Keep), fresh: true);
            _roomInit = false;  // a slot taking over runs no init script (see InitIdle)
        }
        Begin(slot);
    }

    /// <summary>
    /// <paramref name="slot"/>'s programs take over: it is compiled, the overlay state starts afresh, held waits and
    /// step lists end, and entry 0 runs (the init script is the slot's restart handler and does not run here: <see cref="InitIdle"/>). The actor table, the room and the camera stay as they
    /// are (a field entry changes those).
    /// </summary>
    /// <remarks>
    /// The field runs the new slot again: a chapter-end request leaves the field (<see cref="RequestChapterSave"/>),
    /// which stops the old slot's script where it stands (slot 70 +0x173B goes on into the camp's scenes after
    /// Ashley's chapter end), but the slot that takes over afterwards runs with the field going.
    /// </remarks>
    private void Begin(EventSlot slot)
    {
        Left = false;
        Slot = slot;
        World.SlotLoaded();
        Script = EventCompiler.Compile(slot);
        World.Overlay = new FieldOverlay();
        var image = slot.Image;
        World.Overlay.SlotByte = address => image.Span[EventSlot.OffsetOf((ushort)address)];
        int p4 = slot.Pointers.Length > 4 ? slot.Pointers[4] : -1;
        _sound?.SetSlotEffectTable(p4 >= 0 ? image.Span.Slice(p4, Math.Min(256, slot.ValidLength - p4)) : ReadOnlySpan<byte>.Empty);
        // The communicator's program (System's Call) runs in the same event machine, as the game's swaps the program
        // pointer to it (0x80078D38): its programs follow the slot's.
        _callProgram = Script.Programs.Length;
        var call = _communicator ??= EventCompiler.Compile(GetNode<RetailContent>("/root/RetailContent").Communicator);
        Runtime = new FlowRuntime<FieldWorld, EventCommand>(World, [.. Script.Programs, .. call.Programs], this);
        var content = GetNodeOrNull<Wol.Games.Wild2.Runtime.RetailContent>("/root/RetailContent");
        Messages.Setup(_art, World, Runtime, AnchorPoint, content != null ? content.ItemIcon : null, content != null ? content.ToolIcon : null);
        _fieldStarted = false;
        _event = -1;
        World.EventRequests.Clear();
        _waits.Clear(); _stepRuns.Clear(); _systemScreen = null;
        _callSystemScreen = false; _callReturnEvent = -1;
        _initProgram = Script.Programs.Length - 1;
        PlaceRecordActors(); PlaceMarkerSprites();
        // The new slot's records have their own touch areas: the ones the leader stands in are marked as
        // entered, as when a room loads.
        SeedTouchAreas();
        StartField();
    }

    /// <summary>
    /// Whether the slot's init script (its P3 program) is not running: never started, done or cancelled. The init script
    /// is the slot's restart handler: the executable runs it only through its restart programs (table 0x800245F4, whose
    /// programs 0 and 1 begin with a call of 0xFFFE, the P3 program; started by the restart start 0x80078C54, which
    /// first clears flags 962, 963, 966, 967, 970, 975 and 979), never when a slot loads or a room is entered. Every
    /// prologue slot's init tests only those restart flags (slots 23, 24 and 25: the gem lesson on 967, an item used from
    /// the menu on 962, the fall on 966; slots 1, 2, 70 and 93 end at once). Read as the user's allowed last resort.
    /// </summary>
    private static EventScript? _communicator;
    private int _callProgram = -1, _callReturnEvent = -1;
    private bool _callSystemScreen;

    /// <summary>System's Call (the field menu's command): the communicator's program runs as the field's event until
    /// its opcode 0x28 ends the call (the module hangs up on the status bit it sets).</summary>
    public bool StartCall()
    {
        if (_callProgram < 0 || _event >= 0 && Runtime.Status(_event) is not (FlowStatus.Complete or FlowStatus.Cancelled)) return false;
        World.CallEnded = -1;
        bool started = false;
        Guard(() => { _event = _callProgram; started = Runtime.Start(_callProgram); Runtime.Drain(); });
        if (started) Communicator.Open();
        return started;
    }

    /// <summary>Opcode 0x16, <see cref="SystemScreen.Communicator"/>: runs the communicator program while the calling
    /// event script awaits <see cref="CloseSystemScreen"/>, then restores the event and resumes it on hang-up.</summary>
    public bool StartCallScreen()
    {
        if (_callProgram < 0) return false;
        World.CallEnded = -1;
        _callReturnEvent = _event;
        _callSystemScreen = true;
        bool started = false;
        // The screen is presented by a script the runtime is running, so the runtime is already pumping: the call
        // program is not drained here (the running drain takes it up), as draining again would re-enter it.
        Guard(() => { _event = _callProgram; started = Runtime.Start(_callProgram); });
        if (started) Communicator.Open();
        else { _callSystemScreen = false; _event = _callReturnEvent; _callReturnEvent = -1; }
        return started;
    }

    /// <summary>A call that has ended stops its program.</summary>
    private void CallFrame()
    {
        bool calling = _event == _callProgram && Runtime.Status(_event) is not (FlowStatus.Complete or FlowStatus.Cancelled or FlowStatus.Idle);
        if (calling) Communicator.Frame(Messages.PrintedThisFrame, World.ScreenLocation);
        else if (Communicator.Visible) Communicator.Close();
        if (_event == _callProgram && World.CallEnded >= 0)
        {
            if (Runtime.Status(_event) is not (FlowStatus.Complete or FlowStatus.Cancelled)) Runtime.Cancel(_event);
            World.CallEnded = -1;
            calling = false;
        }
        if (_callSystemScreen && !calling)
        {
            _callSystemScreen = false;
            _event = _callReturnEvent;
            _callReturnEvent = -1;
            if (Communicator.Visible) Communicator.Close();
            CloseSystemScreen();
        }
    }

    private bool InitIdle => Runtime.Status(_initProgram) is FlowStatus.Idle or FlowStatus.Complete or FlowStatus.Cancelled;

    /// <summary>Starts entry 0 once the init script has ended.</summary>
    private void StartField()
    {
        if (_fieldStarted || !InitIdle) return;
        _fieldStarted = true;
        if (Script.Programs.Length > 1) { _event = 0; Runtime.Start(0); Runtime.Drain(); }
    }

    /// <summary>
    /// The program of the field's running event: entry 0 once it starts, then each event started from
    /// <see cref="FieldWorld.EventRequests"/>; -1 before entry 0.
    /// </summary>
    private int _event = -1;

    /// <summary>The motion banks the last room entry loaded (a room without a bank keeps the previous room's).</summary>
    private ActorMotionBanks? _banks;

    /// <summary>
    /// Starts the first of <see cref="FieldWorld.EventRequests"/> once no event runs (the field's event is complete or
    /// cancelled), as the executable's event service does (<see cref="FieldWorld.RequestEvent"/>).
    /// </summary>
    private void StartRequestedEvent()
    {
        if (World.EventRequests.Count == 0 || _event >= 0 && Runtime.Status(_event) is not (FlowStatus.Complete or FlowStatus.Cancelled)) return;
        var (entry, flag, actor, record) = World.EventRequests.Dequeue();
        if (entry < 0 || entry >= Script.Programs.Length - 1)
            throw new InvalidOperationException($"STGEVT slot {Slot.Index}: event request for entry {entry}, which the slot does not have.");
        World.StartEvent(flag, actor, record);
        _event = entry;
        Runtime.Start(entry); Runtime.Drain();
    }

    /// <summary>The player talked to (or examined) the actor or object with record <paramref name="record"/>: its program starts.</summary>
    public bool Talk(int record) => StartRecord(record, EventTrigger.Talk);

    /// <summary>The leader walked into the area of record <paramref name="record"/>: its program starts.</summary>
    public bool Touch(int record) => StartRecord(record, EventTrigger.Touch);

    private bool StartRecord(int record, EventTrigger trigger)
    {
        if (record < 0 || record >= Slot.Records.Length || Slot.Records[record].Trigger != trigger) return false;
        bool started = false;
        Guard(() => { started = Runtime.Start(Slot.Records[record].Entry); Runtime.Drain(); });
        return started;
    }

    public override void _Process(double delta)
    {
        Layout();  // every display frame, so a resized window is followed while the field waits, pauses or a battle is up
        if (!Manual && Runtime != null && Fault == null && Battle == null) Frame();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (Runtime != null && Messages.Press(input)) GetViewport().SetInputAsHandled();
    }

    /// <summary>One 60 Hz frame of the field (see the remarks).</summary>
    public void Frame()
    {
        if (Fault != null || Battle != null || Runtime == null) return;
        // The Save screen's play time counts the field's frames (whether retail counts battle time is not established).
        World.PlayFrames++;
        if (Left) { Frames++; return; }
        Guard(() =>
        {
            Frames++;
            Messages.Frame();
            if (Frames % 2 == 0)
            {
                ResolveWaits();
                Runtime.AdvanceTick();
                // The retail's script context holds the running actor only while an actor's program runs: it takes
                // the actor's table index when the program starts and -1 again when it ends.
                if (_event >= 0 && Runtime.Status(_event) is FlowStatus.Complete or FlowStatus.Cancelled) World.RunningActor = -1;
                StartField();
                World.HandlerPhase = (int)(Runtime.Tick & 1);
                World.Camera.Point14.Set(World.Camera.FocusApplied.X >> 8, World.Camera.FocusApplied.Y >> 8, World.Camera.FocusApplied.Z >> 8);
                World.Overlay.RunTasks(World, Slot);
                // The step lists move their actors after the tasks and object handlers have run, so a handler sees
                // where its actor stood before this tick's step. Slot 70's truck needs it: its camera handler puts the
                // focus 8 units (one step) ahead of the truck and its wheel handler takes the truck at x 2304 for x 384,
                // the place its step list wraps it to in the same tick, so the truck, its wheels and the camera all
                // stand at the wrap together and the truck never leaves the picture, as the footage shows (longplay
                // 189.9 and 197.9 s). A list that ends this tick still ends before the next tick's waits are resolved.
                StepActors();
                SkyFrame();
                RainFrame();
                PillarFrame();
                RadarFrame();
                foreach (var draw in World.Overlay.Draws) if (draw is TaskClutEdit clut) EditClut(clut.Edit);
                CallFrame();
                StartRequestedEvent();
                FollowLeader();
                TransitionFrame();
                UpdateSolids();
                ControlFrame();
                GemFrame();
                SparkleFrame();
                ToolFrame();
                EncounterFrame();
                // The "!" stays up once its battle has begun, until the battle takes the screen (footage 528.9 s).
                var encounter = Battle?.Random ?? World.Encounters.Pending;
                Sign.Frame(Battle?.Random is { } active ? active.Sign : World.Encounters.Sign,
                    _camera.Project(World.Leader.Position.X, World.Leader.Position.Y, World.Leader.Position.Z),
                    encounter is { Group: not 1 });
                Gem.Frame(HasControl, Sign.Sign != EncounterSign.None);
                CompassFrame();
                ScreenFrame();
                ShowObjects();
                RefreshLeaderSprite();
                _actors.Frame(World);  // the actors' pictures and their clocks, the game frame
            }
            _camera.Frame(World.Camera);
            _room.Frame();  // the room's video memory and the depth pass's camera, after the camera has moved
            _actors.Place(_camera);  // the sprites where the camera's picture puts them, every frame
            _backdrops.QueueRedraw();
            _fieldDraws.QueueRedraw();
            _draws.QueueRedraw();
            Framed?.Invoke();
        });
    }

    private void Guard(Action step)
    {
        try
        {
            step();
            // A fall's restart (LoadField): the init script runs once the running step is over.
            // (Deferred while the init script itself still runs: slot 23's entry 8, which its init calls, enters field 13
            // and goes on there.)
            if (_roomInit && _handOver == null && InitIdle)
            {
                _roomInit = false;
                Runtime.Start(_initProgram); Runtime.Drain();
            }
            // Opcode 0x0D named another slot: once the running step is over, that slot's programs take over.
            while (_handOver is int next)
            {
                _handOver = null;
                // The slot has taken over even when its first run faults.
                try { Begin(EventSlot.Read(new RetailInstallation(GetNode<RetailContent>("/root/RetailContent").GlobalRoot), next)); }
                finally { SlotEntered?.Invoke(next); }
            }
        }
        catch (Exception error)
        {
            Fault = error;
            GD.PrintErr($"FIELD_FAULT: slot {Slot?.Index} frame {Frames}: {error}");
        }
    }

    /// <summary>The 320 by 240 screen point a message window grows from: its anchor actor's, else the window's centre.</summary>
    private Vector2 AnchorPoint(MessagePlacement placement)
    {
        FieldActor? actor = placement.Anchor switch
        {
            MessageAnchorKind.Actor => World.Actor(placement.Actor),
            MessageAnchorKind.Self => World.RunningActor >= 0 && World.RunningActor < World.Actors.Count ? World.Actors[World.RunningActor] : null,
            _ => null,
        };
        if (actor != null && _camera.Project(actor.Position.X + (placement.OffsetX << 8), actor.Position.Y + (placement.OffsetY << 8),
                actor.Position.Z + (placement.OffsetZ << 8)) is { } point)
            return point;
        var window = placement.Rectangle is { } r ? new Rect2(r.X, r.Y, r.Width, r.Height) : new Rect2(MessageWindow.DefaultWindow.Position, MessageWindow.DefaultWindow.Size);
        return window.GetCenter();
    }

    // ---- presentation ------------------------------------------------------------------------------------------------

    public void Present(in PresentationReceipt receipt, in EventCommand command)
    {
        command.Execute(this, World, receipt);
        if (receipt.Awaited && !command.OwnsCompletion) Runtime.Complete(receipt);
    }

    public void Cancel(in PresentationReceipt receipt)
    {
        Messages.Cancel(receipt);
        var cancelled = receipt;
        _waits.RemoveAll(wait => wait.Receipt.Equals(cancelled));
        if (_systemScreen is { } open && open.Equals(cancelled)) _systemScreen = null;
    }

    public void ShowMessage(PresentationReceipt receipt, FieldMessage message) => Messages.Show(receipt, message);

    public void CloseMessage(PresentationReceipt receipt) => Messages.Close(receipt);

    // ---- scene -------------------------------------------------------------------------------------------------------

    private PresentationReceipt? _systemScreen;

    /// <summary>
    /// Opcode 0x0D. A field number loads that field's room (<see cref="IFieldRoom.Enter"/>): every actor but the leader
    /// leaves, the room's models become <see cref="FieldWorld.RoomModels"/> and the actors resolve motions in the new
    /// room's banks and the leading character's record, and the sound entries load again when the game's room bits say
    /// so (<see cref="IFieldSound.EnterRoom"/>). The leader is placed at the entry's position (a remembered axis
    /// takes the last entry's, which then remembers 0) and facing. A slot number other than the running one hands the
    /// field over to that slot once the running step is over (see <see cref="Begin"/>); a new field of the running slot
    /// runs no init script unless it restarts the room after a fall (<paramref name="fellOut"/>). When and how the screen changes
    /// around it is the field transition's (FieldHost.Transition.cs).
    /// </summary>
    /// <param name="fellOut">The room restarts after a fall (<see cref="FallOutFrame"/>): the restart start with flag 966
    /// (<see cref="FieldWorld.StartWithFlag"/>) and the init script (the executable's restart program 1, 0x800566EC:
    /// slot 23's init drops Ashley into field 13 when field 12 restarts with 966). Any other entry runs no init script
    /// (<see cref="InitIdle"/>), so 966 stays set until the next restart clears it, as in the executable.</param>
    private void LoadField(in FieldEntry entry, bool fresh = false, bool fellOut = false)
    {
        _room.Enter(entry);
        if (entry.Field is int field && _room.Room is { } room)
        {
            World.Variables[FieldWorld.FieldVariable] = field;
            World.Actors.Clear();
            World.Actors.Add(World.Leader);
            _stepRuns.Clear();
            World.Shot.State = 0; World.Shot.Frames = 0;
            World.FieldBlock78Word00 = 0; World.FieldBlock78Word04 = 0; World.FieldBlock78Word06 = 0;
            World.RoomModels = room.Models;
            int character = World.PartyLeaders[World.Scenario];
            _shownLeader = character;
            var record = GetNode<RetailContent>("/root/RetailContent").Character(Math.Clamp(character, 0, CharacterRecord.Count - 1));
            if (_room.LiveVram is { } liveVram)
                for (int i = 0; i < record.Palettes.Length; i++) liveVram[i, CharacterRecord.PaletteRow] = record.Palettes[i];
            _banks = new ActorMotionBanks(room, record, _banks, _room.LiveVram);
            _actors.EnterRoom(_banks, World.Leader, fresh);
            // The game's field.enter handler (0x80076B9C) sets the main loop's room bits (0x800F5F5A): 0x04 for a change
            // that keeps the running slot, which leaves the sound alone (the music plays on across the room), and 0x0E for
            // one that hands over to another slot, whose bit 0x08 has the loop load both sound entries again (the music
            // stops; the new slot's script plays its music). A field load (a new game, a fall's restart) loads them again.
            bool reloadSound = fresh || fellOut || entry.Slot is not null;
            _sound?.EnterRoom(new SoundSets(World.MusicBank, World.EffectBank, MusicKept: false, EffectsKept: false), reloadSound);
            // A new room is seen from the field's default angles, the cam_set_angles default (pitch 512, yaw 0, the
            // default distance 512): the camp's angles stay in force into the Withered Ruins otherwise, whose footage
            // looks straight up the entrance at exactly these (FieldCameraRig's fit). Scripts set their own after. The ruins'
            // other rooms on the footage's route (fields 10, 11, 12, 16, 30, 31) match the footage from these angles too.
            // The world map (field 0) is seen from pitch 384: the executable's camera set-up (0x80039B5C and
            // 0x80039D3C, read as the user's allowed last resort) stores 0x180 for the pitch and the distance when the
            // world map runs, where a room takes the pitch from its header; the distance counts WorldDistanceScale.
            if (field == WorldField)
            {
                World.Camera.SetAngles(WorldCameraAngle, 0, WorldCameraAngle, 0);
                _camera.UseProjection(256, 168, WorldDistanceScale,
                    WorldCameraAngle * WorldDistanceScale + SkyReach * (float)Math.Cos(WorldCameraAngle * Math.Tau / 4096));
            }
            else { World.Camera.SetAngles(512, 0, FieldCamera.DefaultDistanceRequest, 0); _camera.UseProjection(512, 120); }
            Movement.Stop();
            EnterEncounterRoom();
        }
        int Axis(ActorCoordinate axis, ref int remembered, int current)
        {
            switch (axis.Kind)
            {
                case ActorCoordinateKind.Value: remembered = axis.Value << 8; return remembered;
                case ActorCoordinateKind.Remembered: int value = remembered; remembered = 0; return value;
                default: return current;
            }
        }
        var leader = World.Leader.Position;
        int x = _entered.X, y = _entered.Y, z = _entered.Z;
        leader.Set(Axis(entry.X, ref x, leader.X), Axis(entry.Y, ref y, leader.Y), Axis(entry.Z, ref z, leader.Z));
        _entered.Set(x, y, z);
        if (entry.Facing.Kind != ActorFacingKind.Keep) World.Leader.Facing = entry.Facing;
        if (entry.Field != null && _room.Room?.Collision is { } collision)
        {
            // The first frame in a room settles the leader on the ground under it (the executable's field code does so
            // once after each load, read as the user's allowed last resort).
            if (collision.Ground(leader.X >> 8, leader.Y >> 8, leader.Z >> 8, RoomCollision.MoveReach) is int ground) leader.Set(leader.X, ground << 8, leader.Z);
            _roomEntry = (leader.X, leader.Y, leader.Z);
            _roomFacing = World.Leader.Facing;
            World.LeaderState.ClearAir(); World.LeaderState.ClearOops();
        }
        // A new field's camera looks at the entry point: the rig's fit to the footage of Lilka's house found its focus
        // exactly at the point slot 1's 0x0D enters field 51 at, and slot 70's truck interior (field 249) only sets the
        // angles after its entry.
        if (entry.Field != null) World.Camera.Focus(leader.X, leader.Y, leader.Z, 0);
        FollowLeader();
        if (entry.Slot is int slot && slot != Slot.Index) _handOver = slot;
        else if (entry.Field != null)
        {
            PlaceRecordActors(); PlaceMarkerSprites();
            // The room's init may have placed the leader in a touch area: it is marked as entered, so that
            // it fires only once the leader has walked out of it and in again.
            SeedTouchAreas();
            // A fall's restart: the restart start with flag 966, then its program 1, which calls the init script.
            if (fellOut) { World.StartWithFlag(FieldWorld.FellOutFlag); _roomInit = true; }
        }
    }

    /// <summary>The world map's field, and the pitch and distance its camera starts from.</summary>
    public const int WorldField = 0, WorldCameraAngle = 384;

    /// <summary>
    /// What the world map camera's distances count for: the map's world scale 4.0 where a room's is 3.0 (0x80039B14 with
    /// 0x4000 against 0x3000), 3/4. The rig's rooms were fitted to footage with their distances as is; rendering the
    /// map's first frame under pitches 128–448 and distances 128–448 against the footage (longplay ~50:45, Brad by the
    /// two posts) ranks distances 272–288 first, 384 · 3 / 4 = 288. The camera sees as deep as the point 768 units ahead
    /// its sky is hung from (SkyFrame): the footage's terrain ends at the sky.
    /// </summary>
    public const float WorldDistanceScale = 0.75f;

    /// <summary>The room follows the leader (the world map's terrain, <see cref="IFieldRoom.Follow"/>).</summary>
    private void FollowLeader() => _room.Follow(World.Leader.Position.X >> 8, World.Leader.Position.Z >> 8, flag => World.Flags[flag] != 0);

    public void SetTileAnimation(in TileAnimation animation) => _room.SetTileAnimation(animation);
    public void EditClut(in ClutEdit edit)
    {
        _room.EditClut(edit);
        _actors.InvalidateTextures();
    }
    public int GroundHeight(int x, int y, int z, int mode) => _room.GroundHeight(x, y, z, mode);

    public void OpenSystemScreen(in SystemScreen screen, in PresentationReceipt receipt)
    {
        _systemScreen = receipt;
        SystemScreenOpened?.Invoke(screen);
    }

    /// <summary>The game screen <see cref="SystemScreenOpened"/> announced has closed: the field resumes.</summary>
    public void CloseSystemScreen()
    {
        if (_systemScreen is not { } receipt) return;
        _systemScreen = null;
        Runtime.Complete(receipt);
    }

    /// <summary>
    /// The chapter-end request (opcode 0x16 screen 9, 0x27 with 9999). The handler continues next frame, but the game then
    /// leaves the field for the request's screen, so nothing of the field runs after it (<see cref="Left"/>) until
    /// <see cref="Enter"/>: slot 70 +0x173B would otherwise go on into the camp's scenes after Ashley's chapter end.
    /// </summary>
    public void RequestChapterSave()
    {
        Left = true;
        ChapterSaveRequested?.Invoke();
    }

    /// <summary>The game has left the field (<see cref="RequestChapterSave"/>): its frames do nothing until <see cref="Enter"/>.</summary>
    public bool Left { get; private set; }
    public void RequestGameMode(int mode) => GameModeRequested?.Invoke(mode);
    public void SwitchScenario(int scenario) => ScenarioSwitched?.Invoke(scenario);

    // ---- sound -------------------------------------------------------------------------------------------------------
    // Without a sound node the commands have nothing to drive: sounds and music are not played, loads are ready at once
    // and no sequence runs.

    public void PlaySound(int sound, int options) => _sound?.PlaySound(sound, options);
    public void ControlMusic(int command) => _sound?.ControlMusic(command);

    public void LoadSoundSets(in SoundSets sets, in PresentationReceipt receipt)
    {
        _sound?.Load(sets);
        Wait(receipt, WaitKind.SoundLoad);
    }

    public void WaitForSoundSequence(in PresentationReceipt receipt) => Wait(receipt, WaitKind.SoundSequence);
}
