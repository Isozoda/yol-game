using System.Collections.Generic;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Grass tufts, small stones and a few flowers around the camera. Decoration only (not surveyed):
    // their colour follows the satellite photo, and they keep off roads and buildings.
    public sealed class GrassField : MonoBehaviour
    {
        const float Cell = 14f, Radius = 58f;
        const int PerCell = 70, Shades = 16;

        World _world;
        Color[] _photo;
        const int PhotoSize = 256;
        Material _material;
        Camera _camera;
        readonly Dictionary<Vector2Int, GameObject> _cells = new Dictionary<Vector2Int, GameObject>();
        readonly List<Vector2Int> _stale = new List<Vector2Int>();
        // Places the herds have grazed bare (1.4 m squares, map coordinates); the tufts there are not drawn.
        readonly HashSet<Vector2Int> _grazed = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> _dirty = new HashSet<Vector2Int>();
        float _grazeTimer; const float Bite = 1.4f;
        static Vector2Int Square(float x, float z) => new Vector2Int(Mathf.FloorToInt(x / Bite), Mathf.FloorToInt(z / Bite));

        void Graze()
        {
            foreach (Herd h in _world.Herds)
                foreach (Animal a in h.Animals)
                {
                    if (a.Phase != 2 || a.M.Moving || !a.Visible) continue;
                    var p = a.M.Pos;
                    Vector2Int c = Square(p.X, p.Y);
                    bool any = false;
                    for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                        if (_grazed.Add(new Vector2Int(c.x + dx, c.y + dz))) any = true;
                    if (any && _grazed.Count < 60000) _dirty.Add(new Vector2Int(Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(-p.Y / Cell)));
                }
        }

        public static void Create(World world, Texture ground, Transform parent)
        {
            var go = new GameObject("Grass");
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<GrassField>();
            g._world = world;
            g._photo = ReadSmall(ground);
            g._material = Mats.Textured("grass", Swatches(), Color.white, 0f);
        }

        // 0-7 grass from dry straw to green, 8-11 stones, 12-15 flowers.
        static Texture2D Swatches()
        {
            var t = new Texture2D(Shades, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            for (int i = 0; i < 8; i++) t.SetPixel(i, 0, Color.Lerp(new Color(0.55f, 0.46f, 0.26f), new Color(0.27f, 0.41f, 0.13f), i / 7f));
            for (int i = 0; i < 4; i++) t.SetPixel(8 + i, 0, Color.Lerp(new Color(0.45f, 0.40f, 0.34f), new Color(0.70f, 0.66f, 0.58f), i / 3f));
            t.SetPixel(12, 0, new Color(0.86f, 0.16f, 0.10f)); t.SetPixel(13, 0, new Color(0.95f, 0.78f, 0.15f));
            t.SetPixel(14, 0, new Color(0.93f, 0.92f, 0.86f)); t.SetPixel(15, 0, new Color(0.55f, 0.40f, 0.75f));
            t.Apply(false, true);
            return t;
        }

        static Color[] ReadSmall(Texture source)
        {
            var rt = RenderTexture.GetTemporary(PhotoSize, PhotoSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(PhotoSize, PhotoSize, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, PhotoSize, PhotoSize), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color[] px = t.GetPixels();
            Destroy(t);
            return px;
        }

        void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || _world == null) return;
            _grazeTimer -= Time.deltaTime;
            if (_grazeTimer <= 0) { _grazeTimer = 1.5f; Graze(); }
            if (_dirty.Count > 0)                                        // a cell whose grass was eaten: rebuild one per frame
            {
                Vector2Int d = default; foreach (var k in _dirty) { d = k; break; }
                _dirty.Remove(d);
                if (_cells.TryGetValue(d, out GameObject oldCell))
                {
                    var flt = oldCell.GetComponent<MeshFilter>(); if (flt != null) Destroy(flt.sharedMesh);
                    Destroy(oldCell); _cells[d] = BuildCell(d);
                }
            }
            Vector3 p = _camera.transform.position;
            Vector3 f = _camera.transform.forward; f.y = 0;
            p += f.normalized * (Radius * 0.55f);                    // more grass where the player is looking
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell), r = Mathf.CeilToInt(Radius / Cell);

            _stale.Clear();
            foreach (Vector2Int k in _cells.Keys)
                if (Mathf.Abs(k.x - cx) > r + 1 || Mathf.Abs(k.y - cz) > r + 1) _stale.Add(k);
            foreach (Vector2Int k in _stale)
            {
                GameObject old = _cells[k];
                var filter = old.GetComponent<MeshFilter>();
                if (filter != null) Destroy(filter.sharedMesh);
                Destroy(old);
                _cells.Remove(k);
            }

            int budget = _cells.Count == 0 ? 100 : 3;                // all at once on the first frame, then a few per frame
            for (int dz = -r; dz <= r && budget > 0; dz++)
                for (int dx = -r; dx <= r && budget > 0; dx++)
                {
                    var k = new Vector2Int(cx + dx, cz + dz);
                    if (dx * dx + dz * dz > r * r || _cells.ContainsKey(k)) continue;
                    _cells[k] = BuildCell(k);
                    budget--;
                }
        }

        bool Blocked(float x, float z)
        {
            RoadHit h = _world.Roads.Nearest(x, z, 12f);
            if (h.Found && h.Distance < _world.Roads.Roads[h.Road].Width * 0.5f + 0.7f) return true;
            return _world.Static.Overlaps(new System.Numerics.Vector2(x, z), 0.35f);
        }

        GameObject BuildCell(Vector2Int k)
        {
            var mb = new MeshBuilder();
            var rng = new Rng(Rng.Hash(k.x, k.y, 5));
            float half = _world.Heights.Half;
            for (int i = 0; i < PerCell; i++)
            {
                float ux = (k.x + rng.Next01()) * Cell, uz = (k.y + rng.Next01()) * Cell;
                float x = ux, z = -uz;                                   // map +Z points south
                if (Mathf.Abs(x) >= half || Mathf.Abs(z) >= half || Blocked(x, z)) continue;
                bool bare = _grazed.Contains(Square(x, z));
                Color ground = _photo[Mathf.Clamp((int)((1f - (z + half) / (2 * half)) * PhotoSize), 0, PhotoSize - 1) * PhotoSize
                                      + Mathf.Clamp((int)((x + half) / (2 * half) * PhotoSize), 0, PhotoSize - 1)];
                float green = Mathf.Clamp01((ground.g - ground.r * 0.82f) * 7f);
                var at = new Vector3(ux, _world.Heights.Sample(x, z) - YolSpace.BaseH - 0.02f, uz);
                float roll = rng.Next01();
                if (roll < 0.08f)
                {
                    float s = rng.Range(0.07f, 0.24f);
                    mb.Blob(at + Vector3.up * (s * 0.2f), new Vector3(s, s * 0.6f, s * 0.8f), 5, 3, Uv(8 + rng.Int(4)), rng.NextUInt(), 0.3f);
                    continue;
                }
                if (bare) continue;                                      // eaten by the herd
                if (roll > 0.55f + green * 0.45f) continue;              // dry ground grows less
                int shade = Mathf.Clamp(Mathf.RoundToInt(green * 5f) + rng.Int(3), 0, 7);
                float height = rng.Range(0.14f, 0.34f) * (1f + green * 0.5f);
                Tuft(mb, at, height, Uv(shade), rng);
                if (rng.Next01() < 0.025f + green * 0.05f)
                    mb.Blob(at + Vector3.up * (height * 1.05f), Vector3.one * 0.045f, 4, 2, Uv(12 + rng.Int(4)), 1u, 0f);
            }
            var go = mb.ToObject("grass", _material, transform, false);
            go.isStatic = false;
            return go;
        }

        static Vector2 Uv(int shade) => new Vector2((shade + 0.5f) / Shades, 0.5f);

        // A few thin triangular blades, visible from both sides and lit like the ground under them.
        static void Tuft(MeshBuilder mb, Vector3 at, float height, Vector2 uv, Rng rng)
        {
            for (int b = 0; b < 6; b++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f);
                var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var lean = new Vector3(-side.z, 0, side.x);
                Vector3 root = at + lean * rng.Range(-0.12f, 0.12f) + side * rng.Range(-0.1f, 0.1f);
                Vector3 tip = root + Vector3.up * (height * rng.Range(0.7f, 1.15f)) + lean * rng.Range(-0.12f, 0.12f);
                int i = mb.Add(root - side * 0.022f, Vector3.up, uv);
                mb.Add(tip, Vector3.up, uv);
                mb.Add(root + side * 0.022f, Vector3.up, uv);
                mb.Tri(i, i + 1, i + 2); mb.Tri(i, i + 2, i + 1);
            }
        }
    }
}
