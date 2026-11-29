// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Formats;

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Words of the game state (G), the field state (the block at G+0x818), the render block and the leader's record that
/// native routines read and write, with the world services they use. Each was established by reading the routine's code
/// (the user's allowed last resort) and checked against the scripts that call it; a value whose meaning is not
/// established is named by its offset.
/// </summary>
public sealed partial class FieldWorld
{
    /// <summary>
    /// var[12] is the number of the field the leader is in: a field load sets it. Established from the data: no script
    /// writes var[12], and every one of the 102 comparisons of var[12] with a constant in the retail scripts (34 slots, for example
    /// slot 23's init script, which starts entry 8 when var[12] is 12 and flag 966 is set: the fall's restart in field
    /// 12) is a field that slot's own 0x0D instructions enter.
    /// </summary>
    public const int FieldVariable = 12;

    /// <summary>
    /// The block service-table entry 0x98 points to (next to the result register): a request byte, a byte and a
    /// halfword. The fireball's hit test fills it with 1, -1 and 100 when the request byte is clear; what the executable
    /// does with it (a hit on the leader is likely) is not established.
    /// </summary>
    public byte HitRequest;

    public sbyte HitByte1;

    public short HitAmount;

    /// <summary>
    /// The fireball's hit test: a point (whole units) within 16 of the leader in x and z and from 32 above to level with
    /// it in y (the leader's position divided by 256 toward zero; bounds inclusive) makes a hit request, unless
    /// <see cref="FieldMode"/> has bit 2 or a request is pending.
    /// </summary>
    public void Scorch(int x, int y, int z)
    {
        var leader = Leader.Position;
        int lx = leader.X / 256, ly = leader.Y / 256, lz = leader.Z / 256;
        if (x < lx - 16 || lx + 16 < x || y < ly - 32 || ly < y || z < lz - 16 || lz + 16 < z) return;
        if ((FieldMode & 2) != 0 || HitRequest != 0) return;
        HitRequest = 1; HitByte1 = -1; HitAmount = 100;
    }

    /// <summary>Halfwords +0x2C and +0x2E of the field state (G+0x818), after the field colour; the flash handler drives them for actor 0. Meaning not established.</summary>
    public short FieldState2C, FieldState2E;

    /// <summary>Field state (G+0x818) halfword +0x02, written with +0x00 (<see cref="FieldState00"/>, <see cref="FieldState01"/>) by slot 76's leader restore. Meaning not established.</summary>
    public short FieldState02;

    /// <summary>
    /// Halfwords +0x00 and +0x02 of the block the field state (G+0x818) points to at +0x78 (the block that holds
    /// <see cref="FieldPending"/>): the leader's tool in use, +0x00 non-zero while it is used and +0x02 which tool
    /// (the field code sets both when the tool button is pressed, 0x8004D564; the tool routines clear them). Slot 59's
    /// routine 0x01dc055435226586 tests them.
    /// </summary>
    public short FieldBlock78Word00, FieldBlock78Word02;

    /// <summary>
    /// The wand family's shot (tools 6–8; the tool block's +0x22EC): its state (3 while it flies), the facing it was
    /// fired in (16 directions), the frames since it was fired and its point (24.8 fixed point). Established from the
    /// tool routines 0x80071DF4 (the launch) and 0x8006BFCC (the flight).
    /// </summary>
    public sealed class ToolShot
    {
        public int State, Facing, Frames;
        /// <summary>The tool that threw it (a wand, 6–8, or Ashley's knife, 0).</summary>
        public int Tool;
        /// <summary>A bouncing knife's vertical speed (1/256 units a frame, negative up).</summary>
        public int Rise;
        public readonly FieldPoint Position = new();
    }

    public readonly ToolShot Shot = new();

    /// <summary>Slot 59's test (0x01dc055435226586, 16 sites): 1 when <see cref="FieldBlock78Word02"/> is 14 and <see cref="FieldBlock78Word00"/> is not 0, otherwise 0.</summary>
    public int FieldBlock78Is14() => FieldBlock78Word02 == 14 && FieldBlock78Word00 != 0 ? 1 : 0;

