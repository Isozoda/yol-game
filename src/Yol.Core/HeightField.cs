using System;
using System.Numerics;

namespace Yol.Core
{
    // Regular grid of heights over a square [-half, +half]^2 (map coords, +Z south).
    // Row 0 = north edge (z = -half), column 0 = west edge (x = -half).
    // Sample() is smooth (bicubic) with a little decorative micro-relief; the render meshes use Sample()
    // at their vertices, so physics and picture agree to within a few decimetres.
    public sealed class HeightField
    {
        public readonly int N;
        public readonly float Half;
        public readonly float Cell;
        public readonly float[] H;
        public float Min { get; private set; }
        public float Max { get; private set; }

        public HeightField(int n, float half, float[] heights)
        {
            if (heights.Length != n * n) throw new ArgumentException("height count");
            N = n; Half = half; H = heights; Cell = 2f * half / (n - 1);
            float mn = float.MaxValue, mx = float.MinValue;
            for (int i = 0; i < heights.Length; i++) { if (heights[i] < mn) mn = heights[i]; if (heights[i] > mx) mx = heights[i]; }
            Min = mn; Max = mx;
        }

        public static HeightField Decode(int n, float half, float minH, float maxH, string b64)
        {
            byte[] raw = Convert.FromBase64String(b64);
            if (raw.Length != n * n * 2) throw new ArgumentException("height data length");
            var h = new float[n * n];
            float k = (maxH - minH) / 65535f;
            for (int i = 0; i < h.Length; i++) h[i] = minH + (raw[2 * i] | (raw[2 * i + 1] << 8)) * k;
            return new HeightField(n, half, h);
        }

        public static string Encode(float[] h, out float minH, out float maxH)
        {
            float mn = float.MaxValue, mx = float.MinValue;
            for (int i = 0; i < h.Length; i++) { if (h[i] < mn) mn = h[i]; if (h[i] > mx) mx = h[i]; }
            if (mx - mn < 1e-3f) mx = mn + 1f;
            var raw = new byte[h.Length * 2];
            for (int i = 0; i < h.Length; i++)
            {
                int v = (int)Math.Round((h[i] - mn) / (mx - mn) * 65535.0);
                if (v < 0) v = 0; if (v > 65535) v = 65535;
                raw[2 * i] = (byte)(v & 255); raw[2 * i + 1] = (byte)(v >> 8);
            }
            minH = mn; maxH = mx;
            return Convert.ToBase64String(raw);
        }

        public float At(int col, int row) => H[row * N + col];

        // Terrain height: bicubic (Catmull-Rom) through the 10 m grid, so slopes are smooth, plus a little
        // invented micro-relief (a few decimetres) so open ground is not perfectly smooth. The micro-relief is
        // decoration: the real data (SRTM) only has a point every 30 m.
        public float Sample(float x, float z) => x > ArenaFrom ? ArenaY : Smooth(x, z) + Micro(x, z);

        // Everything east of ArenaFrom (outside the map) is the flat floor of the yards and the showroom.
        public const float ArenaFrom = 4000f;
        public float ArenaY => Max + 400f;

        // The plain bilinear height (what the coarse mesh draws).
        public float SampleLinear(float x, float z)
        {
            float fx = (x + Half) / Cell, fz = (z + Half) / Cell;
            if (fx < 0) fx = 0; if (fz < 0) fz = 0;
            float lim = N - 1 - 1e-4f;
            if (fx > lim) fx = lim; if (fz > lim) fz = lim;
            int c = (int)fx, r = (int)fz;
            float u = fx - c, v = fz - r;
            float h00 = H[r * N + c], h10 = H[r * N + c + 1];
            float h01 = H[(r + 1) * N + c], h11 = H[(r + 1) * N + c + 1];
            if (u >= v) return h00 + (h10 - h00) * u + (h11 - h10) * v;
            return h00 + (h11 - h01) * u + (h01 - h00) * v;
        }

        public float Smooth(float x, float z)
        {
            float fx = (x + Half) / Cell, fz = (z + Half) / Cell;
            if (fx < 0) fx = 0; if (fz < 0) fz = 0;
            float lim = N - 1 - 1e-4f;
            if (fx > lim) fx = lim; if (fz > lim) fz = lim;
            int c = (int)fx, r = (int)fz;
            float u = fx - c, v = fz - r;
            float r0 = Row(r - 1, c, u), r1 = Row(r, c, u), r2 = Row(r + 1, c, u), r3 = Row(r + 2, c, u);
            return CatmullRom(r0, r1, r2, r3, v);
        }

        float Row(int r, int c, float u)
        {
            r = r < 0 ? 0 : r > N - 1 ? N - 1 : r;
            int c0 = Math.Max(0, c - 1), c1 = c, c2 = Math.Min(N - 1, c + 1), c3 = Math.Min(N - 1, c + 2);
            return CatmullRom(H[r * N + c0], H[r * N + c1], H[r * N + c2], H[r * N + c3], u);
        }

        static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);
        }

        public static float MicroAmplitude = 1f;      // 0 switches the invented detail off

        public static float Micro(float x, float z)
        {
            if (MicroAmplitude <= 0) return 0;
            return MicroAmplitude * (0.08f * Noise(x / 12f, z / 12f, 1) + 0.18f * Noise(x / 30f, z / 30f, 2) + 0.30f * Noise(x / 70f, z / 70f, 3));
        }

        // Smooth value noise, -1..1.
        static float Noise(float x, float z, uint seed)
        {
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            float fx = x - ix, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            float a = Hash(ix, iz, seed), b = Hash(ix + 1, iz, seed), c = Hash(ix, iz + 1, seed), d = Hash(ix + 1, iz + 1, seed);
            return (a + (b - a) * fx + (c - a) * fz + (a - b - c + d) * fx * fz) * 2f - 1f;
        }

        static float Hash(int x, int z, uint seed)
        {
            uint h = seed * 0x9E3779B9u ^ (uint)x * 0x85EBCA6Bu ^ (uint)z * 0xC2B2AE35u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }

        // Smoothed slope (dh/dx, dh/dz) over a short baseline, good for physics.
        public Vector2 Gradient(float x, float z, float d = 1.5f)
        {
            float gx = (Sample(x + d, z) - Sample(x - d, z)) / (2 * d);
            float gz = (Sample(x, z + d) - Sample(x, z - d)) / (2 * d);
            return new Vector2(gx, gz);
        }

        public Vector3 Normal(float x, float z, float d = 1.5f)
        {
            Vector2 g = Gradient(x, z, d);
            return Vector3.Normalize(new Vector3(-g.X, 1f, -g.Y));
        }
    }
}
