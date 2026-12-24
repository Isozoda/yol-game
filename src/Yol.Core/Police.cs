using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    // Stealing a parked car: if somebody sees it, the police (two cars of the village station; generated, not real) chase the player.
    // Caught: a fine, the car is taken back. Escaped (far away for a while): the car stays with the player.
    public sealed class PoliceUnit { public float FireT, Flash; public Vector2 Aim; public float AimT; public CarSim Car; public float StuckT, ReverseT, Side = 1f; public bool Active; public Vector2 Base; }

    public sealed partial class World
    {
        public readonly List<PoliceUnit> Police = new List<PoliceUnit>();
        public bool Wanted; public CarSim Stolen; public float WantedTime, EscapeTimer, CatchTimer;
        public int Fines, Escapes, Thefts; public int LastFine;
        const float WitnessRange = 45f;

        void BuildPolice(Rng rng)
        {
            // The station cars stand at the far end of a village street, out of the way.
            for (int n = 0; n < 2; n++)
            {
                Vector2 best = Vector2.Zero; float bestD = 0; bool any = false;
                for (int k = 0; k < 40; k++)
                {
                    Road r = Roads.Roads[rng.Int(Roads.Roads.Count)];
                    if (r.Length < 40f || r.Data.kind == "path" || r.Data.kind == "track") continue;
                    Vector2 c = r.PointAt(rng.Range(5f, r.Length - 5f), out Vector2 t);
                    Vector2 p = c + new Vector2(-t.Y, t.X) * (r.Width * 0.5f + 1.5f);
                    float d = Vector2.Distance(p, Player.Pos);
                    if (d < 500f || d > 1500f || Static.Overlaps(p, 2.2f)) continue;
                    if (!any || d < bestD) { best = p; bestD = d; any = true; }
                }
                if (!any) best = Player.Pos + new Vector2(600 + n * 20, 0);
                AddCar(best, 0, 1);
                CarSim car = Cars[Cars.Count - 1];
                car.Ai = true; car.Police = true; car.Occupied = false; car.Look = 90 + n; car.Passenger = n == 0;
                Police.Add(new PoliceUnit { Car = car, Base = best });
            }
        }

        bool Witnessed(Vector2 at)
        {
            foreach (var v in Villagers) if (Vector2.Distance(v.Pos, at) < WitnessRange) return true;
            foreach (var p in Pupils) if (p.Visible && Vector2.Distance(p.M.Pos, at) < WitnessRange) return true;
            foreach (var h in Herds) if (h.Shepherd != null && h.Shepherd.Visible && Vector2.Distance(h.Shepherd.M.Pos, at) < WitnessRange) return true;
            return false;
        }

        void OnEnteredCar(CarSim c)
        {
            if (c.Owned || c.Ai || c.Police) return;
            if (c != Stolen) { Thefts++; c.HomePos = c.Pos; c.HomeHeading = c.Heading; c.HomeSet = true; }
            if (Wanted) return;
            if (Witnessed(c.Pos)) { Stolen = c; Alert("Дуздӣ! Касе дид — милиса меояд!"); }
            else { Stolen = c; Say("Дуздидед… касе надид. Зуд дур шавед!", 5f); }
        }

        void Alert(string text)
        {
            if (Wanted) return;
            Wanted = true; WantedTime = 0; EscapeTimer = 0; CatchTimer = 0; Say(text, 6f); DispatchPolice();
        }

        void DispatchPolice()
        {
            for (int n = 0; n < Police.Count; n++)
            {
                var u = Police[n];
                // appear on a street 150–260 m from the player, the second one a little later
                Vector2 best = Police[n].Base; float bestErr = float.MaxValue; bool found = false;
                for (int i = 0; i < Roads.Roads.Count; i++)
                {
                    Road r = Roads.Roads[i];
                    if (r.Length < 30f || r.Data.kind == "path" || r.Data.kind == "track" || r.Width < 3f) continue;
                    Vector2 c = r.PointAt(r.Length * 0.5f, out _);
                    float err = Math.Abs(Vector2.Distance(c, Player.Pos) - (110f + 40f * n));
                    if (err < bestErr && !Static.Overlaps(c, 2.4f)) { bestErr = err; best = c; found = true; }
                }
                if (!found) best = Player.Pos + new Vector2(120f + 40f * n, 0);
                u.Car.Pos = best; u.Car.Vel = Vector2.Zero; u.Car.Occupied = true; u.Active = true; u.StuckT = u.ReverseT = 0;
                u.Car.Heading = Geo.HeadingOf(Player.Pos - best);
                u.Car.Settle(Heights, 0);
            }
        }

        void StopPolice()
        {
            foreach (var u in Police) { u.Active = false; u.Car.Occupied = false; u.Car.Vel = Vector2.Zero; u.Car.Pos = u.Base; u.Car.Settle(Heights, 0); }
            Wanted = false;
        }

        void StepPolice(float dt)
        {
            if (Mode != GameMode.Free) { if (Wanted) { StopPolice(); } return; }
            foreach (var u in Police)
            {
                if (!u.Active) continue;
                CarSim car = u.Car;
                Vector2 target = PlayerCar >= 0 ? Cars[PlayerCar].Pos + Cars[PlayerCar].Vel * 0.5f : Player.Pos;
                float dist = Vector2.Distance(target, car.Pos);
                u.AimT -= dt; if (u.AimT <= 0) { u.AimT = 0.4f; u.Aim = RouteTarget(car.Pos, target); }
                Vector2 to = u.Aim - car.Pos;
                float err = Geo.WrapAngle(Geo.HeadingOf(to) - car.Heading);
                var ci = new CarInput();
                if (u.ReverseT > 0) { u.ReverseT -= dt; ci.Throttle = -1f; ci.Steer = -u.Side; }
                else
                {
                    ci.Steer = Math.Max(-1f, Math.Min(1f, err * 1.8f));
                    ci.Throttle = dist < 8f ? (car.Vel.Length() > 4f ? -0.5f : 0f) : Math.Abs(err) > 1.0f ? 0.3f : Math.Abs(err) > 0.4f ? 0.6f : 1f;
                    if (car.Vel.Length() < 1.0f && dist > 9f) { u.StuckT += dt; if (u.StuckT > 1.3f) { u.StuckT = 0; u.ReverseT = 1.4f; u.Side = err >= 0 ? 1f : -1f; } }
                    else u.StuckT = 0;
                }
                car.Power = 1.05f;
                car.Step(dt, ci, this);
            }
            if (!Wanted) return;
            WantedTime += dt;
            float nearest = float.MaxValue;
            foreach (var u in Police) if (u.Active) nearest = Math.Min(nearest, Vector2.Distance(u.Car.Pos, Player.Pos));
            float speed = PlayerCar >= 0 ? Cars[PlayerCar].Vel.Length() : 0f;
            bool caught = nearest < (PlayerCar >= 0 ? 6.5f : 5f) && speed < 3.5f;
            CatchTimer = caught ? CatchTimer + dt : 0f;
            if (CatchTimer > 1.5f) { Busted(); return; }
            EscapeTimer = nearest > 230f ? EscapeTimer + dt : 0f;
            if (EscapeTimer > 12f) { Escapes++; Say("Аз милиса гурехтед! Мошин аз они шумост.", 7f); StopPolice(); }
        }

        // The point to steer at: along the streets towards 'dest' (a straight line would run into houses and walls).
        Vector2 RouteTarget(Vector2 from, Vector2 dest)
        {
            if (Vector2.Distance(from, dest) < 40f) return dest;
            RoadHit a = Roads.Nearest(from.X, from.Y, 60f), b = Roads.Nearest(dest.X, dest.Y, 200f);
            if (!a.Found || !b.Found) return dest;
            if (a.Distance > 5f) return a.Point;                  // off the street: back to it first
            var legs = RoutePlanner.Plan(Roads, a.Road, a.S, b.Road, b.S);
            if (legs == null || legs.Count == 0) return dest;
            const float look = 12f;
            float s = a.S; int li = 0; float budget = look;
            while (li < legs.Count)
            {
                var l = legs[li]; Road r = Roads.Roads[l.Road];
                float from0 = li == 0 ? s : l.S0, dir = l.S1 >= from0 ? 1f : -1f, rem = Math.Abs(l.S1 - from0);
                if (rem > budget) return r.PointAt(from0 + dir * budget, out _);
                budget -= rem; li++;
            }
            return Vector2.Distance(b.Point, dest) < 6f ? dest : b.Point;
        }

        void Busted()
        {
            LastFine = Math.Max(20, Math.Min(250, Money / 3)); LastFine = Math.Min(LastFine, Money);
            Money -= LastFine; Fines++;
            if (Stolen != null && Stolen.HomeSet)
            {
                if (PlayerCar >= 0 && Cars[PlayerCar] == Stolen) { PlayerCar = -1; Player.Hidden = false; Player.Pos = Stolen.Pos + Stolen.Right * 2f; Player.Y = Heights.Sample(Player.Pos.X, Player.Pos.Y); }
                Stolen.Wrecked = false; Stolen.Health = 100f;
                Stolen.Occupied = false; Stolen.Vel = Vector2.Zero; Stolen.Pos = Stolen.HomePos; Stolen.Heading = Stolen.HomeHeading; Stolen.Settle(Heights, 0);
            }
            Say("Дастгир шудед! Ҷарима: " + LastFine + " сомонӣ, мошин баргашт.", 7f);
            Stolen = null; StopPolice();
        }
    }
}
