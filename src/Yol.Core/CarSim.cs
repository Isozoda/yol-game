using System;
using System.Numerics;

namespace Yol.Core
{
    public struct CarInput
    {
        public float Throttle;  // +1 gas, -1 brake / reverse
        public float Steer;     // -1 left, +1 right
        public bool Handbrake;
    }

    // Arcade car: kinematic bicycle steering, tyre grip that bleeds off sideways
    // speed, gravity along the slope, and surface-dependent top speed and drag.
    // Heading is a compass bearing in radians: 0 = north, pi/2 = east.
    public sealed class CarSim
    {
        public const float Wheelbase = 2.5f;
        public const float Track = 1.5f;
        public const float HalfLength = 2.0f;
        public const float HalfWidth = 0.85f;
        public const float DiscRadius = 0.95f;
        public const float DiscOffset = 1.05f;

        public Vector2 Pos;
        public float Heading;
        public Vector2 Vel;
        public float Y, Pitch, Roll;
        public float SteerAngle;
        public float WheelSpin;      // radians, for drawing
        public Surface Surface;
        public bool Occupied;
        public static float GripScale = 1f;      // below 1 the tail steps out more easily (the drift setting)
        public bool Sliding;
        public int Paint;            // which body colour to draw
        public bool Ai;              // driven by the village traffic, not enterable
        public bool Passenger;       // somebody sits beside the driver
        public int Look;             // picks the faces and clothes of the people inside
        public int Model;            // index into Catalogue
        public float Power = 1f;     // scales top speed and pull
        public bool Police;          // a police car of the village station
        public Vector2 HomePos; public float HomeHeading; public bool HomeSet;   // where a stolen car stood
        public bool Owned;           // belongs to the player: kept between runs
        public bool Braking, Reversing, HandbrakeOn;   // for the brake and reversing lights
        public float Health = 100f; public bool Wrecked; public float WreckT;     // stolen cars break when crashed (own cars are spared)
        public void Hit(float speed) { if (Owned || Ai || Police || Wrecked) return; Health -= Math.Max(0f, speed - 2.5f) * 5.5f; }
        public double LastBump;      // world time of the last hard hit against a wall, tree or house

        public Vector2 Forward => Geo.Forward(Heading);
        public Vector2 Right => Geo.Right(Heading);
        public float ForwardSpeed => Vector2.Dot(Vel, Forward);
        public float SpeedKmh => Vel.Length() * 3.6f;

        public static float TopSpeed(Surface s)
        {
            switch (s) { case Surface.Asphalt: return 30f; case Surface.Gravel: return 22f; case Surface.Dirt: return 17f; default: return 15f; }   // hard-packed desert steppe: a car can cross it, just slower than a track
        }
        static float Rolling(Surface s)
        {
            switch (s) { case Surface.Asphalt: return 0.25f; case Surface.Gravel: return 0.4f; case Surface.Dirt: return 0.5f; default: return 0.7f; }
        }
        static float Grip(Surface s)
        {
            switch (s) { case Surface.Asphalt: return 9f; case Surface.Gravel: return 6.5f; case Surface.Dirt: return 5.5f; default: return 5.0f; }
        }

