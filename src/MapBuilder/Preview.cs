using StbImageWriteSharp;
using Yol.Core;

namespace MapBuilder;

// A north-up picture of the built map, to check the data by eye before opening Unity.
public static class Preview
{
    sealed class Canvas
    {
        public readonly int S; public readonly byte[] P;
        public Canvas(int s) { S = s; P = new byte[s * s * 3]; }
        public void Blend(int x, int y, int r, int g, int b, float a)
        {
            if (x < 0 || y < 0 || x >= S || y >= S) return;
            int i = (y * S + x) * 3;
            P[i] = (byte)(P[i] + (r - P[i]) * a); P[i + 1] = (byte)(P[i + 1] + (g - P[i + 1]) * a); P[i + 2] = (byte)(P[i + 2] + (b - P[i + 2]) * a);
        }
        public void Dot(float cx, float cy, float rad, int r, int g, int b, float a = 1)
        {
            int x0 = (int)MathF.Floor(cx - rad), x1 = (int)MathF.Ceiling(cx + rad), y0 = (int)MathF.Floor(cy - rad), y1 = (int)MathF.Ceiling(cy + rad);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float cov = Math.Clamp(rad + 0.5f - d, 0, 1);
                    if (cov > 0) Blend(x, y, r, g, b, a * cov);
                }
        }
        public void Line(float x0, float y0, float x1, float y1, float width, int r, int g, int b, float a = 1)
        {
            float len = MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            int steps = Math.Max(1, (int)(len * 2));
            for (int i = 0; i <= steps; i++) { float t = (float)i / steps; Dot(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, width * 0.5f, r, g, b, a); }
        }
        public byte[] Png()
        {
            using var ms = new MemoryStream();
            new ImageWriter().WritePng(P, S, S, ColorComponents.RedGreenBlue, ms);
            return ms.ToArray();
        }
    }

    public static byte[] Render(MapData map, HeightField hf, byte[] ground, int groundPx, int size)
    {
        var cv = new Canvas(size);
        float half = map.halfSize, k = size / (2 * half);
        // Satellite photo shaded by the terrain (sun from the north-west).
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float wx = -half + (x + 0.5f) / k, wz = -half + (y + 0.5f) / k;
                var g = hf.Gradient(wx, wz, 12f);
                float shade = Math.Clamp(1f + (g.X + g.Y) * 0.9f, 0.45f, 1.5f);
                int gi = (Math.Min(groundPx - 1, y * groundPx / size) * groundPx + Math.Min(groundPx - 1, x * groundPx / size)) * 3;
                int i = (y * size + x) * 3;
                for (int c = 0; c < 3; c++) cv.P[i + c] = (byte)Math.Clamp(ground[gi + c] * shade * 1.25f, 0, 255);
            }
        float PX(float wx) => (wx + half) * k;
        foreach (var a in map.areas)
        {
            (int r, int g, int b) col = a.kind switch { "farmland" => (240, 220, 90), "residential" => (255, 255, 255), "military" => (255, 90, 90), "wall" => (40, 40, 40), _ => (120, 200, 255) };
            int n = a.xz.Length / 2;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (j == 0 && (a.kind == "wall" || a.kind == "runway")) break;
                cv.Line(PX(a.xz[2 * i]), PX(a.xz[2 * i + 1]), PX(a.xz[2 * j]), PX(a.xz[2 * j + 1]), 1.2f, col.r, col.g, col.b, 0.75f);
            }
        }
        for (int i = 0; i + 3 < map.trees.Length; i += 4)
        {
            bool poplar = map.trees[i + 2] < 0.5f;
            cv.Dot(PX(map.trees[i]), PX(map.trees[i + 1]), 1.0f, poplar ? 20 : 60, poplar ? 110 : 160, poplar ? 30 : 40, 0.9f);
        }
        foreach (var r in map.roads)
        {
            (int r, int g, int b) col = r.surface switch { "asphalt" => (30, 30, 34), "gravel" => (225, 215, 195), _ => (190, 140, 90) };
            float wpx = Math.Max(1.2f, r.width * k * 1.6f);
            for (int i = 0; i + 3 < r.xz.Length; i += 2)
                cv.Line(PX(r.xz[i]), PX(r.xz[i + 1]), PX(r.xz[i + 2]), PX(r.xz[i + 3]), wpx, col.r, col.g, col.b);
        }
        foreach (var b in map.buildings)
        {
            int n = b.xz.Length / 2;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                cv.Line(PX(b.xz[2 * i]), PX(b.xz[2 * i + 1]), PX(b.xz[2 * j]), PX(b.xz[2 * j + 1]), 2.2f, 230, 30, 30);
            }
        }
        foreach (var p in map.places)
        {
            (int r, int g, int b) col = p.kind switch { "school" => (40, 90, 255), "mosque" => (0, 200, 120), "house" => (255, 60, 180), "hospital" => (255, 40, 40), "stadium" => (150, 255, 90), "sign" => (255, 255, 255), _ => (255, 140, 0) };
            cv.Dot(PX(p.x), PX(p.z), 7, 255, 255, 255); cv.Dot(PX(p.x), PX(p.z), 5, col.r, col.g, col.b);
        }
        // Village centre cross, north arrow (top-left), 500 m scale bar (bottom-left).
        cv.Line(PX(0) - 8, PX(0), PX(0) + 8, PX(0), 1.5f, 255, 255, 0); cv.Line(PX(0), PX(0) - 8, PX(0), PX(0) + 8, 1.5f, 255, 255, 0);
        cv.Line(30, 70, 30, 20, 3, 255, 255, 255); cv.Line(30, 20, 22, 34, 3, 255, 255, 255); cv.Line(30, 20, 38, 34, 3, 255, 255, 255);
        cv.Line(20, size - 20, 20 + 500 * k, size - 20, 4, 255, 255, 255);
        return cv.Png();
    }

    public static byte[] RenderBackdrop(MapData map, byte[] backdrop, int px)
    {
        var cv = new Canvas(px);
        Array.Copy(backdrop, cv.P, backdrop.Length);
        float k = px / (2 * map.backHalfSize), c = px / 2f, h = map.halfSize * k;
        cv.Line(c - h, c - h, c + h, c - h, 2, 255, 255, 0); cv.Line(c + h, c - h, c + h, c + h, 2, 255, 255, 0);
        cv.Line(c + h, c + h, c - h, c + h, 2, 255, 255, 0); cv.Line(c - h, c + h, c - h, c - h, 2, 255, 255, 0);
        return cv.Png();
    }
}
