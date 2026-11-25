// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Runtime.Field;

namespace Wol.Games.Wild2.Scenes.Battle;

/// <summary>
/// The battle's picture as far as it is built: the battle stage, the party and the formation's enemies standing in it,
/// each playing its first motion, seen from the camera that best matches the footage's first battle. There are no rules,
/// menus or camera moves yet.
/// </summary>
/// <remarks>
/// <para><b>Camera and places.</b> Stage 60 matches the footage (longplay 536.5 s) from pitch 128, yaw 1536 and distance
/// 2000 about (0, 0, 0) (<see cref="BattleStage"/>); its Kobold stands on the floor at (−30, 0, −290) and Ashley at
/// (80, 0, 500), facing each other (enemies yaw 0, the party yaw 2048, chosen against the footage). Further enemies stand
/// <see cref="EnemySpacing"/> apart along x: the formations' arrangement byte is not established.</para>
/// <para><b>Motion.</b> Each unit loops its first motion (part 1) one key a 30 Hz game frame: Ashley's 31 keys then loop
/// in about a second, the period the footage shows for her (547.9–548.9 s). Neither the key timing nor that part 1 is the
/// standing motion is established.</para>
/// </remarks>
public partial class BattleScreen : Control
{
    public const int Pitch = 128, Yaw = 1536, Distance = 2000, EnemySpacing = 250;
    public static readonly (int X, int Z) EnemyPlace = (-30, -290), PartyPlace = (80, 500);
    public const int EnemyYaw = 0, PartyYaw = 2048, MotionPart = 1;
    public const double KeyRate = 30;

    private SubViewport _screen = null!;
    private FieldRoomView _view = null!;
    private readonly List<(BattleUnit Unit, BattleMotion Motion, int X, int Z, int Yaw)> _units = new();
    private BattleStage _stage = null!;
    private int _key;
    private double _time;

    /// <summary>The stage shown.</summary>
    public int StageIndex => _stage.Index;
    /// <summary>The units shown, the party first.</summary>
    public int UnitCount => _units.Count;
    /// <summary>The battle's picture, 640 by 480.</summary>
    public Texture2D Picture => _screen.GetTexture();
    /// <summary>The key the units show now (counted from the battle's start).</summary>
    public int Key => _key;

    /// <summary>Shows a battle on stage <paramref name="stage"/> between <paramref name="party"/> (battle unit ids) and
    /// <paramref name="enemies"/>.</summary>
    public void Begin(RetailContent content, int stage, IReadOnlyList<int> party, IReadOnlyList<int> enemies)
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1 });
        _screen = new SubViewport { Size = new Vector2I(640, 480), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(_screen);
        var frame = new AspectRatioContainer { Ratio = 4f / 3f, StretchMode = AspectRatioContainer.StretchModeEnum.Fit, AnchorRight = 1, AnchorBottom = 1 };
        AddChild(frame);
        frame.AddChild(new TextureRect
        {
            Texture = _screen.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Linear,
        });
        _view = new FieldRoomView();
        _screen.AddChild(_view);
        var camera = new FieldCameraRig();
        _screen.AddChild(camera);
        camera.Current = true;
        camera.Place(0, 0, 0, Pitch, Yaw, Distance);

        _stage = BattleStage.Decode(content.Battle, stage);
        var vram = _stage.Vram();
        int slot = 0;
        void Add(int id, int x, int z, int yaw)
        {
            var unit = BattleUnit.Decode(content.Battle, id).OwnArtOnly().InSlot(slot++);
            foreach (var (ux, uy, width, height, pixels) in unit.Uploads) vram.Upload(ux, uy, width, height, pixels);
            _units.Add((unit, BattleMotion.Decode(content.Battle.Part(BattleUnit.Entry(id), MotionPart)), x, z, yaw));
        }
        for (int i = 0; i < party.Count; i++) Add(party[i], PartyPlace.X + EnemySpacing * i, PartyPlace.Z, PartyYaw);
        for (int i = 0; i < enemies.Count; i++) Add(enemies[i], EnemyPlace.X + EnemySpacing * i, EnemyPlace.Z, EnemyYaw);
        _view.Show(vram, _stage.Vertices, _stage.Primitives);
        Pose();
    }

    public override void _Process(double delta)
    {
        if (_units.Count == 0) return;
        bool stepped = false;
        for (_time += delta; _time >= 1 / KeyRate; _time -= 1 / KeyRate) { _key++; stepped = true; }
        if (stepped) Pose();
    }

    /// <summary>The stage and every unit at the current key.</summary>
    private void Pose()
    {
        var vertices = new List<RoomVertex>(_stage.Vertices);
        var primitives = new List<RoomPrimitive>(_stage.Primitives);
        foreach (var (unit, motion, x, z, yaw) in _units)
            motion.Pose(unit, x, 0, z, yaw, vertices, primitives, BattleMotion.BattleScale, _key % motion.Keys);
        _view.Redraw(vertices, primitives);
    }
}
