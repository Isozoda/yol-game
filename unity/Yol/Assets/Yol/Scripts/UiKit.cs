using UnityEngine;
using UnityEngine.UI;

namespace Yol.Game
{
    // Shared pieces of the screens: rounded panels, round icon buttons and the pop-up window.
    public static class UiKit
    {
        static Sprite _round;

        // A rounded rectangle that stretches without distorting its corners.
        public static Sprite Rounded()
        {
            if (_round != null) return _round;
            const int n = 64; const float r = 22f;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - r), qy = Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - r);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            _round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
            return _round;
        }

        public static Image Box(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size, bool raycast = false)
        {
            var img = new GameObject(name, typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = Rounded(); img.type = Image.Type.Sliced; img.color = color; img.raycastTarget = raycast;
            var rt = (RectTransform)img.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return img;
        }

        // A round button: dark disc, thin white ring, a picture. The caller adds Button or TouchButton to the result.
        public static Image RoundButton(Transform parent, string name, Sprite icon, float size, Vector2 anchor, Vector2 pos, Color ring, float alpha = 0.55f)
        {
            var disc = new GameObject(name, typeof(Image)).GetComponent<Image>();
            disc.transform.SetParent(parent, false);
            disc.sprite = ProcTextures.Disc(); disc.color = new Color(0.07f, 0.07f, 0.08f, alpha); disc.raycastTarget = true;
            var rt = (RectTransform)disc.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(size, size);
            var rg = new GameObject("Ring", typeof(Image)).GetComponent<Image>();
            rg.transform.SetParent(rt, false); rg.sprite = ProcTextures.Ring(); rg.color = ring; rg.raycastTarget = false;
            Fill((RectTransform)rg.transform, 0f);
            var pic = new GameObject("Icon", typeof(Image)).GetComponent<Image>();
            pic.transform.SetParent(rt, false); pic.sprite = icon; pic.color = Color.white; pic.raycastTarget = false;
            Fill((RectTransform)pic.transform, 0.22f);
            return disc;
        }

        public static void Fill(RectTransform rt, float inset)
        {
            rt.anchorMin = new Vector2(inset, inset); rt.anchorMax = new Vector2(1 - inset, 1 - inset);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Image IconOf(Image button) => button.transform.Find("Icon").GetComponent<Image>();
        public static Image RingOf(Image button) => button.transform.Find("Ring").GetComponent<Image>();
    }
}
