using UnityEngine;
using UnityEngine.Rendering;
using Yol.Core;

namespace Yol.Game
{
    // The playable square as chunked meshes, plus the coarse ring of surrounding mountains.
    public static class TerrainBuilder
    {
        const int ChunkCells = 55;

        // The village strip drawn from the aerial photo, in map metres. The coarse mesh leaves a hole there.
        [System.Serializable] public class PatchRect { public float x0, x1, z0, z1; }
        static bool _hasPatch; static int _pc0, _pc1, _pr0, _pr1;     // the hole, in coarse cells [c0,c1) x [r0,r1)

        public static void Build(HeightField hf, Texture ground, Transform parent, Texture village = null, PatchRect rect = null)
        {
            Material mat = Mats.Terrain(ground, hf.Half * 2f / 9f, hf.Half * 2f / 9f);   // detail repeats every 9 m
            var root = new GameObject("Terrain");
            root.transform.SetParent(parent, false);
            int cells = hf.N - 1;
            _hasPatch = village != null && rect != null;
            if (_hasPatch)
            {
                _pc0 = Mathf.CeilToInt((rect.x0 + hf.Half) / hf.Cell); _pc1 = Mathf.FloorToInt((rect.x1 + hf.Half) / hf.Cell);
                _pr0 = Mathf.CeilToInt((rect.z0 + hf.Half) / hf.Cell); _pr1 = Mathf.FloorToInt((rect.z1 + hf.Half) / hf.Cell);
            }
            for (int r0 = 0; r0 < cells; r0 += ChunkCells)
                for (int c0 = 0; c0 < cells; c0 += ChunkCells)
                    Chunk(hf, c0, r0, Mathf.Min(ChunkCells, cells - c0), Mathf.Min(ChunkCells, cells - r0), mat, root.transform);
            Skirt(hf, mat, root.transform);
            if (_hasPatch) Patch(hf, village, rect, root.transform);
        }

        // Finer mesh (2 cells per coarse cell) under the aerial photo of the village.
        static void Patch(HeightField hf, Texture photo, PatchRect rect, Transform parent)
        {
            Material mat = Mats.Terrain(photo, (rect.x1 - rect.x0) / 9f, (rect.z1 - rect.z0) / 9f);
            const int sub = 2;                                       // 5 m cells
            float step = hf.Cell / sub;
            float xa = -hf.Half + _pc0 * hf.Cell, za = -hf.Half + _pr0 * hf.Cell;
            int nx = (_pc1 - _pc0) * sub, nz = (_pr1 - _pr0) * sub;
            const int chunk = 100;
            for (int r0 = 0; r0 < nz; r0 += chunk)
                for (int c0 = 0; c0 < nx; c0 += chunk)
                {
                    int nc = Mathf.Min(chunk, nx - c0), nr = Mathf.Min(chunk, nz - r0);
                    int w = nc + 1, h = nr + 1;
                    var v = new Vector3[w * h]; var n = new Vector3[w * h]; var uv = new Vector2[w * h];
                    for (int r = 0; r < h; r++)
                        for (int c = 0; c < w; c++)
                        {
                            int gc = c0 + c, gr = r0 + r;
                            float x = xa + gc * step, z = za + gr * step;
                            float y = hf.Sample(x, z);
                            bool edge = gc == 0 || gr == 0 || gc == nx || gr == nz;
                            if (edge && ((gc & 1) == 1 || (gr & 1) == 1))     // between two coarse nodes: stay on the coarse mesh's straight line
                            {
                                float x0 = (gc & 1) == 1 ? x - step : x, x1 = (gc & 1) == 1 ? x + step : x;
                                float z0 = (gr & 1) == 1 ? z - step : z, z1 = (gr & 1) == 1 ? z + step : z;
                                y = (hf.Sample(x0, z0) + hf.Sample(x1, z1)) * 0.5f;
                            }
                            int i = r * w + c;
                            v[i] = YolSpace.ToUnity(x, z, y);
                            System.Numerics.Vector3 nn = hf.Normal(x, z, step);
                            n[i] = new Vector3(nn.X, nn.Y, -nn.Z);
                            uv[i] = new Vector2((x - rect.x0) / (rect.x1 - rect.x0), 1f - (z - rect.z0) / (rect.z1 - rect.z0));
                        }
                    var t = new int[nc * nr * 6];
                    int k = 0;
                    for (int r = 0; r < nr; r++)
                        for (int c = 0; c < nc; c++)
                        {
                            int a = r * w + c, b = a + 1, d = a + w, e = d + 1;
                            t[k++] = a; t[k++] = b; t[k++] = e;
                            t[k++] = a; t[k++] = e; t[k++] = d;
                        }
                    var m = new Mesh { name = "village_terrain" };
                    m.vertices = v; m.normals = n; m.uv = uv; m.triangles = t;
                    m.RecalculateTangents(); m.RecalculateBounds(); m.UploadMeshData(true);
                    var go = new GameObject($"village_{c0}_{r0}");
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On;
                    go.isStatic = true;
                }
        }