    /// <summary>
    /// Routine 0x310b6da4bf38a1f6 (3 sites in slots 4 and 96) with (first, second, a, b, c, d): the leader's +0x28,
    /// +0x2A, +0x2C and G+0x81C, +0x81E, +0x820 take a, b and c; +0x2E and G+0x822 take d &amp; 0x7F, or for d = -1 the
    /// leader's +0x16; then <see cref="MarkScenario"/>(first, second). Its value is an address and not meaningful.
    /// </summary>
    public void MarkWithLeaderWords(int first, int second, int a, int b, int c, int d)
    {
        short last = d == -1 ? LeaderWord16 : (short)(d & 0x7F);
        LeaderWords28[0] = GameWords81C[0] = (short)a;
        LeaderWords28[1] = GameWords81C[1] = (short)b;
        LeaderWords28[2] = GameWords81C[2] = (short)c;
        LeaderWords28[3] = GameWords81C[3] = last;
        MarkScenario(first, second);
    }

    /// <summary>
    /// The 32 records of 60 bytes the field state (G+0x818) points to at +0xD8: their halfwords +0 and +6, which slot
    /// 72's routine clears (<see cref="ClearFieldRecords"/>). Their meaning is not established.
    /// </summary>
    public readonly short[,] FieldRecords = new short[32, 2];

    /// <summary>Halfwords +0 and +6 of every one of the 32 <see cref="FieldRecords"/> become 0.</summary>
    public void ClearFieldRecords() => Array.Clear(FieldRecords);

    /// <summary>Byte +1 of the request block <see cref="ServiceByte7C"/> is byte +0 of: slot 85's lightning writes 46 (thunder, by its moment) into it.</summary>
    public byte ServiceByte7C1;

    /// <summary>
    /// G+0x380 and G+0x386 (s16): two game-state halfwords slot 92's take_pair hands to var[0] and var[1] and then sets to
    /// -1. What writes them is in the executable and is not established; their value at a new game is taken as 0.
    /// </summary>
    public short GameWord380, GameWord386;

    /// <summary>Slot 92 take_pair() (0x90b27202f5fdc6d4): var[0] = <see cref="GameWord380"/>, var[1] = <see cref="GameWord386"/>, then both become -1.</summary>
    public void TakeGamePair()
    {
        Variables[0] = GameWord380; Variables[1] = GameWord386;
        GameWord380 = -1; GameWord386 = -1;
    }

    /// <summary>
    /// Slot 7 set_party(a, b, c, d, e, f) (0x68bf5afb88869f65), 5 sites in slots 7, 39, 40 and 69: the six places of the
    /// current scenario's member list (<see cref="PartyMembers"/>) take the low bytes of the six arguments (-1 empty).
    /// </summary>
    public void SetScenarioParty(int[] members)
    {
        if (Scenario < 0 || Scenario >= Scenarios) throw new IndexOutOfRangeException($"scenario {Scenario} is outside 0..{Scenarios - 1}.");
        for (int i = 0; i < PartySize; i++) PartyMembers[Scenario * PartySize + i] = (sbyte)members[i];
    }

    /// <summary>order_bit(n), slot 65: var[62] = bit n of <see cref="OrderMask"/> (read as a signed half-word), 1 or 0.</summary>
    public void TestOrderBit(int bit) => Variables[62] = ((short)OrderMask >> (bit & 31)) & 1;

    /// <summary>
    /// Slot 4's story routine: when flag 110 is set it clears <see cref="FieldActor.Word1E"/> of one actor: 85 when
    /// flag 111 is set; otherwise by the current scenario's second mark (<see cref="ScenarioMark.Second"/>, as 16 bits):
    /// 200 actor 60, 197 actor 86, 204 actor 63 when flag 598 is set; any other case clears nothing.
    /// </summary>
    public void ClearStoryWord1E()
    {
        if (Flags[110] == 0) return;
        int actor;
        if (Flags[111] != 0) actor = 85;
        else
        {
            switch ((short)ScenarioProgress[Scenario].Second)
            {
                case 200: actor = 60; break;
                case 197: actor = 86; break;
                case 204 when Flags[598] != 0: actor = 63; break;
                default: return;
            }
        }
        Actor(actor).Word1E = 0;
    }

    /// <summary>Halfwords +0x04, +0x06 and +0x0C of the field state's +0x78 block, which slot 24's routine clears with
    /// <see cref="FieldBlock78Word00"/> and +0x02. A tool's launch sets +0x04 and +0x06 to 1 (a tool is out); the tool
    /// button does nothing while +0x04 is set.</summary>
    public short FieldBlock78Word04, FieldBlock78Word06, FieldBlock78Word0C;

    /// <summary>Slot 24's clear (0x89eaa117f95d502d; 1 site): halfwords +0x0C, +0x04, +0x06, +0x02 and +0x00 of the field state's +0x78 block become 0.</summary>
    public void ClearFieldBlock78()
    {
        FieldBlock78Word0C = 0; FieldBlock78Word04 = 0; FieldBlock78Word06 = 0; FieldBlock78Word02 = 0; FieldBlock78Word00 = 0;
    }

