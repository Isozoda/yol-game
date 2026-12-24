using UnityEngine;
using UnityEngine.Rendering;
using Yol.Core;

namespace Yol.Game
{
    // Built-in-code scenery for the walled places: the showroom courtyard and the parking yards.
    public static class Stage
    {
        static Material _asphalt, _signA, _signB, _glassLit, _concrete, _white, _hazardY, _hazardK, _paving, _mosaic, _stone, _panel, _brick, _iron, _roof, _lamp, _warm, _pot, _trim;

        static void Materials()
        {
            if (_paving != null) return;
            _asphalt = Mats.Textured("yardAsphalt", Stones(256, 1, 1, 0.20f, 0.05f, 11), new Color(0.85f, 0.85f, 0.88f), 0.12f);
            _signA = Mats.Unlit(new Color(0.85f, 0.15f, 0.12f)); _signB = Mats.Unlit(new Color(0.12f, 0.45f, 0.85f));
            _glassLit = Mats.Unlit(new Color(1f, 0.86f, 0.55f));
            _concrete = Mats.Textured("yardConcrete", Stones(256, 2, 2, 0.40f, 0.035f, 9), new Color(0.78f, 0.78f, 0.80f), 0.18f);
            _white = Mats.Lit(new Color(0.9f, 0.9f, 0.88f), 0.25f);
            _hazardY = Mats.Lit(new Color(0.95f, 0.72f, 0.05f), 0.2f); _hazardK = Mats.Lit(new Color(0.04f, 0.04f, 0.045f), 0.2f);
            _paving = Mats.Textured("yardPaving", Stones(256, 4, 4, 0.66f, 0.10f, 1), new Color(0.82f, 0.80f, 0.76f), 0.12f);
            _mosaic = Mats.Textured("yardMosaic", Stones(256, 8, 8, 0.55f, 0.22f, 2), new Color(0.80f, 0.68f, 0.58f), 0.10f);
            _stone = Mats.Textured("yardStone", Stones(256, 3, 5, 0.68f, 0.12f, 3), new Color(0.84f, 0.80f, 0.72f), 0.05f);
            _panel = Mats.Textured("yardPanel", Stones(128, 4, 8, 0.90f, 0.04f, 4), new Color(1f, 0.98f, 0.93f), 0.05f);
            _brick = Mats.Textured("yardBrick", Stones(256, 5, 10, 0.50f, 0.18f, 5), new Color(0.78f, 0.42f, 0.30f), 0.05f);
            _iron = Mats.Lit(new Color(0.025f, 0.025f, 0.03f), 0.45f, 0.5f);
            _roof = Mats.Textured("yardRoof", ProcTextures.Roof(), new Color(0.22f, 0.27f, 0.32f), 0.3f);
            _lamp = Mats.Unlit(new Color(1f, 0.93f, 0.70f));
            _warm = Mats.Unlit(new Color(1f, 0.82f, 0.45f));
            _pot = Mats.Lit(new Color(0.36f, 0.18f, 0.11f), 0.15f);
            _trim = Mats.Lit(new Color(0.55f, 0.50f, 0.44f), 0.1f);
        }

