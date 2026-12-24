using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Yol.Core;

namespace MapBuilder;

// Turns the raw OpenStreetMap answer into roads, buildings, landmarks and areas.
// Nothing is invented here: every object comes from an OSM element.
public sealed class OsmResult
{
    public List<RoadData> Roads = new();
    public List<BuildingData> Buildings = new();
    public List<PlaceData> Places = new();
    public List<AreaData> Areas = new();
    public int HighwayWays;
    public double HighwayKmTotal;   // full length of those ways, also outside the square
    public double HighwayKmInside;
}

public static class Osm
{
    sealed class Node { public double Lat, Lon; public Dictionary<string, string> Tags; }
    sealed class Way { public long Id; public long[] Nodes; public Dictionary<string, string> Tags; }

    static Dictionary<string, string> Tags(JsonElement e)
    {
        var d = new Dictionary<string, string>();
        if (e.TryGetProperty("tags", out var t))
            foreach (var p in t.EnumerateObject()) d[p.Name] = p.Value.GetString() ?? "";
        return d;
    }

    static string Get(Dictionary<string, string> t, string k) => t.TryGetValue(k, out var v) ? v : "";

    public static string LandmarkKind(Dictionary<string, string> t)
    {
        string amenity = Get(t, "amenity"), building = Get(t, "building");
        if (amenity == "school" || amenity == "kindergarten" || building == "school") return "school";
        if (amenity == "place_of_worship" || building == "mosque") return "mosque";
        if (Get(t, "shop") != "" || amenity == "marketplace" || building == "retail") return "shop";
        return "";
    }

    static string BestName(Dictionary<string, string> t)
    {
        foreach (var k in new[] { "name:tg", "name", "name:ru", "name:en" })
            if (Get(t, k) != "") return Get(t, k);
        return "";
    }

    static float R2(double v) => (float)(Math.Round(v * 100.0) / 100.0);