    /// <summary>
    /// Slot 39's routine 0xaed1c9294c4014ed (1 site): var[0] and var[1] take character 1's <see cref="FieldCharacter.Words"/>
    /// 1 and 4 (G+0x114 and G+0x11A, +0x98 and +0x9E of its record), and both halfwords become -1.
    /// </summary>
    public void TakeCharacterWords()
    {
        var character = Characters[1];
        Variables[0] = character.Words[1];
        Variables[1] = character.Words[4];
        character.Words[1] = -1; character.Words[4] = -1;
    }

    /// <summary>
    /// The address of the variable bank (<see cref="Variables"/>): the word at service-table entry 0x24 in the
    /// executable's table at 0x80011124 (entry 0x18 there is <see cref="GameStateAddress"/>). A routine that leaves the
    /// bank's address in v0 returns it.
    /// </summary>
    public const int VariablesAddress = unchecked((int)0x800F6870);

    /// <summary>
    /// Field state (G+0x818) halfwords +0x54 (a latch), +0x56 (a value), +0x58 and +0x5A that slot 3's
    /// <see cref="LatchFieldState54"/> writes (and slot 35's C0514, with 8); slot 62's chain handler reads +0x54.
    /// Meanings not established.
    /// </summary>
    public short FieldState54, FieldState56, FieldState58, FieldState5A;

    /// <summary>
    /// Slot 3's latch_54(value) (3 sites, values 0, 4 and 12): when <see cref="FieldState54"/> is 0 it becomes 1,
    /// +0x56 the value, +0x5A the leader's y in map units (rounded towards zero) and +0x58 -3072; the routine then returns
    /// -3072. Otherwise it changes nothing and returns 1 (its v0, set in the branch delay slot; the value goes to the
    /// result register).
    /// </summary>
    public int LatchFieldState54(int value)
    {
        if (FieldState54 != 0) return 1;
        FieldState54 = 1;
        FieldState56 = (short)value;
        FieldState5A = (short)(Leader.Position.Y / 256);
        FieldState58 = -3072;
        return -3072;
    }

    /// <summary>The slot 22 test: var[0] = 1 when the actor's x is below the leader's, otherwise 0.</summary>
    public void LeftOfLeaderToVariable(FieldActor actor) => Variables[0] = actor.Position.X < Leader.Position.X ? 1 : 0;

    /// <summary>
    /// The loaded room's models, game resource 217 (STGMAP room section 17, <see cref="FieldRoom.Models"/>). The
    /// field scene sets it from the loaded room; a routine that reads it while it is null faults.
    /// </summary>
    public RoomModels? RoomModels;

    /// <summary>
    /// C0396() (slot 65, 3 sites, before the order puzzle starts): clears <see cref="OrderMask"/> and
    /// <see cref="OrderCount"/>, and byte 7 of <see cref="Order"/> seven times over. The routine's loop counts to seven
    /// but never advances its pointer, so bytes 0..6 keep the previous attempt; <see cref="RecordOrder"/> overwrites them
    /// in order. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void ResetOrder()
    {
        Order[7] = 0;
        OrderMask = 0;
        OrderCount = 0;
    }

    /// <summary>
    /// Field state (G+0x818) byte +0x01, the high byte of the halfword at +0x00 whose low byte is
    /// <see cref="FieldState00"/>; C0482 reads the two as one signed halfword. Meaning not established.
    /// </summary>
    public byte FieldState01;

    /// <summary>
    /// C0482() (slot 33, 2 sites): when no hit request is pending (<see cref="HitRequest"/>), makes one with
    /// <see cref="HitByte1"/> = the field state's halfword +0x00 clamped to 0..8 and <see cref="HitAmount"/> = 10.
    /// Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void RequestFieldHit()
    {
        short level = (short)(FieldState00 | FieldState01 << 8);
        if (HitRequest != 0) return;
        HitRequest = 1; HitByte1 = (sbyte)Math.Clamp((int)level, 0, 8); HitAmount = 10;
    }

    /// <summary>
    /// C0431() (slot 44, 2 sites): when the leader stands at x 208..232 or 592..608 in whole map units (x / 256 toward
    /// zero, compared as 16 bits), moves it 8 map units (2048) towards -x. Established from the routine's code.
    /// </summary>
    public void ShiftLeaderX()
    {
        var position = Leader.Position;
        int x = position.X / 256;
        if ((ushort)(x - 208) < 25 || (ushort)(x - 592) < 17) position.X -= 2048;
    }

