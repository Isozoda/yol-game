using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    // What can be bought. 'Body' picks the drawing, 'Power' scales top speed and pull.
    // These are generic body shapes drawn in code, not licensed brand models.
    public sealed class CarModel
    {
        public int Id;
        public string Name;       // shown in the shop
        public string Body;       // "elantra" | "gclass" | "m5" | "x7"
        public int Price;         // somoni; 0 = you start with it
        public float Power;
        public int Paint;         // index into the body-colour table
    }

    public static class Catalogue
    {
        public static readonly CarModel[] All =
        {
            new CarModel { Id = 0, Name = "Hyundai Elantra N",         Body = "elantra",   Price = 0,     Power = 1.00f, Paint = 0 },
            new CarModel { Id = 1, Name = "Mercedes G-класс",        Body = "gclass", Price = 14000, Power = 0.95f, Paint = 4 },
            new CarModel { Id = 2, Name = "BMW X7",                  Body = "x7",    Price = 16000, Power = 1.00f, Paint = 1 },
            new CarModel { Id = 3, Name = "BMW M5",                  Body = "m5",    Price = 26000, Power = 1.10f, Paint = 2 },
            new CarModel { Id = 4, Name = "Мотоцикл (спорт)",        Body = "moto",  Price = 9000,  Power = 1.25f, Paint = 2 },
        };
        public static CarModel Get(int id) => id >= 0 && id < All.Length ? All[id] : All[1];
    }

    // What is written to the phone between runs.
    [Serializable]
    public class OwnedCar { public int model; public int paint; public float x, z, heading; }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int money;
        public bool[] done = new bool[0];       // legacy
        public int[] stars = new int[0];        // best stars per parking level
        public int selected;                    // which owned car is the one you drive
        public OwnedCar[] cars = new OwnedCar[0];
        public bool hasPlayer; public float px, pz, pheading;
        public int inCar = -1;                  // index into cars, or -1 on foot
        public float[] markX = new float[0], markZ = new float[0];     // the player's own map marks
    }

    public enum GameEvent { None, ParkingDone, ParkingRepeat, Bought, NoMoney, Far, ParkingFailed }
    public enum GameMode { Menu, Free, Parking }

    public sealed class Cone { public Vector2 Pos; public bool Down; }

    // A parking exercise: put the car inside the marked slot, straight and still, for a moment.
    public sealed class ParkingLevel
    {
        public string Name;
        public int Number, Style;
        public int Location = 1;       // 0 = walled yard, 1 = out in the village
        public Vector2 YardCenter, YardHalf;
        public List<ParkedCar> Parked = new List<ParkedCar>();
        public List<Block> Buses = new List<Block>();
        public Vector2 Center;
        public float Heading;          // direction of the slot's long side
        public float Length, Width;
        public int Reward;
        public bool Done => Stars > 0;
        public int Stars;              // best result so far, 0 = never finished
        public Vector2 Start; public float StartHeading;     // where the exercise begins
        public List<Vector2> Path = new List<Vector2>();     // the green guide line
        public List<Cone> Cones = new List<Cone>();
        public float TimeLimit;        // 0 = no limit
        public float ParTime;          // finishing before this keeps the third star
        public string Info;
        public float Hold;             // seconds spent correctly parked
        public bool Latched;           // just paid out; the car must leave the slot first
        public const float HoldNeeded = 1.3f;

        public Vector2 Forward => Geo.Forward(Heading);
        public Vector2 Right => Geo.Right(Heading);

        // How far the car is from a perfect spot: true when it counts as parked.
        public bool Fits(CarSim car, out float along, out float across, out float angle)
        {
            Vector2 d = car.Pos - Center;
            along = Vector2.Dot(d, Forward); across = Vector2.Dot(d, Right);
            float a = Math.Abs(Geo.WrapAngle(car.Heading - Heading));
            angle = Math.Min(a, (float)Math.PI - a);                 // nose in or reversed in: both fine
            float alongTol = (Length * 0.5f - CarSim.HalfLength) + 0.4f;
            float acrossTol = (Width * 0.5f - CarSim.HalfWidth) + 0.15f;
            return Math.Abs(along) <= alongTol && Math.Abs(across) <= acrossTol && angle <= 0.16f && car.Vel.Length() < 0.35f;
        }
    }

    public struct DealerSpot { public Vector2 Pos; public float Heading; public bool Found; }

    public sealed partial class World
    {
        public readonly List<ParkingLevel> Levels = new List<ParkingLevel>();
        public DealerSpot Dealer;
        public int Money;
        public GameEvent LastEvent; public int LastEventValue; public double LastEventTime = -99;
        public const float DealerRadius = 14f;

        void Raise(GameEvent e, int value) { LastEvent = e; LastEventValue = value; LastEventTime = Time; }

        // ---- modes and the parking exercise session ----
        public GameMode Mode = GameMode.Menu;
        public int ActiveLevel = -1;
        public float SessionTime;
        public int Hits;
        public int SessionState;          // 0 running, 1 won, 2 failed
        public int EarnedStars, EarnedMoney;
        public int SelectedCar;           // index into Cars of the owned car you drive
        double _lastHitAt = -9;

        // Each location has its own chain: the first is open, every next one needs the one before.
        public bool IsUnlocked(int level) => level >= 0 && level < Levels.Count &&
            (level == 0 || Levels[level - 1].Location != Levels[level].Location || Levels[level - 1].Stars > 0);
        public int NextLevel(int level) => level + 1 < Levels.Count && level >= 0 && Levels[level + 1].Location == Levels[level].Location ? level + 1 : -1;

        // While an exercise runs your car is away from where you left it; this remembers the place.
        bool _away; int _awayCar; Vector2 _homeCar; float _homeHeading;

        void ReturnHome()
        {
            if (!_away) return;
            _away = false;
            CarSim car = Cars[_awayCar];
            car.Pos = _homeCar; car.Heading = _homeHeading; car.Vel = Vector2.Zero; car.SteerAngle = 0; car.Settle(Heights, 0);
            if (PlayerCar == _awayCar) { Player.Pos = car.Pos; Player.Y = car.Y; }
        }

        public void EnterFreeRoam() { ReturnHome(); Mode = GameMode.Free; ActiveLevel = -1; }
        public void EnterMenu() { ReturnHome(); Mode = GameMode.Menu; }

        // Free driving straight from the menu: sit in the chosen car.
        public void DriveSelected()
        {
            EnterFreeRoam();
            if (SelectedCar < 0 || SelectedCar >= Cars.Count || !Cars[SelectedCar].Owned) SelectedCar = 0;
            if (PlayerCar == SelectedCar) return;
            if (PlayerCar >= 0) Cars[PlayerCar].Occupied = false;
            PlayerCar = SelectedCar; Cars[PlayerCar].Occupied = true; Player.Hidden = true;
            Player.Pos = Cars[PlayerCar].Pos; Player.Y = Cars[PlayerCar].Y;
        }

        // Moves your chosen car to the start of an exercise and begins timing.
        public bool StartLevel(int level)
        {
            if (level < 0 || level >= Levels.Count || !IsUnlocked(level)) return false;
            if (SelectedCar < 0 || SelectedCar >= Cars.Count || !Cars[SelectedCar].Owned) SelectedCar = 0;
            if (PlayerCar >= 0 && PlayerCar != SelectedCar) { Cars[PlayerCar].Occupied = false; }
            ParkingLevel lv = Levels[level];
            CarSim car = Cars[SelectedCar];
            if (_away && _awayCar != SelectedCar) ReturnHome();
            if (!_away) { _away = true; _awayCar = SelectedCar; _homeCar = car.Pos; _homeHeading = car.Heading; }
            car.Pos = lv.Start; car.Heading = lv.StartHeading; car.Vel = Vector2.Zero; car.SteerAngle = 0; car.Settle(Heights, 0);
            car.Occupied = true; PlayerCar = SelectedCar; Player.Hidden = true;
            Player.Pos = car.Pos; Player.Y = car.Y;
            foreach (var c in lv.Cones) c.Down = false;
            lv.Hold = 0; lv.Latched = false;
            ActiveLevel = level; Mode = GameMode.Parking;
            SessionTime = 0; Hits = 0; SessionState = 0; EarnedStars = 0; EarnedMoney = 0; _lastHitAt = Time;
            car.LastBump = Time;
            return true;
        }
        public bool Retry() => ActiveLevel >= 0 && StartLevel(ActiveLevel);

        // Builds the exercises: four sites, each used twice (an easy and a harder lane with cones and a clock).
        void PlaceParkingAndDealer(Rng rng)
        {
            var specs = new[]
            {
                new { Name = "Паркинги оддӣ",      Reward = 300,  Len = 6.6f, Wid = 3.6f,  Style = 0, Info = "Ҷои кушод" },
                new { Name = "Байни ду мошин",     Reward = 700,  Len = 5.8f, Wid = 2.95f, Style = 1, Info = "Байни ду мошин" },
                new { Name = "Паркинги параллелӣ", Reward = 1200, Len = 6.7f, Wid = 3.0f,  Style = 2, Info = "Параллелӣ дар назди мошинҳо" },
                new { Name = "Ҷои танг",           Reward = 2200, Len = 5.3f, Wid = 2.5f,  Style = 3, Info = "Ҷои танг бо девор" },
            };
            var used = new List<Vector2>();
            Vector2 start = Player.Pos;
            Dealer = FindSpot(start, 25f, 420f, used, 11f, out float dh) ? new DealerSpot { Pos = used[used.Count - 1], Heading = dh, Found = true } : default;
            var sites = new List<ParkingLevel>();
            foreach (var sp in specs)
            {
                if (!FindSpot(start, 40f, 900f, used, 9f, out float h)) continue;
                Vector2 c = used[used.Count - 1];
                float heading = sp.Style == 1 || sp.Style == 3 ? h + (float)Math.PI * 0.5f : h;
                var lv = new ParkingLevel { Name = sp.Name, Center = c, Heading = Geo.WrapAngle(heading), Length = sp.Len, Width = sp.Wid, Reward = sp.Reward, Info = sp.Info };
                Vector2 fwd = lv.Forward, right = lv.Right;
                if (sp.Style == 1 || sp.Style == 3)
                {
                    float gap = sp.Wid * 0.5f + CarSim.HalfWidth + 0.12f;
                    AddDecoCar(c - right * gap, lv.Heading, 2); AddDecoCar(c + right * gap, lv.Heading, 3);
                    if (sp.Style == 3) Static.AddBox(c + fwd * (sp.Len * 0.5f + 0.35f), sp.Wid * 0.5f + 2.2f, 0.3f, lv.Heading);
                }
                else if (sp.Style == 2)
                {
                    float gap = sp.Len * 0.5f + CarSim.HalfLength + 0.12f;
                    AddDecoCar(c - fwd * gap, lv.Heading, 2); AddDecoCar(c + fwd * gap, lv.Heading, 4);
                }
                sites.Add(lv);
                lv.Style = sp.Style;
            }
            // Easy levels first, then the harder ones on the same sites.
            for (int pass = 0; pass < 2; pass++)
                foreach (var site in sites)
                {
                    var lv = pass == 0 ? site : Clone(site);
                    lv.Number = Levels.Count + 1;
                    DesignApproach(lv, pass == 1);
                    Levels.Add(lv);
                }
            BuildYards();
        }

        static ParkingLevel Clone(ParkingLevel s) => new ParkingLevel
        {
            Name = s.Name, Center = s.Center, Heading = s.Heading, Length = s.Length, Width = s.Width, Reward = s.Reward, Info = s.Info, Style = s.Style
        };

        // Start point, guide line, cones and clock of one exercise.
        void DesignApproach(ParkingLevel lv, bool hard)
        {
            Vector2 fwd = lv.Forward, right = lv.Right, c = lv.Center;
            float dist = hard ? 34f : 20f;
            Vector2 bestStart = c - fwd * dist; Vector2 control = c - fwd * 9f;
            bool ok = false;
            for (int k = 0; k < 6 && !ok; k++)
            {
                float side = (k % 2 == 0 ? 1 : -1) * (k / 2) * 5f;
                Vector2 st, ctl;
                if (lv.Style == 2) { float sg = k % 2 == 0 ? 1 : -1; st = c + right * (sg * dist * 0.6f) - fwd * 4f * (1 + k / 2); ctl = c + right * (sg * 8f); }
                else { st = c - fwd * dist + right * side; ctl = c - fwd * 9f; }
                if (Static.Overlaps(st, 2.6f)) continue;
                bestStart = st; control = ctl; ok = true;
            }
            lv.Start = bestStart;
            lv.StartHeading = Geo.HeadingOf(control - lv.Start);
            // Guide line: a smooth curve start -> control -> slot.
            int n = Math.Max(6, (int)(Vector2.Distance(lv.Start, c) / 1.6f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1 - t;
                lv.Path.Add(u * u * lv.Start + 2 * u * t * control + t * t * c);
            }
            lv.TimeLimit = hard ? 90f : 0f;
            lv.ParTime = hard ? 55f : 0f;
            if (hard)
            {
                lv.Reward = (int)(lv.Reward * 1.6f);
                lv.Info = lv.Info + " · конусҳо · вақт";
                // Cones along both sides of the line, leaving a lane of about 4.5 m.
                for (int i = 2; i < lv.Path.Count - 4; i += 3)
                {
                    Vector2 d = Vector2.Normalize(lv.Path[i + 1] - lv.Path[i]);
                    Vector2 nrm = new Vector2(-d.Y, d.X);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 p = lv.Path[i] + nrm * (s * 2.25f);
                        if (Static.Overlaps(p, 0.4f)) continue;
                        lv.Cones.Add(new Cone { Pos = p });
                    }
                }
            }
        }

        void AddDecoCar(Vector2 pos, float heading, int paint)
        {
            AddCar(pos, heading, paint);
            Cars[Cars.Count - 1].Ai = true;
        }

        bool FindSpot(Vector2 around, float rMin, float rMax, List<Vector2> used, float clear, out float heading)
        {
            heading = 0;
            for (float r = rMin; r <= rMax; r += 20f)
                for (int k = 0; k < 18; k++)
                {
                    float ang = (k * 20f + (r * 0.37f) % 20f) * (float)Math.PI / 180f;
                    Vector2 p = around + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * r;
                    if (Math.Abs(p.X) > Heights.Half - 120f || Math.Abs(p.Y) > Heights.Half - 120f) continue;
                    if (Static.Overlaps(p, clear)) continue;
                    bool near = false; foreach (var u in used) if (Vector2.Distance(u, p) < 60f) { near = true; break; }
                    if (near) continue;
                    float maxSlope = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * (float)Math.PI / 4f;
                        Vector2 q = p + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * 8f;
                        maxSlope = Math.Max(maxSlope, Math.Abs(Heights.Sample(q.X, q.Y) - Heights.Sample(p.X, p.Y)) / 8f);
                    }
                    if (maxSlope > 0.10f) continue;
                    RoadHit h = Roads.Nearest(p.X, p.Y, 90f);
                    if (!h.Found || h.Distance < Roads.Roads[h.Road].Width * 0.5f + 7f) continue;
                    Roads.Roads[h.Road].PointAt(h.S, out Vector2 t);
                    heading = Geo.HeadingOf(t);
                    used.Add(p);
                    return true;
                }
            return false;
        }

        // Every step while an exercise is running: clock, cones, hits, parked?
        void StepParking(float dt)
        {
            if (Mode != GameMode.Parking || ActiveLevel < 0 || SessionState != 0 || PlayerCar < 0) return;
            ParkingLevel lv = Levels[ActiveLevel];
            CarSim car = Cars[PlayerCar];
            SessionTime += dt;
            // Cones: knocked over when the car's body touches them.
            Vector2 fwd = car.Forward, right = car.Right;
            foreach (var cn in lv.Cones)
            {
                if (cn.Down) continue;
                Vector2 d = cn.Pos - car.Pos;
                if (Math.Abs(Vector2.Dot(d, fwd)) < CarSim.HalfLength + 0.15f && Math.Abs(Vector2.Dot(d, right)) < CarSim.HalfWidth + 0.15f) { cn.Down = true; AddHit(); }
            }
            if (car.LastBump > _lastHitAt && car.LastBump > Time - 0.2) AddHit();      // a wall, a tree, a house...
            foreach (var other in Cars)                                                // ... or another car
                if (other != car && Vector2.Distance(other.Pos, car.Pos) < 2.25f && Time - _lastHitAt > 1.5) AddHit();

            bool ok = lv.Fits(car, out _, out _, out _);
            if (!ok) lv.Latched = false;
            lv.Hold = ok ? lv.Hold + dt : 0f;
            if (lv.Hold >= ParkingLevel.HoldNeeded) { Win(lv); return; }
            if (lv.TimeLimit > 0 && SessionTime > lv.TimeLimit) Fail();
            else if (Hits >= 1) Fail();               // as in the real parking games: touching anything ends the attempt
        }

        void AddHit() { if (Time - _lastHitAt < 0.6) return; Hits++; _lastHitAt = Time; }

        void Win(ParkingLevel lv)
        {
            SessionState = 1;
            int stars = lv.ParTime <= 0 || SessionTime <= lv.ParTime ? 3 : SessionTime <= lv.ParTime * 1.5f ? 2 : 1;      // a clean run always; the stars are for speed
            EarnedStars = stars;
            bool first = !lv.Done;
            float k = stars == 3 ? 1f : stars == 2 ? 0.7f : 0.5f;
            EarnedMoney = first ? (int)(lv.Reward * k) : (stars > lv.Stars ? (int)(lv.Reward * 0.25f) : lv.Reward / 10);
            if (stars > lv.Stars) lv.Stars = stars;
            Money += EarnedMoney;
            Raise(first ? GameEvent.ParkingDone : GameEvent.ParkingRepeat, EarnedMoney);
        }

        void Fail() { SessionState = 2; Raise(GameEvent.ParkingFailed, 0); }

        public bool NearDealer => Dealer.Found && PlayerCar < 0 && Vector2.Distance(Player.Pos, Dealer.Pos) <= DealerRadius;

        // Buys a car; it appears on the market square and is yours from then on.
        public int FindOwned(int model) { for (int i = 0; i < Cars.Count; i++) if (Cars[i].Owned && Cars[i].Model == model) return i; return -1; }

        public bool Buy(int modelId, bool fromGarage = false, int paint = -1)
        {
            CarModel m = Catalogue.Get(modelId);
            if (!fromGarage && !NearDealer) { Raise(GameEvent.Far, 0); return false; }
            if (FindOwned(modelId) >= 0) return false;
            if (Money < m.Price) { Raise(GameEvent.NoMoney, m.Price - Money); return false; }
            Vector2 fwd = Geo.Forward(Dealer.Heading), right = Geo.Right(Dealer.Heading);
            Vector2 pos = Dealer.Pos; int ring = 0;
            for (; ring < 12; ring++)
            {
                pos = Dealer.Pos + right * (3.4f * ((ring % 2 == 0 ? 1 : -1) * ((ring + 1) / 2))) + fwd * (-3f + 6f * (ring / 6));
                if (!NearCar(pos, 3.6f) && !Static.Overlaps(pos, 2.2f)) break;
            }
            Money -= m.Price;
            AddCar(pos, Dealer.Heading, paint >= 0 ? paint : m.Paint);
            CarSim c = Cars[Cars.Count - 1];
            c.Model = m.Id; c.Power = m.Power; c.Owned = true;
            SelectedCar = Cars.Count - 1;
            Raise(GameEvent.Bought, m.Price);
            return true;
        }

        // Writes everything that should survive a restart.
        public SaveData Export()
        {
            var s = new SaveData { money = Money, done = new bool[Levels.Count], stars = new int[Levels.Count] };
            for (int i = 0; i < Levels.Count; i++) { s.done[i] = Levels[i].Done; s.stars[i] = Levels[i].Stars; }
            var cars = new List<OwnedCar>();
            int inCar = -1;
            for (int i = 0; i < Cars.Count; i++)
            {
                if (!Cars[i].Owned) continue;
                if (i == PlayerCar) inCar = cars.Count;
                if (i == SelectedCar) s.selected = cars.Count;
                bool away = _away && i == _awayCar;
                Vector2 at = away ? _homeCar : Cars[i].Pos;
                cars.Add(new OwnedCar { model = Cars[i].Model, paint = Cars[i].Paint, x = at.X, z = at.Y, heading = away ? _homeHeading : Cars[i].Heading });
            }
            s.cars = cars.ToArray(); s.inCar = inCar;
            s.markX = new float[Marks.Count]; s.markZ = new float[Marks.Count];
            for (int i = 0; i < Marks.Count; i++) { s.markX[i] = Marks[i].X; s.markZ[i] = Marks[i].Y; }
            Vector2 me = _away && PlayerCar == _awayCar ? _homeCar : InRoom >= 0 ? _outPos : Player.Pos;
            s.hasPlayer = true; s.px = me.X; s.pz = me.Y; s.pheading = Player.Heading;
            return s;
        }

        // Puts the world back the way the player left it. Returns the cars that were added (so they can be drawn).
        public List<CarSim> Import(SaveData s)
        {
            var added = new List<CarSim>();
            if (s == null || s.version != 1) return added;
            Money = Math.Max(0, s.money);
            Marks.Clear();
            if (s.markX != null && s.markZ != null) for (int i = 0; i < Math.Min(s.markX.Length, s.markZ.Length) && i < MaxMarks; i++) if (!float.IsNaN(s.markX[i]) && !float.IsNaN(s.markZ[i])) Marks.Add(new Vector2(s.markX[i], s.markZ[i]));
            MarksVersion++;
            for (int i = 0; i < Levels.Count; i++)
            {
                if (s.stars != null && i < s.stars.Length) Levels[i].Stars = s.stars[i];
                else if (s.done != null && i < s.done.Length && s.done[i]) Levels[i].Stars = 1;
            }
            int ownedIndex = 0;
            var ownedExisting = new List<CarSim>();
            foreach (var c in Cars) if (c.Owned) ownedExisting.Add(c);
            var inCarMap = new List<CarSim>();
            if (s.cars != null)
                foreach (var oc in s.cars)
                {
                    var pos = new Vector2(oc.x, oc.z);
                    if (float.IsNaN(pos.X) || float.IsNaN(pos.Y) || Math.Abs(pos.X) > Heights.Half || Math.Abs(pos.Y) > Heights.Half) continue;
                    CarSim car;
                    if (ownedIndex < ownedExisting.Count && ownedExisting[ownedIndex].Model == oc.model) car = ownedExisting[ownedIndex];
                    else
                    {
                        AddCar(pos, oc.heading, oc.paint);
                        car = Cars[Cars.Count - 1];
                        car.Model = oc.model; car.Power = Catalogue.Get(oc.model).Power; car.Owned = true;
                        added.Add(car);
                    }
                    ownedIndex++;
                    car.Pos = pos; car.Heading = Geo.WrapAngle(oc.heading); car.Vel = Vector2.Zero; car.Settle(Heights, 0);
                    inCarMap.Add(car);
                }
            if (s.selected >= 0 && s.selected < inCarMap.Count) SelectedCar = Cars.IndexOf(inCarMap[s.selected]);
            if (s.hasPlayer && !float.IsNaN(s.px) && !float.IsNaN(s.pz))
            {
                Player.Pos = new Vector2(s.px, s.pz); Player.Heading = s.pheading; Player.Y = Heights.Sample(s.px, s.pz);
            }
            if (s.inCar >= 0 && s.inCar < inCarMap.Count)
            {
                PlayerCar = Cars.IndexOf(inCarMap[s.inCar]); Cars[PlayerCar].Occupied = true; Player.Hidden = true;
            }
            return added;
        }
    }
}
