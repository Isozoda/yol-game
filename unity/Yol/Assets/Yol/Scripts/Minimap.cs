using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // North-up minimap: satellite photo + drawn roads, centred on the player.
    public sealed class Minimap : MonoBehaviour
    {
        public World World;
        public BigMap Big;
        public float Range = 320f;            // metres from the centre to the edge
        RawImage _photo, _overlay;
        RectTransform _arrow;
        float _sizePx;
        readonly List<(RectTransform rt, System.Func<System.Numerics.Vector2> pos)> _markers = new List<(RectTransform, System.Func<System.Numerics.Vector2>)>();

        public static Minimap Create(RectTransform parent, World world, Texture ground, float sizePx)
        {
            var frame = Hud.Panel(parent, "Minimap", new Color(0, 0, 0, 0.55f));
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(1, 1);
            frame.anchoredPosition = new Vector2(-24, -24);
            frame.sizeDelta = new Vector2(sizePx + 8, sizePx + 8);
            var clip = new GameObject("Clip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            clip.SetParent(frame, false);
            clip.anchorMin = clip.anchorMax = clip.pivot = new Vector2(0.5f, 0.5f);
            clip.sizeDelta = new Vector2(sizePx, sizePx);

            var m = frame.gameObject.AddComponent<Minimap>();
            m.World = world; m._sizePx = sizePx;
            m._photo = Raw(clip, "Photo", ground, Color.white);
            m._overlay = Raw(clip, "Roads", RoadTexture(world), Color.white);

            foreach (PlaceData p in world.Map.places)
            {
                PlaceData pp = p;
                Color col = PlaceColor(p.kind);
                m._markers.Add((Dot(clip, col, 13), () => new System.Numerics.Vector2(pp.x, pp.z)));
            }
            foreach (ParkingLevel lv in world.Levels) if (lv.Location == 1)
            {
                ParkingLevel ll = lv;
                m._markers.Add((Dot(clip, new Color(1f, 0.85f, 0.05f), 15), () => ll.Center));
            }
            if (world.Dealer.Found) { var dp = world.Dealer.Pos; m._markers.Add((Dot(clip, new Color(0.2f, 0.85f, 1f), 17), () => dp)); }
            for (int mi = 0; mi < World.MaxMarks; mi++)
            {
                int idx = mi;
                m._markers.Add((Dot(clip, new Color(0.95f, 0.3f, 0.9f), 14), () => idx < world.Marks.Count ? world.Marks[idx] : new System.Numerics.Vector2(1e6f, 1e6f)));
            }
            if (world.HasTaxiStop)
            {
                m._markers.Add((Dot(clip, new Color(1f, 0.55f, 0.1f), 15), () => world.TaxiStop));
                m._markers.Add((Dot(clip, new Color(0.3f, 1f, 0.4f), 17), () => world.Taxi == TaxiState.Riding ? world.TaxiTarget.Point : world.TaxiStop));
            }
            foreach (CarSim c in world.Cars)
            {
                CarSim cc = c;
                m._markers.Add((Dot(clip, new Color(1f, 0.9f, 0.2f), 9), () => cc.Pos));
            }
            // Player arrow.
            var arrow = new GameObject("Player", typeof(Image)).GetComponent<Image>();
            arrow.transform.SetParent(clip, false);
            arrow.sprite = ArrowSprite(); arrow.color = Color.white; arrow.raycastTarget = false;
            m._arrow = (RectTransform)arrow.transform;
            m._arrow.sizeDelta = new Vector2(26, 26);

            Text north = Hud.Label(frame, "Ш", 22, TextAnchor.UpperCenter, Color.white);   // Шимол = north
            north.rectTransform.anchorMin = new Vector2(0, 1); north.rectTransform.anchorMax = new Vector2(1, 1);
            north.rectTransform.pivot = new Vector2(0.5f, 1); north.rectTransform.anchoredPosition = new Vector2(0, -6); north.rectTransform.sizeDelta = new Vector2(0, 28);
            // Tap the small map to open the big one with the names.
            frame.GetComponent<Image>().raycastTarget = true;
            m.Big = BigMap.Create(parent, world, ground, m._overlay.texture);
            var open = frame.gameObject.AddComponent<Button>();
            open.transition = Selectable.Transition.None;
            open.onClick.AddListener(m.Big.Toggle);
            return m;
        }

        public static Color PlaceColor(string kind) =>
            kind == "school" ? new Color(0.25f, 0.5f, 1f) : kind == "mosque" ? new Color(0.1f, 0.85f, 0.55f) : kind == "house" ? new Color(1f, 0.3f, 0.7f) :
            kind == "hospital" ? new Color(1f, 0.15f, 0.15f) : kind == "stadium" ? new Color(0.55f, 1f, 0.35f) : kind == "sign" ? Color.white : new Color(1f, 0.6f, 0.1f);

        static RawImage Raw(RectTransform parent, string name, Texture tex, Color c)
        {
            var r = new GameObject(name, typeof(RawImage)).GetComponent<RawImage>();
            r.transform.SetParent(parent, false);
            var rt = (RectTransform)r.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            r.texture = tex; r.color = c; r.raycastTarget = false;
            return r;
        }

        static RectTransform Dot(RectTransform parent, Color c, float size)
        {
            var i = new GameObject("Dot", typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(parent, false);
            i.sprite = ProcTextures.Disc(); i.color = c; i.raycastTarget = false;
            var rt = (RectTransform)i.transform;
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        static Sprite ArrowSprite()
        {
            const int s = 64;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // Pointing up: a triangle with a notch at the bottom.
                    float u = (x + 0.5f) / s - 0.5f, v = (y + 0.5f) / s;
                    bool inside = Mathf.Abs(u) < (1f - v) * 0.42f && v > 0.08f && !(Mathf.Abs(u) < (0.30f - v) * 0.9f);
                    bool border = inside && (Mathf.Abs(u) > (1f - v) * 0.42f - 0.05f || v < 0.14f || Mathf.Abs(u) < (0.30f - v) * 0.9f + 0.05f);
                    px[y * s + x] = inside ? (border ? new Color32(0, 0, 0, 255) : new Color32(255, 60, 40, 255)) : new Color32(0, 0, 0, 0);
                }
            t.SetPixels32(px); t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        // Roads, real building footprints and mapped walls drawn on a transparent texture.
        static Texture2D RoadTexture(World w)
        {
            const int n = 1024;
            var px = new Color32[n * n];
            float half = w.Heights.Half, k = n / (2f * half);
            void Stamp(float mx, float mz, float radPx, Color32 c)
            {
                float cx = (mx + half) * k, cy = (half - mz) * k;      // row 0 is the south edge
                int r = Mathf.CeilToInt(radPx);
                for (int y = (int)cy - r; y <= (int)cy + r; y++)
                    for (int x = (int)cx - r; x <= (int)cx + r; x++)
                    {
                        if (x < 0 || y < 0 || x >= n || y >= n) continue;
                        if ((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy) <= radPx * radPx) px[y * n + x] = c;
                    }
            }
            void Line(float x0, float z0, float x1, float z1, float radPx, Color32 c)
            {
                float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
                int steps = Mathf.Max(1, Mathf.CeilToInt(len * k * 1.5f));
                for (int i = 0; i <= steps; i++) { float t = i / (float)steps; Stamp(Mathf.Lerp(x0, x1, t), Mathf.Lerp(z0, z1, t), radPx, c); }
            }
            foreach (Surface pass in new[] { Surface.Dirt, Surface.Gravel, Surface.Asphalt })
                foreach (Road r in w.Roads.Roads)
                {
                    Surface s = r.Surface == Surface.OffRoad ? Surface.Dirt : r.Surface;
                    if (s != pass) continue;
                    Color32 c = s == Surface.Asphalt ? new Color32(250, 250, 250, 255) : s == Surface.Gravel ? new Color32(240, 225, 190, 235) : new Color32(215, 175, 120, 215);
                    float rad = Mathf.Max(s == Surface.Asphalt ? 1.9f : 1.2f, r.Width * k * 0.5f);
                    for (int i = 0; i < r.P.Length - 1; i++) Line(r.P[i].X, r.P[i].Y, r.P[i + 1].X, r.P[i + 1].Y, rad, c);
                }
            foreach (BuildingData b in w.Map.buildings)
                for (int i = 0, cnt = b.xz.Length / 2; i < cnt; i++)
                {
                    int j = (i + 1) % cnt;
                    Line(b.xz[2 * i], b.xz[2 * i + 1], b.xz[2 * j], b.xz[2 * j + 1], b.kind == "home" ? 1.8f : 0.9f,
                         b.kind == "home" ? new Color32(255, 60, 190, 255) : new Color32(255, 235, 200, 235));
                }
            var t2 = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t2.SetPixels32(px); t2.Apply(true, true);
            return t2;
        }

        void LateUpdate()
        {
            if (World == null) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame) Big.Toggle();
            System.Numerics.Vector2 p = World.Player.Pos;
            float size = World.Heights.Half * 2f, span = 2f * Range / size;
            var rect = new Rect((p.X + World.Heights.Half) / size - span * 0.5f, 1f - (p.Y + World.Heights.Half) / size - span * 0.5f, span, span);
            _photo.uvRect = rect; _overlay.uvRect = rect;
            _arrow.localRotation = Quaternion.Euler(0, 0, -World.Player.Heading * Mathf.Rad2Deg);
            float k = _sizePx * 0.5f / Range;
            foreach (var m in _markers)
            {
                System.Numerics.Vector2 q = m.pos() - p;
                bool visible = Mathf.Abs(q.X) < Range && Mathf.Abs(q.Y) < Range && q.LengthSquared() > 9f;
                if (m.rt.gameObject.activeSelf != visible) m.rt.gameObject.SetActive(visible);
                if (visible) m.rt.anchoredPosition = new Vector2(q.X * k, -q.Y * k);
            }
        }
    }
}