    /// <summary>
    /// Game-state byte G+0x96C. Slot 0's C0588 sets it to 99 and C0657 to 4 (one site each); its meaning is not
    /// established.
    /// </summary>
    public byte GameByte96C;

    /// <summary>
    /// G+0x00 (32 bits): a word of the game-state block that the slot 36 routine <c>game.word0</c> sets and
    /// game_word_0_clear (C0263) clears. The scripts
    /// pass it products such as 60 * 60 * 5 (slot 36), which reads as a duration in frames; its use is not established.
    /// </summary>
    public int GameWord0;

    /// <summary>
    /// G+0x818 block +0xCC (s16) and +0xCE (s16). The slot 0 routine writes a mode (1 or 2) and clears the second; the
    /// slot 1 routine writes 2 while it places the leader. Their meaning is not established.
    /// </summary>
    public short FieldStateCC, FieldStateCE;

    /// <summary>
    /// G+0x818 block +0xD2 (s16), which slot 93's task 4 waits to fall below 5. The executable's room setup stores it
    /// (0x8002E5A8, 0x8002E7E4) and no halfword read of it was found; what raises it is not established, so it stays 0.
    /// </summary>
    public short FieldStateD2;

    /// <summary>
    /// Halfwords +0x0A and +0x0E of the engine block reached through service-table entry 0x9C (+0x06 is Level9C). The slot 51
    /// toggle puts all three back to 128 when it stops its task, which suggests three channels; not established.
    /// </summary>
    public short Block9C0A = 128, Block9C0E = 128;

    /// <summary>Byte +119 of the engine block at service-table entry 0xAC, which the slot 77 routine clears; its meaning is not established.</summary>
    public byte BlockAC77;

    /// <summary>
    /// The slot 39 routine: unless a hit request is pending (<see cref="HitRequest"/>, the service-0x98 block owned by
    /// FieldOverlay.Effects.cs), it makes one with byte +1 = 0 and +2 = 10.
    /// </summary>
    public void ArmHitRequest()
    {
        if (HitRequest != 0) return;
        HitRequest = 1; HitByte1 = 0; HitAmount = 10;
    }

    /// <summary>
    /// The slot 86 direction routine: var[3] and var[4] become the unit step of direction 0..3 along x and z (0: +z,
    /// 1: -z, 2: +x, 3: -x); any other direction leaves them.
    /// </summary>
    public void DirectionToVariables(int direction)
    {
        (int x, int z)? step = direction switch { 0 => (0, 1), 1 => (0, -1), 2 => (1, 0), 3 => (-1, 0), _ => null };
        if (step is not { } s) return;
        Variables[3] = s.x;
        Variables[4] = s.z;
    }

    /// <summary>
    /// The halfword at +0x06 of the block service-table entry 0x9C points to. Slot 10's and slot 49's pulse task swings
    /// it between 128 and 255 (128 + 127·|sin|) and its launcher puts it back to 128 when it stops the task, so 128 is
    /// its resting value. What it controls is not established.
    /// </summary>
    public short Level9C;

    /// <summary>
    /// The leader's words of the field-state block (G+0x818) that the field's movement owns
    /// (<see cref="LeaderMovement"/>): the "oops" state at an edge (+0x5C..+0x60) and the air state of a jump or fall
    /// (+0x64..+0x6D). Event code reads them (field_word_5e, the "oops" watch of slots 23 and 25) and starts falls with
    /// them (C0151, the slot 19 and slot 32 routines).
    /// </summary>
    public readonly LeaderState LeaderState = new();

    /// <summary>
    /// G+0x0E and G+0x0C (s16): the battle's sound images of BTL/BATLSND.BIN (<see cref="Sound.BattleSoundArchive"/>):
    /// G+0x0E its effects, G+0x0C its music (−1: none, the field's music bank stays). The battle start loads them (the
    /// main loop's states 0x1F5–0x202, 0x8002B0B4, read as the user's allowed last resort). <c>room_change_parameters(a,
    /// b)</c> writes them: all 99 call sites are followed within a few instructions by an opcode 0x1E battle request, with
    /// <c>a</c> always 0 and <c>b</c> one of -1, 1, 4..13 (the music images). A random encounter sets G+0x0E = 0 and
    /// G+0x0C = -1 as its battle starts (0x80075048).
    /// </summary>
    public short BattleEffectsImage, BattleMusicImage = -1;

