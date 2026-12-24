using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // Buildings from real footprints, landmark models at real points, signs, and mapped walls.
    // Nothing is placed here that is not in the map file.
    public static class BuildingBuilder
    {
        // Meshes are merged per material AND per 180 m square, so houses out of view are not drawn.
        sealed class Batch
        {
            public readonly Dictionary<(Material, int, int), MeshBuilder> Parts = new Dictionary<(Material, int, int), MeshBuilder>();
            public int X, Z;
            public void At(float x, float z) { X = Mathf.FloorToInt(x / 180f); Z = Mathf.FloorToInt(z / 180f); }
            public MeshBuilder For(Material m)
            {
                if (!Parts.TryGetValue((m, X, Z), out MeshBuilder b)) Parts[(m, X, Z)] = b = new MeshBuilder();
                return b;
            }
        }

        static Material _glass, _door, _roofRed, _roofGrey, _dome, _board, _stone, _frameBlue, _frameWhite, _wood, _brick, _red;
        static Texture2D _plaster, _roofTex;

        static Material Wall(string kind)
        {
            if (_plaster == null) _plaster = ProcTextures.Plaster();
            switch (kind)
            {
                case "school": return Mats.Textured("plaster", _plaster, new Color(0.93f, 0.86f, 0.62f));
                case "mosque": return Mats.Textured("plaster", _plaster, new Color(0.96f, 0.95f, 0.90f));
                case "shop": return Mats.Textured("plaster", _plaster, new Color(0.70f, 0.82f, 0.88f));
                case "hospital": return Mats.Textured("plaster", _plaster, new Color(0.97f, 0.97f, 0.95f));
                case "village0": return Mats.Textured("plaster", _plaster, new Color(0.93f, 0.90f, 0.82f));
                case "village1": return Mats.Textured("plaster", _plaster, new Color(0.84f, 0.73f, 0.56f));
                case "village2": return Mats.Textured("plaster", _plaster, new Color(0.74f, 0.64f, 0.52f));
                case "village3": return Mats.Textured("plaster", _plaster, new Color(0.85f, 0.88f, 0.90f));
                case "wall": return Mats.Textured("plaster", _plaster, new Color(0.74f, 0.63f, 0.50f));
                default: return Mats.Textured("plaster", _plaster, new Color(0.90f, 0.86f, 0.76f));
            }
        }

        public static void Build(World world, Transform parent)
        {
            if (_roofTex == null) _roofTex = ProcTextures.Roof();
            _glass = Mats.Lit(new Color(0.16f, 0.26f, 0.36f), 0.9f, 0.3f);
            _stone = Mats.Textured("plaster", _plaster ?? (_plaster = ProcTextures.Plaster()), new Color(0.68f, 0.65f, 0.60f));
            _frameBlue = Mats.Lit(new Color(0.16f, 0.42f, 0.66f), 0.2f);
            _frameWhite = Mats.Lit(new Color(0.94f, 0.93f, 0.88f), 0.2f);
            _wood = Mats.Lit(new Color(0.40f, 0.26f, 0.15f), 0.15f);
            _red = Mats.Lit(new Color(0.85f, 0.06f, 0.06f), 0.1f);
            _brick = Mats.Lit(new Color(0.60f, 0.30f, 0.22f), 0.05f);
            _door = Mats.Lit(new Color(0.32f, 0.20f, 0.11f), 0.1f);
            _roofRed = Mats.Textured("roof", _roofTex, new Color(0.55f, 0.24f, 0.18f), 0.25f);
            _roofGrey = Mats.Textured("roof", _roofTex, new Color(0.62f, 0.64f, 0.66f), 0.35f);
            _dome = Mats.Lit(new Color(0.16f, 0.50f, 0.52f), 0.45f);
            _board = Mats.Lit(new Color(0.07f, 0.22f, 0.45f), 0.2f);

            var root = new GameObject("Buildings");
            root.transform.SetParent(parent, false);
            var batch = new Batch();
            MapData map = world.Map;

            foreach (BuildingData b in map.buildings)
            {
                var ring = new List<Vector2>();
                for (int i = 0; i + 1 < b.xz.Length; i += 2) ring.Add(new Vector2(b.xz[i], -b.xz[i + 1]));
                batch.At(ring[0].x, ring[0].y);
                Footprint(world, batch, root.transform, ring, b.height, b.kind, b.name, b.roof, b.source == "traced" && b.kind == "house");
            }
            for (int i = 0; i < map.places.Length; i++)
            {
                PlaceData p = map.places[i];
                if (Landmark.OnRealRoof(map, p)) continue;
                batch.At(p.x, -p.z);
                Landmark.Size(p.kind, out float hw, out float hd, out float h);
                Quaternion rot = YolSpace.Rot(world.PlaceHeading[i]);
                if (p.kind == "sign")
                {
                    // Generic stand-in buildings for named spots that only exist as a point on the map (their real shape is not mapped).
                    float bw = 0, bd = 0, bh = 0;
                    if (p.name == "Ҷамоати деҳоти Ёл") { bw = 7f; bd = 4f; bh = 3.6f; }
                    else if (p.name == "Дидбонгоҳи сарҳадӣ") { bw = 2.4f; bd = 1.9f; bh = 2.8f; }
                    else if (p.name == "Аэропорт") { bw = 11f; bd = 5f; bh = 4.5f; }
                    if (bw > 0)
                    {
                        Vector3 bc = new Vector3(p.x, 0, -p.z); var bring = new List<Vector2>();
                        foreach (Vector3 corner in new[] { new Vector3(-bw, 0, -bd), new Vector3(bw, 0, -bd), new Vector3(bw, 0, bd), new Vector3(-bw, 0, bd) })
                        { Vector3 wv = bc + rot * corner; bring.Add(new Vector2(wv.x, wv.z)); }
                        Footprint(world, batch, root.transform, bring, bh, "public", p.name, "", false);
                        if (p.name == "Дидбонгоҳи сарҳадӣ")        // barrier pole across the road side
                        {
                            Vector3 g0 = OnGround(world, bc + rot * new Vector3(bw + 0.5f, 0, 0));
                            batch.For(_red).Box(g0 + rot * new Vector3(2.5f, 1.0f, 0), new Vector3(5f, 0.12f, 0.12f), rot, Vector2.zero);
                            batch.For(_frameWhite).Box(g0 + Vector3.up * 0.55f, new Vector3(0.2f, 1.1f, 0.2f), rot, Vector2.zero);
                        }
                        continue;
                    }
                    NameBoard(world, batch, root.transform, p, rot); continue;
                }
                if (p.kind == "stadium") { Pitch(world, batch, root.transform, p, rot, hw, hd); continue; }
                Vector3 c = new Vector3(p.x, 0, -p.z);
                var ring = new List<Vector2>();
                foreach (Vector3 corner in new[] { new Vector3(-hw, 0, -hd), new Vector3(hw, 0, -hd), new Vector3(hw, 0, hd), new Vector3(-hw, 0, hd) })
                {
                    Vector3 w = c + rot * corner;
                    ring.Add(new Vector2(w.x, w.z));
                }
                Footprint(world, batch, root.transform, ring, h, p.kind, p.name, "", false);
            }
            foreach (AreaData a in map.areas)
                if (a.kind == "wall") { batch.At(a.xz[0], -a.xz[1]); MappedWall(world, batch, a); }
            foreach (AreaData a in map.areas)
                if (a.kind == "military" && a.xz != null && a.xz.Length >= 8) BorderPost(world, batch, root.transform, a);

            // Walled courtyards round the traced houses (generated: see HouseYards.cs).
            foreach (HouseYard y in world.HouseYards)
            {
                batch.At(y.Centre.X, -y.Centre.Y);
                MeshBuilder wall = batch.For(Wall("wall")), post = batch.For(_brick), gate = batch.For(_frameBlue);
                foreach (var (a, b) in y.Walls) WallSegment(world, wall, a.X, a.Y, b.X, b.Y, 1.9f, 0.3f);
                var side = new System.Numerics.Vector2(-y.GateOut.Y, y.GateOut.X);                 // along the wall
                foreach (float sgn in new[] { -1f, 1f })
                {
                    var pp = y.Gate + side * (sgn * (1.8f + 0.2f));            // pillar either side of the gateway
                    Vector3 p3 = YolSpace.ToUnity(pp.X, pp.Y, world.Heights.Sample(pp.X, pp.Y));
                    post.Box(p3 + Vector3.up * 1.2f, new Vector3(0.55f, 2.6f, 0.55f), Quaternion.identity, Vector2.zero);
                }
                // Gate leaves swung open into the yard, painted blue, green, brown or grey (the colour is a guess, not the real one).
                Color[] leafColours = { new Color(0.10f, 0.30f, 0.62f), new Color(0.10f, 0.45f, 0.26f), new Color(0.42f, 0.24f, 0.13f), new Color(0.55f, 0.57f, 0.60f), new Color(0.60f, 0.12f, 0.12f) };
                int yi = Mathf.Abs((int)(y.Centre.X * 7.3f + y.Centre.Y * 3.1f)) % leafColours.Length;
                MeshBuilder leaf = batch.For(Mats.Lit(leafColours[yi], 0.25f, 0.2f)), bars = batch.For(Mats.Lit(leafColours[yi] * 0.55f, 0.25f, 0.2f));
                foreach (float sgn in new[] { -1f, 1f })
                {
                    var hinge = y.Gate + side * (sgn * 1.8f);
                    var dir = System.Numerics.Vector2.Normalize(-y.GateOut * 0.82f - side * (sgn * 0.57f));
                    var mid = hinge + dir * 0.85f;
                    Vector3 m3 = YolSpace.ToUnity(mid.X, mid.Y, world.Heights.Sample(hinge.X, hinge.Y));
                    Quaternion lq = Quaternion.LookRotation(new Vector3(dir.X, 0, -dir.Y));
                    leaf.Box(m3 + Vector3.up * 1.0f, new Vector3(0.06f, 1.7f, 1.7f), lq, Vector2.zero);
                    foreach (float hy in new[] { 0.35f, 1.0f, 1.65f }) bars.Box(m3 + Vector3.up * hy, new Vector3(0.1f, 0.1f, 1.76f), lq, Vector2.zero);
                    bars.Box(m3 + Vector3.up * 1.0f, new Vector3(0.1f, 1.76f, 0.1f), lq, Vector2.zero);
                    var pc = y.Gate + side * (sgn * 2.0f);
                    post.Box(YolSpace.ToUnity(pc.X, pc.Y, world.Heights.Sample(pc.X, pc.Y)) + Vector3.up * 2.62f, new Vector3(0.75f, 0.14f, 0.75f), Quaternion.identity, Vector2.zero);       // pillar cap
                }
                Vector3 gc = YolSpace.ToUnity(y.Gate.X, y.Gate.Y, world.Heights.Sample(y.Gate.X, y.Gate.Y));
                Quaternion gq = Quaternion.LookRotation(new Vector3(y.GateOut.X, 0, -y.GateOut.Y));
                gate.Box(gc + Vector3.up * 2.45f, new Vector3(4.0f, 0.22f, 0.3f), gq * Quaternion.Euler(0, 90, 0), Vector2.zero);      // a blue lintel over the open gateway
            }

            foreach (var kv in batch.Parts) kv.Value.ToObject("buildings", kv.Key.Item1, root.transform);
        }

        static void WallSegment(World world, MeshBuilder mb, float x0, float z0, float x1, float z1, float h, float thick)
        {
            Vector3 p = YolSpace.ToUnity(x0, z0, world.Heights.Sample(x0, z0));
            Vector3 q = YolSpace.ToUnity(x1, z1, world.Heights.Sample(x1, z1));
            Vector3 d = q - p; d.y = 0;
            float len = d.magnitude;
            if (len < 0.05f) return;
            Vector3 side = Vector3.Cross(Vector3.up, d / len) * (thick * 0.5f), up = Vector3.up * h, down = Vector3.down * 0.6f;
            Vector2 u0 = Vector2.zero, u1 = new Vector2(len / 3f, 0), u2 = new Vector2(len / 3f, h / 3f), u3 = new Vector2(0, h / 3f);
            mb.Quad(p + side + down, p + side + up, q + side + up, q + side + down, u0, u3, u2, u1);
            mb.Quad(q - side + down, q - side + up, p - side + up, p - side + down, u0, u3, u2, u1);
            mb.Quad(p - side + up, q - side + up, q + side + up, p + side + up, u0);
            mb.Quad(p - side + down, p - side + up, p + side + up, p + side + down, u0);
            mb.Quad(q + side + down, q + side + up, q - side + up, q - side + down, u0);
        }

        static float SignedArea(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += (p[j].x * p[i].y - p[i].x * p[j].y);
            return a * 0.5f;
        }

        // ring: Unity XZ coordinates.
        static void Footprint(World world, Batch batch, Transform root, List<Vector2> ring, float height, string kind, string name, string roof, bool plain)
        {
            if (ring.Count < 3) return;
            if (SignedArea(ring) > 0) ring.Reverse();              // make it clockwise seen from above
            int n = ring.Count;
            float lo = float.MaxValue, hi = float.MinValue;
            Vector2 centroid = Vector2.zero;
            foreach (Vector2 p in ring)
            {
                float h = world.Heights.Sample(p.x, -p.y) - YolSpace.BaseH;
                lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); centroid += p;
            }
            centroid /= n;
            float floor = hi + 0.15f, baseY = lo - 0.6f, top = floor + height;

            // Plain village houses get one of four wall colours; from above they cannot be known.
            int tone = (int)(Rng.Hash(Mathf.RoundToInt(centroid.x * 10), Mathf.RoundToInt(centroid.y * 10), 5) % 4);
            MeshBuilder walls = batch.For(plain ? Wall("village" + tone) : Wall(kind));
            MeshBuilder glass = batch.For(_glass);
            MeshBuilder doors = batch.For(_door);
            MeshBuilder stone = batch.For(_stone);
            MeshBuilder frames = batch.For(kind == "school" || kind == "mosque" || kind == "hospital" || kind == "public" ? _frameWhite : _frameBlue);
            MeshBuilder wood = batch.For(_wood);

            // Which wall faces the street: it gets the door and the sign.
            RoadHit rh = world.Roads.Nearest(centroid.x, -centroid.y, 400f);
            Vector2 toRoad = rh.Found ? (new Vector2(rh.Point.X, -rh.Point.Y) - centroid).normalized : Vector2.down;
            int front = 0; float bestScore = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % n], d = b - a;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                Vector2 outward = new Vector2(-d.y, d.x) / len;
                float score = Vector2.Dot(outward, toRoad) * Mathf.Min(len, 12f);
                if (score > bestScore) { bestScore = score; front = i; }
            }

            for (int i = 0; i < n; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % n], d = b - a;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                Vector2 dir = d / len, outward = new Vector2(-dir.y, dir.x);
                Vector3 a0 = new Vector3(a.x, baseY, a.y), a1 = new Vector3(a.x, top, a.y), b0 = new Vector3(b.x, baseY, b.y), b1 = new Vector3(b.x, top, b.y);
                float vh = (top - baseY) / 3f;
                walls.Quad(b0, b1, a1, a0, new Vector2(len / 3f, 0), new Vector2(len / 3f, vh), new Vector2(0, vh), new Vector2(0, 0));

                if (plain)
                {
                    // Hundreds of houses: just a door and windows, to keep the phone fast.
                    if (len < 3.4f) continue;
                    int count = Mathf.Clamp(Mathf.FloorToInt(len / 3.4f), 1, 4);
                    Vector3 off = new Vector3(outward.x, 0, outward.y) * 0.05f, along3 = new Vector3(dir.x, 0, dir.y);
                    for (int s = 0; s < count; s++)
                    {
                        Vector3 c = new Vector3(a.x, 0, a.y) + along3 * ((s + 0.5f) / count * len) + off;
                        bool door = i == front && s == count / 2;
                        float y0 = floor + (door ? 0f : 0.95f), y1 = floor + 2.05f;
                        void Pane(MeshBuilder mb, float half, float low, float high, float lift)
                        {
                            Vector3 o2 = c + new Vector3(outward.x, 0, outward.y) * lift;
                            Vector3 l = o2 + along3 * half, r = o2 - along3 * half;
                            mb.Quad(new Vector3(l.x, low, l.z), new Vector3(l.x, high, l.z), new Vector3(r.x, high, r.z), new Vector3(r.x, low, r.z), Vector2.zero);
                        }
                        Pane(frames, door ? 0.58f : 0.65f, y0 - (door ? 0f : 0.09f), y1 + 0.09f, 0f);
                        Pane(door ? doors : glass, door ? 0.48f : 0.54f, y0, y1, 0.02f);
                    }
                    continue;
                }

                // Stone footing and a wooden board under the eaves.
                Vector3 outward3 = new Vector3(outward.x, 0, outward.y);
                Vector3 po = outward3 * 0.05f;
                stone.Face(a0 + po, b0 + po, new Vector3(b.x, floor + 0.35f, b.y) + po, new Vector3(a.x, floor + 0.35f, a.y) + po, outward3, Vector2.zero);
                stone.Face(new Vector3(a.x, floor + 0.35f, a.y) + po, new Vector3(b.x, floor + 0.35f, b.y) + po, new Vector3(b.x, floor + 0.35f, b.y), new Vector3(a.x, floor + 0.35f, a.y), Vector3.up, Vector2.zero);
                wood.Box(new Vector3((a.x + b.x) * 0.5f, top - 0.10f, (a.y + b.y) * 0.5f) + outward3 * 0.03f, new Vector3(0.08f, 0.18f, len), Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)), Vector2.zero);

                if (len < 3.2f || height < 2.6f) continue;
                int slots = Mathf.FloorToInt(len / 3.2f);
                int doorSlot = i == front ? slots / 2 : -1;
                Vector3 o3 = outward3 * 0.07f, dir3 = new Vector3(dir.x, 0, dir.y);
                for (int s = 0; s < slots; s++)
                {
                    float t = (s + 0.5f) / slots * len;
                    Vector3 c = new Vector3(a.x, 0, a.y) + dir3 * t + o3;
                    bool door = s == doorSlot;
                    float w = door ? 1.0f : 1.1f, y0 = floor + (door ? 0f : 1.0f), y1 = floor + (door ? 2.05f : 2.15f);
                    Vector3 l = c + dir3 * (w * 0.5f), r = c - dir3 * (w * 0.5f);   // seen from outside: b side is left
                    (door ? doors : glass).Quad(new Vector3(l.x, y0, l.z), new Vector3(l.x, y1, l.z), new Vector3(r.x, y1, r.z), new Vector3(r.x, y0, r.z), Vector2.zero);

                    // Frame around the opening, a cross in each window, a sill or a doorstep.
                    Quaternion along = Quaternion.LookRotation(dir3);
                    Vector3 mid = new Vector3(c.x, (y0 + y1) * 0.5f, c.z);
                    foreach (float e in new[] { -1f, 1f })
                        frames.Box(mid + dir3 * (e * (w * 0.5f + 0.045f)), new Vector3(0.07f, y1 - y0 + 0.18f, 0.09f), along, Vector2.zero);
                    frames.Box(new Vector3(c.x, y1 + 0.045f, c.z), new Vector3(0.07f, 0.09f, w), along, Vector2.zero);
                    if (door)
                    {
                        stone.Box(new Vector3(c.x, floor - 0.08f, c.z) + outward3 * 0.2f, new Vector3(0.55f, 0.16f, w + 0.5f), along, Vector2.zero);
                        frames.Box(mid + dir3 * -0.32f + outward3 * 0.02f, new Vector3(0.05f, 0.06f, 0.14f), along, Vector2.zero);
                    }
                    else
                    {
                        frames.Box(new Vector3(c.x, y0 - 0.05f, c.z) + outward3 * 0.04f, new Vector3(0.16f, 0.08f, w + 0.22f), along, Vector2.zero);
                        frames.Box(mid + outward3 * 0.005f, new Vector3(0.02f, y1 - y0, 0.05f), along, Vector2.zero);
                        frames.Box(mid + outward3 * 0.005f + Vector3.up * 0.18f, new Vector3(0.02f, 0.05f, w), along, Vector2.zero);
                    }
                }
            }

            float rise = kind == "mosque" ? 0.5f : roof == "t" ? 0.35f : kind == "house" && roof == "" ? 1.7f : 1.25f;
            Roof(batch.For(RoofMaterial(roof, kind)), ring, centroid, top, rise);
            if (kind == "home" || (kind == "house" && !plain))
            {
                Vector2 at = Vector2.Lerp(centroid, ring[0], 0.3f);
                batch.For(_brick).Box(new Vector3(at.x, top + 1.5f, at.y), new Vector3(0.55f, 1.4f, 0.55f), Quaternion.identity, Vector2.zero);
                batch.For(_stone).Box(new Vector3(at.x, top + 2.26f, at.y), new Vector3(0.75f, 0.12f, 0.75f), Quaternion.identity, Vector2.zero);
            }

            if (kind == "mosque") MosqueExtras(batch, ring, centroid, top, baseY);
            if (kind == "hospital")                                   // red cross on a white plate above the entrance
            {
                Vector2 a = ring[front], b = ring[(front + 1) % n], mid = (a + b) * 0.5f, d = (b - a).normalized;
                Vector3 o = new Vector3(-d.y, 0, d.x);
                Quaternion face = Quaternion.LookRotation(o);
                Vector3 at = new Vector3(mid.x, top + 0.55f, mid.y) + o * 0.2f;
                batch.For(_frameWhite).Box(at, new Vector3(1.2f, 1.2f, 0.08f), face, Vector2.zero);
                batch.For(_red).Box(at + o * 0.05f, new Vector3(0.9f, 0.28f, 0.04f), face, Vector2.zero);
                batch.For(_red).Box(at + o * 0.05f, new Vector3(0.28f, 0.9f, 0.04f), face, Vector2.zero);
            }

            string label = Label(kind, name);
            if (label != null)
            {
                Vector2 a = ring[front], b = ring[(front + 1) % n], mid = (a + b) * 0.5f, d = (b - a).normalized;
                Vector2 outward = new Vector2(-d.y, d.x);
                float width = Mathf.Clamp((b - a).magnitude * 0.7f, 2.5f, 7f);
                Sign(batch, root, new Vector3(mid.x, top - 0.55f, mid.y) + new Vector3(outward.x, 0, outward.y) * 0.12f, new Vector3(outward.x, 0, outward.y), label, width);
                if (kind == "hospital")                                  // the hospital is named on its other long sides too
                    for (int i = 0; i < n; i++)
                    {
                        if (i == front) continue;
                        Vector2 a2 = ring[i], b2 = ring[(i + 1) % n]; if ((b2 - a2).magnitude < 8f) continue;
                        Vector2 m2 = (a2 + b2) * 0.5f, d2 = (b2 - a2).normalized, o2 = new Vector2(-d2.y, d2.x);
                        Sign(batch, root, new Vector3(m2.x, top - 0.55f, m2.y) + new Vector3(o2.x, 0, o2.y) * 0.12f, new Vector3(o2.x, 0, o2.y), label, Mathf.Clamp((b2 - a2).magnitude * 0.7f, 2.5f, 7f));
                    }
            }
        }

        // The roof colour seen in the pictures.
        static Material RoofMaterial(string roof, string kind)
        {
            switch (roof)
            {
                case "b": return Mats.Textured("roof", _roofTex, new Color(0.66f, 0.74f, 0.84f), 0.35f);
                case "w": return Mats.Textured("roof", _roofTex, new Color(0.88f, 0.89f, 0.88f), 0.3f);
                case "r": return Mats.Textured("roof", _roofTex, new Color(0.52f, 0.27f, 0.23f), 0.25f);
                case "d": return Mats.Textured("roof", _roofTex, new Color(0.20f, 0.27f, 0.42f), 0.35f);
                case "t": return Mats.Textured("roof", _roofTex, new Color(0.72f, 0.62f, 0.48f), 0.05f);
                default: return kind == "house" || kind == "shop" ? _roofRed : _roofGrey;
            }
        }

        static string Label(string kind, string name)
        {
            if (kind == "home" || kind == "public") return string.IsNullOrEmpty(name) ? null : name.ToUpperInvariant();
            string head = kind == "hospital" ? "БЕМОРХОНА" : kind == "school" ? "МАКТАБ" : kind == "mosque" ? "МАСҶИД" : kind == "shop" ? "МАҒОЗА" : null;
            if (head == null) return null;
            return string.IsNullOrEmpty(name) ? head : head + " · " + name;
        }

        // Hipped roof for any simple footprint: overhanging eaves rising to a smaller copy of the outline.
        static void Roof(MeshBuilder mb, List<Vector2> ring, Vector2 centroid, float top, float rise)
        {
            int n = ring.Count;
            var eave = new Vector3[n]; var ridge = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 off = ring[i] - centroid;
                Vector2 e = ring[i] + off.normalized * 0.45f, r = centroid + off * 0.45f;
                eave[i] = new Vector3(e.x, top, e.y); ridge[i] = new Vector3(r.x, top + rise, r.y);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float len = Vector3.Distance(eave[i], eave[j]) / 2f;
                mb.Quad(eave[j], ridge[j], ridge[i], eave[i], new Vector2(len, 0), new Vector2(len * 0.5f, 1), new Vector2(0, 1), new Vector2(0, 0));
                // Underside of the eaves.
                mb.Quad(eave[i], new Vector3(ring[i].x, top - 0.02f, ring[i].y), new Vector3(ring[j].x, top - 0.02f, ring[j].y), eave[j], Vector2.zero);
            }
            var flat = new List<Vector2>();
            for (int i = 0; i < n; i++) flat.Add(new Vector2(ridge[i].x, ridge[i].z));
            int start = mb.V.Count;
            for (int i = 0; i < n; i++) mb.Add(ridge[i], Vector3.up, new Vector2(ridge[i].x, ridge[i].z) / 2f);
            foreach (int t in Triangulate(flat)) mb.T.Add(start + t);
        }

        // Ear clipping for a clockwise simple polygon; triangles come out clockwise (facing up).
        static List<int> Triangulate(List<Vector2> p)
        {
            var idx = new List<int>(); var tris = new List<int>();
            for (int i = 0; i < p.Count; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (Cross(p[b] - p[a], p[c] - p[b]) > 0) continue;          // reflex corner in a clockwise ring
                    bool empty = true;
                    for (int k = 0; k < idx.Count && empty; k++)
                    {
                        int q = idx[k];
                        if (q != a && q != b && q != c && InTriangle(p[q], p[a], p[b], p[c])) empty = false;
                    }
                    if (!empty) continue;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    idx.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool InTriangle(Vector2 q, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, q - a), d2 = Cross(c - b, q - b), d3 = Cross(a - c, q - c);
            return (d1 <= 0 && d2 <= 0 && d3 <= 0) || (d1 >= 0 && d2 >= 0 && d3 >= 0);
        }

        static void MosqueExtras(Batch batch, List<Vector2> ring, Vector2 centroid, float top, float baseY)
        {
            float rad = float.MaxValue;
            foreach (Vector2 p in ring) rad = Mathf.Min(rad, Vector2.Distance(p, centroid));
            rad = Mathf.Clamp(rad * 0.42f, 1.2f, 4f);
            MeshBuilder white = batch.For(Wall("mosque")), dome = batch.For(_dome);
            Vector3 c = new Vector3(centroid.x, top + 0.4f, centroid.y);
            white.Tube(c, Quaternion.identity, rad * 1.05f, rad * 1.05f, 1.0f, 16, Vector2.zero, false);
            dome.Ellipsoid(c + Vector3.up * 1.0f, new Vector3(rad, rad * 1.15f, rad), 16, 6, Vector2.zero, true);
            dome.Tube(c + Vector3.up * (1.0f + rad * 1.15f), Quaternion.identity, 0.06f, 0.02f, 1.1f, 5, Vector2.zero);

            // Minaret beside the corner farthest from the centre.
            Vector2 far = ring[0];
            foreach (Vector2 p in ring) if (Vector2.Distance(p, centroid) > Vector2.Distance(far, centroid)) far = p;
            Vector2 m = far + (far - centroid).normalized * 1.6f;
            Vector3 mb = new Vector3(m.x, baseY, m.y);
            float h = (top - baseY) + 8f;
            white.Tube(mb, Quaternion.identity, 0.95f, 0.75f, h, 10, Vector2.zero, false);
            white.Tube(mb + Vector3.up * h, Quaternion.identity, 1.15f, 1.15f, 0.25f, 10, Vector2.zero);
            white.Tube(mb + Vector3.up * (h + 0.25f), Quaternion.identity, 0.6f, 0.6f, 1.7f, 10, Vector2.zero, false);
            dome.Tube(mb + Vector3.up * (h + 1.95f), Quaternion.identity, 0.75f, 0.0f, 2.0f, 10, Vector2.zero, false);
        }

        // Board with text. A world-space canvas is used because UI text is depth-tested and supports Cyrillic.
        static void Sign(Batch batch, Transform root, Vector3 pos, Vector3 outward, string text, float width)
        {
            const float h = 0.75f;
            Quaternion face = Quaternion.LookRotation(outward, Vector3.up);
            batch.For(_board).Box(pos, new Vector3(width, h, 0.08f), face, Vector2.zero);

            var go = new GameObject("Sign: " + text, typeof(Canvas));
            go.transform.SetParent(root, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width * 100f, h * 100f);
            rt.localScale = Vector3.one * 0.01f;
            rt.position = pos + outward * 0.06f;
            rt.rotation = Quaternion.LookRotation(-outward, Vector3.up);   // UI is read looking along its +Z
            var t = new GameObject("Text", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(go.transform, false);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            t.font = Hud.UiFont; t.text = text; t.color = Color.white; t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold; t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = 56; t.raycastTarget = false;
        }

        static Vector3 OnGround(World world, Vector3 unityXZ) =>
            new Vector3(unityXZ.x, world.Heights.Sample(unityXZ.x, -unityXZ.z) - YolSpace.BaseH, unityXZ.z);

        // A named spot that has no building: two posts and a board.
        static void NameBoard(World world, Batch batch, Transform root, PlaceData p, Quaternion rot)
        {
            Vector3 c = OnGround(world, new Vector3(p.x, 0, -p.z));
            foreach (float x in new[] { -1f, 1f })
                batch.For(_wood).Box(c + rot * new Vector3(x, 0.9f, -0.08f), new Vector3(0.12f, 2.4f, 0.12f), rot, Vector2.zero);
            Sign(batch, root, c + Vector3.up * 1.75f, rot * Vector3.forward, p.name, 2.5f);
        }

        // Pitch lines and two goals, following the ground.
        static void Pitch(World world, Batch batch, Transform root, PlaceData p, Quaternion rot, float hw, float hd)
        {
            Vector3 centre = new Vector3(p.x, 0, -p.z);
            MeshBuilder white = batch.For(_frameWhite);
            Vector3 At(float x, float z) => OnGround(world, centre + rot * new Vector3(x, 0, z)) + Vector3.up * 0.06f;
            void Line(float x0, float z0, float x1, float z1)
            {
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(z1 - z0)) / 2f);
                Vector3 side = rot * (new Vector3(-(z1 - z0), 0, x1 - x0).normalized * 0.09f);
                for (int i = 0; i < steps; i++)
                {
                    Vector3 a = At(Mathf.Lerp(x0, x1, i / (float)steps), Mathf.Lerp(z0, z1, i / (float)steps));
                    Vector3 b = At(Mathf.Lerp(x0, x1, (i + 1) / (float)steps), Mathf.Lerp(z0, z1, (i + 1) / (float)steps));
                    white.Face(a - side, a + side, b + side, b - side, Vector3.up, Vector2.zero);
                }
            }
            Line(-hw, -hd, hw, -hd); Line(hw, -hd, hw, hd); Line(hw, hd, -hw, hd); Line(-hw, hd, -hw, -hd); Line(-hw, 0, hw, 0);
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI / 10f, b = (i + 1) * Mathf.PI / 10f;
                Line(Mathf.Cos(a) * 6f, Mathf.Sin(a) * 6f, Mathf.Cos(b) * 6f, Mathf.Sin(b) * 6f);
            }
            foreach (float z in new[] { -hd, hd })
            {
                Vector3 l = At(-3.6f, z), r = At(3.6f, z);
                float top = Mathf.Max(l.y, r.y) + 2.4f;
                white.Box(new Vector3(l.x, (l.y + top) * 0.5f, l.z), new Vector3(0.14f, top - l.y, 0.14f), rot, Vector2.zero);
                white.Box(new Vector3(r.x, (r.y + top) * 0.5f, r.z), new Vector3(0.14f, top - r.y, 0.14f), rot, Vector2.zero);
                Vector3 mid = (l + r) * 0.5f;
                white.Box(new Vector3(mid.x, top, mid.z), new Vector3(7.34f, 0.14f, 0.14f), rot, Vector2.zero);
            }
            NameBoard(world, batch, root, new PlaceData { name = p.name, x = (centre + rot * new Vector3(hw + 3f, 0, 0)).x, z = -(centre + rot * new Vector3(hw + 3f, 0, 0)).z }, rot);
        }

        // barrier=wall ways from OpenStreetMap.

        // The border post compound ("Пограничная застава", mapped as a military area): the outline and the name are real,
        // the buildings inside are a simplified layout drawn from a satellite picture the author supplied, not surveyed shapes.
        static void BorderPost(World world, Batch batch, Transform root, AreaData a)
        {
            int n = a.xz.Length / 2; var pts = new List<Vector2>();
            for (int i = 0; i < n; i++) pts.Add(new Vector2(a.xz[2 * i], a.xz[2 * i + 1]));
            if ((pts[0] - pts[n - 1]).sqrMagnitude < 0.01f) pts.RemoveAt(pts.Count - 1);
            Vector2 cen = Vector2.zero; foreach (var q in pts) cen += q; cen /= pts.Count;
            float sxx = 0, sxy = 0, syy = 0; foreach (var q in pts) { var d = q - cen; sxx += d.x * d.x; sxy += d.x * d.y; syy += d.y * d.y; }
            float ang = 0.5f * Mathf.Atan2(2 * sxy, sxx - syy);
            Vector2 e1 = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), e2 = new Vector2(-e1.y, e1.x);
            if (e2.y < 0) e2 = -e2;                                              // e2 points south (+z of the map): the road side
            float minU = 1e9f, maxU = -1e9f, minV = 1e9f, maxV = -1e9f;
            foreach (var q in pts) { var d = q - cen; float u = Vector2.Dot(d, e1), v = Vector2.Dot(d, e2); minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u); minV = Mathf.Min(minV, v); maxV = Mathf.Max(maxV, v); }
            bool Inside(Vector2 pt) { bool c = false; for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++) if ((pts[i].y > pt.y) != (pts[j].y > pt.y) && pt.x < (pts[j].x - pts[i].x) * (pt.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) c = !c; return c; }
            void Build(float u, float v, float lenU, float lenV, float h, string name)
            {
                Vector2 c = cen + e1 * u + e2 * v;
                var corners = new[] { c - e1 * lenU * 0.5f - e2 * lenV * 0.5f, c + e1 * lenU * 0.5f - e2 * lenV * 0.5f, c + e1 * lenU * 0.5f + e2 * lenV * 0.5f, c - e1 * lenU * 0.5f + e2 * lenV * 0.5f };
                foreach (var k in corners) if (!Inside(k)) return;
                batch.At(c.x, -c.y);
                var ring = new List<Vector2>(); foreach (var k in corners) ring.Add(new Vector2(k.x, -k.y));
                Footprint(world, batch, root, ring, h, "public", name, "", false);
            }
            float L = maxU - minU, W = maxV - minV;
            // layout (metres from the outline's centre; fitted to this particular outline): four barracks side by side, a long hall, small utility buildings
            for (int i = 0; i < 4; i++) Build(-105f + i * 30f, 35f, 13f, 70f, 5.5f, "");
            Build(75f, -55f, 70f, 16f, 6.5f, "Дидбонгоҳи сарҳадӣ");
            Build(35f, 45f, 11f, 11f, 4f, "");
            Build(85f, 40f, 10f, 10f, 4f, "");
            Build(10f, -50f, 12f, 12f, 4f, "");
            // perimeter wall
            var arr = new float[(pts.Count + 1) * 2];
            for (int i = 0; i <= pts.Count; i++) { var q = pts[i % pts.Count]; arr[2 * i] = q.x; arr[2 * i + 1] = q.y; }
            var wall = new AreaData { kind = "wall", xz = arr };
            batch.At(arr[0], -arr[1]); MappedWall(world, batch, wall);
        }

        static void MappedWall(World world, Batch batch, AreaData a)
        {
            MeshBuilder mb = batch.For(Wall("wall"));
            const float h = 2.0f, thick = 0.3f;
            for (int i = 0; i + 3 < a.xz.Length; i += 2)
            {
                Vector3 p = YolSpace.ToUnity(a.xz[i], a.xz[i + 1], world.Heights.Sample(a.xz[i], a.xz[i + 1]));
                Vector3 q = YolSpace.ToUnity(a.xz[i + 2], a.xz[i + 3], world.Heights.Sample(a.xz[i + 2], a.xz[i + 3]));
                Vector3 d = q - p; d.y = 0;
                float len = d.magnitude;
                if (len < 0.05f) continue;
                Vector3 side = Vector3.Cross(Vector3.up, d / len) * (thick * 0.5f), up = Vector3.up * h, down = Vector3.down * 0.5f;
                Vector2 u0 = Vector2.zero, u1 = new Vector2(len / 3f, 0), u2 = new Vector2(len / 3f, h / 3f), u3 = new Vector2(0, h / 3f);
                mb.Quad(p + side + down, p + side + up, q + side + up, q + side + down, u0, u3, u2, u1);
                mb.Quad(q - side + down, q - side + up, p - side + up, p - side + down, u0, u3, u2, u1);
                mb.Quad(p - side + up, q - side + up, q + side + up, p + side + up, u0);
                mb.Quad(p - side + down, p - side + up, p + side + up, p + side + down, u0);
                mb.Quad(q + side + down, q + side + up, q - side + up, q - side + down, u0);
            }
        }
    }
}