    public static OsmResult Parse(byte[] json, Projection proj, float half)
    {
        var res = new OsmResult();
        using var doc = JsonDocument.Parse(json);
        var nodes = new Dictionary<long, Node>();
        var ways = new Dictionary<long, Way>();
        var relations = new List<JsonElement>();
        foreach (var e in doc.RootElement.GetProperty("elements").EnumerateArray())
        {
            string type = e.GetProperty("type").GetString();
            long id = e.GetProperty("id").GetInt64();
            if (type == "node")
                nodes[id] = new Node { Lat = e.GetProperty("lat").GetDouble(), Lon = e.GetProperty("lon").GetDouble(), Tags = Tags(e) };
            else if (type == "way")
                ways[id] = new Way { Id = id, Nodes = e.GetProperty("nodes").EnumerateArray().Select(n => n.GetInt64()).ToArray(), Tags = Tags(e) };
            else if (type == "relation") relations.Add(e);
        }

        List<Vector2> Points(Way w)
        {
            var l = new List<Vector2>();
            foreach (long n in w.Nodes)
                if (nodes.TryGetValue(n, out var nd)) l.Add(new Vector2((float)proj.X(nd.Lon), (float)proj.Z(nd.Lat)));
            return l;
        }
        bool Inside(Vector2 p) => Math.Abs(p.X) <= half && Math.Abs(p.Y) <= half;
        float[] Flat(List<Vector2> pts)
        {
            var a = new float[pts.Count * 2];
            for (int i = 0; i < pts.Count; i++) { a[2 * i] = R2(pts[i].X); a[2 * i + 1] = R2(pts[i].Y); }
            return a;
        }
        Vector2 Centroid(List<Vector2> pts)
        {
            Vector2 c = Vector2.Zero;
            foreach (var p in pts) c += p;
            return c / Math.Max(1, pts.Count);
        }
        void AddBuilding(long id, List<Vector2> ring, Dictionary<string, string> t)
        {
            if (ring.Count > 1 && Vector2.Distance(ring[0], ring[^1]) < 0.01f) ring.RemoveAt(ring.Count - 1);
            if (ring.Count < 3 || !Inside(Centroid(ring))) return;
            string kind = LandmarkKind(t);
            if (kind == "") kind = "house";
            float h = kind == "school" ? 4.2f : kind == "mosque" ? 5f : 3.2f;
            if (float.TryParse(Get(t, "height").Replace("m", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float th) && th > 1) h = th;
            else if (float.TryParse(Get(t, "building:levels"), NumberStyles.Float, CultureInfo.InvariantCulture, out float lv) && lv >= 1) h = lv * 3f + 0.4f;
            res.Buildings.Add(new BuildingData { id = id, kind = kind, name = BestName(t), source = "osm", height = h, xz = Flat(ring) });
        }

        foreach (var w in ways.Values.OrderBy(w => w.Id))
        {
            var t = w.Tags;
            var pts = Points(w);
            if (pts.Count < 2) continue;
            bool closed = w.Nodes.Length > 3 && w.Nodes[0] == w.Nodes[^1];

            string hw = Get(t, "highway");
            if (hw != "" && hw != "proposed" && hw != "construction" && Get(t, "area") != "yes")
            {
                double total = 0;
                for (int i = 1; i < pts.Count; i++) total += Vector2.Distance(pts[i - 1], pts[i]);
                var pieces = ClipToSquare(pts, half - 1f);
                if (pieces.Count > 0) { res.HighwayWays++; res.HighwayKmTotal += total / 1000.0; }
                RoadStyle(hw, Get(t, "surface"), out float width, out string surface);
                foreach (var piece in pieces)
                {
                    for (int i = 1; i < piece.Count; i++) res.HighwayKmInside += Vector2.Distance(piece[i - 1], piece[i]) / 1000.0;
                    res.Roads.Add(new RoadData { id = w.Id, kind = hw, name = BestName(t), surface = surface, width = width, xz = Flat(piece) });
                }
                continue;
            }

            if (Get(t, "building") != "" && Get(t, "building") != "no" && closed) { AddBuilding(w.Id, pts, t); continue; }

            string lk = LandmarkKind(t);
            if (lk != "" && closed)
            {
                Vector2 c = Centroid(pts.GetRange(0, pts.Count - 1));
                if (Inside(c)) res.Places.Add(new PlaceData { kind = lk, name = BestName(t), source = "osm", x = R2(c.X), z = R2(c.Y) });
                continue;
            }

            string area = Get(t, "landuse");
            if (area == "") area = Get(t, "aeroway");
            if (area == "" && Get(t, "barrier") == "wall") area = "wall";
            if (area == "" && Get(t, "natural") != "") area = Get(t, "natural");
            if (area == "" && Get(t, "waterway") != "") area = "waterway";
            if (area != "")
            {
                if (closed && area != "wall") pts.RemoveAt(pts.Count - 1);
                res.Areas.Add(new AreaData { id = w.Id, kind = area, name = BestName(t), xz = Flat(pts) });
            }
        }

        // Buildings mapped as multipolygon relations: use their outer rings.
        foreach (var r in relations)
        {
            var t = Tags(r);
            if (Get(t, "building") == "" || !r.TryGetProperty("members", out var members)) continue;
            foreach (var m in members.EnumerateArray())
            {
                if (m.GetProperty("type").GetString() != "way") continue;
                if (m.TryGetProperty("role", out var role) && role.GetString() == "inner") continue;
                if (ways.TryGetValue(m.GetProperty("ref").GetInt64(), out var w) && w.Nodes.Length > 3 && w.Nodes[0] == w.Nodes[^1] && Get(w.Tags, "building") == "")
                    AddBuilding(w.Id, Points(w), t);
            }
        }

        // Landmarks mapped as single nodes.
        foreach (var kv in nodes.OrderBy(k => k.Key))
        {
            string lk = LandmarkKind(kv.Value.Tags);
            if (lk == "") continue;
            var p = new Vector2((float)proj.X(kv.Value.Lon), (float)proj.Z(kv.Value.Lat));
            if (Inside(p)) res.Places.Add(new PlaceData { kind = lk, name = BestName(kv.Value.Tags), source = "osm", x = R2(p.X), z = R2(p.Y) });
        }
        return res;
    }

    // Game surface and width. OSM has no surface tags around Yol, so without a tag the
    // class of the road decides: the through road is drawn as asphalt, the rest unpaved.
    static void RoadStyle(string highway, string surfaceTag, out float width, out string surface)
    {
        switch (highway)
        {
            case "motorway": case "trunk": case "primary": case "secondary": width = 7.5f; surface = "asphalt"; break;
            case "tertiary": width = 6.5f; surface = "asphalt"; break;
            case "unclassified": width = 5.0f; surface = "gravel"; break;
            case "residential": case "living_street": case "service": width = 4.2f; surface = "gravel"; break;
            case "track": width = 3.0f; surface = "dirt"; break;
            case "path": case "footway": case "bridleway": case "steps": case "cycleway": width = 1.4f; surface = "dirt"; break;
            default: width = 4.0f; surface = "gravel"; break;
        }
        switch (surfaceTag)
        {
            case "asphalt": case "paved": case "concrete": case "concrete:plates": case "paving_stones": surface = "asphalt"; break;
            case "gravel": case "compacted": case "fine_gravel": case "pebblestone": surface = "gravel"; break;
            case "unpaved": case "dirt": case "ground": case "earth": case "sand": case "mud": case "grass": surface = "dirt"; break;
        }
    }

    // Cuts a polyline at the border of the square [-h, h]^2 (Liang-Barsky per segment).
    static List<List<Vector2>> ClipToSquare(List<Vector2> pts, float h)
    {
        var pieces = new List<List<Vector2>>();
        List<Vector2> cur = null;
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 a = pts[i - 1], b = pts[i], d = b - a;
            float t0 = 0, t1 = 1;
            bool ok = Clip(-d.X, a.X + h, ref t0, ref t1) && Clip(d.X, h - a.X, ref t0, ref t1) &&
                      Clip(-d.Y, a.Y + h, ref t0, ref t1) && Clip(d.Y, h - a.Y, ref t0, ref t1);
            if (!ok) { cur = null; continue; }
            Vector2 p = a + d * t0, q = a + d * t1;
            if (cur == null || t0 > 0) { cur = new List<Vector2> { p }; pieces.Add(cur); }
            if (Vector2.Distance(cur[^1], q) > 0.05f) cur.Add(q);
            if (t1 < 1) cur = null;
        }
        pieces.RemoveAll(p => p.Count < 2);
        return pieces;
    }

