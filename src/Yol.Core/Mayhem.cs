using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    // Consequences: police open fire, a car runs people over, a crashed stolen car breaks.
    public sealed partial class World
    {
        readonly Rng _mayhem = new Rng(777);
        public int Shots, RunOvers, AnimalKills; public const int LivestockFine = 100;                    // counters (also for the view: new shot = sound)
        public string LastShooterNote = "";

        public void CarWrecked(CarSim c)
        {
            if (PlayerCar < 0 || Cars[PlayerCar] != c) return;
            Vector2[] tries = { c.Pos - c.Right * 2.2f, c.Pos + c.Right * 2.2f, c.Pos - c.Forward * 3.2f, c.Pos + c.Forward * 3.2f };
            Vector2 spot = tries[0];
            foreach (var t in tries) if (!Static.Overlaps(t, CharacterSim.Radius)) { spot = t; break; }
            Player.Pos = spot; Player.Heading = c.Heading; Player.Hidden = false; Player.Y = Heights.Sample(spot.X, spot.Y);
            c.Occupied = false; c.Vel = Vector2.Zero; PlayerCar = -1;
            Say("Мошин вайрон шуд! Аз он баромадед.", 5f);
            HurtPlayer(1f);
        }

        void StepMayhem(float dt)
        {
            if (Mode != GameMode.Free) return;
            // wrecked cars are towed home after a while
            foreach (var c in Cars)
            {
                if (!c.Wrecked || c.Occupied) continue;
                c.WreckT += dt;
                if (c.WreckT > 90f) { c.Wrecked = false; c.Health = 100f; if (c.HomeSet) { c.Pos = c.HomePos; c.Heading = c.HomeHeading; c.Vel = Vector2.Zero; c.Settle(Heights, 0); } }
            }

            // police fire at the thief
            if (Wanted)
            {
                foreach (var u in Police)
                {
                    if (!u.Active) continue;
                    if (u.Flash > 0) u.Flash -= dt;
                    float d = Vector2.Distance(u.Car.Pos, Player.Pos);
                    u.FireT -= dt;
                    if (u.FireT > 0 || d > 38f || d < 2f) continue;
                    u.FireT = 1.1f + _mayhem.Next01() * 0.8f; u.Flash = 0.18f; Shots++; if (Shots % 5 == 1) Say("Милиса тир мезанад!", 2.5f);
                    float chance = d < 12f ? 0.65f : d < 25f ? 0.45f : 0.25f;
                    if (PlayerCar >= 0) { var pc = Cars[PlayerCar]; if (_mayhem.Next01() < chance + 0.15f) { pc.Health -= 3f; if (!pc.Wrecked && pc.Health <= 0 && !pc.Owned) { pc.Wrecked = true; pc.Health = 0; pc.WreckT = 0; CarWrecked(pc); } } }
                    else if (_mayhem.Next01() < chance) HurtPlayer(0.5f);
                }
            }

            // running people over
            if (PlayerCar >= 0)
            {
                CarSim c = Cars[PlayerCar];
                float speed = c.Vel.Length();
                if (speed > 3f)
                {
                    Vector2 front = c.Pos + c.Forward * 1.3f;
                    foreach (var v in Villagers) if (v.Down <= 0 && Vector2.Distance(v.Pos, front) < 1.7f) { RunOver(c, speed, ref v.Pos, out bool fell); v.Health = fell ? 0 : v.Health - 1; v.Hurt = true; if (fell) { v.Down = 7f; v.Angry = 0; } AfterRunOver(v.Pos, v, null, null); }
                    foreach (var p in Pupils) if (p.Visible && p.Down <= 0 && Vector2.Distance(p.M.Pos, front) < 1.7f) { Vector2 pos = p.M.Pos; RunOver(c, speed, ref pos, out _); p.M.Pos = pos; p.Down = 7f; p.Health = 0; AfterRunOver(pos, null, p, null); }
                    foreach (var h in Herds) foreach (var an in h.Animals)
                        if (an.Visible && an.Down <= 0 && Vector2.Distance(an.M.Pos, front) < 1.6f) { an.Down = 40f; an.Health = 0; c.Vel *= 0.85f; AnimalKills++; AfterLivestock(an.M.Pos, an); }
                    foreach (var h in Herds) { var s = h.Shepherd; if (s != null && s.Visible && s.Down <= 0 && Vector2.Distance(s.M.Pos, front) < 1.7f) { Vector2 pos = s.M.Pos; RunOver(c, speed, ref pos, out _); s.M.Pos = pos; s.Down = 7f; s.Health = 0; AfterRunOver(pos, null, null, s); } }
                }
            }
        }

        // Hitting livestock: the animal dies; if somebody saw it the police fine the driver a small fixed amount.
        void AfterLivestock(Vector2 at, Animal an)
        {
            bool seen = false;
            foreach (var o in Villagers) if (Vector2.Distance(o.Pos, at) < WitnessRange) seen = true;
            foreach (var o in Pupils) if (o.Visible && Vector2.Distance(o.M.Pos, at) < WitnessRange) seen = true;
            foreach (var h in Herds) if (h.Shepherd != null && h.Shepherd.Visible && Vector2.Distance(h.Shepherd.M.Pos, at) < WitnessRange) seen = true;
            if (seen)
            {
                LastFine = Math.Min(Money, LivestockFine); Money -= LastFine; Fines++;
                Say("Чорворо зер кардед! Милиса " + LastFine + " сомонӣ ҷарима кард.", 5f);
            }
            else Say("Чорворо зер кардед… касе надид.", 4f);
        }

        void RunOver(CarSim c, float speed, ref Vector2 pos, out bool fell)
        {
            fell = true;
            Vector2 d = c.Vel / Math.Max(0.1f, speed);
            pos += d * Math.Min(3f, speed * 0.25f);
            c.Vel *= 0.8f; RunOvers++; c.Hit(speed * 0.5f);
        }

        void AfterRunOver(Vector2 at, Villager v, Pupil p, Animal s)
        {
            KnockDowns++;
            bool seen = false;
            foreach (var o in Villagers) if (o != v && Vector2.Distance(o.Pos, at) < WitnessRange) seen = true;
            foreach (var o in Pupils) if (o != p && o.Visible && Vector2.Distance(o.M.Pos, at) < WitnessRange) seen = true;
            foreach (var h in Herds) if (h.Shepherd != null && h.Shepherd != s && h.Shepherd.Visible && Vector2.Distance(h.Shepherd.M.Pos, at) < WitnessRange) seen = true;
            if (seen) Alert("Одамро зер кардед! Касе дид — милиса меояд!");
            else Say("Одамро зер кардед… касе надид. Зуд дур шавед!", 4f);
        }
    }
}
