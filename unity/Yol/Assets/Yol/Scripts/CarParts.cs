using UnityEngine;

namespace Yol.Game
{
    // Shapes shared by the car's outside and inside.
    public static class CarParts
    {
        public static Material Paint(Color c) => Mats.Lit(c, 0.78f, 0.25f);
        public static Material Glass => Mats.Glass();
        public static Material Black => Mats.Lit(new Color(0.045f, 0.045f, 0.055f), 0.25f);
        public static Material Chrome => Mats.Lit(new Color(0.80f, 0.82f, 0.86f), 0.8f, 0.75f);
        public static Material Blue => Mats.Lit(new Color(0.05f, 0.42f, 0.80f), 0.5f);
        public static Material White => Mats.Lit(new Color(0.93f, 0.94f, 0.96f), 0.5f);

        // A convex side outline in (z, y) made into a closed solid; the width may change with height.
        public static void Sweep(MeshBuilder mb, Vector2[] outline, System.Func<float, float> halfWidth)
        {
            int n = outline.Length;
            Vector2 mid = Vector2.zero;
            foreach (Vector2 p in outline) mid += p / n;
            Vector3 P(int i, float x) => new Vector3(x * halfWidth(outline[i].y), outline[i].y, outline[i].x);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 edgeMid = (outline[i] + outline[j]) * 0.5f, d = outline[j] - outline[i];
                Vector2 nrm = new Vector2(-d.y, d.x);
                if (Vector2.Dot(nrm, edgeMid - mid) < 0) nrm = -nrm;
                mb.Face(P(i, -1), P(j, -1), P(j, 1), P(i, 1), new Vector3(0, nrm.y, nrm.x), Vector2.zero);
            }
            foreach (float x in new[] { -1f, 1f })
                for (int i = 1; i + 1 < n; i++) mb.Face(P(0, x), P(i, x), P(i + 1, x), P(i + 1, x), new Vector3(x, 0, 0), Vector2.zero);
        }

        public static void Beam(MeshBuilder mb, Vector3 a, Vector3 b, float width, float thickness)
        {
            Vector3 d = b - a;
            mb.Box((a + b) * 0.5f, new Vector3(width, d.magnitude, thickness), Quaternion.FromToRotation(Vector3.up, d.normalized), Vector2.zero);
        }

        // Flat ring segment (or disc when inner = 0) facing 'rot' * forward; angles in degrees from +x.
        public static void Disc(MeshBuilder mb, Vector3 centre, Quaternion rot, float inner, float outer, float from, float to, int steps)
        {
            Vector3 front = rot * Vector3.forward;
            Vector3 P(float a, float r) => centre + rot * new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, Mathf.Sin(a * Mathf.Deg2Rad) * r, 0);
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)steps), b = Mathf.Lerp(from, to, (i + 1) / (float)steps);
                mb.Face(P(a, inner), P(a, outer), P(b, outer), P(b, inner), front, Vector2.zero);
            }
        }

        // The round blue-and-white badge.
        public static void Badge(MeshBuilder black, MeshBuilder blue, MeshBuilder white, Vector3 centre, Quaternion rot, float radius)
        {
            Disc(black, centre, rot, radius * 0.68f, radius, 0, 360, 20);
            Vector3 up = rot * Vector3.forward * 0.001f;
            for (int q = 0; q < 4; q++) Disc((q & 1) == 0 ? blue : white, centre + up, rot, 0, radius * 0.7f, q * 90, q * 90 + 90, 5);
        }

        public static void Torus(MeshBuilder mb, Vector3 centre, float radius, float tube, int around, int sides)
        {
            int start = mb.V.Count;
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                for (int j = 0; j <= sides; j++)
                {
                    float b = j * Mathf.PI * 2f / sides;
                    Vector3 n = dir * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    mb.Add(centre + dir * radius + n * tube, n, Vector2.zero);
                }
            }
            int w = sides + 1;
            for (int i = 0; i < around; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * w + j, b = a + w;
                    mb.Tri(a, a + 1, b + 1); mb.Tri(a, b + 1, b);
                    mb.Tri(a, b + 1, a + 1); mb.Tri(a, b, b + 1);      // both sides, so the winding cannot hide it
                }
        }

        public static GameObject Add(Transform parent, string name, MeshBuilder mb, Material mat, bool shadows)
        {
            GameObject go = mb.ToObject(name, mat, parent, shadows);
            go.isStatic = false;
            return go;
        }
    }
}
