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

    /// <summary>Slot 70's 64 eight-byte entries at slot +0xB080 (four halfwords each) that its task start clears for the task.</summary>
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
    /// Each offset is r % 512 of a fresh draw of the game's random generator (not reproduced:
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
    [FieldTaskHandler("slot24.rain", 0x0ce00e6c8449f88aul)]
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

    /// <summary>Slot 23's two counters of its ring object (0x80151134 and 0x80151138), which only <see cref="Slot23RingObject"/> uses.</summary>
    public int Slot23RingWord, Slot23RingRadius;

    /// <summary>
    /// Slot 23's object handler 15 (0x3f94ad7fe8aca74a), run for an object of the actor table (<paramref name="record"/> is its
    /// index): while the leader stands in contact with an actor of the object's id (<see cref="FieldWorld.LeaderWord20"/>,
    /// 1-based), its two counters rise by 2 and 3; every frame both fall by 1, then are kept to 20..40 and 0..16. They
    /// become the ring's <see cref="ActorRing.Word2E"/> and <see cref="ActorRing.Radius"/>. The object's model x and z
    /// scale take the low half of <see cref="RingCurtainGrowth"/> and its y scale 4096 more than the high half.
    /// Established from the handler's code (the user's allowed last resort).
    /// </summary>
    [FieldTaskHandler("slot23.ring_object", 0x3f94ad7fe8aca74aul)]
    internal bool Slot23RingObject(FieldWorld world, int record)
    {
        var self = world.Actors[record];
        int touched = world.LeaderWord20;
        if (touched > 0 && touched <= world.Actors.Count && world.Actors[touched - 1].Id == self.Id)
        {
            Slot23RingWord += 2; Slot23RingRadius += 3;
        }
        Slot23RingWord = Math.Clamp(Slot23RingWord - 1, 20, 40);
        Slot23RingRadius = Math.Clamp(Slot23RingRadius - 1, 0, 16);
        Ring.Radius = Slot23RingRadius;
        Ring.Word2E = (short)Slot23RingWord;
        self.ScaleX = self.ScaleZ = (short)RingCurtainGrowth;
        self.ScaleY = (short)((RingCurtainGrowth >> 16) + 4096);
        return true;
    }
}
