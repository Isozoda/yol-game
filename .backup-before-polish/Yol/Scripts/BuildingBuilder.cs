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
        sealed class Batch
        {
            public readonly Dictionary<Material, MeshBuilder> Parts = new Dictionary<Material, MeshBuilder>();
            public MeshBuilder For(Material m)
            {
                if (!Parts.TryGetValue(m, out MeshBuilder b)) Parts[m] = b = new MeshBuilder();
                return b;
            }
        }

        static Material _glass, _door, _roofRed, _roofGrey, _dome, _board;
        static Texture2D _plaster, _roofTex;

        static Material Wall(string kind)
        {
            if (_plaster == null) _plaster = ProcTextures.Plaster();
            switch (kind)
            {
                case "school": return Mats.Textured("plaster", _plaster, new Color(0.93f, 0.86f, 0.62f));
                case "mosque": return Mats.Textured("plaster", _plaster, new Color(0.96f, 0.95f, 0.90f));
                case "shop": return Mats.Textured("plaster", _plaster, new Color(0.70f, 0.82f, 0.88f));
                case "wall": return Mats.Textured("plaster", _plaster, new Color(0.74f, 0.63f, 0.50f));
                default: return Mats.Textured("plaster", _plaster, new Color(0.90f, 0.86f, 0.76f));
            }
        }

        public static void Build(World world, Transform parent)
        {
            if (_roofTex == null) _roofTex = ProcTextures.Roof();
            _glass = Mats.Lit(new Color(0.12f, 0.17f, 0.22f), 0.7f);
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
                Footprint(world, batch, root.transform, ring, b.height, b.kind, b.name);
            }
            for (int i = 0; i < map.places.Length; i++)
            {
                PlaceData p = map.places[i];
                Landmark.Size(p.kind, out float hw, out float hd, out float h);
                Quaternion rot = YolSpace.Rot(world.PlaceHeading[i]);
                Vector3 c = new Vector3(p.x, 0, -p.z);
                var ring = new List<Vector2>();
                foreach (Vector3 corner in new[] { new Vector3(-hw, 0, -hd), new Vector3(hw, 0, -hd), new Vector3(hw, 0, hd), new Vector3(-hw, 0, hd) })
                {
                    Vector3 w = c + rot * corner;
                    ring.Add(new Vector2(w.x, w.z));
                }
                Footprint(world, batch, root.transform, ring, h, p.kind, p.name);
            }
            foreach (AreaData a in map.areas)
                if (a.kind == "wall") MappedWall(world, batch, a);

            foreach (var kv in batch.Parts) kv.Value.ToObject(kv.Key.name, kv.Key, root.transform);
        }

        static float SignedArea(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += (p[j].x * p[i].y - p[i].x * p[j].y);
            return a * 0.5f;
        }

        // ring: Unity XZ coordinates.
        static void Footprint(World world, Batch batch, Transform root, List<Vector2> ring, float height, string kind, string name)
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

            MeshBuilder walls = batch.For(Wall(kind));
            MeshBuilder glass = batch.For(_glass);
            MeshBuilder doors = batch.For(_door);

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

                if (len < 3.2f || height < 2.6f) continue;
                int slots = Mathf.FloorToInt(len / 3.2f);
                int doorSlot = i == front ? slots / 2 : -1;
                Vector3 o3 = new Vector3(outward.x, 0, outward.y) * 0.04f, dir3 = new Vector3(dir.x, 0, dir.y);
                for (int s = 0; s < slots; s++)
                {
                    float t = (s + 0.5f) / slots * len;
                    Vector3 c = new Vector3(a.x, 0, a.y) + dir3 * t + o3;
                    bool door = s == doorSlot;
                    float w = door ? 1.0f : 1.1f, y0 = floor + (door ? 0f : 1.0f), y1 = floor + (door ? 2.05f : 2.15f);
                    Vector3 l = c + dir3 * (w * 0.5f), r = c - dir3 * (w * 0.5f);   // seen from outside: b side is left
                    (door ? doors : glass).Quad(new Vector3(l.x, y0, l.z), new Vector3(l.x, y1, l.z), new Vector3(r.x, y1, r.z), new Vector3(r.x, y0, r.z), Vector2.zero);
                }
            }

            Roof(batch.For(kind == "house" || kind == "shop" ? _roofRed : _roofGrey), ring, centroid, top, kind == "mosque" ? 0.5f : 1.3f);

            if (kind == "mosque") MosqueExtras(batch, ring, centroid, top, baseY);

            string label = Label(kind, name);
            if (label != null)
            {
                Vector2 a = ring[front], b = ring[(front + 1) % n], mid = (a + b) * 0.5f, d = (b - a).normalized;
                Vector2 outward = new Vector2(-d.y, d.x);
                float width = Mathf.Clamp((b - a).magnitude * 0.7f, 2.5f, 7f);
                Sign(batch, root, new Vector3(mid.x, top - 0.55f, mid.y) + new Vector3(outward.x, 0, outward.y) * 0.12f, new Vector3(outward.x, 0, outward.y), label, width);
            }
        }

        static string Label(string kind, string name)
        {
            string head = kind == "school" ? "МАКТАБ" : kind == "mosque" ? "МАСҶИД" : kind == "shop" ? "МАҒОЗА" : null;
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

        // barrier=wall ways from OpenStreetMap.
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
