// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using Godot;
using Wol.Games.Wild2.Sound;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// Wild Arms 2's own sound driver, played live as the PlayStation plays it. The driver's code comes from the player's
/// verified WILDARM2.EXE and runs in the shared engine's PlayStation audio sandbox (<c>NativePs1AudioSandbox</c>):
/// only its sound code executes, the runtime-library calls it makes are answered by the sandbox, and its SPU register
/// writes drive the sandbox's DSP. It is ticked once per vertical blank, as the game's VSync callback ticks it, and
/// its 44.1 kHz stereo goes straight to the audio output. Banks and sequences are the disc's own blocks
/// (<see cref="SoundImage"/>), placed in RAM where the game places them; music and sound effects share the driver's
/// 24 voices, as on the console.
/// </summary>
/// <remarks>
/// <para><b>Code</b> (the user's allowed last resort; nothing in the data or in public notes names these routines).
/// The driver occupies 0x800E31B8–0x800EB200 of WILDARM2.EXE and keeps its state in 0x8012EDD0–0x801319B0 (24 voice
/// records, the bank table of 127 entries at 0x8012F760, 24 sequence records of 0x120 bytes at 0x8012FE58). Its entry
/// points, as the game's own sound routines (0x80034268, 0x8003442C, 0x800345E0, 0x80034DB0, 0x80034EBC, 0x8002F700)
/// call them:</para>
/// <list type="bullet">
/// <item>0x800E8D50 starts the driver: SPU registers cleared, voices reset, DMA completion callback set, SPU control
/// 0xC000. The game then sets the main volume (0x800E9E80, 0x60), CD input on and its volume (0x800EA3BC, 0x800EA4D4,
/// 0x50), reverb mode 4 and depth 0x20 (0x800E9A6C, 0x800E9B30) and 12 effect voices (0x800E99C8).</item>
/// <item>0x800E9404 (samples, header, SPU address) checks the header's <c>SShd</c>, transfers header+4 bytes of samples
/// to SPU memory and returns the bank's number; 0x800E9674 frees it; 0x800EA0E8 (bank, volume) sets a bank's volume.</item>
/// <item>0x800E9758 (bank, sequence) checks the sequence's <c>SSsq</c> and opens one of 24 sequence records, returning its
/// handle; 0x800EA58C starts it, 0x800EA63C (handle, 1) stops it at once and 0x800E996C closes it; 0x800E9EC8 (handle,
/// volume) sets its volume, 0x800EAA20 (handle, frames, volume) moves it; 0x800EAB84 (handle) answers its state, bit 0
/// set while it plays. A record keeps the fade of a stopped sequence (the note-off check, 0x800E84CC, ramps the volume
/// and stops the sequence when it ends), and neither the stop nor the close nor the open clears it, so
/// <see cref="StopSequence"/> ends it.</item>
/// <item>0x800EACF0 (bank, 0, effect, 0x1000, 0x1000, 0x1000; the last two on the stack) plays a sound effect of a bank
/// and returns its handle; 0x800EADD4 (handle) stops it.</item>
/// <item>0x800E31B8 is the tick: the game's VSync callback (0x8002A2AC, installed by 0x8002A3D4 through VSyncCallback
/// 0x800E2590) calls it once per vertical blank. The driver counts tempo in ticks of 60 per second (it stores 60 at
/// +0x42 of its state 0x80131960 and divides by it); the console's vertical blank is slower, <see cref="TickRate"/>,
/// which is why the console plays the sequences slower than their tempo marks.</item>
/// </list>
/// <para>Host routines. The driver's only runtime-library call besides BIOS functions and critical sections (which the
/// sandbox answers itself) is DMACallback (0x800E2560, through libetc's table), answered with <c>add_return</c>. Its SPU
/// transfer, 0x800E8BB0 (direction, RAM address, length, SPU address), marks the driver busy (+0x20 of its state) and
/// programs DMA channel 4, which the sandbox runs as the hardware does; loads made while it is busy are queued (+0x39)
/// and the DMA interrupt handler, 0x800E7F88, clears the mark and starts the next. The host enables the channel's
/// interrupt in DICR as libetc does at boot and, as the interrupt controller would, answers each finished transfer
/// after the driver call that started it by acknowledging its DICR flag and calling the handler. The sandbox cannot
/// interrupt a call, so the one routine that waits for a transfer to finish, 0x800E93CC (whether the driver is busy;
/// its start polls it after sending a block of silence), is answered with <c>add_return</c> as not busy.</para>
/// </remarks>
public sealed partial class SoundDriver : Node
{
    public const int SampleRate = 44100, Voices = 24;

