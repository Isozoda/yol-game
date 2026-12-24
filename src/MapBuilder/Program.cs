using System.Numerics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using StbImageWriteSharp;
using Yol.Core;

namespace MapBuilder;

// Downloads free real-world data for the village of Yol and writes the game map.
//   dotnet run --project src/MapBuilder            build the map (re-reads OpenStreetMap every time)
//   dotnet run --project src/MapBuilder -- --offline   use only what is already in data/raw
//   dotnet run --project src/MapBuilder -- sim         run the game core on the built map (no graphics)
public static class Program
{
    public const double Lat0 = 37.7622423, Lon0 = 70.1885027;   // OSM node 5248856591
    public const float Half = 2200f, BackHalf = 10000f;
    public const int GridN = 441, BackN = 129, GroundPx = 2048, BackPx = 1024;
    const string UserAgent = "YolMapBuilder/1.0 (open-world game map tool)";

    static readonly HttpClient Http = MakeClient();
    static bool _offline;
    static string _raw;

    static HttpClient MakeClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return c;
    }

    public static int Main(string[] args)
    {
        string root = FindRoot(args);
        _offline = args.Contains("--offline");
        _raw = Path.Combine(root, "data", "raw");
        string outDir = Path.Combine(root, "data", "out");
        Directory.CreateDirectory(_raw); Directory.CreateDirectory(outDir);
        if (args.Contains("sim")) return SimTest.Run(Path.Combine(outDir, "yol_map.json"));

        var proj = new Projection(Lat0, Lon0);
        var warnings = new List<string>();
        Console.WriteLine($"Yol MapBuilder — centre {Lat0}, {Lon0}; square ±{Half} m; backdrop ±{BackHalf} m");

        // 1. Geocoding: only a cross-check of the configured centre.
        try
        {
            byte[] geo = Fetch("https://nominatim.openstreetmap.org/search?q=Yol,+Tajikistan&format=json", Path.Combine(_raw, "nominatim.json"), true);
            using var gd = JsonDocument.Parse(geo);
            bool found = false;
            foreach (var e in gd.RootElement.EnumerateArray())
            {
                double la = double.Parse(e.GetProperty("lat").GetString(), System.Globalization.CultureInfo.InvariantCulture);
                double lo = double.Parse(e.GetProperty("lon").GetString(), System.Globalization.CultureInfo.InvariantCulture);
                double d = Math.Sqrt(Math.Pow(proj.X(lo), 2) + Math.Pow(proj.Z(la), 2));
                Console.WriteLine($"  Nominatim: {e.GetProperty("display_name").GetString()} — {d:F0} m from the configured centre");
                found = true;
            }
            if (!found) warnings.Add("Nominatim returned no result for 'Yol, Tajikistan' (the configured centre is used anyway)");
        }
        catch (Exception ex) { warnings.Add("Nominatim check skipped: " + ex.Message); }

        // 2. OpenStreetMap: always re-read so newly traced houses appear.
        double w = proj.Lon(-Half), e2 = proj.Lon(Half), s = proj.Lat(Half), n = proj.Lat(-Half);
        string bbox = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{w:F6},{s:F6},{e2:F6},{n:F6}");
        byte[] osmRaw = Fetch("https://api.openstreetmap.org/api/0.6/map.json?bbox=" + bbox, Path.Combine(_raw, "osm_map.json"), true);
        OsmResult osm = Osm.Parse(osmRaw, proj, Half);
        var manual = Osm.ReadManualPlaces(Path.Combine(root, "data", "places.json"), proj, Half, warnings);
        Console.WriteLine($"  OSM: {osm.HighwayWays} roads ({osm.HighwayKmTotal:F1} km in full, {osm.HighwayKmInside:F1} km inside the square), " +
                          $"{osm.Buildings.Count} building(s), {osm.Places.Count} amenity point(s), {osm.Areas.Count} area(s)");
        Console.WriteLine($"  places.json: {manual.Count} manual landmark(s)");

        // 3. Elevation.
        Mosaic elev = Mosaic.Load(proj, Half, 12, true, (z, x, y) => Tile("terrarium", $"https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png", z, x, y, "png"));
        float[] heights = Smooth(elev.Resample(proj, Half, GridN, false), GridN, 2);
        Mosaic elevBack = Mosaic.Load(proj, BackHalf, 11, true, (z, x, y) => Tile("terrarium", $"https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png", z, x, y, "png"));
        float[] backHeights = elevBack.Resample(proj, BackHalf, BackN, false);
        Console.WriteLine($"  Elevation: {elev.TileCount} + {elevBack.TileCount} tiles; map {heights.Min():F0}–{heights.Max():F0} m, backdrop {backHeights.Min():F0}–{backHeights.Max():F0} m");

        // 4. Satellite colour. NOTE the {z}/{y}/{x} order of this server.
        Mosaic.TileSource s2 = (z, x, y) => Tile("s2cloudless", $"https://tiles.maps.eox.at/wmts/1.0.0/s2cloudless_3857/default/g/{z}/{y}/{x}.jpg", z, y, x, "jpg");
        Mosaic sat = Mosaic.Load(proj, Half, 14, false, s2);
        byte[] ground = ToBytes(sat.Resample(proj, Half, GroundPx, true));
        int pasted = Aerial.Paste(ground, GroundPx, Half, Path.GetDirectoryName(_raw));
        if (pasted > 0) Console.WriteLine($"  Aerial photo of the village pasted into the ground raster ({pasted} px)");
        Mosaic satBack = Mosaic.Load(proj, BackHalf, 12, false, s2);
        byte[] backdrop = ToBytes(satBack.Resample(proj, BackHalf, BackPx, true));
        Console.WriteLine($"  Satellite: {sat.TileCount} + {satBack.TileCount} tiles");

        // 5. Characters (CC0, Quaternius).
        byte[] man = FetchGlb("https://static.poly.pizza/3746be88-6799-4817-929b-6bc067c47caa.glb", Path.Combine(_raw, "man.glb"));
        byte[] woman = FetchGlb("https://static.poly.pizza/46d6db5a-3c9f-4238-8cdf-8eb7194498dc.glb", Path.Combine(_raw, "woman.glb"));
        Console.WriteLine($"  Characters: man {man.Length} bytes, woman {woman.Length} bytes (GLB header lengths verified)");

        // 6. Assemble.
        var map = new MapData { name = "Ёл", lat0 = Lat0, lon0 = Lon0, halfSize = Half, gridN = GridN, backHalfSize = BackHalf, backN = BackN };
        map.heightsB64 = HeightField.Encode(heights, out map.minH, out map.maxH);
        map.backHeightsB64 = HeightField.Encode(backHeights, out map.backMinH, out map.backMaxH);
        map.roads = osm.Roads.ToArray();
        map.buildings = osm.Buildings.ToArray();
        map.areas = osm.Areas.ToArray();
        Traced.Result traced = Traced.Read(Path.Combine(root, "data", "traced_buildings.json"), proj, Half, new RoadIndex(map.roads), osm.Buildings);
        map.buildings = osm.Buildings.Concat(traced.Buildings).ToArray();
        map.areas = osm.Areas.Concat(traced.Walls).ToArray();
        if (traced.Start is Vector2 start) { map.hasStart = true; map.startX = start.X; map.startZ = start.Y; map.startHeading = traced.StartHeading; }
        Console.WriteLine($"  Traced from map pictures: {traced.Buildings.Count} building(s), {traced.Walls.Count} wall(s); {traced.Moved} nudged off a road, {traced.Dropped} left out");

        // A point landmark that already has a real footprint of the same kind around it is dropped.
        var places = new List<PlaceData>();
        foreach (var p in osm.Places.Concat(manual))
        {
            bool covered = osm.Buildings.Any(b => b.kind == p.kind && Colliders.PointInPolygon(Ring(b.xz), new Vector2(p.x, p.z)));
            if (!covered) places.Add(p);
        }
        map.places = places.ToArray();

        // The traced roof nearest the home marker carries its name board.
        PlaceData? home = map.places.FirstOrDefault(p => p.kind == "house");
        BuildingData? front = home == null ? null : traced.Buildings.Where(b => b.kind == "home")
            .OrderBy(b => Vector2.DistanceSquared(Ring(b.xz)[0], new Vector2(home.x, home.z))).FirstOrDefault();
        if (front != null) front.name = home!.name;

        var hf = HeightField.Decode(map.gridN, map.halfSize, map.minH, map.maxH, map.heightsB64);
        var roads = new RoadIndex(map.roads);
        map.trees = Trees.Generate(map, hf, roads, ground, GroundPx);

        map.stats = new MapStats
        {
            osmRoads = osm.HighwayWays, osmRoadKm = (float)Math.Round(osm.HighwayKmTotal, 1), osmBuildings = osm.Buildings.Count, tracedBuildings = traced.Buildings.Count,
            osmAmenities = osm.Places.Count + osm.Buildings.Count(b => b.kind != "house"), manualPlaces = manual.Count,
            generatedBuildings = 0, generatedTrees = map.trees.Length / 4
        };
        map.credits = new[]
        {
            "© OpenStreetMap contributors (ODbL)",
            "Sentinel-2 cloudless – https://s2maps.eu by EOX IT Services GmbH (Contains modified Copernicus Sentinel data 2016)",
            "Elevation: Terrarium tiles (SRTM), Mapzen / AWS Open Data",
            "Characters: Quaternius (CC0) via poly.pizza"
        };

        // 7. Write. Same inputs give byte-identical outputs.
        var jo = new JsonSerializerOptions { IncludeFields = true, WriteIndented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var outputs = new Dictionary<string, byte[]>
        {
            ["yol_map.json"] = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(map, jo)),
            ["yol_ground.jpg"] = Jpg(ground, GroundPx, 90),
            ["yol_backdrop.jpg"] = Jpg(backdrop, BackPx, 88),
            ["man.bytes"] = man,
            ["woman.bytes"] = woman,
        };
        foreach (var kv in outputs) File.WriteAllBytes(Path.Combine(outDir, kv.Key), kv.Value);
        File.WriteAllBytes(Path.Combine(outDir, "preview.png"), Preview.Render(map, hf, ground, GroundPx, 1400));
        File.WriteAllBytes(Path.Combine(outDir, "preview_backdrop.png"), Preview.RenderBackdrop(map, backdrop, BackPx));

        string res = Path.Combine(root, "unity", "Yol", "Assets", "Resources");
        if (Directory.Exists(Path.Combine(root, "unity", "Yol", "Assets")))
        {
            Directory.CreateDirectory(res);
            foreach (var kv in outputs) File.WriteAllBytes(Path.Combine(res, kv.Key), kv.Value);
            Console.WriteLine("  Copied to " + res);
        }

        Console.WriteLine();
        Console.WriteLine("WHAT IS REAL AND WHAT IS NOT");
        Console.WriteLine($"  real   terrain shape (SRTM ~30 m) + ground colour (Sentinel-2, 10 m); the village strip is drawn from the owner's own map pictures (~0.5 m)");
        Console.WriteLine("  NOT real  the small bumps on open ground (a few decimetres): invented, SRTM has a point only every 30 m");
        Console.WriteLine($"  real   {osm.HighwayWays} roads from OpenStreetMap (surface is NOT tagged there: asphalt/gravel/dirt is chosen by road class)");
        Console.WriteLine($"  real   {osm.Buildings.Count} building footprint(s) from OpenStreetMap");
        Console.WriteLine($"  real   {traced.Buildings.Count} roof outlines traced from the owner's map pictures (position to a few metres; height and wall colour are guesses)");
        Console.WriteLine($"  real   {map.places.Length} landmark position(s) ({osm.Places.Count} OSM, {manual.Count} places.json) — the model on each is generic");
        Console.WriteLine($"  NOT real  {map.trees.Length / 4} trees: placed where the satellite photo is green, not surveyed one by one");
        Console.WriteLine($"  NOT real  invented houses: none. Roofs hidden under trees in the pictures are missing.");
        foreach (string wn in warnings) Console.WriteLine("  warning: " + wn);
        Console.WriteLine($"Wrote {outDir}");
        return 0;
    }

    static string FindRoot(string[] args)
    {
        int i = Array.IndexOf(args, "--root");
        if (i >= 0 && i + 1 < args.Length) return Path.GetFullPath(args[i + 1]);
        for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "data", "places.json"))) return d.FullName;
        return Directory.GetCurrentDirectory();
    }

    public static Vector2[] Ring(float[] xz)
    {
        var r = new Vector2[xz.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xz[2 * i], xz[2 * i + 1]);
        return r;
    }

    // refresh: try the network first and fall back to the cached copy; otherwise the cache wins.
    static byte[] Fetch(string url, string path, bool refresh, Func<byte[], string> validate = null)
    {
        if (File.Exists(path) && (!refresh || _offline)) return File.ReadAllBytes(path);
        if (_offline) throw new Exception("--offline, but not cached: " + path);
        Exception last = null;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                byte[] data = Http.GetByteArrayAsync(url).GetAwaiter().GetResult();
                string problem = validate?.Invoke(data);
                if (problem != null) throw new Exception(problem);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path + ".tmp", data);
                File.Move(path + ".tmp", path, true);
                return data;
            }
            catch (Exception ex) { last = ex; Thread.Sleep(1500 * (attempt + 1)); }
        }
        if (File.Exists(path))
        {
            Console.WriteLine($"  warning: could not refresh {Path.GetFileName(path)} ({last.Message}); using the cached copy");
            return File.ReadAllBytes(path);
        }
        throw new Exception($"download failed: {url}: {last.Message}");
    }

    static byte[] Tile(string set, string url, int z, int a, int b, string ext) =>
        Fetch(url, Path.Combine(_raw, set, z.ToString(), a.ToString(), b + "." + ext), false, d => d.Length < 100 ? "tile too small" : null);

    static string GlbProblem(byte[] d)
    {
        if (d.Length < 12 || d[0] != (byte)'g' || d[1] != (byte)'l' || d[2] != (byte)'T' || d[3] != (byte)'F') return "not a GLB file";
        uint declared = BitConverter.ToUInt32(d, 8);
        return declared == d.Length ? null : $"truncated GLB: header says {declared} bytes, got {d.Length}";
    }

    static byte[] FetchGlb(string url, string path)
    {
        if (File.Exists(path) && GlbProblem(File.ReadAllBytes(path)) != null) File.Delete(path);
        return Fetch(url, path, false, GlbProblem);
    }

    static float[] Smooth(float[] h, int n, int passes)
    {
        for (int p = 0; p < passes; p++)
        {
            var o = new float[h.Length];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    float sum = 0;
                    for (int dr = -1; dr <= 1; dr++)
                        for (int dc = -1; dc <= 1; dc++)
                        {
                            int rr = Math.Clamp(r + dr, 0, n - 1), cc = Math.Clamp(c + dc, 0, n - 1);
                            sum += h[rr * n + cc] * ((dr == 0 ? 2 : 1) * (dc == 0 ? 2 : 1));
                        }
                    o[r * n + c] = sum / 16f;
                }
            h = o;
        }
        return h;
    }

    static byte[] ToBytes(float[] f)
    {
        var b = new byte[f.Length];
        for (int i = 0; i < f.Length; i++) b[i] = (byte)Math.Clamp((int)MathF.Round(f[i]), 0, 255);
        return b;
    }

    static byte[] Jpg(byte[] rgb, int size, int quality)
    {
        using var ms = new MemoryStream();
        new ImageWriter().WriteJpg(rgb, size, size, ColorComponents.RedGreenBlue, ms, quality);
        return ms.ToArray();
    }
}
