// SPDX-License-Identifier: AGPL-3.0-only
using System;
using Godot;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// System's Screensaver (Yes): SYS/SCR.BIN's first 0x18000-byte module (the game loads module n − 1 for setting n to the
/// address at 0x800F5DA0, 0x80030F58, starts it at 0x80179F3C, 0x8002AF30, and runs it at 0x8017A02C each frame,
/// 0x8002C074), read as the user's allowed last resort and written here independently: a run of 120 dominoes laid along
/// a wandering path and toppling one after another, the camera circling the falling one.
/// </summary>
/// <remarks>
/// <para><b>Dominoes</b> (records of 0x1C bytes at 0x8017B020: colour, position, tilt, heading). A domino is a box 64
/// wide, 96 high and 24 deep standing on its front bottom edge (corners 0x8017AF10), its six faces lit by their normals.
/// Each is laid 80 units on from the last in the path's heading, 2 lower; the heading turns by a rate redrawn every 25
/// dominoes as ±(40 + random % 40) 4096ths (0x80179A00). Its colour is the path's colour then, which steps by 8 a
/// channel towards a target redrawn (each channel 0 or 128, not all 0) whenever reached.</para>
/// <para><b>Start</b> (0x80179810): dominoes 1–90 are laid from the first; 91–119 wait far off, the last of them already
/// fallen, which starts the first.</para>
/// <para><b>Toppling</b> (0x8017A134): of the four dominoes from the falling one on, one tilted between −0x19F and
/// −0x315 tilts on by 0x12 a frame; any other tilts by 0x2A once the one before it is past −0x19F. When the falling
/// one is past −0x315 the next falls, and the domino 90 places on is laid anew at the path's end.</para>
/// <para><b>Camera</b> (0x8017A6F8): it looks at the falling domino eased towards the next over 9 frames, from 512 away
/// at a yaw that turns 8 a frame, 200 above it and lower still while the yaw's cosine is under 0.125 (by 300 × (cos −
/// 0.125)); the projection distance is 256 (0x8017A0D4).</para>
/// <para><b>The other modules.</b> SCR.BIN holds five more (each a 0x4000-byte program six times over): drifting item
/// icons (modules 1, 3 and 4), the same over all the items (5) and a cube (2), with words "Screensaver 2" to "6" among the
/// menu's. None is reachable: the menu offers only No and Yes (MENU.OVR 0x80189C1C: two words), and only module 0 has
/// code at the entries the game calls; modules 1–5 link their own entries elsewhere. They are left out.</para>
/// </remarks>
public partial class ScreensaverView : SubViewportContainer
{
    public const int Dominoes = 120, Width = 64, Height = 96, Depth = 24, Step = 80, LayAhead = 90, TurnEvery = 25;
    public const int Tipping = -0x19F, Fallen = -0x315, Push = 0x2A, Fall = 0x12;

    private struct Domino { public Vector3I At; public int Tilt, Heading; public Color Colour; }

    private readonly Domino[] _dominoes = new Domino[Dominoes];
    private readonly MeshInstance3D[] _shown = new MeshInstance3D[Dominoes];
    private readonly Random _random = new();
    private SubViewport _view = null!;
    private Camera3D _camera = null!;
    private int _falling, _ease, _heading, _turn, _turnLeft, _cameraYaw;
    private Vector3I _end;
    private int[] _colour = [128, 128, 128], _target = [0, 0, 0];

    /// <summary>Running now.</summary>
    public bool Running { get; private set; }