    /// <summary>The NTSC vertical blank the driver is ticked on: the 53.693175 MHz video clock over 3413 clocks a line and
    /// 263 lines a frame.</summary>
    public const double TickRate = 53_693_175.0 / (3413 * 263);

    /// <summary>The address below which the game decompresses the sequence it plays (0x800345E0); the sequence ends at
    /// the next 16-byte boundary below it.</summary>
    public const long SequenceEnd = 0x80145000;

    private const long Budget = 4_000_000;
    private const long Start = 0x800E8D50, MainVolume = 0x800E9E80, CdInput = 0x800EA3BC, CdVolume = 0x800EA4D4, ReverbMode = 0x800E9A6C, ReverbDepth = 0x800E9B30, EffectVoices = 0x800E99C8;
    private const long LoadBankRoutine = 0x800E9404, FreeBankRoutine = 0x800E9674, BankVolumeRoutine = 0x800EA0E8;
    private const long OpenSequenceRoutine = 0x800E9758, StartSequenceRoutine = 0x800EA58C, StopSequenceRoutine = 0x800EA63C, CloseSequenceRoutine = 0x800E996C;
    private const long SequenceVolumeRoutine = 0x800E9EC8, MoveSequenceVolume = 0x800EAA20, SequenceStateRoutine = 0x800EAB84;
    private const long PlayEffectRoutine = 0x800EACF0, StopEffectRoutine = 0x800EADD4, Tick = 0x800E31B8;
    private const long DmaCallback = 0x800E2560, TransferBusy = 0x800E93CC, DmaInterrupt = 0x800E7F88;
    /// <summary>DICR's top two bytes: bit 20 (0x10 of the third byte) enables channel 4's interrupt and bit 23 (0x80) is
    /// the master enable; bit 28 (0x10 of the fourth byte) is channel 4's flag, cleared by writing 1.</summary>
    private const long DicrEnables = 0x1F8010F6, DicrFlags = 0x1F8010F7;
    private const byte Channel4Enables = 0x90, Channel4Flag = 0x10;
    /// <summary>Where the game's loaders keep a bank's samples while they are transferred (the field's image area).</summary>
    private const long Staging = 0x801A8000;
    /// <summary>The sequence records: 24 of 0x120 bytes; +0x0C is the read offset into the sequence.</summary>
    private const long Sequences = 0x8012FE58;
    private const int SequenceRecord = 0x120;
    /// <summary>The sandbox's stack top: the fifth and sixth arguments of a call are at +0x10 and +0x14.</summary>
    private const long StackArguments = 0x801FF010;

    // The sandbox's methods, named once.
    private static readonly StringName AddReturnMethod = "add_return", CallMethod = "call", GetLastErrorMethod = "get_last_error", LoadExecutableMethod = "load_executable",
        ReadMemoryMethod = "read_memory", RenderMethod = "render", WriteMemoryMethod = "write_memory";

    private GodotObject? _sandbox;
    private AudioStreamGeneratorPlayback? _playback;
    private long _tick;
    private double _owed;

    /// <summary>The failure that stopped the driver, if any; the game then goes on silent.</summary>
    public string Failure { get; private set; } = "";

    /// <summary>The vertical blanks the driver has been ticked.</summary>
    public long Ticks => _tick;

    private bool Running => _sandbox != null && Failure.Length == 0;

    /// <summary>Starts the driver as the game does at boot (0x8003442C).</summary>
    public void Boot(byte[] executable)
    {
        if (!ClassDB.ClassExists("NativePs1AudioSandbox")) throw new InvalidDataException("The shared engine's audio sandbox is unavailable.");
        _sandbox = ClassDB.Instantiate("NativePs1AudioSandbox").AsGodotObject();
        if (!_sandbox.Call(LoadExecutableMethod, executable).AsBool()) throw new InvalidDataException("The game executable could not be loaded for its sound driver.");
        _sandbox.Call(AddReturnMethod, DmaCallback, 0);
        _sandbox.Call(AddReturnMethod, TransferBusy, 0);
        _sandbox.Call(WriteMemoryMethod, DicrEnables, new byte[] { Channel4Enables });
        Run(() =>
        {
            Call(Start);
            Call(MainVolume, 0x60, 0x60);
            Call(CdInput, 1, 1);
            Call(CdVolume, 0x50, 0x50);
            Call(ReverbMode, 4);
            Call(ReverbDepth, 0x20, 0x20);
            Call(EffectVoices, 12);
        });
    }