    /// <summary>
    /// The battle's music commands, var[14] and var[15] (the variable bank at 0x800F6870, +0x38 and +0x3C; read as the
    /// user's allowed last resort): a battle plays var[14] as it loads when its bit 0x040000 is set (the main loop's
    /// state 0x1FD: the field music's place, which then holds the battle's music image) and var[15] in its opening
    /// (0x800D3D10, after a delay, by 0x800D3CBC). Scripts set var[14] = 0 | 256 × 1024 before their battles; a random
    /// encounter sets var[14] = 0 and var[15] = 1 (0x80075030: the resident set's track 1).
    /// </summary>
    public const int BattleLoadMusicVariable = 14, BattleMusicVariable = 15;

    /// <summary>The order puzzle of slot 65 (see <see cref="RecordOrder"/>): a mask of the pieces given, their order, and the count.</summary>
    public ushort OrderMask;

    public readonly byte[] Order = new byte[OrderCapacity];

    public short OrderCount;

    /// <summary>The order array is 8 bytes before the next overlay global in slot 65; retail does not check it.</summary>
    public const int OrderCapacity = 8;

    /// <summary>
    /// order_record(piece), slot 65 (7 sites, pieces 0..6): sets bit piece (16 bits) of <see cref="OrderMask"/>, appends
    /// the piece's low byte to <see cref="Order"/>; when that makes seven, var[62] = 1 if the pieces came in the order
    /// 0, 1, …, 6 and -1 at the first one out of place. Beyond the array's room it faults.
    /// </summary>
    public void RecordOrder(int piece)
    {
        OrderMask = (ushort)(OrderMask | 1 << (short)piece);
        if (OrderCount < 0 || OrderCount >= OrderCapacity) throw new InvalidOperationException($"the order array is full ({OrderCount})");
        Order[OrderCount] = (byte)piece;
        OrderCount++;
        if (OrderCount != 7) return;
        Variables[62] = 1;
        for (int i = 0; i < 7; i++)
            if (Order[i] != i) { Variables[62] = -1; return; }
    }

    /// <summary>
    /// The PS1 C division the routines compile to (<c>x / 4096</c> as an arithmetic shift after adding 4095 to a negative
    /// value): rounds towards zero.
    /// </summary>
    private static int Fixed(long product) => (int)(product / 4096);

    /// <summary>
    /// A halfword of the block the field state (G+0x818) points to at +0x78, at +0x27D4: a pending mark that
    /// <see cref="TakePending"/> consumes and the slot 36 routine <c>slot36.pending_to_var</c> (0xfc4806840b845703)
    /// tests. Who sets it is not established.
    /// </summary>
    public short FieldPending;

    /// <summary>
    /// test_clear_pending() (C0025, 16 sites in 16 slots): 1 when <see cref="FieldPending"/> is set, clearing it;
    /// otherwise 0. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public int TakePending()
    {
        if (FieldPending == 0) return 0;
        FieldPending = 0;
        return 1;
    }

    /// <summary>
    /// C0151() (slot 3, 12 sites): the leader drops from the "oops" edge: in the air (+0x64 = 1) in the "oops" facing
    /// (+0x66 = +0x5E) at the fastest fall at once (+0x68 = 4096), without the crouch (+0x6A = 8), a fall that lands
    /// (+0x6C = 0). Established from the routine's code; the words' meaning from the field's movement code
    /// (<see cref="LeaderMovement"/>).
    /// </summary>
    public void StartFieldState64()
    {
        LeaderState.ClearOops();
        LeaderState.Air = LeaderMovement.Airborne; LeaderState.AirDirection = LeaderState.OopsFacing;
        LeaderState.AirVelocity = 4096; LeaderState.AirCounter = LeaderMovement.WindUpFrames; LeaderState.FallOut = 0;
    }

    /// <summary>Field state (G+0x818) byte +0x00, which C0208 copies into an actor's bytes +0x20 and +0x21. Meaning not established.</summary>
    public byte FieldState00;

    /// <summary>The address of the game-state block G (service-table entry 0x18), which C0288 can return.</summary>
    public const int GameStateAddress = unchecked((int)0x8011A6F0);

    /// <summary>
    /// Service-table entry 0x5C: the angle of (x, y) in 4096ths of a turn, -2048..2048. Computed exactly and rounded; the
    /// retail approximation is not reproduced.
    /// </summary>
    public static int Atan2(int y, int x) => (int)Math.Round(Math.Atan2(y, x) * 2048 / Math.PI);

    /// <summary>
    /// The word at service-table entry 0x14 that the overlay's entry dispatcher passes to every task handler as its third
    /// argument. The slot 38 shake handler uses it as an index into {-1, 1}, so it is 0 or 1 during the field; that it
    /// alternates every frame is suggested by that use but not established. The field scene sets it.
    /// </summary>
    public int HandlerPhase;

