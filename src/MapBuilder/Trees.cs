using System.Numerics;
using Yol.Core;

namespace MapBuilder;

// Trees are GENERATED: one candidate per 7 m cell, kept where the satellite photo is green.
// They show where vegetation is, not where each real tree stands.
public static class Trees
{
    public const float CellSize = 7f;
    public const int MaxTrees = 12000;
    public const float GreenLow = 0.06f, GreenHigh = 0.15f;

    // Excess-green index, 0 for grey/brown ground, about 0.1+ for dense vegetation.
    public static float Greenness(byte[] rgb, int size, float half, float x, float z)
    {
        int px = Math.Clamp((int)((x + half) / (2 * half) * size), 0, size - 1);
        int py = Math.Clamp((int)((z + half) / (2 * half) * size), 0, size - 1);
        int i = (py * size + px) * 3;
        float r = rgb[i], g = rgb[i + 1], b = rgb[i + 2];
        return (2 * g - r - b) / (r + g + b + 1f);
    }

    public static float[] Generate(MapData map, HeightField hf, RoadIndex roads, byte[] ground, int size)
    {
        float half = map.halfSize;
        var farmland = map.areas.Where(a => a.kind == "farmland").Select(a => Program.Ring(a.xz)).ToList();
        var keepOut = map.areas.Where(a => a.kind == "aerodrome" || a.kind == "apron" || a.kind == "military").Select(a => Program.Ring(a.xz)).ToList();
        var buildings = map.buildings.Select(b => Program.Ring(b.xz)).ToList();
        var cand = new List<(uint key, float x, float z, float kind, float h)>();
        int cells = (int)(2 * (half - 40) / CellSize);
        for (int cz = 0; cz < cells; cz++)
            for (int cx = 0; cx < cells; cx++)
            {
                uint h1 = Rng.Hash(cx, cz, 11), h2 = Rng.Hash(cx, cz, 23), h3 = Rng.Hash(cx, cz, 37), h4 = Rng.Hash(cx, cz, 53);
                float x = -half + 40 + (cx + (h1 & 0xFFFF) / 65536f) * CellSize;
                float z = -half + 40 + (cz + (h2 & 0xFFFF) / 65536f) * CellSize;
                float green = Greenness(ground, size, half, x, z);
                float p = Math.Clamp((green - GreenLow) / (GreenHigh - GreenLow), 0f, 1f) * 0.85f;
                if (p <= 0) continue;
                var q = new Vector2(x, z);
                if (farmland.Any(f => Colliders.PointInPolygon(f, q))) p *= 0.10f;   // fields are green but are crops
                if ((h3 & 0xFFFFFF) / 16777216f >= p) continue;
                if (keepOut.Any(f => Colliders.PointInPolygon(f, q))) continue;
                if (hf.Gradient(x, z, 5f).Length() > 0.75f) continue;
                RoadHit rh = roads.Nearest(x, z, 16f);
                if (rh.Found && rh.Distance < roads.Roads[rh.Road].Width * 0.5f + 2.2f) continue;
                if (buildings.Any(b => Colliders.PointInPolygon(b, q) || NearRing(b, q, 2.5f))) continue;
                if (map.places.Any(pl => Vector2.Distance(new Vector2(pl.x, pl.z), q) < (pl.kind == "stadium" ? 45f : pl.kind == "sign" ? 4f : Landmark.OnRealRoof(map, pl) ? 5f : 18f))) continue;
                float u = (h4 & 0xFFFF) / 65536f, v = ((h4 >> 16) & 0xFFFF) / 65536f;
                bool poplar = rh.Found ? u < 0.7f : u < 0.18f;   // poplars line the streets
                float height = poplar ? 9f + v * 6f : 3.5f + v * 2.2f;
                cand.Add((h3, x, z, poplar ? 0f : 1f, height));
            }
        if (cand.Count > MaxTrees) cand = cand.OrderBy(c => c.key).ThenBy(c => c.x).Take(MaxTrees).OrderBy(c => c.z).ThenBy(c => c.x).ToList();
        var o = new float[cand.Count * 4];
        for (int i = 0; i < cand.Count; i++)
        {
            o[4 * i] = MathF.Round(cand[i].x * 100) / 100; o[4 * i + 1] = MathF.Round(cand[i].z * 100) / 100;
            o[4 * i + 2] = cand[i].kind; o[4 * i + 3] = MathF.Round(cand[i].h * 10) / 10;
        }
        return o;
    }

    static bool NearRing(Vector2[] ring, Vector2 q, float d)
    {
        for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
        {
            Vector2 a = ring[j], ab = ring[i] - a;
            float t = Math.Clamp(Vector2.Dot(q - a, ab) / Math.Max(1e-6f, ab.LengthSquared()), 0, 1);
            if (Vector2.Distance(q, a + ab * t) < d) return true;
        }
        return false;
    }
}
