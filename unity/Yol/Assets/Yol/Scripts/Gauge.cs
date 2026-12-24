using UnityEngine;
using UnityEngine.UI;

namespace Yol.Game
{
    // The round speedometer and the drawn pedal shapes.
    public sealed class Gauge : MonoBehaviour
    {
        RectTransform _needle;
        Text _digits;
        const float Max = 200f;
        static float Angle(float kmh) => Mathf.Lerp(225f, -45f, Mathf.Clamp01(kmh / Max));      // degrees from +x

        public static Gauge Create(Transform parent, float size)
        {
            var img = new GameObject("Gauge", typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = Dial(512); img.raycastTarget = false;
            var rt = (RectTransform)img.transform; rt.sizeDelta = new Vector2(size, size);
            var g = img.gameObject.AddComponent<Gauge>();
            for (int v = 0; v <= (int)Max; v += 20)
            {
                float a = Angle(v) * Mathf.Deg2Rad;
                Text n = Hud.Label(rt, v.ToString(), Mathf.RoundToInt(size * 0.062f), TextAnchor.MiddleCenter, Color.white);
                n.fontStyle = FontStyle.BoldAndItalic;
                GarageUi.Place(n.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * 0.30f, new Vector2(60, 30));
            }
            var needle = Hud.Panel(rt, "Needle", Color.white);
            needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f); needle.pivot = new Vector2(0.12f, 0.5f);
            needle.sizeDelta = new Vector2(size * 0.40f, size * 0.022f); needle.anchoredPosition = Vector2.zero;
            g._needle = needle;
            var hub = new GameObject("Hub", typeof(Image)).GetComponent<Image>();
            hub.transform.SetParent(rt, false); hub.sprite = ProcTextures.Disc(); hub.color = new Color(0.82f, 0.84f, 0.88f); hub.raycastTarget = false;
            GarageUi.Place((RectTransform)hub.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size * 0.10f);
            g._digits = Hud.Label(rt, "0", Mathf.RoundToInt(size * 0.13f), TextAnchor.MiddleCenter, Color.white);
            g._digits.fontStyle = FontStyle.Bold;
            GarageUi.Place(g._digits.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -size * 0.28f), new Vector2(160, 50));
            g.Show(0);
            return g;
        }

        public void Show(float kmh)
        {
            _needle.localRotation = Quaternion.Euler(0, 0, Angle(kmh));
            _digits.text = Mathf.RoundToInt(kmh).ToString();
        }

        static Sprite Paint(int w, int h, System.Func<float, float, Color> at)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = at(x + 0.5f, y + 0.5f);
            t.SetPixels(px); t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite Dial(int s) => Paint(s, s, (x, y) =>
        {
            float c = s * 0.5f, R = c - 2f;
            float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy) / R;
            Color col = new Color(0.05f, 0.05f, 0.06f, 0.88f);
            if (d > 0.93f) col = new Color(0.80f, 0.82f, 0.86f, 0.95f);
            else if (d > 0.76f && d < 0.90f)
            {
                float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; if (a < -90f) a += 360f;
                float kmh = (225f - a) / 270f * Max;
                if (kmh > -1f && kmh < Max + 1f)
                {
                    bool big = Mathf.Abs(Mathf.DeltaAngle(a, Angle(Mathf.Round(kmh / 20f) * 20f))) < 1.2f;
                    bool small = d > 0.83f && Mathf.Abs(Mathf.DeltaAngle(a, Angle(Mathf.Round(kmh / 5f) * 5f))) < 0.55f;
                    if (big || small) col = Color.white;
                }
            }
            col.a *= Mathf.Clamp01((1f - d) * R);
            return col;
        });

        // An outlined pedal with grip bars.
        public static Sprite Pedal(int w, int h, int bars) => Paint(w, h, (x, y) =>
        {
            const float r = 28f;
            float qx = Mathf.Max(r - x, 0, x - (w - r)), qy = Mathf.Max(r - y, 0, y - (h - r));
            float inside = r - Mathf.Sqrt(qx * qx + qy * qy);
            if (qx == 0 && qy == 0) inside = Mathf.Min(x, w - x, y, h - y);
            if (inside < 0) return Color.clear;
            if (inside < 7f) return Color.white;
            float step = (h - 30f) / bars, m = (y - 15f) % step;
            bool bar = x > w * 0.17f && x < w * 0.83f && y > 15f && y < h - 15f && Mathf.Abs(m - step * 0.5f) < 6f;
            return bar ? Color.white : new Color(1, 1, 1, 0.14f);
        });
    }
}