    /// <summary>
    /// Byte 0 of the engine block service-table entry 0x7C points to, the one model of that byte: the actor_body_fade
    /// handler sets it to 31 on its first frame, slot 22's drift handler to 38 each time its phase restarts, and slot
    /// 72's periodic task to its script value every few frames. Those are one-off writes at moments of an effect, with
    /// values in the range of the sound numbers opcode 0x1C uses (0..62), which suggests a sound request; what reads the
    /// byte is in the executable and is not established.
    /// </summary>
    public byte ServiceByte7C { get => ServiceBytes7C[0]; set => ServiceBytes7C[0] = value; }

    /// <summary>
    /// The first four bytes of that block: slot 2's data channels (its task 13) write one each, channel n byte n, from
    /// their scripts (<see cref="FieldOverlay.DataChannel"/>).
    /// </summary>
    public readonly byte[] ServiceBytes7C = new byte[4];

    /// <summary>
    /// The word service-table entry 0xB4 points to: slot 23's rising-block handler (object handler 2) does not trigger
    /// while its bit 0x02000000 is set. No native routine or handler writes it; what the executable keeps there is not
    /// established, so it is 0 here.
    /// </summary>
    public uint ServiceWordB4;


    /// <summary>The most events <see cref="RequestEvent"/> holds while one runs (the executable's queue of four).</summary>
    public const int EventQueueLength = 4;

    /// <summary>Events requested by <see cref="RequestEvent"/> that the field has not started yet.</summary>
    public readonly Queue<(int Entry, int Flag, int Actor, EventRecord? Record)> EventRequests = new();

    /// <summary>The P2 record whose program the running event is (a talk or touch), or null (<see cref="StartEvent"/>).</summary>
    public EventRecord? RunningRecord;

    /// <summary>
    /// The flag a flag index names: -1 and -2 are the running record's +0x00 and +0x02 flags
    /// (<see cref="EventRecord.StateFlag"/>, <see cref="EventRecord.HideFlag"/>); a record whose word is -1 has no such
    /// flag (null: it reads 0 and a write is dropped); every other index, and -1, -2 without a running record, names
    /// itself. See <see cref="EventRecord"/> for the evidence (the chests). That a record's -1 names no flag follows from
    /// the chests: every chest's +0x02 is -1 and the chest routine sets <c>flag[-2]</c> after giving its item (slot 23
    /// +0x00D6A), yet the footage's second chest (field 14, longplay 514.6 s, after field 31's at 365.5 s) still gives
    /// its Heal Berry, which a flag shared through -1 would have marked empty.
    /// </summary>
    public int? FlagIndex(int index) => index switch
    {
        -1 when RunningRecord is { } record => record.StateFlag >= 0 ? record.StateFlag : null,
        -2 when RunningRecord is { } record => record.HideFlag >= 0 ? record.HideFlag : null,
        _ => index,
    };

    /// <summary>
    /// Service-table entry 0x60 (executable 0x80079454, read as the user's allowed last resort): requests the running
    /// slot's entry <paramref name="entry"/> as the field's event, with a flag to set (-1: none) and the actor whose
    /// script it runs as (-1: none; the executable takes an actor pointer). The executable starts it at once when no
    /// event runs and otherwise queues it (at most <see cref="EventQueueLength"/>; more are dropped); the field host
    /// starts it from <see cref="EventRequests"/> (<see cref="StartEvent"/>). Not modelled: its refusals while two
    /// engine words (0x800F5F10 and field state byte +0x6C) are set, and the camera reset it makes as the event starts.
    /// </summary>
    public void RequestEvent(int entry, int flag, int actor, EventRecord? record = null)
    {
        if (EventRequests.Count < EventQueueLength) EventRequests.Enqueue((entry, flag, actor, record));
    }

    /// <summary>
    /// The flag a talk (Cross on an actor or object) requests its event with (<see cref="RequestEvent"/>): 961. The
    /// chests' shared routine (slot 23 +0x1159) does nothing unless flag 961 is set, and the routine's other callers
    /// (+0x1260) set 961 themselves before they call its giving part; since every event start clears 961, only the
    /// request can have set it when the player opens a chest, as the footage does at 365.5 s.
    /// </summary>
    public const int TalkFlag = 961;

