using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    // The daily life of the village: a clock, the two herds that go to pasture and come back, the school children.
    // TIME IS COMPRESSED: one game hour lasts World.GameHourSeconds real seconds, and everybody walks a little faster
    // than a person really does, so the whole day can be seen. The routines are the user's description of village life
    // (two herds, two school shifts); the animals, their owners and the pupils' homes are GENERATED, not real people.
    public struct RouteLeg { public int Road; public float S0, S1; }

    public static class RoutePlanner
    {
        // Where two streets meet: the end links, and also crossings in the middle of a street (sampled every 6 m, within 6 m).
        sealed class Graph { public Dictionary<int, List<(int to, float sFrom, float sTo)>> Adj = new Dictionary<int, List<(int, float, float)>>(); }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RoadIndex, Graph> Cache = new System.Runtime.CompilerServices.ConditionalWeakTable<RoadIndex, Graph>();

        static Graph Build(RoadIndex ri)
        {
            var g = new Graph();
            int n = ri.Roads.Count;
            for (int i = 0; i < n; i++) g.Adj[i] = new List<(int, float, float)>();
            var pts = new List<(Vector2 p, float s)>[n];
            for (int i = 0; i < n; i++)
            {
                pts[i] = new List<(Vector2, float)>();
                for (float s = 0; s <= ri.Roads[i].Length; s += 6f) pts[i].Add((ri.Roads[i].PointAt(s, out _), s));
                pts[i].Add((ri.Roads[i].PointAt(ri.Roads[i].Length, out _), ri.Roads[i].Length));
            }
            for (int i = 0; i < n; i++)
                for (int e = 0; e < 2; e++)
                    foreach (var l in ri.Roads[i].EndLinks[e]) g.Adj[i].Add((l.Road, e == 0 ? 0f : ri.Roads[i].Length, l.S));
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    float best = 6f * 6f; float si = 0, sj = 0; bool hit = false;
                    foreach (var a in pts[i]) foreach (var b in pts[j]) { float d = Vector2.DistanceSquared(a.p, b.p); if (d < best) { best = d; si = a.s; sj = b.s; hit = true; } }
                    if (hit) { g.Adj[i].Add((j, si, sj)); g.Adj[j].Add((i, sj, si)); }
                }
            return g;
        }

        // Roads to follow from (r0, s0) to (r1, s1): breadth-first over the junctions.
        public static List<RouteLeg> Plan(RoadIndex ri, int r0, float s0, int r1, float s1)
        {
            if (r0 == r1) return new List<RouteLeg> { new RouteLeg { Road = r0, S0 = s0, S1 = s1 } };
            Graph g = Cache.GetValue(ri, Build);
            var parent = new Dictionary<int, (int prev, float exitS, float entryS)>();
            var seen = new HashSet<int> { r0 }; var q = new Queue<int>(); q.Enqueue(r0);
            while (q.Count > 0 && !parent.ContainsKey(r1))
            {
                int cur = q.Dequeue();
                foreach (var l in g.Adj[cur]) if (seen.Add(l.to)) { parent[l.to] = (cur, l.sFrom, l.sTo); q.Enqueue(l.to); }
            }
            if (!parent.ContainsKey(r1)) return null;
            var chain = new List<int> { r1 };
            while (chain[chain.Count - 1] != r0) chain.Add(parent[chain[chain.Count - 1]].prev);
            chain.Reverse();
            var legs = new List<RouteLeg>();
            for (int k = 0; k < chain.Count; k++)
            {
                int road = chain[k];
                float from = k == 0 ? s0 : parent[road].entryS;
                float to = k == chain.Count - 1 ? s1 : parent[chain[k + 1]].exitS;
                legs.Add(new RouteLeg { Road = road, S0 = from, S1 = to });
            }
            return legs;
        }
    }

    // Walks a body along a list of waypoints, along roads where it makes sense, sliding along walls.
    public sealed class Mover
    {
        public Vector2 Pos; public float Heading, Y; public bool Moving; public bool Done = true;
        public float Speed = 1.5f, Radius = 0.35f;
        public bool Casual; public int Skips; public int SkipsRoad, SkipsFree; public Vector2 LastSkip;                      // how many times it was stuck and had to jump ahead
        struct Seg { public bool OnRoad; public Vector2 To; public int Road; public float S0, S1; }
        readonly List<Seg> _segs = new List<Seg>();
        int _i; float _s, _stuck, _probe; Vector2 _probePos; float _side = 1f;

        public void Place(Vector2 pos, World w) { Pos = pos; Y = w.Heights.Sample(pos.X, pos.Y); Done = true; Moving = false; _segs.Clear(); }

        static Vector2 RoadSide(Road r, float s, float side)
        {
            Vector2 c = r.PointAt(s, out Vector2 t);
            return c + new Vector2(-t.Y, t.X) * (side * Math.Max(0.6f, r.Width * 0.5f - 0.35f));
        }

        // pre: straight waypoints first (a gate); then 'dest' by road when it is far; then post waypoints.
        public void Start(World w, IList<Vector2> pre, Vector2 dest, IList<Vector2> post, bool straightOnly, float side)
        {
            _segs.Clear(); _i = 0; Done = false; _side = side; _stuck = 0; _probe = 0; _probePos = Pos;
            Vector2 from = Pos;
            if (pre != null) foreach (var p in pre) { _segs.Add(new Seg { To = p }); from = p; }
            if (!straightOnly && Vector2.Distance(from, dest) > 25f)
            {
                RoadHit a = w.Roads.Nearest(from.X, from.Y, 120f), b = w.Roads.Nearest(dest.X, dest.Y, 120f);
                if (a.Found && b.Found)
                {
                    var legs = RoutePlanner.Plan(w.Roads, a.Road, a.S, b.Road, b.S);
                    if (legs != null)
                    {
                        _segs.Add(new Seg { To = RoadSide(w.Roads.Roads[a.Road], a.S, side) });
                        foreach (var l in legs) _segs.Add(new Seg { OnRoad = true, Road = l.Road, S0 = l.S0, S1 = l.S1 });
                        _segs.Add(new Seg { To = RoadSide(w.Roads.Roads[b.Road], b.S, side) });
                    }
                }
            }
            _segs.Add(new Seg { To = dest });
            if (post != null) foreach (var p in post) _segs.Add(new Seg { To = p });
        }

        public void Step(float dt, World w)
        {
            Moving = false;
            if (Done || _i >= _segs.Count) { Done = true; return; }
            Seg g = _segs[_i];
            Vector2 target;
            if (g.OnRoad)
            {
                Road r = w.Roads.Roads[g.Road];
                if (_probe == 0 && false) { }
                float dir = g.S1 >= g.S0 ? 1f : -1f;
                if (_s == 0 && _probe >= 0 && _segsStart(g)) { }
                _s += dir * Speed * dt;
                if ((dir > 0 && _s >= g.S1) || (dir < 0 && _s <= g.S1)) { _s = g.S1; Advance(); }
                target = RoadSide(r, _s, _side);
            }
            else
            {
                target = g.To;
                if (Vector2.Distance(Pos, target) < 0.7f) { Advance(); Moving = true; Finish(w); return; }
            }
            Vector2 delta = target - Pos; float dl = delta.Length();
            float step = (Speed + (g.OnRoad ? 1.5f : 0f)) * dt;
            if (dl > 1e-4f)
            {
                Pos = dl <= step ? target : Pos + delta / dl * step;
                Heading = Geo.TurnTowards(Heading, Geo.HeadingOf(delta), 6f * dt);
                Moving = true;
            }
            w.Static.Resolve(ref Pos, Radius, out _);
            Y = w.Heights.Sample(Pos.X, Pos.Y);
            // stuck against a wall: after a few seconds jump to the waypoint instead of standing for ever
            _probe += dt;
            if (_probe >= 1.5f)
            {
                if (Casual && Vector2.Distance(Pos, _probePos) < 0.1f) { Done = true; return; }
                if (Vector2.Distance(Pos, _probePos) < 0.2f * Speed) _stuck += _probe; else _stuck = 0;
                _probe = 0; _probePos = Pos;
                if (_stuck > 2f && _stuck <= 6f) { Vector2 dd = (g.OnRoad ? Pos : g.To) - Pos; if (dd.LengthSquared() > 0.01f) { dd = Vector2.Normalize(dd); Pos += new Vector2(-dd.Y, dd.X) * (Skips % 2 == 0 ? 1.2f : -1.2f); } }
                if (_stuck > 6f) { _stuck = 0; Skips++; LastSkip = Pos; if (g.OnRoad) SkipsRoad++; else SkipsFree++; if (!g.OnRoad) Pos = g.To; else { _s = g.S1; Advance(); } }
            }
        }
        bool _segsStart(Seg g) => false;

        void Advance()
        {
            _i++;
            if (_i < _segs.Count && _segs[_i].OnRoad) _s = _segs[_i].S0;
            if (_i >= _segs.Count) Done = true;
        }
        void Finish(World w) { Y = w.Heights.Sample(Pos.X, Pos.Y); }
    }

    public enum AnimalKind { Cow = 0, Goat = 1, Sheep = 2, Donkey = 3 }

    // A farm animal, or the shepherd (Kind = -1) who walks with the herd.
    public sealed class Animal
    {
        public int Kind; public int Look;
        public Mover M = new Mover();
        public HouseYard Yard; public Herd Herd;
        public Vector2 Spot;                      // home standing place (shepherd: the gathering place)
        public int Phase = -1;
        public float Depart, ToPasture, Back, HomeLeave, Jitter;
        public float GrazeTimer; public Vector2 Offset;
        public bool Visible = true;
        public int Health = 3; public float Down;        // shepherds can be beaten like anybody
        public bool IsShepherd => Kind < 0;
    }

    public sealed class Herd
    {
        public string Name; public Vector2 Gather, Pasture;
        public readonly List<Animal> Animals = new List<Animal>();
        public Animal Shepherd;
    }

    public sealed class Pupil
    {
        public bool Girl; public int Grade, Shift, Look;
        public Mover M = new Mover();
        public Vector2 Home;                       // in front of the family's gate
        public int Phase = -1; public bool InSchool;
        public float Depart, Leave;
        public bool Visible;
        public int Health = 3; public float Down;
    }

    public sealed partial class World
    {
        public const float GameHourSeconds = 150f;              // one game hour in real seconds: a day lasts one hour
        public float Hour = 6.0f;                               // 0..24
        public readonly List<Herd> Herds = new List<Herd>();
        public readonly List<Pupil> Pupils = new List<Pupil>();
        public Vector2 SchoolFront; public bool HasSchool;
        const float AnimalSpeed = 2.3f, PupilSpeed = 1.7f;

        static bool Between(float h, float a, float b) => h >= a && h < b;

        void BuildLife(Rng rng)
        {
            // ---- the two herds (named by the user): one by Akai Khizrali's shop, one at the edge of the graveyard by the sports ground
            Vector2? PlaceAt(string kind, string name)
            {
                foreach (var p in Map.places) if (p.kind == kind && p.name == name) return new Vector2(p.x, p.z);
                return null;
            }
            Vector2? gA = PlaceAt("shop", "Акай Хизрали"), gB = PlaceAt("sign", "Лаби мазор");
            if (gA.HasValue) AddHerd("Подаи сари деҳ", gA.Value);
            if (gB.HasValue) AddHerd("Подаи пуни деҳ", gB.Value);
            if (Herds.Count > 0)
            {
                Vector2 centre = Vector2.Zero; int n = 0;
                foreach (var y in HouseYards) { centre += y.Centre; n++; }
                if (n > 0) centre /= n;
                foreach (var h in Herds) h.Pasture = FindPasture(h.Gather, centre);
                foreach (var y in HouseYards)
                {
                    if (!y.HasSpot || rng.Next01() > 0.42f) continue;
                    Herd herd = null; float best = float.MaxValue;
                    foreach (var h in Herds) { float d = Vector2.Distance(h.Gather, y.Centre); if (d < best) { best = d; herd = h; } }
                    int cows = rng.Next01() < 0.55f ? (rng.Next01() < 0.2f ? 2 : 1) : 0, goats = rng.Int(4), sheep = rng.Int(5);
                    if (cows + goats + sheep == 0) goats = 1;
                    for (int k = 0; k < cows; k++) AddAnimal(herd, y, AnimalKind.Cow, rng);
                    for (int k = 0; k < goats; k++) AddAnimal(herd, y, AnimalKind.Goat, rng);
                    for (int k = 0; k < sheep; k++) AddAnimal(herd, y, AnimalKind.Sheep, rng);
                    if (rng.Next01() < 0.2f) AddAnimal(herd, y, AnimalKind.Donkey, rng);
                }
                foreach (var h in Herds)
                {
                    var s = new Animal { Kind = -1, Look = rng.Int(6), Herd = h, Spot = h.Gather };
                    s.M.Speed = 1.9f; s.M.Radius = 0.35f; s.Depart = 6.7f; s.ToPasture = 7.25f; s.Back = 17.2f; s.HomeLeave = 18.6f; s.Visible = false;
                    h.Shepherd = s;
                }
            }
            // ---- the school: two shifts
            foreach (var b in Map.buildings)
                if (b.kind == "school")
                {
                    Vector2 c = Vector2.Zero; int n = b.xz.Length / 2;
                    for (int i = 0; i < n; i++) c += new Vector2(b.xz[2 * i], b.xz[2 * i + 1]);
                    c /= Math.Max(1, n);
                    RoadHit rh = Roads.Nearest(c.X, c.Y, 200f);
                    SchoolFront = rh.Found ? rh.Point : c; HasSchool = true; break;
                }
            if (HasSchool)
            {
                var homes = new List<HouseYard>();
                foreach (var y in HouseYards) if (y.HasSpot) homes.Add(y);
                for (int i = 0; i < 36 && homes.Count > 0; i++)
                {
                    HouseYard y = homes[rng.Int(homes.Count)];
                    int grade = 1 + rng.Int(11);
                    var p = new Pupil { Girl = rng.Next01() < 0.5f, Grade = grade, Shift = (grade == 1 || grade >= 7) ? 1 : 2, Look = i, Home = y.Outside };
                    p.M.Speed = PupilSpeed; p.M.Radius = 0.3f;
                    float travel = Vector2.Distance(p.Home, SchoolFront) * 1.3f / (PupilSpeed * GameHourSeconds);
                    float arrive = (p.Shift == 1 ? 6.88f : 12.85f) - rng.Range(0f, 0.12f);
                    p.Depart = arrive - travel - 0.02f;
                    p.Leave = (p.Shift == 1 ? 13.0f : 17.0833f) + rng.Range(0f, 0.08f);       // 13:00 and 17:05
                    Pupils.Add(p);
                }
            }
            SetHour(Hour);
        }

        void AddHerd(string name, Vector2 gather)
        {
            RoadHit rh = Roads.Nearest(gather.X, gather.Y, 80f);
            Herds.Add(new Herd { Name = name, Gather = rh.Found ? rh.Point : gather });
        }

        void AddAnimal(Herd herd, HouseYard y, AnimalKind kind, Rng rng)
        {
            var a = new Animal { Kind = (int)kind, Look = rng.Int(6), Herd = herd, Yard = y, Jitter = rng.Range(0f, 0.25f) };
            a.Spot = y.Spot + new Vector2(rng.Range(-0.8f, 0.8f), rng.Range(-0.8f, 0.8f));
            a.M.Speed = AnimalSpeed * (kind == AnimalKind.Cow || kind == AnimalKind.Donkey ? 0.9f : 1f) * rng.Range(0.9f, 1.1f); a.M.Radius = kind == AnimalKind.Cow ? 0.6f : kind == AnimalKind.Donkey ? 0.5f : 0.35f;
            float travel = Vector2.Distance(a.Spot, herd.Gather) * 1.35f / (a.M.Speed * GameHourSeconds);
            a.Depart = Math.Max(4.6f, 7.05f - travel - a.Jitter);
            a.ToPasture = 7.3f + a.Jitter * 0.4f; a.Back = 17.2f + a.Jitter * 0.4f; a.HomeLeave = 18.3f + a.Jitter;
            herd.Animals.Add(a);
        }

        Vector2 FindPasture(Vector2 gather, Vector2 villageCentre)
        {
            Vector2 outward = gather - villageCentre; if (outward.LengthSquared() < 1f) outward = new Vector2(1, 0);
            outward = Vector2.Normalize(outward);
            foreach (float dist in new[] { 220f, 260f, 180f, 300f, 140f })
                for (int k = 0; k < 13; k++)
                {
                    float ang = ((k % 2 == 0 ? 1 : -1) * (k / 2)) * 0.25f;
                    float c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
                    Vector2 dir = new Vector2(outward.X * c - outward.Y * s, outward.X * s + outward.Y * c);
                    Vector2 p = gather + dir * dist;
                    if (Math.Abs(p.X) > Heights.Half - 100f || Math.Abs(p.Y) > Heights.Half - 100f) continue;
                    if (Static.Overlaps(p, 8f)) continue;
                    float slope = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * (float)Math.PI / 4f;
                        Vector2 q = p + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * 8f;
                        slope = Math.Max(slope, Math.Abs(Heights.Sample(q.X, q.Y) - Heights.Sample(p.X, p.Y)) / 8f);
                    }
                    if (slope > 0.14f) continue;
                    bool clear = true;
                    for (float t = 4f; t < dist && clear; t += 4f) if (Static.Overlaps(gather + dir * t, 1.2f)) clear = false;
                    if (clear) return p;
                }
            return gather + outward * 120f;
        }

        // The state of the day for an animal at this hour (0 home, 1 gathering, 2 pasture, 3 gathering again, 4 going home).
        static int AnimalPhase(Animal a, float h)
        {
            if (h < a.Depart) return 0;
            if (h < a.ToPasture) return 1;
            if (h < a.Back) return 2;
            if (h < a.HomeLeave) return 3;
            return 4;
        }

        public void SetHour(float h)
        {
            Hour = ((h % 24f) + 24f) % 24f;
            foreach (var herd in Herds)
            {
                foreach (var a in herd.Animals) { a.Phase = -1; PlaceAnimal(a); }
                var s = herd.Shepherd; if (s != null) { s.Phase = -1; PlaceAnimal(s); }
            }
            foreach (var p in Pupils) { p.Phase = -1; PlacePupil(p); }
        }

        void PlaceAnimal(Animal a)
        {
            int ph = AnimalPhase(a, Hour);
            a.Phase = ph;
            a.Offset = a.IsShepherd ? Vector2.Zero : RingOffset(a, 10f);
            Vector2 at = ph == 0 || ph == 4 ? a.Spot : ph == 2 ? a.Herd.Pasture + a.Offset : a.Herd.Gather + RingOffset(a, 5f);
            if (a.IsShepherd) at = ph == 2 ? a.Herd.Pasture : a.Herd.Gather;
            a.M.Place(at, this);
            a.Visible = !a.IsShepherd || (ph >= 1 && ph <= 3);
        }

        void PlacePupil(Pupil p)
        {
            bool inLesson = Hour >= (p.Shift == 1 ? 7.0f : 13.0f) && Hour < p.Leave;
            if (Hour < p.Depart || (Hour >= p.Leave + 2f)) { p.Phase = 0; p.InSchool = false; p.M.Place(p.Home, this); p.Visible = false; }
            else if (inLesson) { p.Phase = 2; p.InSchool = true; p.M.Place(SchoolFront, this); p.Visible = false; }
            else if (Hour < p.Leave) { p.Phase = 1; p.InSchool = false; p.M.Place(p.Home, this); StartWalk(p, p.Home, SchoolFront); p.Visible = true; }
            else { p.Phase = 3; p.M.Place(SchoolFront, this); StartWalk(p, SchoolFront, p.Home); p.Visible = true; }
        }

        void StartWalk(Pupil p, Vector2 from, Vector2 to) { p.M.Pos = from; p.M.Start(this, null, to, null, false, p.Look % 2 == 0 ? 1f : -1f); }

        public void StepLifeOnly(float dt) => StepLife(dt);
        void StepLife(float dt)
        {
            Hour += dt / GameHourSeconds; if (Hour >= 24f) Hour -= 24f;
            foreach (var herd in Herds)
            {
                foreach (var a in herd.Animals) StepAnimal(a, dt, herd);
                if (herd.Shepherd != null) StepAnimal(herd.Shepherd, dt, herd);
            }
            foreach (var p in Pupils) StepPupil(p, dt);
        }

        void StepAnimal(Animal a, float dt, Herd herd)
        {
            if (a.Down > 0) { a.Down -= dt; if (a.Down <= 0) a.Health = 3; return; }
            int want = AnimalPhase(a, Hour);
            if (want != a.Phase)
            {
                int old = a.Phase; a.Phase = want; a.M.Casual = false;
                if (want == 0) { a.M.Place(a.Spot, this); }                                  // a new day: everybody is home again
                else if (want == 1) a.M.Start(this, a.IsShepherd ? null : new[] { a.Spot, a.Yard.Gate, a.Yard.Outside }, herd.Gather + RingOffset(a, 5f), null, a.IsShepherd, 1f);
                else if (want == 2) { a.M.Casual = false; a.Offset = RingOffset(a, a.IsShepherd ? 0f : 10f); a.M.Start(this, null, herd.Pasture + a.Offset, null, false, 1f); }
                else if (want == 3) a.M.Start(this, null, herd.Gather + RingOffset(a, 5f), null, false, 1f);
                else if (want == 4 && !a.IsShepherd) a.M.Start(this, null, a.Yard.Outside, new[] { a.Yard.Gate, a.Spot }, false, 1f);
                if (want != 0 && old == 0 && want > 1) { }
            }
            a.Visible = !a.IsShepherd || (a.Phase >= 1 && a.Phase <= 3);
            a.M.Step(dt, this);
            if (a.Phase == 2 && a.M.Done)                                                    // grazing: wander slowly on the pasture
            {
                a.GrazeTimer -= dt;
                if (a.GrazeTimer <= 0)
                {
                    a.GrazeTimer = 5f + (a.Look + (int)(Hour * 10)) % 7;
                    float ang = (a.Look * 1.7f + Hour * 13f), r = a.IsShepherd ? 3f : 6f + a.Look % 6;
                    Vector2 t = herd.Pasture + a.Offset + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * r;
                    if (!Static.Overlaps(t, 0.8f)) { a.M.Casual = true; a.M.Start(this, null, t, null, true, 1f); }
                }
            }
        }

        static Vector2 RingOffset(Animal a, float radius)
        {
            float ang = a.Look * 2.1f + a.Kind * 0.9f + a.Jitter * 20f;
            return new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * radius * (0.4f + (a.Look % 5) / 5f);
        }

        void StepPupil(Pupil p, float dt)
        {
            if (p.Down > 0) { p.Down -= dt; if (p.Down <= 0) p.Health = 3; return; }
            if (!HasSchool) return;
            bool lessonOn = Hour >= (p.Shift == 1 ? 7.0f : 13.0f) && Hour < p.Leave;
            if (Hour < p.Depart || Hour >= p.Leave + 2.5f) { if (p.Phase != 0) { p.Phase = 0; p.InSchool = false; p.M.Place(p.Home, this); } }
            else if (Hour < p.Leave)
            {
                if (p.Phase != 1 && p.Phase != 2) { p.Phase = 1; StartWalk(p, p.Home, SchoolFront); }
                if (p.Phase == 1 && p.M.Done && Vector2.Distance(p.M.Pos, SchoolFront) < 25f) { p.Phase = 2; p.InSchool = true; }
            }
            else if (p.Phase != 3 && p.Phase != 0) { p.Phase = 3; p.InSchool = false; StartWalk(p, SchoolFront, p.Home); }
            else if (p.Phase == 0 && Hour >= p.Leave && Hour < p.Leave + 0.2f) { p.Phase = 3; StartWalk(p, SchoolFront, p.Home); }
            p.M.Step(dt, this);
            if (p.Phase == 3 && p.M.Done) { p.Phase = 0; p.M.Place(p.Home, this); }
            p.Visible = p.Phase == 1 || (p.Phase == 3 && !p.M.Done);
            _ = lessonOn;
        }
    }
}