    public override void _Ready()
    {
        // The Dummy driver takes no frames: there is no output to feed, and the driver keeps time instead (_Process).
        if (AudioServer.GetDriverName() == "Dummy") return;
        var stream = new AudioStreamGenerator { MixRate = SampleRate, BufferLength = 0.15f };
        var player = new AudioStreamPlayer { Name = "Output", Stream = stream, Bus = "Master" };
        AddChild(player);
        player.Play();
        _playback = player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public override void _ExitTree()
    {
        _playback?.Dispose();
        _sandbox?.Dispose();
    }

    /// <summary>
    /// Runs the driver for the frames the output can take. Without an audio device (the Dummy driver takes nothing),
    /// it keeps time with the game instead, so the music still moves on.
    /// </summary>
    public override void _Process(double delta)
    {
        if (!Running) return;
        bool device = _playback != null;
        _owed = device ? _playback!.GetFramesAvailable() : Math.Min(_owed + delta * SampleRate, SampleRate / 4.0);
        while (Running && _owed >= FramesOf(_tick))
        {
            byte[] samples = Advance();
            int count = samples.Length / 4;
            _owed -= count;
            if (!device || count == 0) continue;
            var frames = new Vector2[count];
            for (int i = 0; i < count; i++)
                frames[i] = new Vector2(BitConverter.ToInt16(samples, i * 4) / 32768f, BitConverter.ToInt16(samples, i * 4 + 2) / 32768f);
            _playback!.PushBuffer(frames);
        }
    }

    private static int FramesOf(long tick) => (int)((long)Math.Floor((tick + 1) * SampleRate / TickRate) - (long)Math.Floor(tick * SampleRate / TickRate));

    /// <summary>One vertical blank: the driver's tick, then that blank's 44.1 kHz stereo (little-endian int16 pairs).</summary>
    public byte[] Advance()
    {
        if (!Running) return Array.Empty<byte>();
        int count = FramesOf(_tick);
        byte[] samples = Array.Empty<byte>();
        Run(() =>
        {
            Call(Tick);
            samples = _sandbox!.Call(RenderMethod, count).AsByteArray();
        });
        _tick++;
        return samples;
    }

    /// <summary>
    /// Loads a bank as the game's loaders do: its header block to <paramref name="header"/> in RAM, where the driver
    /// reads it while it plays, and its samples to the loaders' staging area, then 0x800E9404, which sends the samples to
    /// SPU memory at <paramref name="spuAddress"/> by DMA (see the remarks). Returns the driver's bank number, or -1.
    /// </summary>
    public int LoadBank(SoundBank bank, long header, int spuAddress)
    {
        if (!Running) return -1;
        int number = -1;
        Run(() =>
        {
            _sandbox!.Call(WriteMemoryMethod, header, bank.Header);
            _sandbox.Call(WriteMemoryMethod, Staging, bank.Samples);
            number = (short)Call(LoadBankRoutine, Staging, header, spuAddress);
        });
        return number;
    }

    /// <summary>Frees a bank's number (0x800E9674).</summary>
    public void FreeBank(int bank)
    {
        if (Running && bank >= 0) Run(() => Call(FreeBankRoutine, bank));
    }

    /// <summary>Sets a bank's volume, 0 to 127 (0x800EA0E8), as the game does after loading a sound-effect bank.</summary>
    public void BankVolume(int bank, int volume)
    {
        if (Running && bank >= 0) Run(() => Call(BankVolumeRoutine, bank, Math.Clamp(volume, 0, 127)));
    }

    /// <summary>
    /// Plays a sequence on a bank as the game does (0x800345E0, then 0x80034BF8 on its next frame): the sequence is
    /// written to end at the 16-byte boundary below <see cref="SequenceEnd"/>, opened (0x800E9758), set to volume 127
    /// (0x800E9EC8) and started (0x800EA58C). Returns its handle, or -1.
    /// </summary>
    public int PlaySequence(int bank, SoundSequence sequence)
    {
        if (!Running || bank < 0) return -1;
        int handle = -1;
        Run(() =>
        {
            long at = SequenceEnd - (sequence.Data.Length + 15 & ~15);
            _sandbox!.Call(WriteMemoryMethod, at, sequence.Data);
            handle = (short)Call(OpenSequenceRoutine, bank, at);
            if (handle < 0) return;
            Call(SequenceVolumeRoutine, handle, 0x7F);
            Call(StartSequenceRoutine, handle);
        });
        return handle;
    }

    /// <summary>
    /// Stops a sequence at once and closes it (0x800EA63C with 1, then 0x800E996C), as the game's 0x8003481C does, and
    /// ends the volume fade the record may still carry: the driver keeps the fade in the record (the pending flag +0x8E,
    /// the target volume +0x9E, the steps left +0xAE, the steps +0xBE, the old volume +0xCE, the pending stop +0x3A and
    /// the note-on flag +0x3C) and neither the stop nor the close clears it, so a record that is opened again would
    /// carry the old fade into the new sequence and fade it out (the Withered Ruins' theme died two seconds after the
    /// truck scene's fade-out, 0x1D 0x010000, had been cut short by the room change). The fade ends with the music it
    /// fades, so the record is cleared here.
    /// </summary>
    public void StopSequence(int handle)
    {
        if (!Running || handle < 0) return;
        Run(() =>
        {
            Call(StopSequenceRoutine, handle, 1);
            Call(CloseSequenceRoutine, handle);
            EndFade(handle);
        });
    }

    /// <summary>Clears the volume fade a record carries (see <see cref="StopSequence"/>).</summary>
    private void EndFade(int handle)
    {
        long record = Sequences + handle * SequenceRecord;
        foreach (int at in new[] { 0x3A, 0x3C, 0x8E, 0x9E, 0xAE, 0xBE, 0xCE })
            _sandbox!.Call(WriteMemoryMethod, record + at, new byte[] { 0 });
    }

    /// <summary>
    /// Moves a sequence's volume to <paramref name="target"/> (0 to 127) over <paramref name="steps"/> frames
    /// (0x800EAA20). A target of 0 also marks the sequence to stop when the fade ends (+0x3A).
    /// </summary>
    public void MoveVolume(int handle, int steps, int target)
    {
        if (Running && handle >= 0) Run(() => Call(MoveSequenceVolume, handle, steps, target));
    }

    /// <summary>Whether a sequence plays (bit 0 of 0x800EAB84's answer).</summary>
    public bool Playing(int handle)
    {
        if (!Running || handle < 0) return false;
        int state = 0;
        Run(() => state = Call(SequenceStateRoutine, handle));
        return (state & 1) != 0;
    }

    /// <summary>A sequence's read offset (+0x0C of its record), which goes back when the sequence loops.</summary>
    public int Position(int handle)
    {
        if (!Running || (uint)handle >= Voices) return -1;
        return BitConverter.ToInt32(Memory(Sequences + handle * SequenceRecord + 0x0C, 4));
    }

    /// <summary>Plays sound effect <paramref name="effect"/> of a bank as the game does (0x800EACF0 with 0x1000 for its
    /// three scales). Returns the effect's handle, or -1.</summary>
    public int PlayEffect(int bank, int effect)
    {
        if (!Running || bank < 0) return -1;
        int handle = -1;
        Run(() =>
        {
            _sandbox!.Call(WriteMemoryMethod, StackArguments, new byte[] { 0x00, 0x10, 0, 0, 0x00, 0x10, 0, 0 });
            handle = (short)Call(PlayEffectRoutine, bank, 0, effect, 0x1000);
        });
        return handle;
    }

    /// <summary>Stops a sound effect by its handle (0x800EADD4).</summary>
    public void StopEffect(int handle)
    {
        if (Running) Run(() => Call(StopEffectRoutine, handle));
    }

    /// <summary>Reads the driver's RAM (the executable's data, as the game's tables are read from it).</summary>
    public byte[] Memory(long address, int length) => _sandbox == null ? new byte[length] : _sandbox.Call(ReadMemoryMethod, address, length).AsByteArray();

    private void Run(Action action)
    {
        try { action(); }
        catch (InvalidDataException error) { Failure = error.Message; }
    }

    private int Call(long address, params long[] arguments)
    {
        var values = new int[arguments.Length];
        for (int i = 0; i < arguments.Length; i++) values[i] = unchecked((int)arguments[i]);
        int result = Enter(address, values);
        while ((_sandbox!.Call(ReadMemoryMethod, DicrFlags, 1).AsByteArray()[0] & Channel4Flag) != 0)
        {
            _sandbox.Call(WriteMemoryMethod, DicrFlags, new byte[] { Channel4Flag });
            Enter(DmaInterrupt, Array.Empty<int>());
        }
        return result;
    }

    /// <summary>Runs one driver routine in the sandbox.</summary>
    private int Enter(long address, int[] arguments)
    {
        int result = _sandbox!.Call(CallMethod, address, arguments, Budget).AsInt32();
        string error = _sandbox.Call(GetLastErrorMethod).AsString();
        if (error.Length != 0) throw new InvalidDataException("The sound driver failed: " + error);
        return result;
    }
}
