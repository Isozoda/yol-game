using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yol.Game
{
    // Collects triangles and turns them into a Mesh / GameObject.
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();

        public int Add(Vector3 v, Vector3 n, Vector2 uv) { V.Add(v); N.Add(n); UV.Add(uv); return V.Count - 1; }
        public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

        // a, b, c, d clockwise seen from the front; flat normal.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = Add(a, n, ua); Add(b, n, ub); Add(c, n, uc); Add(d, n, ud);
            Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv) => Quad(a, b, c, d, uv, uv, uv, uv);

        public void Box(Vector3 centre, Vector3 size, Quaternion rot, Vector2 uv)
        {
            Vector3 h = size * 0.5f;
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = centre + rot * new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
            Quad(p[2], p[6], p[7], p[3], uv); // top
            Quad(p[0], p[1], p[5], p[4], uv); // bottom
            Quad(p[0], p[2], p[3], p[1], uv); // back (-z)
            Quad(p[5], p[7], p[6], p[4], uv); // front (+z)
            Quad(p[4], p[6], p[2], p[0], uv); // left
            Quad(p[1], p[3], p[7], p[5], uv); // right
        }

        // Tapered tube along +Y of 'rot' from 'baseCentre'. Smooth sides, optional top cap.
        public void Tube(Vector3 baseCentre, Quaternion rot, float r0, float r1, float height, int sides, Vector2 uv, bool cap = true)
        {
            int start = V.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 n = rot * new Vector3(dir.x, (r0 - r1) / Mathf.Max(0.001f, height), dir.z).normalized;
                Add(baseCentre + rot * (dir * r0), n, uv);
                Add(baseCentre + rot * (dir * r1 + Vector3.up * height), n, uv);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                Tri(a, a + 1, a + 3); Tri(a, a + 3, a + 2);
            }
            if (cap && r1 > 0.001f)
            {
                Vector3 up = rot * Vector3.up;
                int c = Add(baseCentre + up * height, up, uv);
                int ring = V.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    Add(baseCentre + rot * (new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r1 + Vector3.up * height), up, uv);
                }
                for (int i = 0; i < sides; i++) Tri(c, ring + i + 1, ring + i);
            }
        }

        // Ellipsoid (or dome when 'hemisphere'), smooth normals.
        public void Ellipsoid(Vector3 centre, Vector3 radii, int sides, int rings, Vector2 uv, bool hemisphere = false)
        {
            int start = V.Count;
            for (int r = 0; r <= rings; r++)
            {
                float phi = hemisphere ? r * Mathf.PI * 0.5f / rings : r * Mathf.PI / rings;   // from the top
                float y = Mathf.Cos(phi), s = Mathf.Sin(phi);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    Vector3 d = new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s);
                    Vector3 n = new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized;
                    Add(centre + Vector3.Scale(d, radii), n, uv);
                }
            }
            int w = sides + 1;
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + r * w + i, b = a + w;
                    Tri(a, a + 1, b + 1); Tri(a, b + 1, b);
                }
        }

        // Flat quad whose front is turned towards 'outward', whatever order the corners come in.
        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Vector2 uv)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), outward) >= 0) Quad(a, b, c, d, uv);
            else Quad(d, c, b, a, uv);
        }

        // Lumpy ball for foliage and stones: an ellipsoid with every vertex pushed in or out.
        public void Blob(Vector3 centre, Vector3 radii, int sides, int rings, Vector2 uv, uint seed, float lumps = 0.28f)
        {
            int start = V.Count;
            for (int r = 0; r <= rings; r++)
            {
                float phi = r * Mathf.PI / rings, y = Mathf.Cos(phi), s = Mathf.Sin(phi);
                for (int i = 0; i <= sides; i++)
                {
                    float a = (i + (r & 1) * 0.5f) * Mathf.PI * 2f / sides;
                    Vector3 d = new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s);
                    int key = r == 0 || r == rings ? r * 97 : r * 97 + i % sides;     // the seam and the poles must match
                    uint h = unchecked((seed + (uint)key) * 2654435761u);
                    float k = 1f + (((h >> 16) & 0xFF) / 255f - 0.5f) * 2f * lumps;
                    Add(centre + Vector3.Scale(d, radii) * k, (d + Vector3.up * 0.25f).normalized, uv);
                }
            }
            int w = sides + 1;
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + r * w + i, b = a + w;
                    Tri(a, a + 1, b + 1); Tri(a, b + 1, b);
                }
        }

        public Mesh ToMesh(string name, bool tangents = false, bool recalcNormals = false)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, UV); m.SetTriangles(T, 0);
            if (recalcNormals) m.RecalculateNormals();
            if (tangents) m.RecalculateTangents();
            m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }

        public GameObject ToObject(string name, Material mat, Transform parent, bool shadows = true, bool tangents = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (V.Count == 0) return go;
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name, tangents);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.isStatic = true;
            return go;
        }
    }
}