    /// <summary>
    /// A requested event starts (the field host calls it before it starts the entry): as the executable starts one, flags
    /// 960 to 964, 969, 972 and 973 are cleared, the request's flag is set and its actor becomes the running actor
    /// (<see cref="RunningActor"/>, -1 for none). The request's record becomes <see cref="RunningRecord"/> and, when it has
    /// one, its value (+0x0C) is var[10], where the chests' routine reads the item it gives (see <see cref="EventRecord"/>).
    /// </summary>
    /// <summary>
    /// The taken gems (<see cref="Wol.Games.Wild2.Field.FieldGem"/>): bit <c>g</c> of word <c>g / 32</c> is set once the
    /// gem with flag <c>g</c> (RoomMarker.GemFlag) has been picked up; such a gem is not placed again. The executable
    /// keeps them at 0x800F6550 and clears those 16 bytes as an event slot's data is loaded, unless flag
    /// <see cref="KeepGemsFlag"/> is set (<see cref="SlotLoaded"/>).
    /// </summary>
    public readonly uint[] GemsTaken = new uint[4];

    /// <summary>The Album's monster cards (0x800F6560: one bit a card, 0x80079994 tests one, 0x8007990C sets one).</summary>
    public readonly uint[] Cards = new uint[16];

    /// <summary>The code a communicator call ended with (opcode 0x28, gp+0x486), or −1 while none has.</summary>
    public int CallEnded = -1;
    public bool HasCard(int card) => (uint)card < 32 * 16 && (Cards[card >> 5] >> (card & 31) & 1) != 0;

    /// <summary>The cards linked as one (0x800A2538): holding any of a group gives all of it.</summary>
    private static readonly int[][] CardGroups = [[0x18C, 0x18D, 0x19B, 0x19C, 0x19D, 0x19E], [0x175, 0x195, 0x196, 0x197, 0x198, 0x199, 0x19A], [0xE, 0xF, 0x14, 0x15, 0x3A]];

    /// <summary>A won battle's cards collected (0x800A2798), then the linked groups completed.</summary>
    public void CollectCards(System.Collections.Generic.IEnumerable<int> cards)
    {
        foreach (int card in cards) if ((uint)card < 32 * 16) Cards[card >> 5] |= 1u << (card & 31);
        foreach (var group in CardGroups)
            if (System.Linq.Enumerable.Any(group, HasCard))
                foreach (int card in group) Cards[card >> 5] |= 1u << (card & 31);
    }

    /// <summary>
    /// The System settings, G+0x990 to G+0x9B5 (MENU.OVR's System screen reads and writes them through 0x80188E14 and
    /// 0x80188E5C): a byte per choice, 0 the first of its two words unless the item stores it inverted.
    /// </summary>
    public readonly byte[] Settings = NewSettings();

    /// <summary>The settings as the boot sets them (0x8002E438): MotionView Yes, the Screensaver off with a time of 1:00,
    /// +0x0C and +0x0E 320 and 224, the Custom design's corners (0x8002E3E8: upper left (7, 135, 71), upper right (7, 87,
    /// 55), lower left (7, 71, 39), lower right (7, 39, 23)), +0x20 1 and WindowDesign Type A; the rest 0.</summary>
    private static byte[] NewSettings()
    {
        var settings = new byte[0x28];
        settings[MotionViewSetting] = 1;
        settings[ScreensaverHours] = 1;
        settings[0x0C] = 0x40; settings[0x0D] = 0x01; settings[0x0E] = 0xE0;
        byte[] corners = [7, 135, 71, 0, 7, 87, 55, 0, 7, 71, 39, 0, 7, 39, 23, 0];
        corners.CopyTo(settings, CornerSetting);
        settings[0x20] = 1;
        settings[WindowDesignSetting] = 1;
        return settings;
    }

    /// <summary>System's Screensaver: G+0x994 its choice (0 No, 1 Yes; the menu offers no other), G+0x995 and G+0x996 the
    /// idle time before it starts, hours (0–99) and minutes (0–59; never 0:00).</summary>
    public const int ScreensaverSetting = 4, ScreensaverHours = 5, ScreensaverMinutes = 6;

    /// <summary>The idle time before the Screensaver starts, in 60 Hz frames (0x80054E9C: hours × 216000 + minutes × 3600).</summary>
    public int ScreensaverFrames => Settings[ScreensaverHours] * 216000 + Settings[ScreensaverMinutes] * 3600;
    /// <summary>The settings' places: Sound (0 Stereo), MotionView (inverted: 1 Yes), CursorLocation (0 Return),
    /// Compass (0 Yes), BattleCommand (0 Neutral).</summary>
    public const int SoundSetting = 0, MotionViewSetting = 1, CursorSetting = 2, CompassSetting = 3, BattleCommandSetting = 7;
    /// <summary>G+0x9B6: Auto Battle, 1 on (the field menu's Auto, 0x8008600C; battle reads it at 0x800A17F8).</summary>
    public const int AutoSetting = 0x26;