        public void Step(float dt, CarInput input, World w)
        {
            if (!Occupied || Wrecked) { input.Throttle = 0; input.Steer = 0; input.Handbrake = true; }
            Vector2 fwd = Forward, right = Right;
            float vf = Vector2.Dot(Vel, fwd), vl = Vector2.Dot(Vel, right);

            Surface = Pos.X > HeightField.ArenaFrom ? Surface.Asphalt : w.Roads.SurfaceAt(Pos.X, Pos.Y);
            float vmax = TopSpeed(Surface) * Power;
            float thr = Math.Max(-1f, Math.Min(1f, input.Throttle));

            HandbrakeOn = Occupied && input.Handbrake;
            Braking = Occupied && ((thr < -0.05f && vf > 0.5f) || input.Handbrake);
            Reversing = Occupied && vf < -0.3f && thr < 0;
            float a = 0;
            if (thr > 0)
            {
                if (vf >= -0.5f) a += 6.5f * Power * thr * Math.Max(0f, 1f - vf / vmax);
                else a += 13f * thr;                       // braking while rolling backwards
            }
            else if (thr < 0)
            {
                if (vf > 0.5f) a += 14f * thr;             // brake
                else a += 4.5f * thr * Math.Max(0f, 1f + vf / 7f); // reverse
            }
            if (vf > vmax) a -= (vf - vmax) * 1.6f;        // e.g. leaving the road at speed

            // Gravity along the slope the car is pointing on.
            Vector2 g = w.Heights.Gradient(Pos.X, Pos.Y);
            float slopeF = Vector2.Dot(g, fwd), slopeL = Vector2.Dot(g, right);
            float gravF = -9.81f * slopeF / (float)Math.Sqrt(1 + slopeF * slopeF);
            a += gravF;

            // Rolling resistance, and brakes that can hold the car on a moderate hill.
            float roll = Rolling(Surface) + 0.012f * Math.Abs(vf);
            float hold = roll + (input.Handbrake ? 9f : 0f);
            if (Math.Abs(thr) < 0.05f && Math.Abs(vf) < 0.4f && Math.Abs(gravF) < hold + 0.5f) { vf = 0; a = 0; }
            else
            {
                float dec = hold * dt;
                if (Math.Abs(vf) > dec) a -= Math.Sign(vf) * hold;
                else if (Math.Abs(a) < hold) { vf = 0; a = 0; }
            }
            vf += a * dt;

            // Sideways: tyres kill lateral speed; the handbrake and very steep cross-slopes let it slide.
            float grip = input.Handbrake ? 1.4f : Grip(Surface) * GripScale;
            if (Math.Abs(slopeL) > 0.55f) vl += -9.81f * slopeL * 0.5f * dt;
            vl *= (float)Math.Exp(-grip * dt);
            Sliding = Math.Abs(vl) > 2.5f;

            // Steering: less lock at speed, the wheel takes time to turn.
            float speed = Math.Abs(vf);
            float lockMax = Geo.Lerp(0.55f, 0.12f, Math.Min(1f, speed / 20f));     // gentle at speed: easy to keep on the road
            float target = Math.Max(-1f, Math.Min(1f, input.Steer)) * lockMax;
            float rate = 3.2f * dt;
            SteerAngle += Math.Max(-rate, Math.Min(rate, target - SteerAngle));
            float yaw = vf / Wheelbase * (float)Math.Tan(SteerAngle);
            yaw = Math.Max(-1.2f, Math.Min(1.2f, yaw));
            if (input.Handbrake && speed > 4f) yaw *= 1.35f;
            Vel = fwd * vf + right * vl;
            Heading = Geo.WrapAngle(Heading + yaw * dt);

            Pos += Vel * dt;
            WheelSpin += vf * dt / 0.33f;

            // Two discs (front and rear) against static obstacles.
            fwd = Forward;
            for (int k = -1; k <= 1; k += 2)
            {
                Vector2 c = Pos + fwd * (DiscOffset * k), c0 = c;
                if (w.Static.Resolve(ref c, DiscRadius, out Vector2 n))
                {
                    Pos += c - c0;
                    float vn = Vector2.Dot(Vel, n);
                    if (vn < -0.8f) LastBump = w.Time;
                    if (vn < -2.5f) { Hit(-vn); if (!Wrecked && Health <= 0) { Wrecked = true; Health = 0; WreckT = 0; w.CarWrecked(this); } }
                    if (vn < 0) { Vel -= n * (vn * 1.2f); Vel *= 0.85f; }
                }
            }
            float lim = Pos.X > HeightField.ArenaFrom ? float.MaxValue : w.Heights.Half - 25f;     // yards have walls instead
            if (Pos.X < -lim) { Pos.X = -lim; if (Vel.X < 0) Vel.X = 0; }
            if (Pos.X > lim) { Pos.X = lim; if (Vel.X > 0) Vel.X = 0; }
            if (Pos.Y < -lim) { Pos.Y = -lim; if (Vel.Y < 0) Vel.Y = 0; }
            if (Pos.Y > lim) { Pos.Y = lim; if (Vel.Y > 0) Vel.Y = 0; }

            Settle(w.Heights, dt);
        }

        // Sits the body on the terrain under its four wheels.
        public void Settle(HeightField hf, float dt)
        {
            Vector2 fwd = Forward, right = Right;
            Vector2 f = Pos + fwd * (Wheelbase * 0.5f), r = Pos - fwd * (Wheelbase * 0.5f);
            Vector2 s = right * (Track * 0.5f);
            float fl = hf.Sample(f.X - s.X, f.Y - s.Y), fr = hf.Sample(f.X + s.X, f.Y + s.Y);
            float rl = hf.Sample(r.X - s.X, r.Y - s.Y), rr = hf.Sample(r.X + s.X, r.Y + s.Y);
            float y = (fl + fr + rl + rr) * 0.25f;
            float pitch = (float)Math.Atan2((fl + fr - rl - rr) * 0.5f, Wheelbase);
            float roll = (float)Math.Atan2((fl + rl - fr - rr) * 0.5f, Track);
            float k = dt <= 0 ? 1f : 1f - (float)Math.Exp(-14f * dt);
            Y += (y - Y) * (dt <= 0 ? 1f : 1f - (float)Math.Exp(-30f * dt));
            Pitch += (pitch - Pitch) * k;
            Roll += (roll - Roll) * k;
        }
    }

    public static class Geo
    {
        public static Vector2 Forward(float heading) => new Vector2((float)Math.Sin(heading), -(float)Math.Cos(heading));
        public static Vector2 Right(float heading) => new Vector2((float)Math.Cos(heading), (float)Math.Sin(heading));
        public static float HeadingOf(Vector2 dir) => (float)Math.Atan2(dir.X, -dir.Y);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float WrapAngle(float a)
        {
            const float twoPi = (float)(Math.PI * 2);
            a %= twoPi;
            if (a > Math.PI) a -= twoPi; else if (a < -Math.PI) a += twoPi;
            return a;
        }
        public static float TurnTowards(float from, float to, float maxStep)
        {
            float d = WrapAngle(to - from);
            if (d > maxStep) d = maxStep; else if (d < -maxStep) d = -maxStep;
            return WrapAngle(from + d);
        }
    }

    // Small deterministic generator, so the same map always gives the same world.
    public sealed class Rng
    {
        uint _s;
        public Rng(uint seed) { _s = seed == 0 ? 0x9E3779B9u : seed; }
        public uint NextUInt() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
        public float Next01() => (NextUInt() & 0xFFFFFF) / 16777216f;
        public float Range(float a, float b) => a + (b - a) * Next01();
        public int Int(int n) => (int)(NextUInt() % (uint)n);
        public static uint Hash(int x, int z, uint seed)
        {
            uint h = seed ^ 0x85EBCA6Bu;
            h = (h ^ (uint)x) * 0xCC9E2D51u; h = (h << 15) | (h >> 17);
            h = (h ^ (uint)z) * 0x1B873593u; h ^= h >> 16; h *= 0x85EBCA6Bu; h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;
            return h;
        }
    }
}
