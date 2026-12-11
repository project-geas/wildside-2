// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The Crest Magic Guild (opcode 0x16, <see cref="SystemScreen.SpellGuild"/>) on the 320 by 240 screen: lists the
/// sixteen Level 1 (0–15) or Level 2 (16–31) Crest spells (<see cref="BattleSpells"/>), shows which are already bound
/// in <see cref="FieldWorld.Spells"/>, and lets the player bind an unbound spell into the next free slot (0xFF) or
/// unbind a bound spell back to 0xFF. Circle closes and resumes the field.
/// </summary>
public partial class SpellGuildScreen : Node2D
{
    public enum Stage { Closed, Spell, Confirm }

    public const int Level1Start = 0, Level2Start = 16, SpellsPerLevel = 16;

    private static readonly Color White = new(243 / 255f, 250 / 255f, 244 / 255f),
        Gold = new(243 / 255f, 210 / 255f, 118 / 255f),
        Grey = new(112 / 255f, 118 / 255f, 118 / 255f),
        Box = new(1, 1, 1, 0.26f);
    private static readonly Rect2I MessageArea = new(8, 12, 304, 28), ListArea = new(8, 42, 304, 144),
        InfoArea = new(10, 189, 300, 28), AskArea = new(124, 96, 72, 36);
    private const int Columns = 2, Rows = 8, ColumnStep = 146, RowStep = 16, LineStep = 12;

    private WindowArt _art = null!;
    private BattleSpells _spells = null!;
    private Wol.Games.Wild2.Title.MenuText _menuText = null!;
    private FieldWorld _world = null!;
    private readonly List<int> _offered = new();

    public Stage At { get; private set; }
    public int Level { get; private set; } = 1;
    public int SpellAt { get; private set; }
    public bool Yes { get; private set; } = true;
    public int SelectedSpell => _offered.Count > 0 ? _offered[SpellAt] : -1;

    /// <summary>The Magic Guild closed: the field goes on.</summary>
    public event Action? Closed;

    public void Setup(WindowArt art, BattleSpells spells, Wol.Games.Wild2.Title.MenuText menuText)
    {
        _art = art; _spells = spells; _menuText = menuText;
        Scale = new Vector2(2, 2);
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public void Open(FieldWorld world, int level)
    {
        _world = world;
        Level = level == 2 ? 2 : 1;
        int start = Level == 2 ? Level2Start : Level1Start;
        _offered.Clear();
        for (int i = 0; i < SpellsPerLevel; i++) _offered.Add(start + i);
        SpellAt = 0;
        At = Stage.Spell;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Resident SYSSND.BIN sound seam (0 move, 1 confirm, 2 cancel).</summary>
    public IFieldSound? Sound { get; set; }

    public bool Press(InputEvent input)
    {
        if (At == Stage.Closed) return false;
        if (input.IsActionPressed("ps_up")) { Move(-1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_down")) { Move(1); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_left")) { Move(-Rows); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_right")) { Move(Rows); Sound?.PlaySound(0, 0); }
        else if (input.IsActionPressed("ps_cross")) { Confirm(); Sound?.PlaySound(1, 0); }
        else if (input.IsActionPressed("ps_circle")) { Back(); Sound?.PlaySound(2, 0); }
        else return false;
        return true;
    }

    public void Move(int step)
    {
        if (At == Stage.Spell && _offered.Count > 0)
            SpellAt = ((SpellAt + step) % _offered.Count + _offered.Count) % _offered.Count;
        else if (At == Stage.Confirm)
            Yes = !Yes;
        QueueRedraw();
    }

    private int BoundIndex(int spell)
    {
        for (int i = 0; i < _world.Spells.Length; i++)
            if (_world.Spells[i] == spell) return i;
        return -1;
    }

    private int FreeSlot()
    {
        for (int i = 0; i < _world.Spells.Length; i++)
            if (_world.Spells[i] == 0xFF) return i;
        return -1;
    }

    public void Confirm()
    {
        if (At == Stage.Spell && _offered.Count > 0)
        {
            int spell = SelectedSpell;
            if (BoundIndex(spell) < 0 && FreeSlot() < 0) return;
            Yes = true;
            At = Stage.Confirm;
            QueueRedraw();
            return;
        }
        if (At == Stage.Confirm)
        {
            if (Yes)
            {
                int spell = SelectedSpell;
                int existing = BoundIndex(spell);
                if (existing >= 0) _world.Spells[existing] = 0xFF;
                else if (FreeSlot() is var slot and >= 0) _world.Spells[slot] = (byte)spell;
            }
            At = Stage.Spell;
            QueueRedraw();
        }
    }

    public void Back()
    {
        if (At == Stage.Confirm) { At = Stage.Spell; QueueRedraw(); return; }
        At = Stage.Closed;
        Visible = false;
        Closed?.Invoke();
    }

    public override void _Draw()
    {
        if (At == Stage.Closed || _art == null) return;
        _art.DrawWindow(this, MessageArea);
        string title = $"Magic Guild  LV {Level.ToString(CultureInfo.InvariantCulture)}";
        _art.Write(this, title, MessageArea.Position.X + 8, MessageArea.Position.Y + 9, White);
        if (SelectedSpell >= 0)
        {
            bool bound = BoundIndex(SelectedSpell) >= 0;
            string status = bound ? "Bound" : FreeSlot() >= 0 ? "Unbound" : "Full";
            _art.Write(this, status, MessageArea.End.X - 8 - _art.Measure(status), MessageArea.Position.Y + 9, bound ? Gold : Grey);
        }
        _art.DrawWindow(this, ListArea);
        for (int i = 0; i < _offered.Count; i++)
        {
            int col = i / Rows, row = i % Rows;
            int x = ListArea.Position.X + 10 + col * ColumnStep;
            int y = ListArea.Position.Y + 8 + row * RowStep;
            if (i == SpellAt) DrawRect(new Rect2(x - 4, y - 1, ColumnStep - 10, 12), Box);
            int id = _offered[i];
            var spell = _spells[id];
            bool bound = BoundIndex(id) >= 0;
            _art.Write(this, spell.Name, x, y, bound ? Gold : White);
            string fp = (spell.FpCost / 10).ToString(CultureInfo.InvariantCulture);
            _art.Write(this, fp, x + ColumnStep - 18 - _art.Measure(fp), y, bound ? Gold : i == SpellAt ? White : Grey);
        }
        _art.DrawWindow(this, InfoArea);
        if (SelectedSpell >= 0)
        {
            string help = _spells.Help(SelectedSpell);
            if (help.Length > 0) _art.Write(this, help, InfoArea.Position.X + 8, InfoArea.Position.Y + 9, White);
        }
        if (At == Stage.Confirm)
        {
            _art.DrawWindow(this, AskArea);
            for (int i = 0; i < 2; i++)
            {
                int y = AskArea.Position.Y + 6 + LineStep * i;
                if (Yes == (i == 0)) DrawRect(new Rect2(AskArea.Position.X + 4, y - 1, AskArea.Size.X - 8, LineStep), Box);
                _art.Write(this, i == 0 ? _menuText.Yes : _menuText.No, AskArea.Position.X + 8, y, White);
            }
        }
    }
}
