// SPDX-License-Identifier: AGPL-3.0-only
using System.Numerics;

namespace Wol.Games.Wild2.Battle;

/// <summary>
/// A fighter's elemental affinities: four element bit sets, from a unit record's +0x2B (halved), +0x2C (nullified),
/// +0x2D (absorbed) and +0x2E (weak, tripled).
/// </summary>
/// <remarks>
/// <para>Established from the executable's code (the user's allowed last resort), the routine 0x800A2D9C that the
/// value-applying routine calls with the action's value: with n the number of the action's element bits (action byte
/// +0x0D), each element bit of the action that the target is weak to contributes value / n × 3, one it absorbs −value /
/// n, one it nullifies nothing, one it halves value / n / 2, and the rest value / n; a mask higher in that order takes
/// the bit from the lower ones. An action with no element, or none the target has, keeps its value.</para>
/// <para>Data and footage: the Gohm (unit 220) halves fire (4) and is weak to 0x20: the footage's Flame takes a white 18
/// from one and Freeze a red 108 (longplay 4064 s and 4089 s; a weakness's number is red). Olivier (unit 336, formation
/// 3) halves 0x20 and is weak to fire, and the footage's Flame takes a red 126 from him (longplay 5181 s). The footage's
/// Freeze (action 23, element 0x20) also takes a red 138 (longplay 5092 s, the same battle: Olivier's title card at
/// 5050 s, Flame's red 126 at 5181 s), which this rule does not give. The routine reads only the target's +0x2B..+0x2E
/// (and, for a target whose status word has bit 0x02000000, ORs its byte +0x7FF into the halved set; a party
/// attacker's weapon element replaces the action's for some actions); the red number is the weak flag (+0x7D8 bit
/// 0x20000) it sets for a weak bit hit, and nothing else in the executable sets that bit. So retail's Olivier is weak to
/// 0x20 in that battle. Not established where that comes from: no battle code writes a unit's weak byte (+0x2E); +0x2F
/// is copied to the record's +0x10 and +0x30 is not an element set; Freeze (action 23) is element 0x20 and Flame
/// (action 19) 0x04 with the same formula (36) and power; the only action seen before the Freeze in the footage is
/// Olivier's Horse Field Kick (and later his "Olivier Juice").</para>
/// </remarks>
public readonly record struct BattleElements(int Halved, int Nullified, int Absorbed, int Weak)
{
    /// <summary>Elemental affinities granted by a party member's worn equipment (<see cref="Wol.Games.Wild2.Field.ItemStats.ElementHalf"/>).</summary>
    public static BattleElements FromEquipment(Wol.Games.Wild2.Field.FieldCharacter record, Wol.Games.Wild2.Field.ItemStats items)
    {
        int halved = 0;
        for (int slot = 0; slot < Wol.Games.Wild2.Field.FieldMenuText.Slots; slot++)
            halved |= items.ElementHalf(record.Equipment(slot));
        return new BattleElements(halved, 0, 0, 0);
    }
    /// <summary><paramref name="value"/> after an action of <paramref name="elements"/> meets these affinities.</summary>
    public int Apply(int value, int elements)
    {
        if ((elements & (Halved | Nullified | Absorbed | Weak)) == 0) return value;
        int n = BitOperations.PopCount((uint)(elements & 0xFF));
        int absorbed = Absorbed & ~Weak, nullified = Nullified & ~absorbed, halved = Halved & ~nullified;
        int weak = BitOperations.PopCount((uint)(elements & Weak)), absorb = BitOperations.PopCount((uint)(elements & absorbed)),
            none = BitOperations.PopCount((uint)(elements & nullified)), half = BitOperations.PopCount((uint)(elements & halved));
        return value * weak / n * 3 - value * absorb / n + value * half / n / 2 + value * (n - weak - absorb - none - half) / n;
    }
}