        static void Chunk(HeightField hf, int c0, int r0, int nc, int nr, Material mat, Transform parent)
        {
            int w = nc + 1, h = nr + 1;
            var v = new Vector3[w * h]; var n = new Vector3[w * h]; var uv = new Vector2[w * h];
            float size = hf.Half * 2f;
            for (int r = 0; r < h; r++)
                for (int c = 0; c < w; c++)
                {
                    float x = -hf.Half + (c0 + c) * hf.Cell, z = -hf.Half + (r0 + r) * hf.Cell;
                    int i = r * w + c;
                    v[i] = YolSpace.ToUnity(x, z, hf.Sample(x, z));
                    System.Numerics.Vector3 nn = hf.Normal(x, z, hf.Cell);
                    n[i] = new Vector3(nn.X, nn.Y, -nn.Z);
                    uv[i] = new Vector2((x + hf.Half) / size, 1f - (z + hf.Half) / size);
                }
            var t = new int[nc * nr * 6];
            int k = 0;
            for (int r = 0; r < nr; r++)
                for (int c = 0; c < nc; c++)
                {
                    int gc = c0 + c, gr = r0 + r;
                    if (_hasPatch && gc >= _pc0 && gc < _pc1 && gr >= _pr0 && gr < _pr1) continue;     // drawn by the village patch
                    int a = r * w + c, b = a + 1, d = a + w, e = d + 1;   // a=00 b=10 d=01 e=11
                    t[k++] = a; t[k++] = b; t[k++] = e;
                    t[k++] = a; t[k++] = e; t[k++] = d;
                }
            System.Array.Resize(ref t, k);
            var m = new Mesh { name = "terrain" };
            m.vertices = v; m.normals = n; m.uv = uv; m.triangles = t;
            m.RecalculateTangents();                                       // needed by the URP Lit detail variant
            m.RecalculateBounds();
            m.UploadMeshData(true);
            var go = new GameObject($"chunk_{c0}_{r0}");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            go.isStatic = true;
        }

        // A wall hanging down from the edge, hiding the seam to the coarser backdrop.
        static void Skirt(HeightField hf, Material mat, Transform parent)
        {
            var mb = new MeshBuilder();
            float size = hf.Half * 2f;
            const float drop = 90f;
            void Edge(System.Func<int, (float x, float z)> at, Vector3 outward)
            {
                for (int i = 0; i < hf.N - 1; i++)
                {
                    var p = at(i); var q = at(i + 1);
                    Vector3 a = YolSpace.ToUnity(p.x, p.z, hf.Sample(p.x, p.z)), b = YolSpace.ToUnity(q.x, q.z, hf.Sample(q.x, q.z));
                    Vector2 ua = new Vector2((p.x + hf.Half) / size, 1f - (p.z + hf.Half) / size), ub = new Vector2((q.x + hf.Half) / size, 1f - (q.z + hf.Half) / size);
                    int s = mb.Add(a, outward, ua); mb.Add(b, outward, ub); mb.Add(b + Vector3.down * drop, outward, ub); mb.Add(a + Vector3.down * drop, outward, ua);
                    mb.Tri(s, s + 1, s + 2); mb.Tri(s, s + 2, s + 3); mb.Tri(s, s + 2, s + 1); mb.Tri(s, s + 3, s + 2);   // both sides
                }
            }
            float H = hf.Half, C = hf.Cell;
            Edge(i => (-H + i * C, -H), Vector3.forward);
            Edge(i => (-H + i * C, H), Vector3.back);
            Edge(i => (-H, -H + i * C), Vector3.left);
            Edge(i => (H, -H + i * C), Vector3.right);
            mb.ToObject("skirt", mat, parent, false, true);
        }

        public static void BuildBackdrop(MapData map, HeightField main, Texture photo, Transform parent)
        {
            var hf = HeightField.Decode(map.backN, map.backHalfSize, map.backMinH, map.backMaxH, map.backHeightsB64);
            int n = hf.N;
            var v = new Vector3[n * n]; var nrm = new Vector3[n * n]; var uv = new Vector2[n * n];
            float size = hf.Half * 2f, inner = main.Half;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    float x = -hf.Half + c * hf.Cell, z = -hf.Half + r * hf.Cell;
                    float h = hf.At(c, r);
                    // Under the playable square the backdrop is pushed down so it can never poke through.
                    if (Mathf.Abs(x) < inner - 1f && Mathf.Abs(z) < inner - 1f) h = Mathf.Min(h, main.Sample(x, z)) - 40f;
                    int i = r * n + c;
                    v[i] = YolSpace.ToUnity(x, z, h);
                    System.Numerics.Vector3 nn = hf.Normal(x, z, hf.Cell);
                    nrm[i] = new Vector3(nn.X, nn.Y, -nn.Z);
                    uv[i] = new Vector2((x + hf.Half) / size, 1f - (z + hf.Half) / size);
                }
            var t = new System.Collections.Generic.List<int>();
            for (int r = 0; r < n - 1; r++)
                for (int c = 0; c < n - 1; c++)
                {
                    float x0 = -hf.Half + c * hf.Cell, z0 = -hf.Half + r * hf.Cell, x1 = x0 + hf.Cell, z1 = z0 + hf.Cell;
                    bool hidden = Mathf.Max(Mathf.Abs(x0), Mathf.Abs(x1)) < inner - hf.Cell && Mathf.Max(Mathf.Abs(z0), Mathf.Abs(z1)) < inner - hf.Cell;
                    if (hidden) continue;
                    int a = r * n + c, b = a + 1, d = a + n, e = d + 1;
                    t.Add(a); t.Add(b); t.Add(e); t.Add(a); t.Add(e); t.Add(d);
                }
            var m = new Mesh { name = "backdrop" };
            m.vertices = v; m.normals = nrm; m.uv = uv; m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.UploadMeshData(true);
            var go = new GameObject("Backdrop");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Textured("backdrop", photo, Color.white, 0f);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.isStatic = true;
        }
    }
}
