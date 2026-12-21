// SPDX-License-Identifier: AGPL-3.0-only
using System;

namespace Wol.Games.Wild2.Events;

/// <summary>The prologue slots' routines' own state: slot 1 (Lilka's), slot 24 (Brad's) and slot 70 (Ashley's).
/// Established by reading the routines' code (the user's allowed last resort) and written independently.</summary>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The globals slot 24's angle task routine (0xba41bdc7fecafeab) leaves for its task: the angle of render point B
    /// seen from point A in the y–z plane (slot +0xF164: atan2(-(B.y - A.y), B.z - A.z), 4096 a turn, 0..4095), two
    /// words it clears (+0xF168, +0xF16C) and the distance between the points in that plane (+0xF170).
    /// </summary>
    public int Slot24Angle, Slot24WordF168, Slot24WordF16C, Slot24Distance;

    /// <summary>
    /// Slot 24's angle task routine: starts <paramref name="task"/> in the first free record with its record word +0x02
    /// set to 1, and measures render point A to point B for it (<see cref="Slot24Angle"/>, <see cref="Slot24Distance"/>).
    /// With no free record it does nothing.
    /// </summary>
    public void StartSlot24AngleTask(FieldWorld world, int task)
    {
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 1] = 1;
        int dy = world.RenderPointBY - world.RenderPointAY, dz = world.RenderPointBZ - world.RenderPointAZ;
        Slot24Angle = (short)(FieldWorld.Atan2(-dy, dz) & 0xFFF);
        Slot24WordF168 = 0; Slot24WordF16C = 0;
        Slot24Distance = (int)Math.Sqrt((double)dy * dy + (double)dz * dz);
    }

    /// <summary>
    /// Slot 1's actor 85 toggle(task) (2 sites): stops the task if a record runs it. Otherwise it starts the task in the
    /// first free record with its record word +0x04 cleared, clears var[0], sets the model scale of actor 85 to 5120 on
    /// each axis (1.25) and clears its +0x4A. With no free record retail writes past its record table; here nothing
    /// happens then.
    /// </summary>
    public void ToggleSlot1Actor85(FieldWorld world, int task)
    {
        if (FindTask((short)task) is var running and >= 0) { Tasks[running] = 0; return; }
        int record = StartTask(task);
        if (record < 0) return;
        RecordWords[record, 2] = 0;
        world.Variables[0] = 0;
        var actor = world.Actor(85);
        actor.ScaleX = actor.ScaleY = actor.ScaleZ = 5120;
        actor.Word4A = 0;
    }

    /// <summary>Slot 70's 64 converging sparks (8 bytes at slot +0xB080): a start point in map units (x, y, z) and the
    /// progress (+6; 0 free), which its task start clears and its task 8 (<see cref="Slot70Sparks"/>) runs.</summary>
    public readonly short[,] Slot70Entries = new short[64, 4];

    /// <summary>Slot 70's task start(task): starts the task in the first free record and, when one was free, clears
    /// <see cref="Slot70Entries"/>.</summary>
    public void StartSlot70Task(int task)
    {
        if (StartTask(task) < 0) return;
        Array.Clear(Slot70Entries);
    }

    /// <summary>
    /// Slot 24's rain, task 2 (0x0ce00e6c8449f88a), over the falling particles <see cref="Particles"/> that
    /// <see cref="StartParticles"/> sets up; it never ends its task. Each frame:
    /// <list type="bullet">
    /// <item>Up to ten free particles start falling (state 1) at x and z within -256..255 of a centre and y 256 above
    /// it: the camera's focus target in map units (rounded toward zero) when <see cref="FieldWorld.FieldMode"/> has bit
    /// 2, otherwise the camera's <see cref="FieldCamera.Point14"/> (low halfwords), as slot 17's flakes take theirs.
    /// Each offset is r % 512 of a fresh draw of the game's random generator (whose sequence is the retail's own:
    /// <see cref="FieldWorld.NextRandom"/>), x first.</item>
    /// <item>A falling particle is a gouraud semi-transparent line (GP0 0x52) from its point in (0x3F, 0x64, 0x7F) to 32
    /// above it in (0x1F, 0x32, 0x3F), then falls 20; once its y passes <see cref="ParticleGround"/> it splashes
    /// (state 2).</item>
    /// <item>A splashing particle, while <see cref="ParticleLanding"/> is not 0, is two one-pixel dots in (0x3F, 0x64,
    /// 0x7F) at its projected point plus (∓state / 2, -state / 2); its state counts up and at 6 it is free.</item>
    /// </list>
    /// The draw-mode word the handler links last, so the GPU meets it first, is 0xE1000200: its lines and dots blend by
    /// rule 0 (<see cref="ScreenBlend.Average"/>). Established from the handler's code (the user's allowed last resort).
    /// </summary>
    /// <remarks>Slot 2's task 1 (0xdb03d239f6b1262e, T'Bok's rain on Brad's arrival) is the same routine over its own
    /// table (0x801548A0): the same counts, colours, fall, splash and draw mode (read from its code).</remarks>
    [FieldTaskHandler("slot24.rain", 0x0ce00e6c8449f88aul, 0xdb03d239f6b1262eul)]
    internal bool RainHandler(FieldWorld world, int record)
    {
        var camera = world.Camera;
        bool focus = (world.FieldMode & 2) != 0;
        int cx = focus ? camera.FocusTarget.X / 256 : (ushort)camera.Point14.X;
        int cy = focus ? camera.FocusTarget.Y / 256 : (ushort)camera.Point14.Y;
        int cz = focus ? camera.FocusTarget.Z / 256 : (ushort)camera.Point14.Z;
        for (int started = 0; started < RainStartsPerFrame; started++)
        {
            int free = -1;
            for (int i = 0; i < ParticleCount && free < 0; i++) if (Particles[i, 3] == 0) free = i;
            if (free < 0) continue;
            Particles[free, 0] = (short)(cx - 256 + world.NextRandom(32768) % 512);
            Particles[free, 2] = (short)(cz - 256 + world.NextRandom(32768) % 512);
            Particles[free, 1] = (short)(cy - 256);
            Particles[free, 3] = 1;
        }
        var bright = new ScreenColor(0x3F, 0x64, 0x7F);
        var dim = new ScreenColor(0x1F, 0x32, 0x3F);
        for (int i = 0; i < ParticleCount; i++)
        {
            short state = Particles[i, 3];
            if (state == 0) continue;
            var at = new TaskPoint(Particles[i, 0], Particles[i, 1], Particles[i, 2]);
            if (state == 1)
            {
                Draws.Add(new TaskWorldLine(new(at, bright), new(at with { Y = (short)(at.Y - 32) }, dim), ScreenBlend.Average));
                Particles[i, 1] = (short)(Particles[i, 1] + 20);
                if (ParticleGround < Particles[i, 1]) Particles[i, 3] = 2;
                continue;
            }
            if (ParticleLanding != 0)
            {
                short half = (short)(state / 2);
                Draws.Add(new TaskPointDot(at, (short)-half, (short)-half, bright, ScreenBlend.Average));
                Draws.Add(new TaskPointDot(at, half, (short)-half, bright, ScreenBlend.Average));
            }
            Particles[i, 3] = (short)(state + 1);
            if (Particles[i, 3] >= 6) Particles[i, 3] = 0;
        }
        // After the falling lines and splashes, retail links a full-screen semi-transparent flat quad (GP0 0x2A,
        // RGB (0x00, 0x10, 0x30), draw mode 0xE1000200 / ScreenBlend.Average; slot 24 0x80152eb8..0x80152f78).
        var wash = new ScreenColor(0x00, 0x10, 0x30);
        Draws.Add(new ScreenColourQuad(new(0, 0, wash), new(320, 0, wash), new(0, 224, wash), new(320, 224, wash), ScreenBlend.Average));
        return true;
    }

    private const int RainStartsPerFrame = 10;

    /// <summary>
    /// Slot 24's task 9 (0x802cf373ac4a6a16): waits until the actor that <see cref="StartSlot24WordTask"/> named
    /// (<see cref="Slot24Word"/>, looked up as <see cref="FieldWorld.Actor(int)"/>) stands at x 352 map units or more
    /// (rounded toward zero), then clears var[0] and ends. Established from the handler's code (the user's allowed last
    /// resort).
    /// </summary>
    [FieldTaskHandler("slot24.actor_past_x", 0x802cf373ac4a6a16ul)]
    internal bool Slot24ActorPastX(FieldWorld world, int record)
    {
        if (world.Actor(Slot24Word).Position.X / 256 < 352) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>Slot 24's task 10 (0x1b442d6978e68c8f): while the camera's yaw target is above 0 it turns it 4 lower each
    /// frame; it never ends its task. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot24.yaw_down", 0x1b442d6978e68c8ful)]
    internal bool Slot24YawDown(FieldWorld world, int record)
    {
        if (world.Camera.YawTarget > 0) world.Camera.YawTarget -= 4;
        return true;
    }

    /// <summary>Slot 24's task 15 (0x06dc8d84b39baeb9): looks actor 77 up (<see cref="FieldWorld.Actor(int)"/>) and does
    /// nothing with it; the task runs on. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot24.idle_lookup", 0x06dc8d84b39baeb9ul)]
    internal bool Slot24IdleLookup(FieldWorld world, int record)
    {
        world.Actor(77);
        return true;
    }

    /// <summary>Slot 24's task 1 (0x23466c67052fc5d7): while the camera's distance target is 385 or more it draws in by 16
    /// a frame; below that it clears var[0] and ends. Established from the handler's code (the user's allowed last
    /// resort).</summary>
    [FieldTaskHandler("slot24.distance_in", 0x23466c67052fc5d7ul)]
    internal bool Slot24DistanceIn(FieldWorld world, int record)
    {
        if (world.Camera.DistanceTarget >= 385) { world.Camera.DistanceTarget -= 16; return true; }
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>
    /// Slot 24's task 11 (0x74c5a340d9f7d0c2): turns the camera's yaw target 32 toward 0 each frame (down from 1..2047,
    /// up from 2048 and above, read as a signed halfword), and once it is 0 clears var[0] and ends. Established from
    /// the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.yaw_to_zero", 0x74c5a340d9f7d0c2ul)]
    internal bool Slot24YawToZero(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if ((uint)((ushort)camera.YawTarget - 1) < 2047) camera.YawTarget -= 32;
        if (camera.YawTarget >= 2048) camera.YawTarget += 32;
        if (camera.YawTarget != 0) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>Slot 24's counter at 0x801534DC (starts 0), which only <see cref="Slot24ActorDrift"/> uses.</summary>
    public int Slot24DriftCount;

    /// <summary>
    /// Slot 24's task 31 (0xf5a87fbc2f6a8c41): while its counter is below 28, actor 52 moves along z by
    /// counter × 160 / 28 (24.8 units, rounded toward zero); the counter runs 0..35 and starts again. The task runs on.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.actor_drift", 0xf5a87fbc2f6a8c41ul)]
    internal bool Slot24ActorDrift(FieldWorld world, int record)
    {
        var actor = world.Actor(52);
        if (Slot24DriftCount < 28) actor.Position.Z += Slot24DriftCount * 160 / 28;
        if (Slot24DriftCount == 35) Slot24DriftCount = 0;
        Slot24DriftCount++;
        return true;
    }

    /// <summary>
    /// One of slot 24's two model sways: a value its launcher stores, an amplitude, an angle and the last rotation it
    /// gave. Sway X (globals 0x80154178, 0x8015417A, 0x80153D30, 0x80154180) is task 14's; sway Z (0x8015417C,
    /// 0x8015417E, 0x80153D32, 0x80154184) task 13's. Sway Z's value also lets both decay.
    /// </summary>
    public sealed class Slot24Sway
    {
        public short Value, Amplitude, Angle, Rotation;
    }

    public readonly Slot24Sway Slot24SwayX = new(), Slot24SwayZ = new();

    /// <summary>
    /// C0189(task, value), slot 24's two sway launchers (one fingerprint, 8 sites: 0x8014C548 for sway X, 0x8014C400 for
    /// sway Z, the same code over their own globals): when the task runs, the amplitude becomes 128 and the value is
    /// stored. Otherwise, when a record is free, starts it, clears the rotation and the angle, sets the amplitude to 128
    /// and stores the value; with no free record nothing changes.
    /// </summary>
    public void StartSlot24Sway(Slot24Sway sway, int task, int value)
    {
        if (FindTask(task) < 0)
        {
            if (StartTask(task) < 0) return;
            sway.Rotation = 0; sway.Angle = 0;
        }
        sway.Amplitude = 128;
        sway.Value = (short)value;
    }

    /// <summary>One frame of a sway of actor 77's model: the rotation is sin(angle) × amplitude / 4096, the angle steps on
    /// and, while sway Z's value is not 0, the amplitude falls by 1; at amplitude 0 the task ends.</summary>
    private bool StepSway(Slot24Sway sway, int step, out short rotation)
    {
        rotation = sway.Rotation = (short)(Sine(sway.Angle) * sway.Amplitude >> 12);
        sway.Angle += (short)step;
        if (Slot24SwayZ.Value != 0) sway.Amplitude--;
        return sway.Amplitude != 0;
    }

    /// <summary>Slot 24's task 13 (0x6253920c33c32452): sway Z on actor 77's model z rotation, the angle 64 a frame.
    /// Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot24.sway_z", 0x6253920c33c32452ul)]
    internal bool Slot24SwayZHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(77);
        bool running = StepSway(Slot24SwayZ, 64, out short rotation);
        actor.RotationZ = rotation;
        return running;
    }

    /// <summary>Slot 24's task 14 (0xf41a5b50e74993e5): sway X on actor 77's model x rotation, the angle 32 a frame.
    /// Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot24.sway_x", 0xf41a5b50e74993e5ul)]
    internal bool Slot24SwayXHandler(FieldWorld world, int record)
    {
        var actor = world.Actor(77);
        bool running = StepSway(Slot24SwayX, 32, out short rotation);
        actor.RotationX = rotation;
        return running;
    }

    /// <summary>
    /// Slot 24's task 16 (0xd218699ff72910d9): sweeps the camera's yaw target round to 2560 by 32 a frame. In order: from
    /// 513..2559 (unsigned) it turns up; below 513 (signed) it turns down; above 2560 down; a yaw of 0 becomes 4096;
    /// at exactly 2560 it clears var[0] and ends. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.yaw_sweep", 0xd218699ff72910d9ul)]
    internal bool Slot24YawSweep(FieldWorld world, int record)
    {
        var camera = world.Camera;
        if ((uint)((ushort)camera.YawTarget - 513) < 2047) camera.YawTarget += 32;
        if (camera.YawTarget < 513) camera.YawTarget -= 32;
        if (camera.YawTarget >= 2561) camera.YawTarget -= 32;
        if (camera.YawTarget == 0) camera.YawTarget = 4096;
        if (camera.YawTarget != 2560) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>Slot 70's task 9 (0xf50659e254ed60a7): the camera's focus target sinks by 4 field units (1024 in 24.8) a frame; the
    /// task runs on. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot70.focus_sink", 0xf50659e254ed60a7ul)]
    internal bool Slot70FocusSink(FieldWorld world, int record)
    {
        world.Camera.FocusTarget.Y -= 1024;
        return true;
    }

    /// <summary>Slot 70's tilt speed (0x8014F068, starts 0), which only <see cref="Slot70Tilt"/> uses.</summary>
    public int Slot70TiltSpeed;

    /// <summary>
    /// Slot 70's task 12 (0x1f8156e4b5d738df): actor 24's model tips forward (x rotation) by the tilt speed each frame; the speed
    /// grows by 1 on frames whose <see cref="FieldWorld.HandlerPhase"/> is not 0, up to 24. Once the rotation reaches 891
    /// the task clears var[0] and ends. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot70.tilt", 0x1f8156e4b5d738dful)]
    internal bool Slot70Tilt(FieldWorld world, int record)
    {
        var actor = world.Actor(24);
        actor.RotationX += (short)Slot70TiltSpeed;
        if (Slot70TiltSpeed < 24 && world.HandlerPhase != 0) Slot70TiltSpeed++;
        if (actor.RotationX < 891) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>
    /// Slot 70's object handler 3 (0xf62810d6b803c7cd), run for an object of the actor table (<see cref="RunObjects"/>, the
    /// <paramref name="record"/> is the object's table index): objects 18..23 keep to actor 17 at (x, z) offsets (72, 24),
    /// (72, -24), (-8, 24), (-8, -24), (-32, 24), (-32, -24) field units, any other at (0, 0), and 14 units above it; when
    /// actor 17 stands at x 2304 exactly the x is 384 plus the offset instead. The object's model x and y rotation
    /// become 0 and its z rotation turns by 256 a frame. Established from the handler's code (the user's allowed last
    /// resort).
    /// </summary>
    [FieldTaskHandler("slot70.follow_17", 0xf62810d6b803c7cdul)]
    internal bool Slot70Follow17(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        var leader = world.Actor(17).Position;
        var (dx, dz) = self.Id switch
        {
            18 => (72, 24), 19 => (72, -24), 20 => (-8, 24), 21 => (-8, -24), 22 => (-32, 24), 23 => (-32, -24),
            _ => (0, 0),
        };
        int x = leader.X / 256 == 2304 ? (dx << 8) + (384 << 8) : leader.X + (dx << 8);
        self.Position.Set(x, leader.Y - 3584, leader.Z + (dz << 8));
        self.RotationX = 0; self.RotationY = 0;
        self.RotationZ += 256;
        return true;
    }

    /// <summary>Slot 70's colour actor (0x80150078): set with task 13 by the slot's launcher at 0x80148110 (task, actor),
    /// which no reached script calls.</summary>
    public int Slot70ColourActor;

    /// <summary>
    /// Slot 70's task 13 (0x882df773bafceabd): the colour actor's model colour bytes (motion player +0x1D..+0x1F,
    /// <see cref="FieldActor.ModelRed"/>…) each rise by 2 a frame, and actor 1's too while the colour actor is 13; once
    /// the colour actor's red passes 128 the task clears var[0] and ends. Established from the handler's code (the user's
    /// allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot70.brighten", 0x882df773bafceabdul)]
    internal bool Slot70Brighten(FieldWorld world, int record)
    {
        static void Brighten(FieldActor actor) { actor.ModelRed += 2; actor.ModelGreen += 2; actor.ModelBlue += 2; }
        var actor = world.Actor(Slot70ColourActor);
        Brighten(actor);
        if (Slot70ColourActor == 13) Brighten(world.Actor(1));
        if (actor.ModelRed < 129) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>Slot 70's task 14 (0x53d7ce3126c4e00a): every frame the whole picture loses (0, 16, 16) (a flat quad blended by
    /// subtraction, draw mode 0xE1000240): a red cast. The task runs on. Established from the handler's code (the user's
    /// allowed last resort).</summary>
    [FieldTaskHandler("slot70.red_cast", 0x53d7ce3126c4e00aul)]
    internal bool Slot70RedCast(FieldWorld world, int record)
    {
        var cyan = new ScreenColor(0, 16, 16);
        Draws.Add(new ScreenColourQuad(new(0, 0, cyan), new(320, 0, cyan), new(0, 224, cyan), new(320, 224, cyan), ScreenBlend.Subtract));
        return true;
    }

    /// <summary>The ring object's two counters (slot 23: 0x80151134 and 0x80151138; slot 25: 0x80151128 and 0x8015112C), which
    /// only <see cref="RingObject"/> uses.</summary>
    public int RingObjectWord, RingObjectRadius;

    /// <summary>
    /// The ring object, an object handler (slot 23's handler 15; slot 25's handler 26, the same code over its own globals; 0x3f94ad7fe8aca74a) run for an object of the actor table (<paramref name="record"/> is its
    /// index): while the leader stands in contact with an actor of the object's id (<see cref="FieldWorld.LeaderWord20"/>,
    /// 1-based), its two counters rise by 2 and 3; every frame both fall by 1, then are kept to 20..40 and 0..16. They
    /// become the ring's <see cref="ActorRing.Word2E"/> and <see cref="ActorRing.Radius"/>. The object's model x and z
    /// scale take the low half of <see cref="RingCurtainGrowth"/> and its y scale 4096 more than the high half.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("ring_object", 0x3f94ad7fe8aca74aul)]
    internal bool RingObject(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        int touched = world.LeaderWord20;
        if (touched > 0 && touched <= world.Actors.Count && world.Actors[touched - 1].Id == self.Id)
        {
            RingObjectWord += 2; RingObjectRadius += 3;
        }
        RingObjectWord = Math.Clamp(RingObjectWord - 1, 20, 40);
        RingObjectRadius = Math.Clamp(RingObjectRadius - 1, 0, 16);
        Ring.Radius = RingObjectRadius;
        Ring.Word2E = (short)RingObjectWord;
        self.ScaleX = self.ScaleZ = (short)RingCurtainGrowth;
        self.ScaleY = (short)((RingCurtainGrowth >> 16) + 4096);
        return true;
    }

    /// <summary>Whether the leader stands at <paramref name="actor"/>'s height and within 32 map units of it in x and z
    /// (whole map units, rounded toward zero): the trigger of slot 23's falling and rising blocks.</summary>
    private static bool LeaderOver(FieldWorld world, FieldActor actor)
    {
        var leader = world.Leader.Position;
        var at = actor.Position;
        return Math.Abs(leader.X / 256 - at.X / 256) <= 32 && leader.Y / 256 == at.Y / 256 && Math.Abs(leader.Z / 256 - at.Z / 256) <= 32;
    }

    /// <summary>
    /// Slot 23's object handler 3 (0x5d58453ca854f6d7), a falling block, over the object's state (<see cref="FieldActor.Byte49"/>)
    /// and speed (<see cref="FieldActor.Word4A"/>): in state 0, once the leader stands over it (<see cref="LeaderOver"/>),
    /// state 1 starts with speed 0 and <see cref="FieldWorld.ServiceByte7C"/> becomes 44. In state 1 it moves down by the
    /// speed (24.8), which grows by 512 a frame; below y 256 it blinks (<see cref="FieldActor.Word1E"/> toggles each
    /// frame) and below 512 it is gone (Word1E 0). Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.falling_block", 0x5d58453ca854f6d7ul)]
    internal bool Slot23FallingBlock(FieldWorld world, int record)
    {
        var block = world.Actors[record];
        if (block.Byte49 == 0)
        {
            if (!LeaderOver(world, block)) return true;
            block.Byte49 = 1; block.Word4A = 0;
            world.ServiceByte7C = 44;
            return true;
        }
        if (block.Byte49 != 1) return true;
        block.Position.Y += block.Word4A;
        block.Word4A += 512;
        if (block.Position.Y / 256 >= 257) block.Word1E ^= 1;
        if (block.Position.Y / 256 >= 513) block.Word1E = 0;
        return true;
    }

    /// <summary>
    /// Slot 23's object handler 2 (0x12e12b16d107acea), a rising block: in state 0, unless <see cref="FieldWorld.ServiceWordB4"/>
    /// has bit 0x02000000, once the leader stands over it state 1 starts with speed 0, its box sizes are cleared and
    /// <see cref="FieldWorld.ServiceByte7C"/> becomes 44. In state 1 it moves by the speed (24.8), which grows by 512 a
    /// frame, until it is at y -31 or below (screen up) no more: then it stands at y -32, state 2 starts with the counter
    /// 0 and it launches slot 23's burst at itself 32 lower (<see cref="StartSlot23Burst"/>, task 16). In state 2 it
    /// blinks (<see cref="FieldActor.Word1E"/> toggles) for 30 frames, then is gone. Established from the handler's code
    /// (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.rising_block", 0x12e12b16d107aceaul)]
    internal bool Slot23RisingBlock(FieldWorld world, int record)
    {
        var block = world.Actors[record];
        switch (block.Byte49)
        {
            case 0:
                if ((world.ServiceWordB4 & 0x02000000) != 0 || !LeaderOver(world, block)) break;
                block.Byte49 = 1; block.Word4A = 0;
                block.BoxSizeX = block.BoxSizeY = block.BoxSizeZ = 0;
                world.ServiceByte7C = 44;
                break;
            case 1:
                block.Position.Y += block.Word4A;
                block.Word4A += 512;
                if (block.Position.Y / 256 < -31) break;
                block.Position.Y = -8192;
                block.Word4A = 0; block.Byte49 = 2;
                StartSlot23Burst(world, 16, block.Id, 0, 32, 0);
                break;
            case 2:
                block.Word1E ^= 1;
                block.Word4A++;
                if (block.Word4A >= 30) block.Word1E = 0;
                break;
        }
        return true;
    }

    /// <summary>One of slot 23's 48 burst entries (12 bytes at 0x80152200; +0 in use, the rest the handler's).</summary>
    public readonly short[,] Slot23BurstEntries = new short[48, 6];

    /// <summary>Slot 23's burst globals: the actor (0x801521FC), the centre in map units (0x80152440..44) and a word cleared on start (0x80151340).</summary>
    public int Slot23BurstActor, Slot23BurstWord;
    public short Slot23BurstX, Slot23BurstY, Slot23BurstZ;

    /// <summary>
    /// Slot 23's burst launcher (0x8014A8BC, called by the rising block): when a record runs the task, its id becomes
    /// -task. Otherwise, when a record is free, it starts the task, clears the 48 entries' in-use words, stores the actor
    /// and the actor's position in map units (rounded toward zero) plus the offset as the centre, and clears
    /// <see cref="Slot23BurstWord"/>. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void StartSlot23Burst(FieldWorld world, int task, int actor, int dx, int dy, int dz)
    {
        if (FindTask((short)task) is var running and >= 0) { Tasks[running] = (short)-task; return; }
        if (StartTask(task) < 0) return;
        for (int i = 0; i < 48; i++) Slot23BurstEntries[i, 0] = 0;
        Slot23BurstActor = actor;
        var at = world.Actor(actor).Position;
        Slot23BurstX = (short)(at.X / 256 + dx); Slot23BurstY = (short)(at.Y / 256 + dy); Slot23BurstZ = (short)(at.Z / 256 + dz);
        Slot23BurstWord = 0;
    }

    /// <summary>
    /// Slot 23's burst, task 16 (0x6b979c78029dbfc2), over <see cref="Slot23BurstEntries"/> (+0 in use, +1 age, +2..+4 the point
    /// in map units). Its counter (<see cref="Slot23BurstWord"/>) grows each frame; past 20 the record's id becomes -16
    /// and no more puffs start. While the id is positive, up to two free entries start a puff each frame at the centre
    /// with x and z moved by r % 32 - 16. Each puff in use is a <see cref="TaskDustPuff"/> in grey 128 - 4 × age, then
    /// drifts by ±1 in x and z (by the parity of a random draw) and rises by 2 (3 when the draw is 0); at age 24 it is
    /// free. With no puff left the task ends and every entry is freed. The game's random generator is the retail's own
    /// (<see cref="FieldWorld.NextRandom"/>). Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.burst", 0x6b979c78029dbfc2ul)]
    internal bool Slot23BurstHandler(FieldWorld world, int record)
    {
        if (++Slot23BurstWord > 20) Tasks[record] = -16;
        if (Tasks[record] > 0)
        {
            int started = 0;
            for (int i = 0; i < 48 && started < 2; i++)
            {
                if (Slot23BurstEntries[i, 0] != 0) continue;
                Slot23BurstEntries[i, 0] = 1; Slot23BurstEntries[i, 1] = 0;
                Slot23BurstEntries[i, 2] = (short)(Slot23BurstX + world.NextRandom(32768) % 32 - 16);
                Slot23BurstEntries[i, 3] = Slot23BurstY;
                Slot23BurstEntries[i, 4] = (short)(Slot23BurstZ + world.NextRandom(32768) % 32 - 16);
                started++;
            }
        }
        int alive = 0;
        for (int i = 0; i < 48; i++)
        {
            if (Slot23BurstEntries[i, 0] == 0) continue;
            alive++;
            byte grey = (byte)(128 - 4 * Slot23BurstEntries[i, 1]);
            Draws.Add(new TaskDustPuff(Slot23BurstEntries[i, 2], Slot23BurstEntries[i, 3], Slot23BurstEntries[i, 4], new ScreenColor(grey, grey, grey)));
            Slot23BurstEntries[i, 2] += (short)((world.NextRandom(32768) & 1) != 0 ? -1 : 1);
            Slot23BurstEntries[i, 3] += (short)(world.NextRandom(32768) != 0 ? -2 : -3);
            Slot23BurstEntries[i, 4] += (short)((world.NextRandom(32768) & 1) != 0 ? -1 : 1);
            if (++Slot23BurstEntries[i, 1] == 24) Slot23BurstEntries[i, 0] = 0;
        }
        if (alive > 0) return true;
        for (int i = 0; i < 48; i++) Slot23BurstEntries[i, 0] = 0;
        return false;
    }

    /// <summary>One of slot 23's four colour flashes (28 bytes at 0x80152730): the hue, the saturation and the speed the
    /// launcher gives, the level (+0x0C), in use (+0x0E), its backup line's index (+0x10) and the run it changes
    /// (+0x14: x, line, width).</summary>
    public sealed class Slot23Flash
    {
        public int Hue, Saturation, Speed, Backup;
        public short Level, Active, X, Line, Width;
    }

    public readonly Slot23Flash[] Slot23Flashes = [new(), new(), new(), new()];

    /// <summary>The next backup line's index (0x801527A0), cleared when the flash task starts.</summary>
    public int Slot23FlashBackups;

    /// <summary>
    /// Slot 23's flash launcher (0x3db49923f9546713; task, hue, saturation, speed, row, x in 16s, width in 16s): when the
    /// task does not run and a record is free, starts it, clears the backup count and frees the four flashes. Then the
    /// first free flash takes the run of colours at (16 × x, 479 + row), 16 × width long, with level 0 and the next backup
    /// line, and that run is backed up to line 448 + backup at x 0 (returned for the stage). With no free flash it does
    /// nothing. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public ClutEdit? StartSlot23Flash(int task, int hue, int saturation, int speed, int row, int x, int width)
    {
        if (FindTask((short)task) < 0 && StartTask(task) >= 0)
        {
            Slot23FlashBackups = 0;
            foreach (var each in Slot23Flashes) each.Active = 0;
        }
        var flash = Array.Find(Slot23Flashes, each => each.Active == 0);
        if (flash is null) return null;
        flash.Hue = hue; flash.Saturation = saturation; flash.Speed = speed; flash.Level = 0; flash.Active = 1;
        flash.Backup = Slot23FlashBackups++;
        flash.X = (short)(x << 4); flash.Line = (short)(479 + row); flash.Width = (short)(width << 4);
        return new ClutEdit(0, 448 + flash.Backup, flash.Width, 1, ClutOperation.CopyRows, SourceY: flash.Line, SourceX: flash.X);
    }

    /// <summary>
    /// Slot 23's flash, task 8 (0x57396f40a3701f64): each flash in use turns its run toward its hue by its level from the backup
    /// (<see cref="ClutOperation.BlendToHue"/>, as a <see cref="TaskClutEdit"/>), then its level grows by its speed; at
    /// 4096 the flash is free (its colours stay as they are). In a frame with no flash in use the task clears var[0] and
    /// ends. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.flash", 0x57396f40a3701f64ul)]
    internal bool Slot23FlashHandler(FieldWorld world, int record)
    {
        int used = 0;
        foreach (var flash in Slot23Flashes)
        {
            if (flash.Active == 0) continue;
            Draws.Add(new TaskClutEdit(new ClutEdit(flash.X, flash.Line, flash.Width, 1, ClutOperation.BlendToHue,
                SourceY: 448 + (short)flash.Backup, SourceX: 0, Hue: flash.Hue, Saturation: flash.Saturation, Level: flash.Level)));
            flash.Level = (short)(flash.Level + flash.Speed);
            if (flash.Level >= 4096) flash.Active = 0;
            used++;
        }
        if (used > 0) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>One of slot 23's 32 drifting objects (52 bytes at 0x80151348): in use (+0), age (+4), the point in map units
    /// (+8..+0C), the object made from <see cref="Resource"/> (+0x10, drawn by service-table entry 0x54) and three
    /// colour bytes (+0x2D..+0x2F). No routine of slot 23 that the scripts reach fills them.</summary>
    public sealed class Slot23Drifter
    {
        public short Active, Age, X, Y, Z;
        public int Resource;
        public byte Red, Green, Blue;
    }

    public readonly Slot23Drifter[] Slot23Drifters = Slot23MakeDrifters();
    private static Slot23Drifter[] Slot23MakeDrifters() { var all = new Slot23Drifter[32]; for (int i = 0; i < all.Length; i++) all[i] = new(); return all; }

    /// <summary>
    /// Slot 23's task 4 (0x15237f7ba945bed5), over <see cref="Slot23Drifters"/>: each one in use is drawn (<see cref="TaskObject"/>),
    /// ages by 1, moves by r % 3 - 1 in x and z (a third random draw is made between them and not used) and loses 1 of
    /// each non-zero colour byte. Then every entry whose age is above r % 32 + 60 is freed. With none in use the task
    /// ends. The game's random generator is the retail's own (<see cref="FieldWorld.NextRandom"/>). Established from the
    /// handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.drifters", 0x15237f7ba945bed5ul)]
    internal bool Slot23DriftersHandler(FieldWorld world, int record)
    {
        int used = 0;
        foreach (var drifter in Slot23Drifters)
        {
            if (drifter.Active != 0)
            {
                Draws.Add(new TaskObject(drifter.Resource, drifter.X, drifter.Y, drifter.Z, new ScreenColor(drifter.Red, drifter.Green, drifter.Blue)));
                drifter.Age++;
                used++;
                drifter.X += (short)(world.NextRandom(32768) % 3 - 1);
                world.NextRandom(32768);
                drifter.Z += (short)(world.NextRandom(32768) % 3 - 1);
                if (drifter.Red != 0) drifter.Red--;
                if (drifter.Green != 0) drifter.Green--;
                if (drifter.Blue != 0) drifter.Blue--;
            }
            if (world.NextRandom(32768) % 32 + 60 < drifter.Age) drifter.Active = 0;
        }
        return used > 0;
    }

    /// <summary>Slot 23's shade level (0x8015102C, starts 0), which only <see cref="Slot23Shade"/> uses.</summary>
    public int Slot23ShadeLevel;

    /// <summary>
    /// Slot 23's task 11 (0x71a0861f46169a41): a shade over a fixed patch of the room: the four field points the slot keeps at
    /// 0x80151030 (8 bytes apart; read from the installed slot) as a flat <see cref="TaskFieldQuad"/> in grey
    /// level × 255 / 4096, subtracted from the picture (draw mode 0xE1000240), linked by the average depth (the record's DepthBias applies to the last-vertex rule only; retail links this one at
    /// the average less 7). The
    /// level then grows by 48 a frame up to 4096; the task runs on. Established from the handler's code (the user's
    /// allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.shade", 0x71a0861f46169a41ul)]
    internal bool Slot23Shade(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the shade runs outside RunTasks");
        byte grey = (byte)(Slot23ShadeLevel * 255 / 4096);
        var colour = new ScreenColor(grey, grey, grey);
        var corners = new TaskVertex[4];
        for (int i = 0; i < 4; i++)
        {
            var at = slot.Image.Span[(Slot23ShadePoints + 8 * i)..];
            corners[i] = new TaskVertex(new TaskPoint(System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(at),
                System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(at[2..]), System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(at[4..])), colour);
        }
        Draws.Add(new TaskFieldQuad(corners[0], corners[1], corners[2], corners[3], ScreenBlend.Subtract, TaskQuadDepth.Average, -7));
        if (Slot23ShadeLevel < 4096) Slot23ShadeLevel += 48;
        if (Slot23ShadeLevel > 4096) Slot23ShadeLevel = 4096;
        return true;
    }

    /// <summary>The shade's points: slot offset 0xC030 (0x80151030).</summary>
    private const int Slot23ShadePoints = 0x0C030;

    /// <summary>Slot 23's diamonds' level (0x80151050, starts 0), which only <see cref="Slot23Diamonds"/> uses.</summary>
    public int Slot23DiamondLevel;

    /// <summary>
    /// Slot 23's task 12 (0xafc6e51407cdd31e): two opaque flat quads in grey level × 255 / 4096 at field points made from the
    /// four (x, y) pairs the slot keeps at 0x80151054 (8 bytes apart; read from the installed slot): one at (336 + x,
    /// y - 160, 704), its mirror at (304 - x, y - 160, 704), both linked at ordering-table entry 1 (over everything). The
    /// level then grows by 96 a frame up to 4096; the task runs on. Established from the handler's code (the user's
    /// allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.diamonds", 0xafc6e51407cdd31eul)]
    internal bool Slot23Diamonds(FieldWorld world, int record)
    {
        var slot = RunningSlot ?? throw new InvalidOperationException("the diamonds run outside RunTasks");
        byte grey = (byte)(Slot23DiamondLevel * 255 / 4096);
        var colour = new ScreenColor(grey, grey, grey);
        var right = new TaskVertex[4];
        var left = new TaskVertex[4];
        for (int i = 0; i < 4; i++)
        {
            var at = slot.Image.Span[(0x0C054 + 8 * i)..];
            int x = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(at), y = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(at[2..]);
            right[i] = new TaskVertex(new TaskPoint((short)(336 + x), (short)(y - 160), 704), colour);
            left[i] = new TaskVertex(new TaskPoint((short)(304 - x), (short)(y - 160), 704), colour);
        }
        Draws.Add(new TaskFieldQuad(right[0], right[1], right[2], right[3], null, TaskQuadDepth.Front, 0));
        Draws.Add(new TaskFieldQuad(left[0], left[1], left[2], left[3], null, TaskQuadDepth.Front, 0));
        if (Slot23DiamondLevel < 4096) Slot23DiamondLevel += 96;
        if (Slot23DiamondLevel > 4096) Slot23DiamondLevel = 4096;
        return true;
    }

    /// <summary>Slot 23's heal flash: its direction (0x80152940; 0 opens) and progress (0x80152942, 0..4096).</summary>
    public short Slot23HealDirection, Slot23HealProgress;

    /// <summary>
    /// Slot 23's heal flash launcher (0x801508F0; task, direction), which no reached script calls: a running task
    /// stops; otherwise, when a record is free, it starts with the direction, progress 0 (opening) or 4096 (closing),
    /// and overlay bit 1 set. Established from the routine's code (the user's allowed last resort).
    /// </summary>
    public void StartSlot23Heal(int task, int direction)
    {
        if (FindTask((short)task) is var running and >= 0) { Tasks[running] = 0; return; }
        if (StartTask(task) < 0) return;
        Slot23HealDirection = (short)direction;
        Slot23HealProgress = (short)(direction == 0 ? 0 : 4096);
        SetBit(1);
    }

    /// <summary>
    /// Slot 23's heal flash, task 20 (0xae2d16f0ab1f6f8c): an elliptical iris (half as high as wide) around the picture's centre
    /// (160, 112). The progress p is kept within 0..4096; the radius is r = p × 15 / 128 (480 at 4096) and the ring's
    /// inside max(0, min(4096, r - 64)). Each of 32 segments of 128ths of a turn is a gouraud quad from black at the
    /// inside to white at r, subtracted from the picture (draw mode 0xE1000240), and an opaque black quad from r out to
    /// 480 whose outer corners are kept to the picture; a point at angle a and radius q is (160 + q cos a,
    /// 112 - q sin a / 2). Then, opening (direction 0), p grows by 48, and at 4096 instead the task ends, overlay bit 1
    /// clears and the party rests (<see cref="FieldWorld.RestParty"/>); closing, p falls by 48 and does so at 0.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.heal_flash", 0xae2d16f0ab1f6f8cul)]
    internal bool Slot23HealFlash(FieldWorld world, int record)
    {
        Slot23HealProgress = (short)Math.Clamp((int)Slot23HealProgress, 0, 4096);
        int radius = Slot23HealProgress * 15 >> 7, inside = Math.Clamp(radius - 64, 0, 4096);
        var black = new ScreenColor(0, 0, 0);
        var white = new ScreenColor(255, 255, 255);
        static ScreenVertex At(int angle, int q, ScreenColor colour, bool clamp)
        {
            int x = (160 * 4096 + Cosine(angle) * q) >> 12;
            int y = (112 * 4096 - Sine(angle) * q / 2) >> 12;
            if (clamp) { x = Math.Clamp(x, 0, 320); y = Math.Clamp(y, 0, 224); }
            return new ScreenVertex((short)x, (short)y, colour);
        }
        for (int k = 0; k < 32; k++)
        {
            int a0 = k * 128, a1 = (k + 1) * 128;
            Draws.Add(new ScreenColourQuad(At(a0, inside, black, false), At(a1, inside, black, false), At(a0, radius, white, false), At(a1, radius, white, false), ScreenBlend.Subtract));
            Draws.Add(new ScreenColourQuad(At(a0, radius, black, false), At(a1, radius, black, false), At(a0, 480, black, true), At(a1, 480, black, true), null));
        }
        bool opening = Slot23HealDirection == 0;
        if (Slot23HealProgress != (opening ? 4096 : 0))
        {
            Slot23HealProgress += (short)(opening ? 48 : -48);
            return true;
        }
        ClearBit(1);
        world.RestParty(RunningSlot ?? throw new InvalidOperationException("the heal flash runs outside RunTasks"));
        return false;
    }

    /// <summary>Slot 1's task 2 (0x772113961b4090fe): the camera's focus target sinks by 2 field units (512 in 24.8) a
    /// frame; the task runs on. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot1.focus_sink", 0x772113961b4090feul)]
    internal bool Slot1FocusSink(FieldWorld world, int record)
    {
        world.Camera.FocusTarget.Y -= 512;
        return true;
    }

    /// <summary>Slot 1's task 4 (0xe6f54d8ff529a760): the camera's distance target comes in by 2 a frame; below 384 the
    /// task ends. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot1.distance_in", 0xe6f54d8ff529a760ul)]
    internal bool Slot1DistanceIn(FieldWorld world, int record)
    {
        world.Camera.DistanceTarget -= 2;
        return world.Camera.DistanceTarget >= 384;
    }

    /// <summary>Slot 1's countdown (0x80151920, 0 in the slot), which only <see cref="Slot1Countdown"/> uses.</summary>
    public short Slot1CountdownValue;

    /// <summary>Slot 1's task 15 (0xcafef1da421b9879): its countdown falls by 3 a frame; once below 0 it is 0 and the task
    /// ends. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot1.countdown", 0xcafef1da421b9879ul)]
    internal bool Slot1Countdown(FieldWorld world, int record)
    {
        Slot1CountdownValue -= 3;
        if (Slot1CountdownValue >= 0) return true;
        Slot1CountdownValue = 0;
        return false;
    }

    /// <summary>
    /// Slot 1's task 7 (0xc67864210036b46d): while var[0] is 1, actor 85's model turns by -64 about y each frame, its
    /// record counter (+0x04) counting; at 16 the counter and var[0] are cleared. The task runs on. Established from the
    /// handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot1.turn_85", 0xc67864210036b46dul)]
    internal bool Slot1Turn85(FieldWorld world, int record)
    {
        var actor = world.Actor(85);
        if (world.Variables[0] != 1) return true;
        if (RecordWords[record, 2] >= 16) { world.Variables[0] = 0; RecordWords[record, 2] = 0; return true; }
        actor.RotationY -= 64;
        RecordWords[record, 2]++;
        return true;
    }

    /// <summary>
    /// Slot 1's object handler 8 (0x1490fab8053d6083): when the leader is in contact with an actor of the object's id
    /// (<see cref="FieldWorld.LeaderWord20"/>), the object goes (<see cref="FieldActor.Word1E"/> 0); object 48 then also
    /// requests entry 83 and takes actors 76 and 77 away the same way. Established from the handler's code (the user's
    /// allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot1.pick_up", 0x1490fab8053d6083ul)]
    internal bool Slot1PickUp(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        int touched = world.LeaderWord20;
        if (touched <= 0 || touched > world.Actors.Count || world.Actors[touched - 1].Id != self.Id) return true;
        self.Word1E = 0;
        if (self.Id != 48) return true;
        world.RequestEvent(83, -1, -1);
        world.Actor(76).Word1E = 0;
        world.Actor(77).Word1E = 0;
        return true;
    }

    /// <summary>
    /// Slot 1's object handler 10 (0x7d1be2598d2c31c0): when the leader is within 31 map units of the object in x and z
    /// (whole units, rounded toward zero, compared as 16 bits) and flag 122 is set, the object goes
    /// (<see cref="FieldActor.Word1E"/> 0) and entry 83 is requested. Established from the handler's code (the user's
    /// allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot1.reach", 0x7d1be2598d2c31c0ul)]
    internal bool Slot1Reach(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        var leader = world.Leader.Position;
        short dx = (short)Math.Abs(self.Position.X / 256 - leader.X / 256), dz = (short)Math.Abs(self.Position.Z / 256 - leader.Z / 256);
        if (dx >= 32 || dz >= 32 || world.Flags[122] == 0) return true;
        self.Word1E = 0;
        world.RequestEvent(83, -1, -1);
        return true;
    }

    /// <summary>Slot 1's task 1 (0x3c828dabc16f3a1b): every frame a flat quad over the whole picture in blue at the
    /// countdown's level (<see cref="Slot1CountdownValue"/>'s low byte), blended by averaging (draw mode 0xE1000200);
    /// the task runs on. Established from the handler's code (the user's allowed last resort).</summary>
    [FieldTaskHandler("slot1.blue_wash", 0x3c828dabc16f3a1bul)]
    internal bool Slot1BlueWash(FieldWorld world, int record)
    {
        var blue = new ScreenColor(0, 0, (byte)Slot1CountdownValue);
        Draws.Add(new ScreenColourQuad(new(0, 0, blue), new(320, 0, blue), new(0, 224, blue), new(320, 224, blue), ScreenBlend.Average));
        return true;
    }

    /// <summary>
    /// Slot 1's object handler 9 (0x2ee1f41c8c636f0d): when the leader is in contact with an actor of the object's id
    /// (<see cref="FieldWorld.LeaderWord20"/>) and flag 122 is set, the object goes (<see cref="FieldActor.Word1E"/> 0);
    /// objects 45, 46 and 47 then request entry 83 and take actors 70 and 71, 72 and 73, or 74 and 75 away the same way.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot1.pick_up_pair", 0x2ee1f41c8c636f0dul)]
    internal bool Slot1PickUpPair(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        int touched = world.LeaderWord20;
        if (touched <= 0 || touched > world.Actors.Count || world.Actors[touched - 1].Id != self.Id || world.Flags[122] == 0) return true;
        self.Word1E = 0;
        int first = self.Id switch { 45 => 70, 46 => 72, 47 => 74, _ => -1 };
        if (first < 0) return true;
        world.RequestEvent(83, -1, -1);
        world.Actor(first).Word1E = 0;
        world.Actor(first + 1).Word1E = 0;
        return true;
    }

    /// <summary>
    /// Slot 24's object handler 29 (0xd93141717601a18e): when the leader stands at x 424..448 and z 272..304 map units (rounded
    /// toward zero), <see cref="FieldWorld.FieldBlock78Word00"/> is not 0, <see cref="FieldWorld.FieldBlock78Word02"/> is 3
    /// and <see cref="FieldWorld.FieldState02"/> is 2..6, it sets flag 882, requests entry 73 run as this object, and
    /// clears the object's <see cref="FieldActor.Byte48"/>. Established from the handler's code (the user's allowed last
    /// resort).
    /// </summary>
    [FieldTaskHandler("slot24.leader_at_door", 0xd93141717601a18eul)]
    internal bool Slot24LeaderAtDoor(FieldWorld world, int record)
    {
        var leader = world.Leader.Position;
        if ((uint)(leader.X / 256 - 424) >= 25 || (uint)(leader.Z / 256 - 272) >= 33) return true;
        if (world.FieldBlock78Word00 == 0 || world.FieldBlock78Word02 != 3 || (uint)((ushort)world.FieldState02 - 2) >= 5) return true;
        world.Flags[882] = 1;
        world.RequestEvent(73, -1, record);
        world.Actors[record].Byte48 = 0;
        return true;
    }

    /// <summary>Slot 24's view globals: a distance (0x80153B0C) and two angles (0x80153D36, 0x80153D3A) that its launcher at
    /// 0x8014C0xx (task, distance, pitch, yaw; -1 keeps, -2 takes the camera's distance, pitch or yaw target) sets; no
    /// reached script calls it.</summary>
    public short Slot24ViewDistance, Slot24ViewPitch, Slot24ViewYaw;

    /// <summary>
    /// Slot 24's task 6 (0x978f0c74f0573047): the camera's auxiliary target becomes its focus target plus the vector (0, 0,
    /// -distance × 4096) turned by the rotation of (pitch, yaw, 0) (<see cref="Rotation"/>), shifted right by 12. The
    /// task runs on. Not reproduced: the routine computes the turn with the GTE's MVMVA but then stores the GTE's
    /// screen point and depth registers (SXY2, SZ3), which MVMVA does not write, so in retail the offset is whatever
    /// the last perspective projection left there; the turned vector, which the routine evidently means, is used.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.view_offset", 0x978f0c74f0573047ul)]
    internal bool Slot24ViewOffset(FieldWorld world, int record)
    {
        var m = Rotation(Slot24ViewPitch, Slot24ViewYaw, 0);
        long z = -(long)Slot24ViewDistance << 12;
        var camera = world.Camera;
        camera.AuxiliaryTarget.Set(camera.FocusTarget.X + (short)(m[2] * z >> 12), camera.FocusTarget.Y + (short)(m[5] * z >> 12),
            camera.FocusTarget.Z + (short)(m[8] * z >> 12));
        return true;
    }

    /// <summary>Slot 24's door swing (0x801534C4, 0 in the slot), which only <see cref="Slot24Doors"/> uses.</summary>
    public int Slot24DoorSwing;

    /// <summary>
    /// Slot 24's object handler 7 (0xda6dbf0ee5003c11): while flag 208 is set the object's box sizes are 0 and the doors open:
    /// while the swing is 1024 or less, actor 80's model y rotation is 1024 - swing and actor 81's 1024 + swing, and the
    /// swing grows by 64; past 1024 var[0] and flag 208 clear, the object goes (<see cref="FieldActor.Word1E"/> 0) and
    /// the swing is 0. With flag 208 clear the swing is 0. Established from the handler's code (the user's allowed last
    /// resort).
    /// </summary>
    [FieldTaskHandler("slot24.doors", 0xda6dbf0ee5003c11ul)]
    internal bool Slot24Doors(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        if (world.Flags[208] == 0) { Slot24DoorSwing = 0; return true; }
        self.BoxSizeX = self.BoxSizeY = self.BoxSizeZ = 0;
        if (Slot24DoorSwing <= 1024)
        {
            int swing = (ushort)Slot24DoorSwing;
            world.Actor(80).RotationY = (short)(1024 - swing);
            Slot24DoorSwing += 64;
            world.Actor(81).RotationY = (short)(swing + 1024);
            return true;
        }
        world.Variables[0] = 0;
        world.Flags[208] = 0;
        self.Word1E = 0;
        Slot24DoorSwing = 0;
        return true;
    }

    /// <summary>
    /// Slot 24's task 17 (0x587d1b5e1ff2a852): render point A circles point B over the angle task's globals
    /// (<see cref="FieldWorld.PlaceRenderPointOrbit"/> with mode 3, elevation record +0x04, angle <see cref="Slot24Angle"/>,
    /// turn <see cref="Slot24WordF168"/>, length <see cref="Slot24Distance"/>), with <see cref="FieldWorld.Render190"/> and
    /// <see cref="FieldWorld.Render192"/> at 20. Once its count (<see cref="Slot24WordF16C"/>) is 2048 it clears var[0]
    /// and record +0x02 and ends; otherwise the turn grows by 128 up to 2048, the count by 128 and the length falls by 2.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.orbit", 0x587d1b5e1ff2a852ul)]
    internal bool Slot24Orbit(FieldWorld world, int record)
    {
        world.Render190 = 20; world.Render192 = 20;
        world.PlaceRenderPointOrbit(RecordWords[record, 2], Slot24Angle, Slot24WordF168, Slot24Distance, 3);
        if (Slot24WordF16C == 2048) { world.Variables[0] = 0; RecordWords[record, 1] = 0; return false; }
        if (Slot24WordF168 < 2048) Slot24WordF168 += 128;
        Slot24WordF16C += 128;
        Slot24Distance -= 2;
        return true;
    }

    /// <summary>
    /// Slot 24's task 18 (0x8a9d6dc293fa386b): render point A placed as task 17 places it but with mode 1 and without turning,
    /// while the length grows by 4 and the record's counter (+0x0A) by 2; at a counter of 64 the task clears var[0] and
    /// record +0x02 and ends. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.orbit_out", 0x8a9d6dc293fa386bul)]
    internal bool Slot24OrbitOut(FieldWorld world, int record)
    {
        if (RecordWords[record, 5] == 64) { world.Variables[0] = 0; RecordWords[record, 1] = 0; return false; }
        world.PlaceRenderPointOrbit(RecordWords[record, 2], Slot24Angle, Slot24WordF168, Slot24Distance, 1);
        Slot24Distance += 4;
        RecordWords[record, 5] += 2;
        return true;
    }

    /// <summary>Slot 24's flight counter (0x801534D8, 0 in the slot), which only <see cref="Slot24Flight"/> uses.</summary>
    public int Slot24FlightCount;

    /// <summary>
    /// Slot 24's task 28 (0xcec4674ede4e3133): actors 73 and 74 fly apart: 73 moves 24 up and 24 along z (24.8 units), 74 32 up
    /// and 32 back along z, and while 73's model x rotation is below 512 both tip by 70. From the counter's 7th frame
    /// on, on frames whose <see cref="FieldWorld.HandlerPhase"/> is not 0, both blink (<see cref="FieldActor.Word1E"/>
    /// toggles). The counter grows; the task runs on. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.flight", 0xcec4674ede4e3133ul)]
    internal bool Slot24Flight(FieldWorld world, int record)
    {
        var first = world.Actor(73);
        var second = world.Actor(74);
        first.Position.Z += 24; second.Position.Z -= 32;
        first.Position.Y -= 24; second.Position.Y -= 32;
        if (first.RotationX < 512) { first.RotationX += 70; second.RotationX += 70; }
        if (Slot24FlightCount >= 7 && world.HandlerPhase != 0) { first.Word1E ^= 1; second.Word1E ^= 1; }
        Slot24FlightCount++;
        return true;
    }

    /// <summary>Slot 24's hop: the actor (0x80153B28), its start and end points in map units (0x80153B20, 0x80153B18), its
    /// progress (0x80153D50, 0..4096), speed (0x80153D54) and height (0x80153F58), which the slot's launcher at 0x8014CABC
    /// (task, actor, start, end, speed, height) sets; no reached script calls it.</summary>
    public int Slot24HopActor, Slot24HopProgress, Slot24HopSpeed, Slot24HopHeight;
    public short Slot24HopFromX, Slot24HopFromY, Slot24HopFromZ, Slot24HopToX, Slot24HopToY, Slot24HopToZ;

    /// <summary>
    /// Slot 24's task 12 (0xe1484fcc04c9165d): the hop's actor stands at the start and end points mixed by the progress t (each
    /// axis (start × (4096 - t) + end × t) / 4096 map units), raised by sin(t / 2) × height / 16 (24.8); the progress then
    /// grows by cos(t / 8) × speed / 4096 (eased), and once it reaches 4095 var[0] clears and the task ends. Established
    /// from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.hop", 0xe1484fcc04c9165dul)]
    internal bool Slot24Hop(FieldWorld world, int record)
    {
        var actor = world.Actor(Slot24HopActor);
        int t = Slot24HopProgress, keep = 4096 - t;
        int Mix(int from, int to) => (from * keep + to * t) / 4096 << 8;
        actor.Position.Set(Mix(Slot24HopFromX, Slot24HopToX), Mix(Slot24HopFromY, Slot24HopToY), Mix(Slot24HopFromZ, Slot24HopToZ));
        actor.Position.Y -= Sine(t / 2) * Slot24HopHeight >> 4;
        Slot24HopProgress += Cosine(Slot24HopProgress / 8) * Slot24HopSpeed >> 12;
        if (Slot24HopProgress < 4095) return true;
        world.Variables[0] = 0;
        return false;
    }

    /// <summary>Slot 24's second flight counter (0x801534D4, 0 in the slot), which only <see cref="Slot24Fling"/> uses.</summary>
    public int Slot24FlingCount;

    /// <summary>
    /// Slot 24's task 23 (0x15a817407b02b14f): actors 73 and 74 lose their box sizes and are flung: for counts 0..5, 73 moves
    /// 18 units and 74 14 along x and both tip by 170 about x; at count 6 both drop 4 units and take the rotations
    /// (1024, 0, 256) and (1024, 0, 32); for counts 6..47, on frames whose <see cref="FieldWorld.HandlerPhase"/> is not
    /// 0, both blink (<see cref="FieldActor.Word1E"/> toggles); from count 49 the task ends and both are gone. The
    /// count grows each frame. Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.fling", 0x15a817407b02b14ful)]
    internal bool Slot24Fling(FieldWorld world, int record)
    {
        var first = world.Actor(73);
        var second = world.Actor(74);
        first.BoxSizeX = first.BoxSizeY = first.BoxSizeZ = 0;
        second.BoxSizeX = second.BoxSizeY = second.BoxSizeZ = 0;
        int count = Slot24FlingCount;
        if (count < 6)
        {
            first.Position.X += 4608; second.Position.X += 3584;
            first.RotationX += 170; second.RotationX += 170;
        }
        if (count == 6)
        {
            first.Position.Y -= 1024; second.Position.Y -= 1024;
            first.RotationX = 1024; first.RotationY = 0; first.RotationZ = 256;
            second.RotationX = 1024; second.RotationY = 0; second.RotationZ = 32;
        }
        if ((uint)(count - 6) < 42 && world.HandlerPhase != 0) { first.Word1E ^= 1; second.Word1E ^= 1; }
        bool running = true;
        if (count >= 49) { running = false; first.Word1E = 0; second.Word1E = 0; }
        Slot24FlingCount = count + 1;
        return running;
    }

    /// <summary>
    /// Slot 24's task 8 (0xbcd561a022f19663): actors 50 and 51 ride on actor 77: the vector (0, 64, 0) is turned by the rotation of
    /// (sway X's rotation, 0, sway Z's rotation) (<see cref="Rotation"/>; the two sways' rotations lie either side of the
    /// halfword the handler clears) with the GTE's MVMVA (products shifted right by 12), 4 is added to its x, and both
    /// actors stand at actor 77's position plus that, in map units. The task runs on. Established from the handler's
    /// code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot24.riders", 0xbcd561a022f19663ul)]
    internal bool Slot24Riders(FieldWorld world, int record)
    {
        var mount = world.Actor(77).Position;
        var m = Rotation(Slot24SwayX.Rotation, 0, Slot24SwayZ.Rotation);
        int dx = (m[1] * 64 >> 12) + 4, dy = m[4] * 64 >> 12, dz = m[7] * 64 >> 12;
        foreach (int id in (ReadOnlySpan<int>)[50, 51])
            world.Actor(id).Position.Set(mount.X + (dx << 8), mount.Y + (dy << 8), mount.Z + (dz << 8));
        return true;
    }

    /// <summary>
    /// Slot 24's task 25 (0xdd9397aa35cbc66c): the night sky behind the room: four <see cref="ScreenTexturedBackdrop"/>s, each the
    /// whole 256 × 256 texture of page x 512 (8-bit, attribute 0xA8) with the colour table at (0, 483) (0x78C0) stretched
    /// over 161 × 113 picture pixels at (0, 0), (160, 0), (0, 112) and (160, 112), in grey 192, linked at the back of
    /// the ordering table (entry 2033). The task runs on. Established from the handler's code (the user's allowed last
    /// resort).
    /// </summary>
    [FieldTaskHandler("slot24.sky", 0xdd9397aa35cbc66cul)]
    internal bool Slot24Sky(FieldWorld world, int record)
    {
        foreach (var (x, y) in (ReadOnlySpan<(short, short)>)[(0, 0), (160, 0), (0, 112), (160, 112)])
        {
            short right = (short)(x + 161), bottom = (short)(y + 113);
            Draws.Add(new ScreenTexturedBackdrop(new(x, y, 0, 0, 192, 192, 192), new(right, y, 255, 0, 192, 192, 192),
                new(x, bottom, 0, 255, 192, 192, 192), new(right, bottom, 255, 255, 192, 192, 192), 0xA8, 0x78C0));
        }
        return true;
    }

    /// <summary>Slot 70's spark level (0x8014F06C) and frame count (0x8014F070), which only <see cref="Slot70Sparks"/> changes.</summary>
    public int Slot70SparkLevel, Slot70SparkFrames;

    /// <summary>
    /// Slot 70's task 8 (0x0ba8bfe5c50af2b1), sparks converging on a point: from frame 61 the level grows by 96 (while below 4096); the
    /// frames count, from 81 var[0] is cleared, and at 101 the task ends (still drawing that frame). Each frame the first
    /// free spark starts at (560 + r % 128, -464 + r % 64, 704 - r % 64) map units; every spark in use, by its progress
    /// t, is a <see cref="TaskScreenDisc"/> of radius t / 1024 white at the centre and black at the rim at the point
    /// ((x (4096 - t) + 624 t) / 4096, -408, (z (4096 - t) + 960 t) / 4096); t then grows by 128 and past 4096 the spark
    /// is free. The game's random generator is the retail's own (<see cref="FieldWorld.NextRandom"/>). Established from
    /// the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot70.sparks", 0x0ba8bfe5c50af2b1ul)]
    internal bool Slot70Sparks(FieldWorld world, int record)
    {
        if (Slot70SparkLevel < 4096 && Slot70SparkFrames >= 61) Slot70SparkLevel += 96;
        Slot70SparkFrames++;
        if (Slot70SparkFrames >= 81) world.Variables[0] = 0;
        bool running = Slot70SparkFrames < 101;
        for (int i = 0; i < 64; i++)
        {
            if (Slot70Entries[i, 3] != 0) continue;
            Slot70Entries[i, 0] = (short)(world.NextRandom(32768) % 128 + 560);
            Slot70Entries[i, 1] = (short)(world.NextRandom(32768) % 64 - 464);
            Slot70Entries[i, 2] = (short)(704 - world.NextRandom(32768) % 64);
            Slot70Entries[i, 3] = 1;
            break;
        }
        var white = new ScreenColor(255, 255, 255);
        var black = new ScreenColor(0, 0, 0);
        for (int i = 0; i < 64; i++)
        {
            int t = Slot70Entries[i, 3];
            if (t == 0) continue;
            short x = (short)((Slot70Entries[i, 0] * (4096 - t) + 624 * t) / 4096), z = (short)((Slot70Entries[i, 2] * (4096 - t) + 960 * t) / 4096);
            Draws.Add(new TaskScreenDisc(x, -408, z, (short)(t / 1024), white, black));
            t += 128;
            Slot70Entries[i, 3] = (short)(t > 4096 ? 0 : t);
        }
        return running;
    }
}
