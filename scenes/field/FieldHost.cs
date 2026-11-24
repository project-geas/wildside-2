// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Events;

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
    private SubViewport _screen = null!, _view = null!;
    private Node2D _field = null!, _actorLayer = null!, _draws = null!;
    private ColorRect _fade = null!;
    private TextureRect _capture = null!;
    private IFieldRoom _room = null!;
    private IFieldActors _actors = null!;
    private IFieldCamera _camera = null!;
    private IFieldSound? _sound;
    private int _initProgram;
    private bool _fieldStarted;

    /// <summary>The 3D field view: the room and camera nodes are added here.</summary>
    public SubViewport Stage => _view;
    /// <summary>
    /// The actors' layer: field actors are 2D sprites (ActorSprite), drawn over the room at their projected foot points on
    /// the 320 by 240 grid (the layer is drawn at twice its size), shifted by the display offset and multiplied by the
    /// field tint together with the room.
    /// </summary>
    public Node2D ActorLayer => _actorLayer;
    /// <summary>The composed 640 by 480 screen.</summary>
    public SubViewport Screen => _screen;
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

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 });
        _screen = new SubViewport { Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_screen);
        var frame = new AspectRatioContainer { Ratio = 4f / 3f, StretchMode = AspectRatioContainer.StretchModeEnum.Fit, AnchorRight = 1, AnchorBottom = 1 };
        AddChild(frame);
        frame.AddChild(new TextureRect
        {
            Texture = _screen.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Linear,
        });
        _screen.AddChild(new ColorRect { Color = Colors.Black, Size = new Vector2(640, 480) });
        _view = new SubViewport { Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, OwnWorld3D = true };
        _screen.AddChild(_view);
        _field = new Node2D();
        _screen.AddChild(_field);
        _field.AddChild(new TextureRect { Texture = _view.GetTexture(), Size = new Vector2(640, 480) });
        _actorLayer = new Node2D { Scale = new Vector2(2, 2), TextureFilter = TextureFilterEnum.Nearest };
        _field.AddChild(_actorLayer);
        _draws = new TaskDrawLayer(this);
        _screen.AddChild(_draws);
        _fade = new ColorRect { Size = new Vector2(640, 480), Visible = false, Material = new CanvasItemMaterial() };
        _screen.AddChild(_fade);
        _capture = new TextureRect { Visible = false, TextureFilter = TextureFilterEnum.Nearest };
        _screen.AddChild(_capture);
        Messages = new MessageWindow();
        _screen.AddChild(Messages);
    }

    /// <summary>Plugs in the room, actor, camera and (optional) sound nodes' seams. Call before <see cref="Load"/>.</summary>
    public void Attach(IFieldRoom room, IFieldActors actors, IFieldCamera camera, IFieldSound? sound)
    {
        _room = room; _actors = actors; _camera = camera; _sound = sound;
    }

    /// <summary>
    /// Compiles <paramref name="slot"/> and starts it on <paramref name="world"/>: a fresh overlay state, the leader as
    /// the table's entry 0, and the init script. <paramref name="art"/> draws the message window.
    /// </summary>
    public void Load(EventSlot slot, FieldWorld world, WindowArt art)
    {
        if (_room == null || _actors == null || _camera == null) throw new InvalidOperationException("Attach the room, actor and camera seams before loading a slot.");
        Slot = slot; World = world;
        Script = EventCompiler.Compile(slot);
        world.Overlay = new FieldOverlay();
        if (world.Actors.Count == 0) world.Actors.Add(world.Leader);
        Runtime = new FlowRuntime<FieldWorld, EventCommand>(world, Script.Programs, this);
        Messages.Setup(art, world, Runtime, AnchorPoint);
        Frames = 0; Fault = null; _fieldStarted = false;
        _waits.Clear(); _stepRuns.Clear();
        _initProgram = Script.Programs.Length - 1;
        Guard(() => { Runtime.Start(_initProgram); Runtime.Drain(); StartField(); });
    }

    /// <summary>Starts entry 0 once the init script has ended.</summary>
    private void StartField()
    {
        if (_fieldStarted || Runtime.Status(_initProgram) is not (FlowStatus.Complete or FlowStatus.Cancelled)) return;
        _fieldStarted = true;
        if (Script.Programs.Length > 1) { Runtime.Start(0); Runtime.Drain(); }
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
        if (!Manual && Runtime != null && Fault == null) Frame();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (Runtime != null && Messages.Press(input)) GetViewport().SetInputAsHandled();
    }

    /// <summary>One 60 Hz frame of the field (see the remarks).</summary>
    public void Frame()
    {
        if (Fault != null) return;
        Guard(() =>
        {
            Frames++;
            Messages.Frame();
            if (Frames % 2 == 0)
            {
                StepActors();
                ResolveWaits();
                Runtime.AdvanceTick();
                StartField();
                World.HandlerPhase = (int)(Runtime.Tick & 1);
                World.Overlay.RunTasks(World, Slot);
                ScreenFrame();
                _actors.Frame(World, _camera);
            }
            _camera.Frame(World.Camera);
            _draws.QueueRedraw();
        });
    }

    private void Guard(Action step)
    {
        try { step(); }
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

    public void EnterField(in FieldEntry entry) => _room.Enter(entry);
    public void ChangeRoom(in RoomChange change) => _room.Change(change);
    public void SetTileAnimation(in TileAnimation animation) => _room.SetTileAnimation(animation);
    public void UseMarker(in FieldMarker marker) => _room.UseMarker(marker);
    public void EditClut(in ClutEdit edit) => _room.EditClut(edit);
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

    public void RequestChapterSave() => ChapterSaveRequested?.Invoke();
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
