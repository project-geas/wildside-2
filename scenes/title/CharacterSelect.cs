// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Scenes.Title;

/// <summary>
/// CHARACTER SELECT, which follows New Game's opening movie: the remaining characters' cards (<see cref="CharacterSelectArt"/>)
/// stand on a turning ring over the background on the PlayStation's 320 by 240 screen (drawn twice its size). The card
/// in front is the choice, at full brightness; the others stand behind it to the left and right at half brightness.
/// Left and Right turn the ring a step, bringing the card on that side to the front; Cross chooses the front card: the
/// others swing away, it comes towards the viewer and the screen fades to black, then <see cref="Chosen"/> reports the
/// choice's <see cref="PrologueStart"/>.
/// </summary>
/// <remarks>
/// <para>Measured on retail footage (the 60 fps cut of the longplay, 1028 by 720, at 3.225 picture pixels a screen
/// pixel and 3 a line): the background sits on lines 8 to 231 (it fills the capture's width); every card is drawn 110
/// by 171 (its 160 lines stretched); the front card's left edge is at x 105, top on line 46; the cards behind are 73
/// pixels to either side of the centre with their tops on line 59, at half brightness. A step of the ring takes 12
/// frames, and a card halfway (8 of 12 frames, 40 degrees from the front) sits where a ring turning at an even rate
/// puts it (centre x 214, top line 48); the card going round the back passes behind the centre. Brightness does not
/// follow the ring: for the first 6 frames of a step the old front card stays at full brightness and the new one at
/// half, then over the last 6 they cross over evenly. The screen appears 60 frames after the movie ends (footage: 0.9 s
/// after the stream's length; the screen's code also starts a 60 count). Fades are subtractive: an even amount is taken
/// from every colour, so the footage's bright corner falls 8 levels every 2 frames while dark parts reach black first.
/// The fade in takes 32 frames; choosing takes 64: the screen fades to black at the same rate, the front card grows as
/// if coming closer (110, 121, 139 and 156 pixels wide after 0, 14, 30 and 42 frames, a scale of 1 / (1 − 0.007 t))
/// with its centre moving only about 2 pixels up and left, and the side cards turn edge-on as they move outwards and
/// are gone after about 20 frames.</para>
/// <para>Not established: which of Left and Right turns which way (the footage only shows the right-hand card coming
/// forward three times); whether retail draws the turning cards with perspective (they are drawn here as flat
/// rectangles, narrowed while turning); and the layout for fewer than three remaining characters, drawn here at equal
/// steps around the ring.</para>
/// </remarks>
public partial class CharacterSelect : Node2D
{
    public enum Phase { Waiting, FadingIn, Choosing, Turning, Confirming, Done }

    public const int WaitFrames = 60, FadeInFrames = 32, TurnFrames = 12, ConfirmFrames = 64;
    private const int CardWidth = 110, CardHeight = 171, FrontTop = 41, BackTop = 54, CentreX = 160;
    private const float BackOffset = 73, BackBrightness = 0.5f;
    // Confirming: the front card's approach per frame, its rise and drift over the first 14 frames, and the side cards'
    // outward speed and turn per frame.
    private const float Approach = 0.007f, Rise = 2, Drift = 2, SideSpeed = 4.7f, SideTurn = 4.5f;
    private const int SideFrames = 20, DriftFrames = 14;

    public event Action<PrologueStart>? Chosen;

    public Phase Current { get; private set; } = Phase.Done;
    /// <summary>The card in front.</summary>
    public PrologueStart Front => _choices[_front];
    /// <summary>The cards on offer, in character order.</summary>
    public IReadOnlyList<PrologueStart> Choices => _choices;

    private IReadOnlyList<PrologueStart> _choices = Array.Empty<PrologueStart>();
    private Texture2D _background = null!;
    private Texture2D[] _cards = null!;
    private ColorRect _fade = null!;
    private int _front, _from, _step, _frame;