        // Rows of blocks with mortar between them, every other row shifted.
        static Texture2D Stones(int size, int across, int rows, float level, float vary, int seed)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color32[size * size];
            var rng = new System.Random(seed);
            var tone = new float[rows, across];
            for (int r = 0; r < rows; r++) for (int c = 0; c < across; c++) tone[r, c] = level + ((float)rng.NextDouble() - 0.5f) * vary * 2f;
            float bw = size / (float)across, bh = size / (float)rows;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int r = Mathf.Min(rows - 1, (int)(y / bh));
                    float sx = (x + ((r & 1) == 1 ? bw * 0.5f : 0f)) % size;
                    int c = Mathf.Min(across - 1, (int)(sx / bw));
                    float ex = Mathf.Min(sx - c * bw, (c + 1) * bw - sx), ey = Mathf.Min(y - r * bh, (r + 1) * bh - y);
                    float g = Mathf.Min(ex, ey) < size / 128f ? level * 0.45f : tone[r, c] + (Mathf.PerlinNoise(x * 0.11f, y * 0.11f) - 0.5f) * 0.10f;
                    byte b = (byte)(Mathf.Clamp01(g) * 255);
                    px[y * size + x] = new Color32(b, b, b, 255);
                }
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        // A flat floor, cut into pieces so that each piece gets its own lamps.
        static void Floor(Transform parent, Vector3 centre, float halfX, float halfZ, float metresPerTexture, Material mat)
        {
            const float piece = 7f;
            int nx = Mathf.CeilToInt(halfX * 2 / piece), nz = Mathf.CeilToInt(halfZ * 2 / piece);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x0 = -halfX + i * halfX * 2 / nx, x1 = -halfX + (i + 1) * halfX * 2 / nx;
                    float z0 = -halfZ + j * halfZ * 2 / nz, z1 = -halfZ + (j + 1) * halfZ * 2 / nz;
                    var mb = new MeshBuilder();
                    Vector2 U(float x, float z) => new Vector2(x, z) / metresPerTexture;
                    mb.Quad(centre + new Vector3(x0, 0, z0), centre + new Vector3(x0, 0, z1), centre + new Vector3(x1, 0, z1), centre + new Vector3(x1, 0, z0),
                        U(x0, z0), U(x0, z1), U(x1, z1), U(x1, z0));
                    mb.ToObject("Floor", mat, parent, false);
                }
        }

        static void Disc(Transform parent, Vector3 centre, float radius, Material mat)
        {
            var mb = new MeshBuilder();
            const int n = 40;
            int mid = mb.Add(centre, Vector3.up, Vector2.zero);
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
                mb.Add(centre + d, Vector3.up, new Vector2(d.x, d.z) / 2.2f);
            }
            for (int i = 0; i < n; i++) mb.Tri(mid, mid + i + 2, mid + i + 1);
            mb.ToObject("Disc", mat, parent, false);
        }

        // A wall from a to b (on the floor), its textured face turned towards 'inward'.
        static void Wall(Transform parent, Vector3 a, Vector3 b, float height, Vector3 inward, Material mat)
        {
            float len = Vector3.Distance(a, b);
            var mb = new MeshBuilder();
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 6f));
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)n), q = Vector3.Lerp(a, b, (i + 1) / (float)n);
                float u0 = len * i / n / 2.4f, u1 = len * (i + 1) / n / 2.4f, v = height / 2.4f;
                Vector3 up = Vector3.up * height;
                if (Vector3.Dot(Vector3.Cross(up, q - p), inward) >= 0)
                    mb.Quad(p, p + up, q + up, q, new Vector2(u0, 0), new Vector2(u0, v), new Vector2(u1, v), new Vector2(u1, 0));
                else
                    mb.Quad(q, q + up, p + up, p, new Vector2(u1, 0), new Vector2(u1, v), new Vector2(u0, v), new Vector2(u0, 0));
            }
            mb.ToObject("Wall", mat, parent, true);
            var cap = new MeshBuilder();
            Quaternion along = Quaternion.LookRotation((b - a).normalized);
            Vector3 centre = (a + b) * 0.5f - inward.normalized * 0.12f;
            cap.Box(centre + Vector3.up * (height + 0.09f), new Vector3(0.55f, 0.18f, len), along, Vector2.zero);
            cap.Box(centre + Vector3.up * 0.22f, new Vector3(0.40f, 0.44f, len), along, Vector2.zero);
            cap.ToObject("Cap", _trim, parent, true);
        }

        static void Lamp(Transform parent, Vector3 at, bool light)
        {
            var frame = new MeshBuilder();
            frame.Box(at + Vector3.up * 0.30f, new Vector3(0.34f, 0.07f, 0.34f), Quaternion.identity, Vector2.zero);
            frame.Box(at - Vector3.up * 0.24f, new Vector3(0.22f, 0.07f, 0.22f), Quaternion.identity, Vector2.zero);
            frame.ToObject("LampFrame", _iron, parent, false);
            var glass = new MeshBuilder();
            glass.Box(at, new Vector3(0.24f, 0.44f, 0.24f), Quaternion.identity, Vector2.zero);
            glass.ToObject("LampGlass", _lamp, parent, false);
            if (!light) return;
            var l = new GameObject("LampLight").AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.position = at;
            l.type = LightType.Point; l.range = 9f; l.intensity = 9f; l.color = new Color(1f, 0.82f, 0.55f); l.shadows = LightShadows.None;
        }

        static void Plant(Transform parent, Vector3 at, float size, uint seed)
        {
            var pot = new MeshBuilder();
            pot.Tube(at, Quaternion.identity, 0.28f * size, 0.40f * size, 0.55f * size, 12, Vector2.zero);
            pot.ToObject("Pot", _pot, parent, true);
            var leaf = new MeshBuilder();
            for (int i = 0; i < 4; i++)
            {
                uint s = seed * 31u + (uint)i;
                Vector3 o = new Vector3(((s * 13u) % 7u) - 3f, i * 1.3f, ((s * 29u) % 7u) - 3f) * 0.07f * size;
                leaf.Blob(at + o + Vector3.up * 0.75f * size, Vector3.one * 0.30f * size, 9, 6, ProcTextures.PaletteUv(4 + i % 4), s, 0.45f);
            }
            leaf.ToObject("Leaves", Mats.Palette(), parent, true);
        }

        // Iron gate with an arched top, standing just in front of a wall that faces -Z.
        static void Gate(Transform parent, Vector3 foot, float width, float height)
        {
            var frame = new MeshBuilder();
            float hw = width * 0.5f;
            frame.Box(foot + new Vector3(0, height * 0.5f, 0.06f), new Vector3(width, height, 0.05f), Quaternion.identity, Vector2.zero);
            for (float x = -hw + 0.12f; x < hw; x += 0.24f)
            {
                float top = height + 0.7f * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (hw * hw)));
                frame.Box(foot + new Vector3(x, top * 0.5f, 0), new Vector3(0.05f, top, 0.05f), Quaternion.identity, Vector2.zero);
            }
            foreach (float y in new[] { 0.3f, height * 0.55f, height })
                frame.Box(foot + new Vector3(0, y, -0.01f), new Vector3(width, 0.09f, 0.07f), Quaternion.identity, Vector2.zero);
            for (float x = -hw * 0.75f; x <= hw * 0.76f; x += hw * 0.5f)
                CarParts.Torus(frame, foot + new Vector3(x, height * 0.76f, -0.04f), 0.26f, 0.028f, 20, 6);
            frame.ToObject("Gate", _iron, parent, true);
            var posts = new MeshBuilder();
            foreach (float s in new[] { -1f, 1f }) posts.Box(foot + new Vector3(s * (hw + 0.35f), (height + 1f) * 0.5f, 0), new Vector3(0.6f, height + 1f, 0.6f), Quaternion.identity, Vector2.zero);
            posts.ToObject("Posts", _trim, parent, true);
        }

        static void Roof(Transform parent, Vector3 centre, float width)
        {
            var mb = new MeshBuilder();
            float hw = width * 0.5f;
            mb.Quad(centre + new Vector3(-hw, 0, -0.4f), centre + new Vector3(-hw + 0.8f, 1.7f, 2.2f), centre + new Vector3(hw - 0.8f, 1.7f, 2.2f), centre + new Vector3(hw, 0, -0.4f),
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(width / 4f, 1), new Vector2(width / 4f, 0));
            mb.ToObject("Roof", _roof, parent, true);
        }

        // The garage courtyard the chosen car stands in. 'floor' is the middle of the car's spot.
        public static GameObject Showroom(Transform parent, Vector3 floor)
        {
            Materials();
            var root = new GameObject("Showroom");
            root.transform.SetParent(parent, false);
            Transform t = root.transform;
            Floor(t, floor, 16f, 14f, 2.4f, _paving);
            Disc(t, floor + Vector3.up * 0.006f, 3.9f, _mosaic);
            Disc(t, floor + new Vector3(-4.6f, 0.004f, -2.6f), 2.7f, _mosaic);
            Disc(t, floor + new Vector3(0.6f, 0.008f, 0), 1.6f, _paving);

            float back = 6.5f;
            Wall(t, floor + new Vector3(-13f, 0, back), floor + new Vector3(13f, 0, back), 4.0f, Vector3.back, _stone);
            Wall(t, floor + new Vector3(10.5f, 0, -12f), floor + new Vector3(10.5f, 0, back), 4.0f, Vector3.left, _stone);
            Wall(t, floor + new Vector3(-10.5f, 0, -12f), floor + new Vector3(-10.5f, 0, back), 4.0f, Vector3.right, _stone);
            Gate(t, floor + new Vector3(0.4f, 0, back - 0.2f), 3.4f, 3.5f);
            var posts = new MeshBuilder(); var panels = new MeshBuilder();
            foreach (float x in new[] { -9.6f, -6.4f, -2.4f, 3.2f, 7.0f, 10.2f })
                posts.Box(floor + new Vector3(x, 2.15f, back - 0.12f), new Vector3(0.5f, 4.3f, 0.24f), Quaternion.identity, Vector2.zero);
            posts.ToObject("Pillars", _stone, t, true);
            foreach (float x in new[] { -8.0f, -4.4f, 5.1f, 8.6f })
            {
                Wall(t, floor + new Vector3(x - 1.05f, 1.15f, back - 0.04f), floor + new Vector3(x + 1.05f, 1.15f, back - 0.04f), 1.6f, Vector3.back, _panel);
                Lamp(t, floor + new Vector3(x, 3.35f, back - 0.3f), x > -6f && x < 6f);
            }
            Lamp(t, floor + new Vector3(-2.4f, 3.2f, back - 0.45f), true);
            float[] px = { -9.0f, -7.3f, -3.4f, -2.5f, 3.7f, 4.6f, 5.6f, 6.5f, 7.6f, 8.8f };
            for (int i = 0; i < px.Length; i++) Plant(t, floor + new Vector3(px[i], 0, back - 0.8f - (i % 3) * 0.22f), 0.9f + (i % 4) * 0.12f, (uint)(i + 3));
            Roof(t, floor + new Vector3(-6.8f, 4.3f, back), 8.5f);
            Roof(t, floor + new Vector3(7.4f, 4.5f, back), 9.5f);

            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.transform.SetParent(t, false); key.transform.position = floor + new Vector3(-3.5f, 4.5f, -4f);
            key.type = LightType.Point; key.range = 14f; key.intensity = 16f; key.color = new Color(1f, 0.95f, 0.88f); key.shadows = LightShadows.None;
            return root;
        }

        // Walls, paving, buses and lamps of one parking yard.
        public static void Yard(Transform parent, ParkingLevel l, float floorY)
        {
            Materials();
            Vector3 c = YolSpace.ToUnity(l.YardCenter, floorY);
            float hx = l.YardHalf.X, hz = l.YardHalf.Y;
            bool street = l.Number % 4 == 1;      // a village street: asphalt, zebra crossing, pavement and lit shop fronts
            bool garage = !street && l.Number % 2 == 0;      // every other yard is a car-park deck: concrete, painted bays, hazard-striped walls
            Floor(parent, c, hx, hz, street ? 5f : garage ? 4f : 2.4f, street ? _asphalt : garage ? _concrete : _paving);
            if (street) StreetMarks(parent, c, hx, hz);
            if (garage) GarageMarks(parent, c, hx, hz);
            var around = new MeshBuilder();       // dark ground past the walls
            const float far = 160f;
            Vector3 low = c - Vector3.up * 0.06f;
            around.Quad(low + new Vector3(-far, 0, -far), low + new Vector3(-far, 0, far), low + new Vector3(far, 0, far), low + new Vector3(far, 0, -far), Vector2.zero);
            around.ToObject("Around", Mats.Lit(new Color(0.07f, 0.075f, 0.08f)), parent, false);
            Material wall = l.Number % 3 == 0 ? _brick : _stone;
            Vector3 sw = c + new Vector3(-hx, 0, -hz), se = c + new Vector3(hx, 0, -hz), nw = c + new Vector3(-hx, 0, hz), ne = c + new Vector3(hx, 0, hz);
            Wall(parent, nw, ne, 3.6f, Vector3.back, wall);
            Wall(parent, sw, se, 2.2f, Vector3.forward, wall);      // the near wall is low so it never hides the car
            Wall(parent, sw, nw, 3.6f, Vector3.right, _brick);
            Wall(parent, se, ne, 3.6f, Vector3.left, _stone);

            // Garage doors and lamps round the walls.
            var doors = new MeshBuilder(); var frames = new MeshBuilder();
            for (float x = -hx + 4f; x < hx - 3f && !street; x += 7f)
            {
                frames.Box(c + new Vector3(x, 1.45f, hz - 0.03f), new Vector3(3.5f, 2.9f, 0.05f), Quaternion.identity, Vector2.zero);
                doors.Box(c + new Vector3(x, 1.35f, hz - 0.07f), new Vector3(3.1f, 2.7f, 0.05f), Quaternion.identity, Vector2.zero);
                Lamp(parent, c + new Vector3(x + 2.4f, 3.0f, hz - 0.25f), true);
            }
            frames.ToObject("Frames", _trim, parent, false);
            doors.ToObject("Doors", _roof, parent, false);
            for (float z = -hz + 5f; z < hz - 3f; z += 9f)
            {
                Lamp(parent, c + new Vector3(-hx + 0.25f, 3.0f, z), true);
                Lamp(parent, c + new Vector3(hx - 0.25f, 3.0f, z), true);
            }
            Roof(parent, c + new Vector3(0, 3.7f, hz), hx * 1.6f);
            uint seed = (uint)l.Number * 7u;
            foreach (float x in new[] { -hx + 0.9f, hx - 0.9f })
                foreach (float z in new[] { -hz + 0.9f, hz - 0.9f }) Plant(parent, c + new Vector3(x, 0, z), 1.1f, ++seed);

            foreach (Block b in l.Buses) Bus(parent, YolSpace.ToUnity(b.Pos, floorY), b);
        }

        // Zebra crossing, centre dashes, a pavement strip and shop fronts along the far wall.
        static void StreetMarks(Transform parent, Vector3 c, float hx, float hz)
        {
            var paint = new MeshBuilder(); float y = 0.012f;
            float zx = -hx * 0.45f;                                   // zebra: bars across the yard's long axis
            for (float z = -hz + 1.2f; z < hz - 6.5f; z += 0.9f)
                paint.Quad(c + new Vector3(zx - 1.6f, y, z), c + new Vector3(zx - 1.6f, y, z + 0.5f), c + new Vector3(zx + 1.6f, y, z + 0.5f), c + new Vector3(zx + 1.6f, y, z), Vector2.zero);
            for (float x = -hx + 1f; x < hx - 1f; x += 3.2f)            // dashed line down the middle of the lane
                paint.Quad(c + new Vector3(x, y, -0.07f), c + new Vector3(x, y, 0.07f), c + new Vector3(x + 1.6f, y, 0.07f), c + new Vector3(x + 1.6f, y, -0.07f), Vector2.zero);
            paint.ToObject("StreetPaint", _white, parent, false);
            var walk = new MeshBuilder();
            walk.Quad(c + new Vector3(-hx, 0.012f, hz - 2.2f), c + new Vector3(-hx, 0.012f, hz), c + new Vector3(hx, 0.012f, hz), c + new Vector3(hx, 0.012f, hz - 2.2f), Vector2.zero);
            walk.ToObject("Pavement", _trim, parent, false);
            var kerb = new MeshBuilder();
            kerb.Box(c + new Vector3(0, 0.02f, hz - 2.25f), new Vector3(hx * 2f, 0.04f, 0.12f), Quaternion.identity, Vector2.zero);
            kerb.ToObject("Kerb", _white, parent, false);
            var win = new MeshBuilder(); var sa = new MeshBuilder(); var sb = new MeshBuilder();
            int k = 0;
            for (float x = -hx + 3.2f; x < hx - 2.5f; x += 6.4f, k++)
            {
                win.Box(c + new Vector3(x, 1.35f, hz - 0.08f), new Vector3(3.6f, 1.7f, 0.04f), Quaternion.identity, Vector2.zero);
                ((k & 1) == 0 ? sa : sb).Box(c + new Vector3(x, 2.55f, hz - 0.08f), new Vector3(3.6f, 0.5f, 0.05f), Quaternion.identity, Vector2.zero);
                Lamp(parent, c + new Vector3(x + 2.8f, 3.0f, hz - 0.25f), true);
            }
            win.ToObject("ShopWindows", _glassLit, parent, false);
            sa.ToObject("SignsA", _signA, parent, false); sb.ToObject("SignsB", _signB, parent, false);
        }

        // Painted bay lines along the far wall and a yellow-black band at the foot of every wall.
        static void GarageMarks(Transform parent, Vector3 c, float hx, float hz)
        {
            var lines = new MeshBuilder();
            float y = 0.012f;
            for (float x = -hx + 2f; x <= hx - 1.9f; x += 2.9f)
            {
                lines.Quad(c + new Vector3(x - 0.06f, y, hz - 5.6f), c + new Vector3(x - 0.06f, y, hz - 0.3f), c + new Vector3(x + 0.06f, y, hz - 0.3f), c + new Vector3(x + 0.06f, y, hz - 5.6f), Vector2.zero);
            }
            lines.Quad(c + new Vector3(-hx + 2f, y, hz - 5.66f), c + new Vector3(-hx + 2f, y, hz - 5.54f), c + new Vector3(hx - 1.9f, y, hz - 5.54f), c + new Vector3(hx - 1.9f, y, hz - 5.66f), Vector2.zero);
            lines.ToObject("BayLines", _white, parent, false);
            var yel = new MeshBuilder(); var blk = new MeshBuilder();
            void Band(Vector3 a, Vector3 b, Vector3 inward)
            {
                float len = Vector3.Distance(a, b); int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.55f));
                Vector3 d = (b - a) / n;
                for (int i = 0; i < n; i++)
                    ((i & 1) == 0 ? yel : blk).Box(a + d * (i + 0.5f) + inward * 0.03f + Vector3.up * 0.45f, new Vector3(Mathf.Abs(d.x) + Mathf.Abs(inward.x) * 0.06f + 0.003f, 0.9f, Mathf.Abs(d.z) + Mathf.Abs(inward.z) * 0.06f + 0.003f), Quaternion.identity, Vector2.zero);
            }
            Band(c + new Vector3(-hx, 0, hz), c + new Vector3(hx, 0, hz), Vector3.back);
            Band(c + new Vector3(-hx, 0, -hz), c + new Vector3(hx, 0, -hz), Vector3.forward);
            Band(c + new Vector3(-hx, 0, -hz), c + new Vector3(-hx, 0, hz), Vector3.right);
            Band(c + new Vector3(hx, 0, -hz), c + new Vector3(hx, 0, hz), Vector3.left);
            yel.ToObject("HazardY", _hazardY, parent, false);
            blk.ToObject("HazardK", _hazardK, parent, false);
        }

        static void Bus(Transform parent, Vector3 at, Block b)
        {
            var body = new MeshBuilder(); var glass = new MeshBuilder(); var tyre = new MeshBuilder(); var lamp = new MeshBuilder();
            float w = b.HalfW * 2f - 0.1f, len = b.HalfL * 2f - 0.2f;
            body.Box(at + new Vector3(0, 1.05f, 0), new Vector3(w, 1.3f, len), Quaternion.identity, Vector2.zero);
            body.Box(at + new Vector3(0, 2.72f, 0), new Vector3(w, 0.35f, len), Quaternion.identity, Vector2.zero);
            glass.Box(at + new Vector3(0, 2.12f, 0), new Vector3(w - 0.06f, 0.85f, len - 0.06f), Quaternion.identity, Vector2.zero);
            for (float z = -len * 0.5f + 0.1f; z <= len * 0.5f; z += (len - 0.2f) / 5f)
                body.Box(at + new Vector3(0, 2.12f, z), new Vector3(w, 0.85f, 0.14f), Quaternion.identity, Vector2.zero);
            foreach (float z in new[] { -len * 0.32f, len * 0.32f })
                foreach (float x in new[] { -1f, 1f })
                    tyre.Tube(at + new Vector3(x * (w * 0.5f - 0.2f), 0.48f, z), Quaternion.Euler(0, 0, x * -90f), 0.48f, 0.48f, 0.24f, 16, Vector2.zero);
            foreach (float x in new[] { -0.7f, 0.7f }) lamp.Box(at + new Vector3(x, 0.8f, -len * 0.5f - 0.02f), new Vector3(0.3f, 0.16f, 0.03f), Quaternion.identity, Vector2.zero);
            body.ToObject("BusBody", CarParts.Paint(new Color(0.86f, 0.87f, 0.88f)), parent, true);
            glass.ToObject("BusGlass", CarParts.Black, parent, true);
            tyre.ToObject("BusTyres", CarParts.Black, parent, true);
            lamp.ToObject("BusLamps", _warm, parent, false);
        }
    }
}
