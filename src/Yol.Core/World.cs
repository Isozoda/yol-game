using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    public struct PlayerInput
    {
        public Vector2 Move;        // on foot: desired direction in map coords (x east, y south), length 0..1
        public bool Run;
        public float Throttle;      // in a car
        public float Steer;
        public bool Handbrake;
        public bool ToggleVehicle;  // pressed this step
        public bool Punch, Kick;    // on foot, pressed this step
    }

    public sealed class CharacterSim
    {
        public const float Radius = 0.35f;
        public Vector2 Pos;
        public float Heading;
        public float Y;
        public float Speed;         // actual ground speed, m/s
        public bool Hidden;         // sitting in a car

        public void Step(float dt, Vector2 move, bool run, World w)
        {
            float mag = move.Length();
            Vector2 p0 = Pos;
            if (mag > 0.05f)
            {
                Vector2 dir = move / mag;
                if (mag > 1) mag = 1;
                float slope = Vector2.Dot(w.Heights.Gradient(Pos.X, Pos.Y, 0.8f), dir);
                float k = Math.Max(0.35f, Math.Min(1.15f, 1f - slope * 0.9f));
                if (slope > 1.4f) k = 0;                       // too steep to climb
                float v = (run ? 5.6f : 2.8f) * mag * k * (w.Boost > 0 ? 1.25f : 1f);
                Pos += dir * v * dt;
                Heading = Geo.TurnTowards(Heading, Geo.HeadingOf(dir), 10f * dt);
            }
            w.Static.Resolve(ref Pos, Radius, out _);
            w.PushOutOfCars(ref Pos, Radius, -1);
            float lim = w.Heights.Half - 20f;
            if (Pos.X <= HeightField.ArenaFrom) Pos = Vector2.Clamp(Pos, new Vector2(-lim), new Vector2(lim));
            Speed = dt > 0 ? Vector2.Distance(p0, Pos) / dt : 0;
            Y = w.Heights.Sample(Pos.X, Pos.Y);
        }
    }

    // A villager strolling along the edge of a street.
    // A village driver who follows the roads at a calm speed, keeps to the right and stops for anything in front.
    public sealed class TrafficDriver
    {
        public CarSim Car;
        public int Road, Dir = 1;
        public float S, Cruise, StuckTime;
        public Rng Rng;

        public void Step(float dt, World w, int self)
        {
            Road r = w.Roads.Roads[Road];
            // Keep S in step with where the car really is (search a few metres around it).
            float best = float.MaxValue, bs = S;
            for (float s = Math.Max(0, S - 6f); s <= Math.Min(r.Length, S + 8f); s += 0.75f)
            {
                float d = Vector2.DistanceSquared(r.PointAt(s, out _), Car.Pos);
                if (d < best) { best = d; bs = s; }
            }
            S = bs;
            if ((Dir > 0 && S > r.Length - 4f) || (Dir < 0 && S < 4f))
            {
                int e = Dir > 0 ? 1 : 0;
                var links = r.EndLinks[e];
                if (links.Count > 0 && Rng.Next01() < 0.9f)
                {
                    RoadLink l = links[Rng.Int(links.Count)];
                    Road nr = w.Roads.Roads[l.Road];
                    if (nr.Data.kind != "path" && nr.Data.kind != "track") { Road = l.Road; S = l.S; r = nr; }
                    Dir = S < 1f ? 1 : S > r.Length - 1f ? -1 : (Rng.Next01() < 0.5f ? 1 : -1);
                }
                else { Dir = -Dir; }
            }
            float look = 6f + Car.ForwardSpeed * 0.7f;
            float ts = Math.Max(0, Math.Min(r.Length, S + Dir * look));
            Vector2 c = r.PointAt(ts, out Vector2 t);
            t *= Dir;
            Vector2 target = c + Geo.Right(Geo.HeadingOf(t)) * Math.Max(1.0f, r.Width * 0.25f);
            float err = Geo.WrapAngle(Geo.HeadingOf(target - Car.Pos) - Car.Heading);

            float want = Cruise * (1f - 0.65f * Math.Min(1f, Math.Abs(err) / 0.9f));
            Vector2 fwd = Car.Forward;
            for (int i = 0; i < w.Cars.Count; i++)
            {
                if (i == self) continue;
                Vector2 d = w.Cars[i].Pos - Car.Pos;
                float ahead = Vector2.Dot(d, fwd);
                if (ahead > 0 && ahead < 11f && Math.Abs(Vector2.Dot(d, Car.Right)) < 2.3f) want = 0;
            }
            Vector2 pp = w.Player.Pos - Car.Pos;
            if (!w.Player.Hidden && Vector2.Dot(pp, fwd) > 0 && Vector2.Dot(pp, fwd) < 9f && Math.Abs(Vector2.Dot(pp, Car.Right)) < 2.2f) want = 0;
            foreach (var v in w.Villagers)
            {
                Vector2 d = v.Pos - Car.Pos;
                float ahead = Vector2.Dot(d, fwd);
                if (ahead > 0 && ahead < 9f && Math.Abs(Vector2.Dot(d, Car.Right)) < 2.0f) want = 0;
            }

            var ci = new CarInput
            {
                Steer = Math.Max(-1f, Math.Min(1f, err / 0.45f)),
                Throttle = Math.Max(-1f, Math.Min(1f, (want - Car.ForwardSpeed) * 0.7f))
            };
            Car.Step(dt, ci, w);

            // Wedged against something for a long while: set it back on the road.
            if (want > 1f && Car.Vel.Length() < 0.4f) StuckTime += dt; else StuckTime = 0;
            if (StuckTime > 7f)
            {
                StuckTime = 0;
                Vector2 q = r.PointAt(S, out Vector2 tt);
                Car.Pos = q + Geo.Right(Geo.HeadingOf(tt * Dir)) * Math.Max(1.0f, r.Width * 0.25f);
                Car.Heading = Geo.HeadingOf(tt * Dir); Car.Vel = Vector2.Zero;
            }
        }
    }

    public sealed class Villager
    {
        public int Kind;            // 0 man, 1 woman
        public Vector2 Pos;
        public float Heading, Y;
        public bool Moving;
        public int Road;
        public float S;
        public int Dir;             // +1 / -1 along the road
        public float Side;          // which edge: +1 / -1
        public float Offset;        // current sideways offset from the centre line
        public float Speed;
        public float Pause;
        public Rng Rng;
        public int Health = 3;
        public float Down, Flee;    // knocked down (seconds left) / running away after getting up
        public bool Hurt;           // a blow landed this step (for the view)
        public bool Taken;          // sitting in the player's taxi
        public float Angry, Swing, Cooldown;   // hit back at the player: time left angry / swinging / until the next blow

        public void Step(float dt, World w)
        {
            if (Taken) { Moving = false; return; }
            if (Down > 0) { Down -= dt; Moving = false; if (Down <= 0) { Flee = 9f; Health = 3; } return; }
            if (Swing > 0) Swing -= dt; if (Cooldown > 0) Cooldown -= dt;
            if (Angry > 0 && w.PlayerCar < 0 && w.Mode == GameMode.Free)
            {
                Angry -= dt;
                Vector2 to = w.Player.Pos - Pos; float dd = to.Length();
                if (dd > 1.25f && dd < 40f) { Vector2 dn = to / dd; Pos += dn * 3.2f * dt; Heading = Geo.HeadingOf(dn); Moving = true; w.Static.Resolve(ref Pos, 0.3f, out _); Y = w.Heights.Sample(Pos.X, Pos.Y); }
                else Moving = false;
                if (dd <= 1.6f && Cooldown <= 0) { Cooldown = 1.3f; Swing = 0.5f; w.HurtPlayer(1f); }
                return;
            }
            float spd = Speed; if (Flee > 0) { Flee -= dt; spd = Speed * 2.4f; }
            Road r = w.Roads.Roads[Road];
            float want = Side * Math.Max(0.6f, r.Width * 0.5f - 0.35f);
            bool wait = false;

            // Give way to moving cars.
            for (int i = 0; i < w.Cars.Count; i++)
            {
                CarSim c = w.Cars[i];
                Vector2 d = Pos - c.Pos;
                float dist = d.Length();
                if (dist > 14f || c.Vel.LengthSquared() < 1f) continue;
                if (Vector2.Dot(c.Vel, d) > 0)
                {
                    want = Side * (r.Width * 0.5f + 1.3f);
                    if (dist < 8f) wait = true;
                }
            }
            Offset += Math.Max(-2.5f * dt, Math.Min(2.5f * dt, want - Offset));

            if (Pause > 0) { Pause -= dt; wait = true; }
            else if (Rng.Next01() < dt / 45f) Pause = Rng.Range(2f, 7f);

            if (!wait)
            {
                S += Dir * spd * dt;
                if (S <= 0 || S >= r.Length)
                {
                    int e = S <= 0 ? 0 : 1;
                    var links = r.EndLinks[e];
                    if (links.Count > 0 && Rng.Next01() < 0.85f)
                    {
                        RoadLink l = links[Rng.Int(links.Count)];
                        Road = l.Road; S = l.S;
                        Road nr = w.Roads.Roads[Road];
                        if (S < 1f) Dir = 1; else if (S > nr.Length - 1f) Dir = -1; else Dir = Rng.Next01() < 0.5f ? 1 : -1;
                        r = nr;
                    }
                    else { Dir = -Dir; S = Math.Max(0, Math.Min(r.Length, S)); Side = -Side; }
                }
            }
            Moving = !wait;

            Vector2 c0 = r.PointAt(S, out Vector2 t);
            Vector2 nrm = new Vector2(-t.Y, t.X);
            Vector2 target = c0 + nrm * Offset;
            // Ease towards the target so road changes do not teleport.
            Vector2 delta = target - Pos;
            float dl = delta.Length();
            float maxStep = (spd + 1.5f) * dt;
            Pos = dl <= maxStep ? target : Pos + delta / dl * maxStep;
            w.Static.Resolve(ref Pos, 0.3f, out _);
            w.PushOutOfCars(ref Pos, 0.3f, -1);
            Heading = Geo.TurnTowards(Heading, Geo.HeadingOf(t * Dir), 5f * dt);
            Y = w.Heights.Sample(Pos.X, Pos.Y);
        }
    }

    public struct Pole { public Vector2 Pos; public float Heading; public int Road; }

    // Size of the generic model placed at a landmark that is known only as a point.
    public static class Landmark
    {
        // True when the map already has the real roof for this marker, so no generic model is needed.
        public static bool OnRealRoof(MapData map, PlaceData p)
        {
            string kind = p.kind == "house" ? "home" : p.kind;
            foreach (BuildingData b in map.buildings)
            {
                if (b.kind != kind) continue;
                float x = 0, z = 0; int n = b.xz.Length / 2;
                for (int i = 0; i < n; i++) { x += b.xz[2 * i]; z += b.xz[2 * i + 1]; }
                if ((x / n - p.x) * (x / n - p.x) + (z / n - p.z) * (z / n - p.z) < 30f * 30f) return true;
            }
            return false;
        }

        public static void Size(string kind, out float halfW, out float halfD, out float height)
        {
            switch (kind)
            {
                case "school": halfW = 14f; halfD = 5f; height = 4.2f; break;
                case "mosque": halfW = 6f; halfD = 7f; height = 5f; break;
                case "house": halfW = 6f; halfD = 4.5f; height = 3.0f; break;
                case "hospital": halfW = 10f; halfD = 5f; height = 3.8f; break;
                case "stadium": halfW = 20f; halfD = 30f; height = 0f; break;        // an open pitch
                case "sign": halfW = 1.1f; halfD = 0.15f; height = 2.2f; break;      // a name board only
                default: halfW = 4f; halfD = 3f; height = 3.2f; break;
            }
        }
    }

    // Everything that moves, plus the static world it moves in. No engine types.
    public sealed partial class World
    {
        public readonly MapData Map;
        public readonly HeightField Heights;
        public readonly RoadIndex Roads;
        public readonly Colliders Static = new Colliders();
        public readonly List<CarSim> Cars = new List<CarSim>();
        public readonly List<Villager> Villagers = new List<Villager>();
        public readonly List<TrafficDriver> Traffic = new List<TrafficDriver>();
        public readonly List<Pole> Poles = new List<Pole>();
        public readonly float[] PlaceHeading;   // facing of each landmark model (towards its nearest road)
        public readonly CharacterSim Player = new CharacterSim();
        public int PlayerCar = -1;              // index into Cars, or -1 on foot
        public double Time;

        public const float EnterDistance = 4.0f;
        public const float PoleSpacing = 45f;

        public World(MapData map, uint seed = 20261117u, int villagers = 26, int parkedCars = 4, int traffic = 6)
        {
            Map = map;
            Heights = HeightField.Decode(map.gridN, map.halfSize, map.minH, map.maxH, map.heightsB64);
            Roads = new RoadIndex(map.roads);
            var rng = new Rng(seed);

            foreach (var b in map.buildings)
            {
                var ring = new Vector2[b.xz.Length / 2];
                for (int i = 0; i < ring.Length; i++) ring[i] = new Vector2(b.xz[2 * i], b.xz[2 * i + 1]);
                Static.AddPolygon(ring);
            }
            PlaceHeading = new float[map.places.Length];
            for (int i = 0; i < map.places.Length; i++)
            {
                PlaceData p = map.places[i];
                RoadHit h = Roads.Nearest(p.x, p.z, 150f);
                PlaceHeading[i] = h.Found && h.Distance > 0.5f ? Geo.HeadingOf(h.Point - new Vector2(p.x, p.z)) : (float)Math.PI;
                Landmark.Size(p.kind, out float hw, out float hd, out _);
                if (p.kind != "stadium" && !Landmark.OnRealRoof(map, p)) Static.AddBox(new Vector2(p.x, p.z), hw, hd, PlaceHeading[i]);   // you can drive onto the pitch
            }
            foreach (var a in map.areas)
            {
                if (a.kind != "wall") continue;
                for (int i = 0; i + 3 < a.xz.Length; i += 2)
                {
                    Vector2 p = new Vector2(a.xz[i], a.xz[i + 1]), q = new Vector2(a.xz[i + 2], a.xz[i + 3]);
                    float len = Vector2.Distance(p, q);
                    if (len > 0.05f) Static.AddBox((p + q) * 0.5f, 0.15f, len * 0.5f, Geo.HeadingOf(q - p));
                }
            }
            for (int i = 0; i + 3 < map.trees.Length; i += 4)
                Static.AddCircle(new Vector2(map.trees[i], map.trees[i + 1]), map.trees[i + 2] < 0.5f ? 0.22f : 0.28f);

            // Utility poles along the main (asphalt) road, on its right-hand side.
            for (int ri = 0; ri < Roads.Roads.Count; ri++)
            {
                Road r = Roads.Roads[ri];
                if (r.Surface != Surface.Asphalt) continue;
                for (float s = PoleSpacing * 0.5f; s < r.Length; s += PoleSpacing)
                {
                    Vector2 c = r.PointAt(s, out Vector2 t);
                    Vector2 p = c + new Vector2(-t.Y, t.X) * (r.Width * 0.5f + 2.2f);
                    if (Static.Overlaps(p, 0.5f)) continue;
                    Poles.Add(new Pole { Pos = p, Heading = Geo.HeadingOf(t), Road = ri });
                    Static.AddCircle(p, 0.16f);
                }
            }

            // Player car on the road nearest to the village centre; player standing beside it.
            RoadHit centre = Roads.Nearest(0, 0, 3000f);
            Vector2 carPos = Vector2.Zero; float carHeading = 0;
            if (centre.Found)
            {
                Road r = Roads.Roads[centre.Road];
                carPos = r.PointAt(centre.S, out Vector2 t);
                carHeading = Geo.HeadingOf(t);
            }
            if (map.hasStart) { carPos = new Vector2(map.startX, map.startZ); carHeading = map.startHeading; }
            Vector2 playerPos = carPos + Geo.Right(carHeading) * -2.4f;
            float playerHeading = carHeading;
            // The game begins in front of the shop "Odil": the player stands at its door, the car waits beside him.
            // ...now in front of the player's own house "Хонаи мо" (falls back to Odil if the place is missing).
            int startPlace = -1;
            for (int pi = 0; pi < map.places.Length; pi++) if (map.places[pi].name == "Хонаи мо") startPlace = pi;
            if (startPlace < 0) for (int pi = 0; pi < map.places.Length; pi++) if (map.places[pi].name == "Odil") startPlace = pi;
            for (int pi = 0; pi < map.places.Length; pi++)
            {
                PlaceData p = map.places[pi];
                if (pi != startPlace) continue;
                bool home = p.name == "Хонаи мо";
                Vector2 shop = new Vector2(p.x, p.z);
                RoadHit h = Roads.Nearest(p.x, p.z, 400f);
                Vector2 u = h.Found && h.Distance > 1f ? Vector2.Normalize(h.Point - shop) : Geo.Forward(PlaceHeading[pi]);   // the shop's front looks towards the street
                Vector2 side = new Vector2(-u.Y, u.X);
                float d = home ? 5f : 8f;
                while (d < 30f && Static.Overlaps(shop + u * d, CharacterSim.Radius + 0.6f)) d += 1f;
                d += home ? 3f : 4.5f;                        // a few steps back from the wall, so the whole front shows
                playerPos = shop + u * d;
                playerHeading = Geo.HeadingOf(-u);
                carHeading = Geo.HeadingOf(side);
                carPos = playerPos + side * 3f;
                for (int k = 0; k < 8 && Static.Overlaps(carPos, 2.2f); k++) carPos += u * 1.0f;
                if (Static.Overlaps(carPos, 2.2f)) carPos = playerPos - side * 3f;
                break;
            }
            AddCar(carPos, carHeading, 0);
            Cars[0].Owned = true; Cars[0].Model = 0; Cars[0].Power = 1f;
            Player.Pos = playerPos;
            Player.Heading = playerHeading;
            HomeSpot = playerPos; HomeHeading = playerHeading;
            Player.Y = Heights.Sample(Player.Pos.X, Player.Pos.Y);

            // Parked cars and villagers on village streets near the centre.
            var streets = new List<int>();
            for (int i = 0; i < Roads.Roads.Count; i++)
            {
                Road r = Roads.Roads[i];
                if (r.Length < 30f || r.Data.kind == "path" || r.Data.kind == "track") continue;
                Vector2 mid = r.PointAt(r.Length * 0.5f, out _);
                if (mid.Length() < 1100f) streets.Add(i);
            }
            if (streets.Count == 0) for (int i = 0; i < Roads.Roads.Count; i++) streets.Add(i);
            if (streets.Count > 0)
            {
                for (int i = 0; i < parkedCars; i++)
                {
                    for (int attempt = 0; attempt < 20; attempt++)
                    {
                        Road r = Roads.Roads[streets[rng.Int(streets.Count)]];
                        float s = rng.Range(8f, Math.Max(9f, r.Length - 8f));
                        Vector2 c = r.PointAt(s, out Vector2 t);
                        Vector2 p = c + new Vector2(-t.Y, t.X) * (r.Width * 0.5f + 1.4f);
                        if (Vector2.Distance(p, carPos) < 25f || Static.Overlaps(p, 2.2f) || NearCar(p, 12f)) continue;
                        AddCar(p, Geo.HeadingOf(t) + (rng.Next01() < 0.5f ? 0 : (float)Math.PI), 1 + i % 3);
                        break;
                    }
                }
                // Cars with drivers (and often a passenger) going about their day.
                for (int i = 0, made = 0; i < traffic * 6 && made < traffic; i++)
                {
                    int ri = streets[rng.Int(streets.Count)];
                    Road r = Roads.Roads[ri];
                    if (r.Width < 3f || r.Length < 60f) continue;
                    int dir = rng.Next01() < 0.5f ? 1 : -1;
                    float s = rng.Range(12f, r.Length - 12f);
                    Vector2 c = r.PointAt(s, out Vector2 t);
                    float hd = Geo.HeadingOf(t * dir);
                    Vector2 p = c + Geo.Right(hd) * Math.Max(1.0f, r.Width * 0.25f);
                    if (Vector2.Distance(p, carPos) < 40f || Static.Overlaps(p, 2.2f) || NearCar(p, 20f)) continue;
                    AddCar(p, hd, 1 + (made + 2) % 4);
                    CarSim car = Cars[Cars.Count - 1];
                    car.Ai = true; car.Occupied = true; car.Look = made * 7 + 3; car.Passenger = rng.Next01() < 0.55f;
                    Traffic.Add(new TrafficDriver { Car = car, Road = ri, S = s, Dir = dir, Cruise = rng.Range(5.5f, 9f), Rng = new Rng(rng.NextUInt()) });
                    made++;
                }
                for (int i = 0; i < villagers; i++)
                {
                    int ri = streets[rng.Int(streets.Count)];
                    Road r = Roads.Roads[ri];
                    var v = new Villager
                    {
                        Kind = i % 2, Road = ri, S = rng.Range(0, r.Length), Dir = rng.Next01() < 0.5f ? 1 : -1,
                        Side = rng.Next01() < 0.5f ? 1 : -1, Speed = rng.Range(1.0f, 1.5f), Rng = new Rng(rng.NextUInt())
                    };
                    v.Offset = v.Side * Math.Max(0.6f, r.Width * 0.5f - 0.35f);
                    Vector2 c = r.PointAt(v.S, out Vector2 t);
                    v.Pos = c + new Vector2(-t.Y, t.X) * v.Offset;
                    v.Heading = Geo.HeadingOf(t * v.Dir);
                    v.Y = Heights.Sample(v.Pos.X, v.Pos.Y);
                    Villagers.Add(v);
                }
            }
            BuildHouseYards(rng);
            BuildLife(rng);
            BuildInteriors(rng);
            BuildTaxi(rng);
            BuildPolice(rng);
            PlaceParkingAndDealer(rng);
        }

        bool NearCar(Vector2 p, float d)
        {
            foreach (var c in Cars) if (Vector2.Distance(c.Pos, p) < d) return true;
            return false;
        }

        void AddCar(Vector2 pos, float heading, int paint)
        {
            var c = new CarSim { Pos = pos, Heading = Geo.WrapAngle(heading), Paint = paint };
            c.Settle(Heights, 0);
            Cars.Add(c);
        }

        public void PushOutOfCars(ref Vector2 pos, float radius, int exceptCar)
        {
            for (int i = 0; i < Cars.Count; i++)
            {
                if (i == exceptCar) continue;
                CarSim c = Cars[i];
                Vector2 d = pos - c.Pos;
                if (d.LengthSquared() > 16f) continue;
                Vector2 f = c.Forward, r = c.Right;
                float lf = Vector2.Dot(d, f), lr = Vector2.Dot(d, r);
                float ex = CarSim.HalfLength + radius, ey = CarSim.HalfWidth + radius;
                if (Math.Abs(lf) >= ex || Math.Abs(lr) >= ey) continue;
                float pf = ex - Math.Abs(lf), pr = ey - Math.Abs(lr);
                if (pr < pf) pos += r * (lr >= 0 ? pr : -pr); else pos += f * (lf >= 0 ? pf : -pf);
            }
        }

        public int NearestCar(out float distance)
        {
            int best = -1; distance = float.MaxValue;
            for (int i = 0; i < Cars.Count; i++)
            {
                float d = Vector2.Distance(Cars[i].Pos, Player.Pos);
                if (Cars[i].Ai) continue;
                if (d < distance) { distance = d; best = i; }
            }
            return best;
        }

        public bool CanEnter { get { if (PlayerCar >= 0) return false; int i = NearestCar(out float d); return i >= 0 && d <= EnterDistance && !Cars[i].Wrecked; } }
        public bool CanExit => PlayerCar >= 0 && Cars[PlayerCar].Vel.Length() < 3f;

        public bool ToggleVehicle()
        {
            if (PlayerCar < 0)
            {
                int i = NearestCar(out float d);
                if (i < 0 || d > EnterDistance) return false;
                if (Cars[i].Wrecked) { Say("Ин мошин вайрон шуд — каме сабр кунед, мекашонанд.", 3f); return false; }
                PlayerCar = i; Cars[i].Occupied = true; Player.Hidden = true;
                OnEnteredCar(Cars[i]);
                return true;
            }
            CarSim c = Cars[PlayerCar];
            if (c.Vel.Length() >= 3f) return false;
            // Step out on the driver's (left) side, or the other side if a wall is there.
            Vector2[] tries = { c.Pos - c.Right * 1.9f, c.Pos + c.Right * 1.9f, c.Pos - c.Forward * 3.0f, c.Pos + c.Forward * 3.0f };
            Vector2 spot = tries[0];
            foreach (var t in tries) if (!Static.Overlaps(t, CharacterSim.Radius)) { spot = t; break; }
            Player.Pos = spot; Player.Heading = c.Heading; Player.Hidden = false;
            Player.Y = Heights.Sample(spot.X, spot.Y);
            c.Occupied = false; PlayerCar = -1;
            return true;
        }

        public void Step(float dt, PlayerInput input)
        {
            if (dt <= 0) return;
            if (dt > 0.05f) dt = 0.05f;
            Time += dt;
            if (input.ToggleVehicle) ToggleVehicle();

            for (int i = 0; i < Cars.Count; i++)
            {
                var ci = new CarInput();
                if (Cars[i].Ai) continue;      // the traffic drivers step their own cars below
                if (i == PlayerCar) { ci.Throttle = input.Throttle; ci.Steer = input.Steer; ci.Handbrake = input.Handbrake; }
                Cars[i].Step(dt, ci, this);
            }
            foreach (var d in Traffic) d.Step(dt, this, Cars.IndexOf(d.Car));
            // Cars shove each other apart (simple disc test on the centres).
            for (int i = 0; i < Cars.Count; i++)
                for (int j = i + 1; j < Cars.Count; j++)
                {
                    CarSim a = Cars[i], b = Cars[j];
                    Vector2 d = b.Pos - a.Pos;
                    float l = d.Length(), min = 2.3f;
                    if (l >= min || l < 1e-4f) continue;
                    Vector2 n = d / l;
                    float pen = min - l;
                    float rel = Vector2.Dot(a.Vel - b.Vel, n);
                    a.Pos -= n * pen * 0.5f; b.Pos += n * pen * 0.5f;
                    if (rel > 0) { a.Vel -= n * rel * 0.6f; b.Vel += n * rel * 0.5f; }
                    if (rel > 3.5f && !a.Police && !b.Police) { a.Hit(rel); b.Hit(rel); foreach (var cc in new[] { a, b }) if (!cc.Wrecked && cc.Health <= 0 && !cc.Owned && !cc.Ai && !cc.Police) { cc.Wrecked = true; cc.Health = 0; cc.WreckT = 0; CarWrecked(cc); } }
                }

            if (PlayerCar >= 0)
            {
                CarSim c = Cars[PlayerCar];
                Player.Pos = c.Pos; Player.Heading = c.Heading; Player.Y = c.Y; Player.Speed = 0;
            }
            else Player.Step(dt, ShopOpen ? Vector2.Zero : input.Move, input.Run, this);
            StepFight(dt, input);
            StepMayhem(dt);

            for (int i = 0; i < Villagers.Count; i++) Villagers[i].Step(dt, this);
            StepLife(dt);
            StepTaxi(dt);
            StepPolice(dt);
            StepParking(dt);
        }
    }
}
