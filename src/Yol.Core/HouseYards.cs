using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    // A walled courtyard (hovli) round one traced house. The HOUSE position and outline are real (traced from the satellite
    // picture); the yard wall, the gate and the trees in it are GENERATED to make the village look lived in. They are not surveyed.
    public sealed class HouseYard
    {
        public Vector2 Centre; public float Heading, HalfW, HalfD;
        public Vector2 Gate, GateOut;                              // gateway centre and the direction it opens to
        public readonly List<(Vector2 A, Vector2 B)> Walls = new List<(Vector2, Vector2)>();
        public readonly List<Vector2> Trees = new List<Vector2>();
        public Vector2 Spot; public bool HasSpot;                   // where the family's animals stand in the yard
        public Vector2 Outside => Gate + GateOut * 4f;             // a few steps in front of the gate
    }

    public sealed partial class World
    {
        public readonly List<HouseYard> HouseYards = new List<HouseYard>();
        const float GateWidth = 3.6f;

        void BuildHouseYards(Rng rng)
        {
            var rings = new List<Vector2[]>();
            foreach (var b in Map.buildings)
            {
                var r = new Vector2[b.xz.Length / 2];
                for (int i = 0; i < r.Length; i++) r[i] = new Vector2(b.xz[2 * i], b.xz[2 * i + 1]);
                rings.Add(r);
            }
            var rects = new List<HouseYard>();
            var newTrees = new List<float>();
            for (int bi = 0; bi < Map.buildings.Length; bi++)
            {
                BuildingData b = Map.buildings[bi];
                if (b.kind != "house" && b.kind != "home") continue;
                Vector2[] ring = rings[bi];
                if (ring.Length < 3) continue;
                // Frame of the house: its longest edge.
                float best = 0; Vector2 edge = new Vector2(1, 0);
                for (int i = 0; i < ring.Length; i++)
                {
                    Vector2 e = ring[(i + 1) % ring.Length] - ring[i];
                    if (e.Length() > best) { best = e.Length(); edge = e; }
                }
                float h = Geo.HeadingOf(edge);
                Vector2 right = Geo.Right(h), fwd = Geo.Forward(h);
                float minR = float.MaxValue, maxR = float.MinValue, minF = float.MaxValue, maxF = float.MinValue;
                foreach (var p in ring)
                {
                    float a = Vector2.Dot(p, right), f = Vector2.Dot(p, fwd);
                    minR = Math.Min(minR, a); maxR = Math.Max(maxR, a); minF = Math.Min(minF, f); maxF = Math.Max(maxF, f);
                }
                Vector2 hc = right * ((minR + maxR) * 0.5f) + fwd * ((minF + maxF) * 0.5f);
                // Which of the four sides looks at the nearest road: the gate goes there.
                RoadHit rh = Roads.Nearest(hc.X, hc.Y, 120f);
                if (!rh.Found) continue;
                Vector2 toRoad = rh.Point - hc;
                int gateSide; float dr = Vector2.Dot(toRoad, right), df = Vector2.Dot(toRoad, fwd);
                if (Math.Abs(dr) > Math.Abs(df)) gateSide = dr > 0 ? 0 : 1; else gateSide = df > 0 ? 2 : 3;     // +right, -right, +fwd, -fwd

                HouseYard y = null;
                foreach (float margin in new[] { 6.0f, 4.5f, 3.2f, 2.2f })
                {
                    float front = margin + 1.5f;
                    float hw = (maxR - minR) * 0.5f + margin, hd = (maxF - minF) * 0.5f + margin;
                    Vector2 c = hc;
                    // the gate side reaches a little further, so a car can stand in front of the gate
                    float shift = (front - margin) * 0.5f;
                    if (gateSide == 0) { hw += shift; c += right * shift; } else if (gateSide == 1) { hw += shift; c -= right * shift; }
                    else if (gateSide == 2) { hd += shift; c += fwd * shift; } else { hd += shift; c -= fwd * shift; }
                    var cand = new HouseYard { Centre = c, Heading = h, HalfW = hw, HalfD = hd };
                    if (YardFree(cand, bi, rings, rects)) { y = cand; break; }
                }
                if (y == null) continue;
                MakeWalls(y, gateSide);
                // Fruit trees in the corners away from the house.
                int treeCount = 1 + rng.Int(3);
                for (int t = 0; t < treeCount; t++)
                {
                    float tr = rng.Range(0f, 1f) < 0.5f ? -1f : 1f, tf = rng.Range(0f, 1f) < 0.5f ? -1f : 1f;
                    Vector2 p = y.Centre + Geo.Right(h) * (tr * (y.HalfW - 1.6f)) + Geo.Forward(h) * (tf * (y.HalfD - 1.6f));
                    if (Vector2.Distance(p, y.Gate) < 4f) continue;
                    bool inside = false; foreach (var rg in rings) if (Colliders.PointInPolygon(rg, p)) { inside = true; break; }
                    if (inside) continue;
                    y.Trees.Add(p);
                }
                foreach (var (sr, sf) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })      // a free corner far from the gate for the animals
                {
                    Vector2 p = y.Centre + Geo.Right(h) * (sr * (y.HalfW - 2.2f)) + Geo.Forward(h) * (sf * (y.HalfD - 2.2f));
                    if (Vector2.Distance(p, y.Gate) < 5f) continue;
                    bool bad = false; foreach (var rg in rings) if (Colliders.PointInPolygon(rg, p)) { bad = true; break; }
                    foreach (var t in y.Trees) if (Vector2.Distance(t, p) < 1.5f) bad = true;
                    if (!bad && (!y.HasSpot || Vector2.Distance(p, y.Gate) > Vector2.Distance(y.Spot, y.Gate))) { y.Spot = p; y.HasSpot = true; }
                }
                rects.Add(y); HouseYards.Add(y);
                foreach (var (a, c2) in y.Walls)
                {
                    float len = Vector2.Distance(a, c2);
                    if (len > 0.05f) Static.AddBox((a + c2) * 0.5f, 0.15f, len * 0.5f, Geo.HeadingOf(c2 - a));
                }
                foreach (var t in y.Trees) { Static.AddCircle(t, 0.28f); newTrees.Add(t.X); newTrees.Add(t.Y); newTrees.Add(1f); newTrees.Add(rng.Range(3.2f, 4.6f)); }
            }
            if (newTrees.Count > 0)
            {
                var all = new float[Map.trees.Length + newTrees.Count];
                Map.trees.CopyTo(all, 0); newTrees.CopyTo(all, Map.trees.Length);
                Map.trees = all;
            }
        }

        // Four walls of the yard; the gate side is split in two with a gateway between.
        static void MakeWalls(HouseYard y, int gateSide)
        {
            Vector2 r = Geo.Right(y.Heading), f = Geo.Forward(y.Heading);
            Vector2 c = y.Centre;
            Vector2 p0 = c - r * y.HalfW - f * y.HalfD, p1 = c + r * y.HalfW - f * y.HalfD, p2 = c + r * y.HalfW + f * y.HalfD, p3 = c - r * y.HalfW + f * y.HalfD;
            // sides in the order +right, -right, +fwd, -fwd
            var sides = new (Vector2 A, Vector2 B, Vector2 Out)[] { (p1, p2, r), (p3, p0, -r), (p2, p3, f), (p0, p1, -f) };
            for (int i = 0; i < 4; i++)
            {
                var s = sides[i];
                if (i != gateSide) { y.Walls.Add((s.A, s.B)); continue; }
                Vector2 mid = (s.A + s.B) * 0.5f, dir = Vector2.Normalize(s.B - s.A);
                Vector2 g0 = mid - dir * (GateWidth * 0.5f), g1 = mid + dir * (GateWidth * 0.5f);
                y.Walls.Add((s.A, g0)); y.Walls.Add((g1, s.B));
                y.Gate = mid; y.GateOut = s.Out;
            }
        }

        // A yard may not touch another building, a road, another yard, a car or the player's start.
        bool YardFree(HouseYard y, int ownBuilding, List<Vector2[]> rings, List<HouseYard> others)
        {
            Vector2 r = Geo.Right(y.Heading), f = Geo.Forward(y.Heading);
            var samples = new List<Vector2>();
            for (float a = -y.HalfW; a <= y.HalfW; a += 1.0f) { samples.Add(y.Centre + r * a - f * y.HalfD); samples.Add(y.Centre + r * a + f * y.HalfD); }
            for (float a = -y.HalfD; a <= y.HalfD; a += 1.0f) { samples.Add(y.Centre - r * y.HalfW + f * a); samples.Add(y.Centre + r * y.HalfW + f * a); }
            foreach (var p in samples)
            {
                for (int i = 0; i < rings.Count; i++)
                    if (i != ownBuilding && Colliders.PointInPolygon(rings[i], p)) return false;
                RoadHit h = Roads.Nearest(p.X, p.Y, 20f);
                if (h.Found && h.Distance < Roads.Roads[h.Road].Width * 0.5f + 1.2f) return false;
                foreach (var o in others)
                {
                    Vector2 d = p - o.Centre; Vector2 ro = Geo.Right(o.Heading), fo = Geo.Forward(o.Heading);
                    if (Math.Abs(Vector2.Dot(d, ro)) < o.HalfW + 0.5f && Math.Abs(Vector2.Dot(d, fo)) < o.HalfD + 0.5f) return false;
                }
                foreach (var c in Cars) if (Vector2.Distance(c.Pos, p) < 3.5f) return false;
                if (Vector2.Distance(Player.Pos, p) < 4f) return false;
            }
            // the other buildings must also not stand inside: any ring point within the rectangle
            for (int i = 0; i < rings.Count; i++)
            {
                if (i == ownBuilding) continue;
                foreach (var q in rings[i])
                {
                    Vector2 d = q - y.Centre;
                    if (Math.Abs(Vector2.Dot(d, r)) < y.HalfW + 0.3f && Math.Abs(Vector2.Dot(d, f)) < y.HalfD + 0.3f) return false;
                }
            }
            return true;
        }
    }
}
