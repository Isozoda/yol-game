using MapBuilder;
using System.Numerics;
using System.Text.Json;
using Yol.Core;

namespace MapBuilder;

// data/traced_buildings.json: roofs read off the map pictures the owner sent, one by one.
// Positions and outlines are real (to a few metres); heights and wall colours are not visible from above.
// Entries: { "kind": "house|home|school|mosque|shop|hospital|public", "roof": "b|w|r|d|t", "name": "..", "ring": [[lat,lon],..] }
// plus "wall" (an open line) and "start" (where the player begins, then a point to face).
public static class Traced
{
    public sealed class Result
    {
        public readonly List<BuildingData> Buildings = new();
        public readonly List<AreaData> Walls = new();
        public Vector2? Start; public float StartHeading;
        public int Moved, Dropped;
    }

    public static Result Read(string path, Projection proj, float half, RoadIndex roads, List<BuildingData> osm)
    {
        var res = new Result();
        if (!File.Exists(path)) return res;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        long id = 0;
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            id++;
            string kind = e.GetProperty("kind").GetString() ?? "";
            var ring = e.GetProperty("ring").EnumerateArray()
                .Select(p => new Vector2((float)proj.X(p[1].GetDouble()), (float)proj.Z(p[0].GetDouble()))).ToArray();
            if (ring.Any(p => Math.Abs(p.X) > half - 20 || Math.Abs(p.Y) > half - 20)) continue;
            if (kind == "start")
            {
                res.Start = ring[0];
                res.StartHeading = Geo.HeadingOf(ring[1] - ring[0]);
                continue;
            }
            if (kind == "wall") { res.Walls.Add(new AreaData { id = -id, kind = "wall", xz = Flat(ring) }); continue; }

            Vector2 centre = ring.Aggregate(Vector2.Zero, (a, b) => a + b) / ring.Length;
            if (osm.Any(b => Colliders.PointInPolygon(Program.Ring(b.xz), centre))) continue;     // already mapped in OSM
            if (!ClearRoads(ring, roads, res)) { res.Dropped++; continue; }

            string name = e.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            float height = kind switch { "school" => 4.0f, "mosque" => 4.4f, "hospital" => 3.8f, "public" => 6.0f, "shop" => 3.0f, _ => 2.7f + (id * 7 % 5) * 0.12f };
            res.Buildings.Add(new BuildingData
            {
                id = -id, kind = kind, name = name, source = "traced", height = MathF.Round(height * 100) / 100,
                roof = e.TryGetProperty("roof", out var r) ? r.GetString() ?? "" : "", xz = Flat(ring)
            });
        }
        return res;
    }

    // Nothing may stand on a road: nudge a building sideways by a few metres, or leave it out.
    static bool ClearRoads(Vector2[] ring, RoadIndex roads, Result res)
    {
        bool moved = false;
        for (int pass = 0; pass < 6; pass++)
        {
            Vector2 push = Vector2.Zero; float worst = 0;
            Vector2 centre = ring.Aggregate(Vector2.Zero, (a, b) => a + b) / ring.Length;
            for (int i = 0; i < ring.Length; i++)
                for (int k = 0; k < 4; k++)
                {
                    Vector2 p = Vector2.Lerp(ring[i], ring[(i + 1) % ring.Length], k / 4f);
                    RoadHit h = roads.Nearest(p.X, p.Y, 12f);
                    if (!h.Found) continue;
                    float need = roads.Roads[h.Road].Width * 0.5f + 0.5f - h.Distance;
                    if (need <= worst) continue;
                    Vector2 away = centre - h.Point;
                    if (away.Length() < 0.1f) return false;
                    worst = need; push = Vector2.Normalize(away) * (need + 0.1f);
                }
            if (worst <= 0) { if (moved) res.Moved++; return true; }
            if (worst > 6f) return false;
            for (int i = 0; i < ring.Length; i++) ring[i] += push;
            moved = true;
        }
        return false;
    }

    static float[] Flat(Vector2[] p)
    {
        var o = new float[p.Length * 2];
        for (int i = 0; i < p.Length; i++) { o[2 * i] = MathF.Round(p[i].X * 100) / 100; o[2 * i + 1] = MathF.Round(p[i].Y * 100) / 100; }
        return o;
    }
}