    /// <summary>Gives the screen its disc pictures.</summary>
    public void Setup(CharacterSelectArt art)
    {
        _background = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(art.Background));
        _cards = new Texture2D[art.Cards.Count];
        for (int i = 0; i < _cards.Length; i++) _cards[i] = ImageTexture.CreateFromImage(Runtime.RetailContent.ImageOf(art.Cards[i]));
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
        _fade = new ColorRect
        {
            Size = new Vector2(320, 240), Color = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Sub },
        };
        AddChild(_fade);
    }

    /// <summary>Opens the screen on <paramref name="choices"/> (the remaining characters, in character order), the first in front.</summary>
    public void Open(IReadOnlyList<PrologueStart> choices)
    {
        if (choices.Count == 0) throw new ArgumentException("CHARACTER SELECT needs a character to offer.", nameof(choices));
        _choices = choices;
        _front = _from = 0;
        _step = 0;
        Enter(Phase.Waiting);
        Visible = true;
    }

    /// <summary>Resident SYSSND.BIN sound callback (0 turn, 1 confirm).</summary>
    public Action<int>? PlaySound { get; set; }

    /// <summary>Acts on a pad press; returns whether the screen used it.</summary>
    public bool Press(InputEvent input)
    {
        if (Current != Phase.Choosing) return Current is Phase.Waiting or Phase.FadingIn or Phase.Turning or Phase.Confirming
            && (input.IsActionPressed("ps_left") || input.IsActionPressed("ps_right") || input.IsActionPressed("ps_cross"));
        int count = _choices.Count;
        if (input.IsActionPressed("ps_right") && count > 1) { Turn(-1); PlaySound?.Invoke(0); }
        else if (input.IsActionPressed("ps_left") && count > 1) { Turn(1); PlaySound?.Invoke(0); }
        else if (input.IsActionPressed("ps_cross")) { Enter(Phase.Confirming); PlaySound?.Invoke(1); }
        else return false;
        return true;
    }

    /// <summary>Starts a step of the ring: <paramref name="step"/> -1 brings the right-hand card (the one before the front in the list) forward, 1 the left-hand one.</summary>
    private void Turn(int step)
    {
        _from = _front;
        _step = step;
        _front = ((_front + step) % _choices.Count + _choices.Count) % _choices.Count;
        Enter(Phase.Turning);
    }

    private void Enter(Phase phase)
    {
        Current = phase;
        _frame = 0;
        Redraw();
    }

    /// <summary>Sets the subtractive fade for this frame and redraws.</summary>
    private void Redraw()
    {
        float fade = Current switch
        {
            Phase.Waiting or Phase.Done => 1,
            Phase.FadingIn => 1 - (float)_frame / FadeInFrames,
            Phase.Confirming => (float)_frame / ConfirmFrames,
            _ => 0,
        };
        _fade.Color = new Color(fade, fade, fade);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible || Current == Phase.Done) return;
        _frame++;
        switch (Current)
        {
            case Phase.Waiting when _frame >= WaitFrames: Enter(Phase.FadingIn); break;
            case Phase.FadingIn when _frame >= FadeInFrames: Enter(Phase.Choosing); break;
            case Phase.Turning when _frame >= TurnFrames: Enter(Phase.Choosing); break;
            case Phase.Confirming when _frame >= ConfirmFrames:
                Enter(Phase.Done);
                Chosen?.Invoke(Front);
                break;
        }
        Redraw();
    }

    /// <summary>How far round the ring card <paramref name="index"/> stands from the front, in degrees (-180 to 180).</summary>
    private float Angle(int index)
    {
        float spacing = 360f / _choices.Count;
        float angle = Current == Phase.Turning
            ? -(index - _from) * spacing + _step * spacing * _frame / TurnFrames
            : -(index - _front) * spacing;
        angle %= 360;
        if (angle > 180) angle -= 360;
        if (angle <= -180) angle += 360;
        return angle;
    }

    /// <summary>Card <paramref name="index"/>'s brightness: full in front, half behind, crossing over in a step's second half.</summary>
    private float Brightness(int index)
    {
        if (Current != Phase.Turning) return index == _front ? 1 : BackBrightness;
        float cross = Math.Max(0, _frame - TurnFrames / 2) / (float)(TurnFrames / 2);
        if (index == _from) return 1 - (1 - BackBrightness) * cross;
        if (index == _front) return BackBrightness + (1 - BackBrightness) * cross;
        return BackBrightness;
    }

    public override void _Draw()
    {
        if (Current is Phase.Waiting or Phase.Done) return;

        DrawTextureRect(_background, new Rect2(0, 0, 320, 240), false);
        var order = new List<(float Depth, int Index)>();
        for (int i = 0; i < _choices.Count; i++) order.Add((MathF.Cos(Angle(i) * MathF.PI / 180), i));
        order.Sort((a, b) => a.Depth.CompareTo(b.Depth));
        foreach (var (depth, index) in order)
        {
            var texture = _cards[(int)_choices[index].Character];
            float angle = Angle(index) * MathF.PI / 180;
            float centre = CentreX + BackOffset / MathF.Sin(MathF.PI / 3) * MathF.Sin(angle);
            float top = FrontTop + (BackTop - FrontTop) * (1 - depth) / 1.5f;
            float brightness = Brightness(index);
            float width = CardWidth, height = CardHeight;
            if (Current == Phase.Confirming)
            {
                if (index == _front)
                {
                    float scale = 1 / (1 - Approach * _frame), early = Math.Min(_frame, DriftFrames) / (float)DriftFrames;
                    float middle = FrontTop + CardHeight / 2f - Rise * early;
                    width = CardWidth * scale; height = CardHeight * scale;
                    centre -= Drift * early;
                    top = middle - height / 2;
                }
                else
                {
                    if (_frame >= SideFrames) continue;
                    centre += MathF.Sign(centre - CentreX) * SideSpeed * _frame;
                    width = CardWidth * MathF.Cos(SideTurn * _frame * MathF.PI / 180);
                }
            }
            DrawTextureRect(texture, new Rect2(centre - width / 2, top, width, height), false, new Color(brightness, brightness, brightness));
        }
    }
}
