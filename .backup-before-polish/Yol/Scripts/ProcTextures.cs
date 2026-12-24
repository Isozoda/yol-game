using UnityEngine;

namespace Yol.Game
{
    // Small tiling textures made from code: no art files needed.
    public static class ProcTextures
    {
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 362437);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        // Value noise that wraps at 'period' cells, so the texture tiles seamlessly.
        static float Noise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float tx = x - xi, ty = y - yi;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            int x0 = ((xi % period) + period) % period, x1 = (x0 + 1) % period;
            int y0 = ((yi % period) + period) % period, y1 = (y0 + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), tx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), tx), ty);
        }

        static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            int p = basePeriod;
            for (int o = 0; o < octaves; o++) { sum += Noise(u * p, v * p, p, seed + o * 17) * amp; norm += amp; amp *= 0.5f; p *= 2; }
            return sum / norm;
        }

        static Texture2D Make(int size, System.Func<float, float, Color> f, bool linear = false)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, linear) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            t.SetPixels32(px);
            t.Apply(true, false);
            return t;
        }

        static Color Grey(float v) => new Color(v, v, v, 1);

        // Detail map for the terrain: multiplied x2 over the satellite colour, so 0.5 is neutral.
        public static Texture2D Detail(int size = 256) => Make(size, (u, v) =>
        {
            float n = Fbm(u, v, 4, 5, 3) * 0.7f + Hash((int)(u * size), (int)(v * size), 9) * 0.3f;
            return Grey(Mathf.Clamp01(0.5f + (n - 0.5f) * 0.55f));
        });

        public static Texture2D Asphalt() => Make(128, (u, v) =>
        {
            float n = Fbm(u, v, 8, 4, 21), s = Hash((int)(u * 128), (int)(v * 128), 5);
            float g = 0.23f + n * 0.08f + (s > 0.9f ? 0.07f : 0f);
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1 - u) * 9f);       // dusty shoulders
            return Color.Lerp(new Color(0.46f, 0.40f, 0.33f), new Color(g, g, g * 1.03f), edge);
        });

        public static Texture2D Gravel() => Make(128, (u, v) =>
        {
            float n = Fbm(u, v, 8, 4, 31), s = Hash((int)(u * 128), (int)(v * 128), 7);
            float g = 0.50f + n * 0.16f + (s - 0.5f) * 0.14f;
            float rut = 1f - 0.10f * (Mathf.Exp(-Mathf.Pow((u - 0.28f) * 9f, 2)) + Mathf.Exp(-Mathf.Pow((u - 0.72f) * 9f, 2)));
            return new Color(g * 1.00f * rut, g * 0.93f * rut, g * 0.82f * rut, 1);
        });

        public static Texture2D Dirt() => Make(128, (u, v) =>
        {
            float n = Fbm(u, v, 6, 4, 41), s = Hash((int)(u * 128), (int)(v * 128), 11);
            float g = 0.42f + n * 0.16f + (s - 0.5f) * 0.08f;
            float rut = 1f - 0.20f * (Mathf.Exp(-Mathf.Pow((u - 0.27f) * 8f, 2)) + Mathf.Exp(-Mathf.Pow((u - 0.73f) * 8f, 2)));
            return new Color(g * 1.05f * rut, g * 0.82f * rut, g * 0.60f * rut, 1);
        });

        // Whitewashed / mud-plaster wall.
        public static Texture2D Plaster() => Make(128, (u, v) =>
        {
            float n = Fbm(u, v, 4, 4, 51);
            float dirt = Mathf.Lerp(0.82f, 1f, Mathf.SmoothStep(0f, 0.25f, v));     // darker at the foot
            return Grey((0.86f + n * 0.14f) * dirt);
        });

        // Corrugated metal roof: ridges along V.
        public static Texture2D Roof() => Make(64, (u, v) =>
        {
            float ridge = 0.80f + 0.20f * Mathf.Sin(u * Mathf.PI * 2f * 8f);
            return Grey(ridge * (0.9f + Fbm(u, v, 4, 3, 61) * 0.1f));
        });

        // 4x4 palette for trees and props; UV of cell (i, j) centre = ((i + .5) / 4, (j + .5) / 4).
        public static readonly Color[] Palette =
        {
            new Color(0.30f, 0.22f, 0.15f), new Color(0.36f, 0.27f, 0.19f), new Color(0.42f, 0.38f, 0.33f), new Color(0.20f, 0.17f, 0.14f), // trunks, pole
            new Color(0.17f, 0.33f, 0.11f), new Color(0.21f, 0.38f, 0.13f), new Color(0.25f, 0.42f, 0.16f), new Color(0.15f, 0.29f, 0.12f), // poplar greens
            new Color(0.24f, 0.40f, 0.12f), new Color(0.30f, 0.45f, 0.14f), new Color(0.35f, 0.47f, 0.17f), new Color(0.27f, 0.36f, 0.13f), // orchard greens
            new Color(0.55f, 0.55f, 0.57f), new Color(0.10f, 0.10f, 0.11f), new Color(0.80f, 0.78f, 0.72f), new Color(0.50f, 0.20f, 0.15f),
        };

        public static Vector2 PaletteUv(int index) => new Vector2((index % 4 + 0.5f) / 4f, (index / 4 + 0.5f) / 4f);

        public static Texture2D PaletteTexture()
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            t.SetPixels(Palette);
            t.Apply(false, false);
            return t;
        }

        static Sprite _disc, _ring;

        public static Sprite Disc()
        {
            if (_disc == null) _disc = Round(128, 0f);
            return _disc;
        }

        public static Sprite Ring()
        {
            if (_ring == null) _ring = Round(128, 0.86f);
            return _ring;
        }

        static Sprite Round(int size, float inner)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f, rad = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(rad - d);
                    if (inner > 0) a *= Mathf.Clamp01(d - rad * inner);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels32(px);
            t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
