using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    // Static 2D obstacles: building footprints (polygons) and round things (tree trunks, poles).
    public sealed class Colliders
    {
        sealed class Poly { public Vector2[] P; public Vector2 Min, Max; }
        struct Circle { public Vector2 C; public float R; }

        readonly List<Poly> _polys = new List<Poly>();
        readonly List<Circle> _circles = new List<Circle>();
        readonly Dictionary<long, List<int>> _grid = new Dictionary<long, List<int>>(); // >=0 poly, <0 circle (~i)
        const float CellSize = 32f;

        static int CellOf(float v) => (int)Math.Floor(v / CellSize);
        static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        void Insert(Vector2 mn, Vector2 mx, int id)
        {
            for (int cz = CellOf(mn.Y); cz <= CellOf(mx.Y); cz++)
                for (int cx = CellOf(mn.X); cx <= CellOf(mx.X); cx++)
                {
                    long k = Key(cx, cz);
                    if (!_grid.TryGetValue(k, out var l)) _grid[k] = l = new List<int>();
                    l.Add(id);
                }
        }

        public void AddPolygon(Vector2[] ring)
        {
            if (ring.Length < 3) return;
            var p = new Poly { P = ring, Min = ring[0], Max = ring[0] };
            foreach (var v in ring) { p.Min = Vector2.Min(p.Min, v); p.Max = Vector2.Max(p.Max, v); }
            _polys.Add(p);
            Insert(p.Min, p.Max, _polys.Count - 1);
        }

        public void AddBox(Vector2 centre, float halfW, float halfD, float heading)
        {
            float c = (float)Math.Cos(heading), s = (float)Math.Sin(heading);
            Vector2 right = new Vector2(c, s), fwd = new Vector2(s, -c);
            AddPolygon(new[]
            {
                centre - right * halfW - fwd * halfD, centre + right * halfW - fwd * halfD,
                centre + right * halfW + fwd * halfD, centre - right * halfW + fwd * halfD
            });
        }

        public void AddCircle(Vector2 c, float r)
        {
            _circles.Add(new Circle { C = c, R = r });
            Insert(c - new Vector2(r, r), c + new Vector2(r, r), ~(_circles.Count - 1));
        }

        public static bool PointInPolygon(Vector2[] p, Vector2 q)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if ((p[i].Y > q.Y) != (p[j].Y > q.Y) &&
                    q.X < (p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside;
            return inside;
        }

        // Pushes a disc out of every obstacle it overlaps.
        // Returns true on contact; normal = summed push direction (unit).
        public bool Resolve(ref Vector2 pos, float radius, out Vector2 normal)
        {
            normal = Vector2.Zero;
            bool hit = false;
            for (int iter = 0; iter < 3; iter++)
            {
                bool any = false;
                int x0 = CellOf(pos.X - radius), x1 = CellOf(pos.X + radius), z0 = CellOf(pos.Y - radius), z1 = CellOf(pos.Y + radius);
                for (int cz = z0; cz <= z1; cz++)
                    for (int cx = x0; cx <= x1; cx++)
                    {
                        if (!_grid.TryGetValue(Key(cx, cz), out var list)) continue;
                        for (int k = 0; k < list.Count; k++)
                        {
                            int id = list[k];
                            Vector2 push;
                            bool h = id >= 0 ? PushOutPoly(_polys[id], pos, radius, out push) : PushOutCircle(_circles[~id], pos, radius, out push);
                            if (!h) continue;
                            pos += push;
                            float l = push.Length();
                            if (l > 1e-6f) normal += push / l;
                            any = true; hit = true;
                        }
                    }
                if (!any) break;
            }
            if (hit && normal.LengthSquared() > 1e-8f) normal = Vector2.Normalize(normal);
            return hit;
        }

        public bool Overlaps(Vector2 pos, float radius)
        {
            Vector2 p = pos;
            return Resolve(ref p, radius, out _);
        }

        static bool PushOutCircle(Circle c, Vector2 pos, float radius, out Vector2 push)
        {
            push = Vector2.Zero;
            Vector2 d = pos - c.C;
            float rr = radius + c.R, l2 = d.LengthSquared();
            if (l2 >= rr * rr) return false;
            float l = (float)Math.Sqrt(l2);
            push = l > 1e-5f ? d / l * (rr - l) : new Vector2(rr, 0);
            return true;
        }

        static bool PushOutPoly(Poly poly, Vector2 pos, float radius, out Vector2 push)
        {
            push = Vector2.Zero;
            if (pos.X < poly.Min.X - radius || pos.X > poly.Max.X + radius || pos.Y < poly.Min.Y - radius || pos.Y > poly.Max.Y + radius) return false;
            Vector2[] p = poly.P;
            float best = float.MaxValue; Vector2 bestQ = pos;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                Vector2 a = p[j], ab = p[i] - a;
                float len2 = ab.LengthSquared();
                float t = len2 > 1e-8f ? Vector2.Dot(pos - a, ab) / len2 : 0;
                if (t < 0) t = 0; if (t > 1) t = 1;
                Vector2 q = a + ab * t;
                float d = Vector2.DistanceSquared(pos, q);
                if (d < best) { best = d; bestQ = q; }
            }
            float dist = (float)Math.Sqrt(best);
            bool inside = PointInPolygon(p, pos);
            if (!inside && dist >= radius) return false;
            Vector2 dir = pos - bestQ;
            if (dist < 1e-5f) dir = new Vector2(1, 0); else dir /= dist;
            push = inside ? -dir * (dist + radius) : dir * (radius - dist);
            return true;
        }
    }
}