    /// <summary>System's Controller (0x80122A90): two buttons for each field action, pad bit + 1
    /// (<see cref="Wol.Games.Wild2.Field.ControllerAssignment"/>); all zero until the defaults are set.</summary>
    public readonly byte[] Controller = new byte[Wol.Games.Wild2.Field.ControllerAssignment.Actions * Wol.Games.Wild2.Field.ControllerAssignment.Slots];
    /// <summary>G+0x9B3: BattleEncounter, 0 a press cancels the "!", 1 a press starts the battle (0x80075664).</summary>
    public const int EncounterSetting = 0x23;
    /// <summary>G+0x9B4: WindowDesign (0 Custom, 1–4 Type A–D); G+0x9A0 + 4k: Custom's corner k (upper left, upper right,
    /// lower left, lower right) as red, green, blue bytes.</summary>
    public const int WindowDesignSetting = 0x24, CornerSetting = 0x10;
    /// <summary>G+0x9B5: IconDesign, the menu cursor's type (0–3: Type A–D).</summary>
    public const int IconDesignSetting = 0x25;
    /// <summary>G+0x998 and G+0x99A: ScreenLocation's X and Y (signed halfwords, −8..8).</summary>
    public const int ScreenXSetting = 8, ScreenYSetting = 0xA, ScreenLimit = 8;

    /// <summary>ScreenLocation as an offset in the screen's pixels.</summary>
    public Godot.Vector2I ScreenLocation
    {
        get => new((short)(Settings[ScreenXSetting] | Settings[ScreenXSetting + 1] << 8), (short)(Settings[ScreenYSetting] | Settings[ScreenYSetting + 1] << 8));
        set
        {
            short x = (short)Math.Clamp(value.X, -ScreenLimit, ScreenLimit), y = (short)Math.Clamp(value.Y, -ScreenLimit, ScreenLimit);
            Settings[ScreenXSetting] = (byte)x; Settings[ScreenXSetting + 1] = (byte)(x >> 8);
            Settings[ScreenYSetting] = (byte)y; Settings[ScreenYSetting + 1] = (byte)(y >> 8);
        }
    }

    /// <summary>The flag that keeps the taken gems when a slot loads.</summary>
    public const int KeepGemsFlag = 1017;

    public bool GemTaken(int gem) => (GemsTaken[gem >> 5] >> (gem & 31) & 1) != 0;

    public void TakeGem(int gem) => GemsTaken[gem >> 5] |= 1u << (gem & 31);

    /// <summary>An event slot's data has been loaded: the taken gems are forgotten unless <see cref="KeepGemsFlag"/> is set.</summary>
    public void SlotLoaded()
    {
        if (Flags[KeepGemsFlag] == 0) Array.Clear(GemsTaken);
    }

    /// <summary>A gem's heal: every member of the running scenario's party heals <paramref name="percent"/> percent
    /// (<see cref="FieldCharacter.HealPercent"/>), in party order.</summary>
    public void HealParty(int percent)
    {
        for (int i = 0; i < PartySize; i++)
            if (PartyMembers[Scenario * PartySize + i] is var member and >= 0 && member < Characters.Length) Characters[member].HealPercent(percent);
    }

    /// <summary>
    /// The executable's restart start (0x80078C54, read as the user's allowed last resort): flags 962, 963, 966, 967, 970,
    /// 975 and 979 are cleared and <paramref name="flag"/> is set. A room restarted after a fall starts with
    /// <see cref="FellOutFlag"/> (0x800565F4); the other callers are the countdown running out (970, 0x8003E2F0), a gem
    /// picked up (967), the end of some tools' use (963) and item use from the menu (962, 975).
    /// </summary>
    public void StartWithFlag(int flag)
    {
        foreach (int cleared in (ReadOnlySpan<int>)[962, 966, 967, 963, 970, 979, 975]) Flags[cleared] = 0;
        Flags[flag] = 1;
    }

    /// <summary>The flag a room restarted after a fall starts with (<see cref="StartWithFlag"/>).</summary>
    public const int FellOutFlag = 966;

    public void StartEvent(int flag, int actor, EventRecord? record = null)
    {
        foreach (int cleared in (ReadOnlySpan<int>)[960, 961, 962, 963, 964, 969, 972, 973]) Flags[cleared] = 0;
        if (flag >= 0) Flags[flag] = 1;
        RunningActor = actor;
        RunningRecord = record;
        if (record is { } running) Variables[10] = running.Value;
    }
}
