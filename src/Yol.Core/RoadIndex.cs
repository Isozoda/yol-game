using System;
using System.Collections.Generic;
using System.Numerics;

namespace Yol.Core
{
    public enum Surface { OffRoad = 0, Dirt = 1, Gravel = 2, Asphalt = 3 }

    public sealed class Road
    {
        public RoadData Data;
        public Vector2[] P;      // polyline (x, z)
        public float[] Cum;      // cumulative length at each vertex
        public float Length;
        public float Width;
        public Surface Surface;
        // Where a walker can go on reaching the start (0) or the end (1).
        public List<RoadLink>[] EndLinks = { new List<RoadLink>(), new List<RoadLink>() };

        public Vector2 PointAt(float s, out Vector2 tangent)
        {
            if (s <= 0) { tangent = Dir(0); return P[0]; }
            if (s >= Length) { tangent = Dir(P.Length - 2); return P[P.Length - 1]; }
            int lo = 0, hi = P.Length - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (Cum[m] <= s) lo = m; else hi = m; }
            float seg = Cum[lo + 1] - Cum[lo];
            float t = seg > 1e-5f ? (s - Cum[lo]) / seg : 0;
            tangent = Dir(lo);
            return Vector2.Lerp(P[lo], P[lo + 1], t);
        }

        Vector2 Dir(int i)
        {
            Vector2 d = P[i + 1] - P[i];
            float l = d.Length();
            return l > 1e-5f ? d / l : new Vector2(1, 0);
        }
    }

    public struct RoadLink { public int Road; public float S; }

    public struct RoadHit
    {
        public bool Found;
        public int Road;
        public float Distance;   // from the centre line
        public float S;          // distance along the road
        public Vector2 Point;
    }

    // Spatial hash over all road segments: "which road am I on?" in O(1).
    public sealed class RoadIndex
    {
        public readonly List<Road> Roads = new List<Road>();
        readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
        readonly List<int> _segRoad = new List<int>();
        readonly List<int> _segIdx = new List<int>();
        const float CellSize = 40f;

        public static Surface ParseSurface(string s)
        {
            switch (s) { case "asphalt": return Surface.Asphalt; case "gravel": return Surface.Gravel; case "dirt": return Surface.Dirt; default: return Surface.OffRoad; }
        }

        public RoadIndex(RoadData[] roads)
        {
            foreach (var rd in roads)
            {
                int n = rd.xz.Length / 2;
                if (n < 2) continue;
                var r = new Road { Data = rd, P = new Vector2[n], Cum = new float[n], Width = rd.width, Surface = ParseSurface(rd.surface) };
                for (int i = 0; i < n; i++) r.P[i] = new Vector2(rd.xz[2 * i], rd.xz[2 * i + 1]);
                for (int i = 1; i < n; i++) r.Cum[i] = r.Cum[i - 1] + Vector2.Distance(r.P[i - 1], r.P[i]);
                r.Length = r.Cum[n - 1];
                if (r.Length < 0.5f) continue;
                int ri = Roads.Count;
                Roads.Add(r);
                for (int i = 0; i < n - 1; i++)
                {
                    int si = _segRoad.Count;
                    _segRoad.Add(ri); _segIdx.Add(i);
                    Vector2 a = r.P[i], b = r.P[i + 1];
                    int x0 = CellOf(Math.Min(a.X, b.X) - 1), x1 = CellOf(Math.Max(a.X, b.X) + 1);
                    int z0 = CellOf(Math.Min(a.Y, b.Y) - 1), z1 = CellOf(Math.Max(a.Y, b.Y) + 1);
                    for (int cz = z0; cz <= z1; cz++)
                        for (int cx = x0; cx <= x1; cx++)
                        {
                            long key = Key(cx, cz);
                            if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<int>();
                            list.Add(si);
                        }
                }
            }
            BuildLinks();
        }

        static int CellOf(float v) => (int)Math.Floor(v / CellSize);
        static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        public RoadHit Nearest(float x, float z, float maxDist, int excludeRoad = -1)
        {
            var best = new RoadHit { Found = false, Distance = maxDist, Road = -1 };
            var p = new Vector2(x, z);
            int x0 = CellOf(x - maxDist), x1 = CellOf(x + maxDist), z0 = CellOf(z - maxDist), z1 = CellOf(z + maxDist);
            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    if (!_cells.TryGetValue(Key(cx, cz), out var list)) continue;
                    for (int k = 0; k < list.Count; k++)
                    {
                        int si = list[k];
                        int ri = _segRoad[si];
                        if (ri == excludeRoad) continue;
                        Road r = Roads[ri];
                        int i = _segIdx[si];
                        Vector2 a = r.P[i], ab = r.P[i + 1] - a;
                        float len2 = ab.LengthSquared();
                        float t = len2 > 1e-8f ? Vector2.Dot(p - a, ab) / len2 : 0;
                        if (t < 0) t = 0; if (t > 1) t = 1;
                        Vector2 q = a + ab * t;
                        float d = Vector2.Distance(p, q);
                        if (d < best.Distance)
                        {
                            best.Found = true; best.Distance = d; best.Road = ri; best.Point = q;
                            best.S = r.Cum[i] + (float)Math.Sqrt(len2) * t;
                        }
                    }
                }
            return best;
        }

        // Surface under a point: the best (hardest) road whose ribbon covers it.
        public Surface SurfaceAt(float x, float z)
        {
            Surface best = Surface.OffRoad;
            var p = new Vector2(x, z);
            int x0 = CellOf(x - 6), x1 = CellOf(x + 6), z0 = CellOf(z - 6), z1 = CellOf(z + 6);
            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    if (!_cells.TryGetValue(Key(cx, cz), out var list)) continue;
                    for (int k = 0; k < list.Count; k++)
                    {
                        int si = list[k];
                        Road r = Roads[_segRoad[si]];
                        if (r.Surface <= best) continue;
                        int i = _segIdx[si];
                        Vector2 a = r.P[i], ab = r.P[i + 1] - a;
                        float len2 = ab.LengthSquared();
                        float t = len2 > 1e-8f ? Vector2.Dot(p - a, ab) / len2 : 0;
                        if (t < 0) t = 0; if (t > 1) t = 1;
                        if (Vector2.DistanceSquared(p, a + ab * t) <= r.Width * r.Width * 0.25f + 0.3f) best = r.Surface;
                    }
                }
            return best;
        }

        void BuildLinks()
        {
            for (int ri = 0; ri < Roads.Count; ri++)
            {
                Road r = Roads[ri];
                for (int e = 0; e < 2; e++)
                {
                    Vector2 end = e == 0 ? r.P[0] : r.P[r.P.Length - 1];
                    for (int rj = 0; rj < Roads.Count; rj++)
                    {
                        if (rj == ri) continue;
                        Road o = Roads[rj];
                        float bestD = 6f, bestS = -1;
                        for (int i = 0; i < o.P.Length - 1; i++)
                        {
                            Vector2 a = o.P[i], ab = o.P[i + 1] - a;
                            float len2 = ab.LengthSquared();
                            float t = len2 > 1e-8f ? Vector2.Dot(end - a, ab) / len2 : 0;
                            if (t < 0) t = 0; if (t > 1) t = 1;
                            float d = Vector2.Distance(end, a + ab * t);
                            if (d < bestD) { bestD = d; bestS = o.Cum[i] + (float)Math.Sqrt(len2) * t; }
                        }
                        if (bestS >= 0) r.EndLinks[e].Add(new RoadLink { Road = rj, S = bestS });
                    }
                }
            }
        }
    }
}