    static bool Clip(float p, float q, ref float t0, ref float t1)
    {
        if (Math.Abs(p) < 1e-9f) return q >= 0;
        float r = q / p;
        if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
        else { if (r < t0) return false; if (r < t1) t1 = r; }
        return true;
    }

    // data/places.json: [{ "kind": "school|mosque|shop|house|hospital|stadium|sign", "name": "...", "lat": .., "lon": .. }]
    public static List<PlaceData> ReadManualPlaces(string path, Projection proj, float half, List<string> warnings)
    {
        var list = new List<PlaceData>();
        if (!File.Exists(path)) return list;
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        int i = 0;
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            i++;
            string kind = e.TryGetProperty("kind", out var k) ? k.GetString() ?? "" : "";
            string name = e.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (kind != "school" && kind != "mosque" && kind != "shop" && kind != "house" && kind != "hospital" && kind != "stadium" && kind != "sign") { warnings.Add($"places.json #{i}: unknown kind '{kind}' (use school, mosque, shop, house, hospital, stadium or sign) — skipped"); continue; }
            if (!e.TryGetProperty("lat", out var la) || !e.TryGetProperty("lon", out var lo)) { warnings.Add($"places.json #{i}: lat/lon missing — skipped"); continue; }
            float x = R2(proj.X(lo.GetDouble())), z = R2(proj.Z(la.GetDouble()));
            if (Math.Abs(x) > half - 30 || Math.Abs(z) > half - 30) { warnings.Add($"places.json #{i} '{name}': outside the map square — skipped"); continue; }
            list.Add(new PlaceData { kind = kind, name = name, source = "manual", x = x, z = z });
        }
        return list;
    }
}
