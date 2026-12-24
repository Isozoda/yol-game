using StbImageSharp;

namespace MapBuilder;

// Local metres <-> lat/lon <-> Web Mercator pixels.
public sealed class Projection
{
    public const double MetresPerDegree = 111319.49;
    public readonly double Lat0, Lon0, CosLat0;

    public Projection(double lat0, double lon0)
    {
        Lat0 = lat0; Lon0 = lon0; CosLat0 = Math.Cos(lat0 * Math.PI / 180.0);
    }

    // +X east, +Z south.
    public double X(double lon) => (lon - Lon0) * MetresPerDegree * CosLat0;
    public double Z(double lat) => -(lat - Lat0) * MetresPerDegree;
    public double Lon(double x) => Lon0 + x / (MetresPerDegree * CosLat0);
    public double Lat(double z) => Lat0 - z / MetresPerDegree;

    public static double PixelX(double lon, int z) => (lon + 180.0) / 360.0 * (256.0 * (1 << z));
    public static double PixelY(double lat, int z)
    {
        double r = lat * Math.PI / 180.0;
        return (1.0 - Math.Asinh(Math.Tan(r)) / Math.PI) / 2.0 * (256.0 * (1 << z));
    }
}

// Several map tiles stitched into one raster that can be sampled at global pixel coordinates.
public sealed class Mosaic
{
    public int Zoom, TileX0, TileY0, W, H, Channels;
    public float[] D;

    public delegate byte[] TileSource(int z, int x, int y);

    // Covers the local square [-half, half]^2 plus a safety margin of a few pixels.
    public static Mosaic Load(Projection proj, double half, int zoom, bool elevation, TileSource source)
    {
        double pxW = Projection.PixelX(proj.Lon(-half), zoom), pxE = Projection.PixelX(proj.Lon(half), zoom);
        double pyN = Projection.PixelY(proj.Lat(-half), zoom), pyS = Projection.PixelY(proj.Lat(half), zoom);
        int tx0 = (int)Math.Floor((pxW - 3) / 256), tx1 = (int)Math.Floor((pxE + 3) / 256);
        int ty0 = (int)Math.Floor((pyN - 3) / 256), ty1 = (int)Math.Floor((pyS + 3) / 256);
        var m = new Mosaic { Zoom = zoom, TileX0 = tx0, TileY0 = ty0, W = (tx1 - tx0 + 1) * 256, H = (ty1 - ty0 + 1) * 256, Channels = elevation ? 1 : 3 };
        m.D = new float[m.W * m.H * m.Channels];
        for (int ty = ty0; ty <= ty1; ty++)
            for (int tx = tx0; tx <= tx1; tx++)
            {
                ImageResult img = ImageResult.FromMemory(source(zoom, tx, ty), ColorComponents.RedGreenBlue);
                if (img.Width != 256 || img.Height != 256) throw new Exception($"tile {zoom}/{tx}/{ty}: unexpected size {img.Width}x{img.Height}");
                int ox = (tx - tx0) * 256, oy = (ty - ty0) * 256;
                for (int y = 0; y < 256; y++)
                    for (int x = 0; x < 256; x++)
                    {
                        int s = (y * 256 + x) * 3;
                        int d = ((oy + y) * m.W + ox + x) * m.Channels;
                        if (elevation) m.D[d] = img.Data[s] * 256f + img.Data[s + 1] + img.Data[s + 2] / 256f - 32768f;
                        else { m.D[d] = img.Data[s]; m.D[d + 1] = img.Data[s + 1]; m.D[d + 2] = img.Data[s + 2]; }
                    }
            }
        return m;
    }

    public int TileCount => (W / 256) * (H / 256);

    float At(int x, int y, int c)
    {
        if (x < 0) x = 0; else if (x >= W) x = W - 1;
        if (y < 0) y = 0; else if (y >= H) y = H - 1;
        return D[(y * W + x) * Channels + c];
    }

    static float Cubic(float p0, float p1, float p2, float p3, float t) =>
        p1 + 0.5f * t * (p2 - p0 + t * (2f * p0 - 5f * p1 + 4f * p2 - p3 + t * (3f * (p1 - p2) + p3 - p0)));

    // gx, gy: global pixel coordinates at this zoom (pixel centres are at .5). Catmull-Rom.
    public float Sample(double gx, double gy, int c)
    {
        double lx = gx - TileX0 * 256.0 - 0.5, ly = gy - TileY0 * 256.0 - 0.5;
        int ix = (int)Math.Floor(lx), iy = (int)Math.Floor(ly);
        float tx = (float)(lx - ix), ty = (float)(ly - iy);
        Span<float> rows = stackalloc float[4];
        for (int j = 0; j < 4; j++)
            rows[j] = Cubic(At(ix - 1, iy - 1 + j, c), At(ix, iy - 1 + j, c), At(ix + 1, iy - 1 + j, c), At(ix + 2, iy - 1 + j, c), tx);
        return Cubic(rows[0], rows[1], rows[2], rows[3], ty);
    }

    // Resamples the local square [-half, half]^2 into an n x n raster (row 0 = north).
    // pixelCentres: true for images (samples at pixel centres), false for grids (samples on the edges).
    public float[] Resample(Projection proj, double half, int n, bool pixelCentres)
    {
        var o = new float[n * n * Channels];
        var gx = new double[n];
        for (int i = 0; i < n; i++)
        {
            double x = pixelCentres ? -half + (i + 0.5) * (2 * half / n) : -half + i * (2 * half / (n - 1));
            gx[i] = Projection.PixelX(proj.Lon(x), Zoom);
        }
        Parallel.For(0, n, r =>
        {
            double z = pixelCentres ? -half + (r + 0.5) * (2 * half / n) : -half + r * (2 * half / (n - 1));
            double gy = Projection.PixelY(proj.Lat(z), Zoom);
            for (int c = 0; c < n; c++)
                for (int k = 0; k < Channels; k++)
                    o[(r * n + c) * Channels + k] = Sample(gx[c], gy, k);
        });
        return o;
    }
}
