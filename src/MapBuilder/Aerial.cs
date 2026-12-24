using StbImageSharp;
using System.Text.Json;

namespace MapBuilder;

// The village strip photographed from the user's own screenshots (made by hand into data/aerial/village_aerial.jpg).
// Here it is pasted into the 2 m ground raster, so tree placement, the minimap and the big map see the real canopy.
public static class Aerial
{
    public static int Paste(byte[] ground, int size, float half, string dataDir)
    {
        string jpg = Path.Combine(dataDir, "aerial", "village_aerial.jpg"), js = Path.Combine(dataDir, "aerial", "village_aerial.json");
        if (!File.Exists(jpg) || !File.Exists(js)) return 0;
        using var doc = JsonDocument.Parse(File.ReadAllText(js));
        float x0 = doc.RootElement.GetProperty("x0").GetSingle(), x1 = doc.RootElement.GetProperty("x1").GetSingle();
        float z0 = doc.RootElement.GetProperty("z0").GetSingle(), z1 = doc.RootElement.GetProperty("z1").GetSingle();
        ImageResult img = ImageResult.FromMemory(File.ReadAllBytes(jpg), ColorComponents.RedGreenBlue);
        float ppm = size / (2 * half);
        int pxa = Math.Max(0, (int)MathF.Ceiling((x0 + half) * ppm)), pxb = Math.Min(size - 1, (int)MathF.Floor((x1 + half) * ppm));
        int pya = Math.Max(0, (int)MathF.Ceiling((z0 + half) * ppm)), pyb = Math.Min(size - 1, (int)MathF.Floor((z1 + half) * ppm));
        int n = 0;
        for (int py = pya; py <= pyb; py++)
            for (int px = pxa; px <= pxb; px++)
            {
                // average a small box of the photo under this ground pixel
                float cx = (px + 0.5f) / ppm - half, cz = (py + 0.5f) / ppm - half;
                float u = (cx - x0) / (x1 - x0) * img.Width, v = (cz - z0) / (z1 - z0) * img.Height;
                float rw = img.Width / (x1 - x0) / ppm * 0.5f, rh = img.Height / (z1 - z0) / ppm * 0.5f;
                int ua = Math.Clamp((int)(u - rw), 0, img.Width - 1), ub = Math.Clamp((int)(u + rw), 0, img.Width - 1);
                int va = Math.Clamp((int)(v - rh), 0, img.Height - 1), vb = Math.Clamp((int)(v + rh), 0, img.Height - 1);
                int r = 0, g = 0, b = 0, c = 0;
                for (int yy = va; yy <= vb; yy += 2)
                    for (int xx = ua; xx <= ub; xx += 2)
                    {
                        int i = (yy * img.Width + xx) * 3;
                        r += img.Data[i]; g += img.Data[i + 1]; b += img.Data[i + 2]; c++;
                    }
                if (c == 0) continue;
                int o = (py * size + px) * 3;
                ground[o] = (byte)(r / c); ground[o + 1] = (byte)(g / c); ground[o + 2] = (byte)(b / c);
                n++;
            }
        return n;
    }
}