    public override void _Ready()
    {
        Stretch = true;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Visible = false;
        _view = new SubViewport { OwnWorld3D = true, TransparentBg = false };
        AddChild(_view);
        _view.AddChild(new WorldEnvironment { Environment = new Godot.Environment
            { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Color,
              AmbientLightColor = new Color(0.4f, 0.4f, 0.4f) } });
        _view.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45, 30, 0), LightEnergy = 0.9f });
        // The projection distance 256 on the 240-line screen.
        _camera = new Camera3D { Fov = Mathf.RadToDeg(2 * MathF.Atan(120f / 256f)), Far = 20000 };
        _view.AddChild(_camera);
        // A box standing on its front bottom edge: x −32..32, y 0..96 up, z 0..24 back (the game's z −24..0).
        var box = new BoxMesh { Size = new Vector3(Width, Height, Depth) };
        for (int i = 0; i < Dominoes; i++)
        {
            var pivot = new MeshInstance3D { Mesh = box, Position = new Vector3(0, Height / 2f, Depth / 2f) };
            _shown[i] = new MeshInstance3D();
            _shown[i].AddChild(pivot);
            _view.AddChild(_shown[i]);
        }
    }

    /// <summary>Starts the saver afresh (0x80179810).</summary>
    public void Start()
    {
        _falling = 0; _ease = 0; _heading = 0; _cameraYaw = 0; _turnLeft = TurnEvery; _end = Vector3I.Zero;
        _colour = [128, 128, 128]; _target = [0, 0, 0];
        NewTurn();
        NextTarget();
        _dominoes[0] = new Domino { Colour = Colour() };
        // Dominoes 1–90 are laid; the rest wait far off (z 0x7FFF, 0x80179C64), the last of them already fallen
        // (tilt −0x1000, 0x80179FB4) so that the first has one to fall from.
        for (int i = 1; i <= LayAhead; i++) Lay(i);
        for (int i = LayAhead + 1; i < Dominoes; i++) _dominoes[i] = new Domino { At = new Vector3I(0, 0, 0x7FFF) };
        _dominoes[Dominoes - 1].Tilt = -0x1000;
        Running = true;
        Visible = true;
    }

    public void Stop() { Running = false; Visible = false; }

    private void NewTurn()
    {
        _turn = 40 + _random.Next() % 40;
        if ((_random.Next() & 1) != 0) _turn = -_turn;
    }

    private void NextTarget()
    {
        do { for (int c = 0; c < 3; c++) _target[c] = (_random.Next() & 1) != 0 ? 128 : 0; }
        while (_target[0] == 0 && _target[1] == 0 && _target[2] == 0);
    }

    private Color Colour() => new(_colour[0] / 128f, _colour[1] / 128f, _colour[2] / 128f);

    /// <summary>Lays domino <paramref name="i"/> after the one before it in the ring.</summary>
    private void Lay(int i)
    {
        var before = _dominoes[(i + Dominoes - 1) % Dominoes];
        _heading += _turn;
        double angle = _heading * Math.Tau / 4096;
        var at = before.At + new Vector3I((int)(Math.Sin(angle) * Step), 2, (int)(Math.Cos(angle) * Step));
        if (--_turnLeft == 0) { _turnLeft = TurnEvery; NewTurn(); }
        _dominoes[i] = new Domino { At = at, Tilt = 0, Heading = _heading, Colour = Colour() };
        for (int c = 0; c < 3; c++) if (_colour[c] != _target[c]) _colour[c] += _colour[c] < _target[c] ? 8 : -8;
        if (_colour[0] == _target[0] && _colour[1] == _target[1] && _colour[2] == _target[2]) NextTarget();
    }

    /// <summary>One game frame.</summary>
    public void Frame()
    {
        if (!Running) return;
        // The whole window, whatever its size (the 3D picture is drawn at the window's own resolution).
        if (Size != GetViewportRect().Size) { Position = Vector2.Zero; Size = GetViewportRect().Size; }
        for (int j = _falling; j < _falling + 4; j++)
        {
            int k = j % Dominoes;
            ref var domino = ref _dominoes[k];
            if (domino.Tilt >= Fallen && domino.Tilt < Tipping) domino.Tilt -= Fall;
            else if (_dominoes[(k + Dominoes - 1) % Dominoes].Tilt < Tipping) domino.Tilt -= Push;
        }
        _ease = Math.Min(_ease + 1, 8);
        if (_dominoes[_falling].Tilt < Fallen)
        {
            _falling = (_falling + 1) % Dominoes;
            _ease = 0;
            Lay((_falling + LayAhead) % Dominoes);
        }
        Place();
    }

    private static Vector3 Godot3(Vector3 game) => new(game.X, -game.Y, -game.Z);

    private void Place()
    {
        for (int i = 0; i < Dominoes; i++)
        {
            var domino = _dominoes[i];
            var basis = new Basis(Vector3.Up, -domino.Heading * MathF.Tau / 4096) * new Basis(Vector3.Right, domino.Tilt * MathF.Tau / 4096);
            _shown[i].Transform = new Transform3D(basis, Godot3(domino.At));
            var pivot = (MeshInstance3D)_shown[i].GetChild(0);
            if (pivot.MaterialOverride is not StandardMaterial3D material) pivot.MaterialOverride = material = new StandardMaterial3D();
            material.AlbedoColor = domino.Colour;
        }
        var from = _dominoes[_falling].At;
        var to = _dominoes[(_falling + 1) % Dominoes].At;
        var target = new Vector3((from.X * (9 - _ease) + to.X * _ease) / 9f, (from.Y * (9 - _ease) + to.Y * _ease) / 9f, (from.Z * (9 - _ease) + to.Z * _ease) / 9f);
        _cameraYaw = (_cameraYaw + 8) & 0xFFF;
        float yaw = _cameraYaw * MathF.Tau / 4096, cos = MathF.Cos(yaw);
        float height = -200 + (cos * 4096 - 512 <= 0 ? 300 * (cos * 4096 - 512) / 4096 : 0);
        var eye = target + new Vector3(MathF.Sin(yaw) * 512, height, cos * 512);
        _camera.LookAtFromPosition(Godot3(eye), Godot3(target), Vector3.Up);
    }
}
