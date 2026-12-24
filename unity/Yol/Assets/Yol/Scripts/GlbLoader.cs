using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yol.Game
{
    // Minimal binary glTF 2.0 loader for skinned, animated characters.
    // (The com.unity.cloud.gltfast package needs a Hub sign-in, so the game brings its own.)
    // glTF is right-handed, Unity left-handed: X is mirrored everywhere — positions (-x, y, z),
    // rotations (x, -y, -z, w), triangle winding flipped, bind matrices S*M*S.
    // Animations become legacy clips on an Animation component.
    public static class GlbLoader
    {
        sealed class Ctx
        {
            public Dictionary<string, object> Json;
            public byte[] Bin; public int BinStart;
            public List<object> Accessors, Views;
        }

        public static GameObject Load(byte[] glb, string name)
        {
            if (glb == null || glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != 0x46546C67) throw new Exception(name + ": not a GLB file");
            if (BitConverter.ToUInt32(glb, 8) != glb.Length) throw new Exception(name + ": GLB is truncated");
            var c = new Ctx { Bin = glb };
            int off = 12;
            while (off + 8 <= glb.Length)
            {
                int len = (int)BitConverter.ToUInt32(glb, off); uint type = BitConverter.ToUInt32(glb, off + 4);
                if (type == 0x4E4F534A) c.Json = MiniJson.Obj(MiniJson.Parse(Encoding.UTF8.GetString(glb, off + 8, len)));
                else if (type == 0x004E4942) c.BinStart = off + 8;
                off += 8 + len;
            }
            c.Accessors = MiniJson.Arr(c.Json, "accessors"); c.Views = MiniJson.Arr(c.Json, "bufferViews");

            var root = new GameObject(name);
            List<object> nodes = MiniJson.Arr(c.Json, "nodes");
            var tr = new Transform[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = MiniJson.Obj(nodes[i]);
                tr[i] = new GameObject(MiniJson.Str(n, "name", "node" + i)).transform;
            }
            var hasParent = new bool[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = MiniJson.Obj(nodes[i]);
                foreach (object ch in MiniJson.Arr(n, "children")) { int ci = (int)(double)ch; tr[ci].SetParent(tr[i], false); hasParent[ci] = true; }
                float[] t = MiniJson.Floats(n, "translation", new float[] { 0, 0, 0 });
                float[] r = MiniJson.Floats(n, "rotation", new float[] { 0, 0, 0, 1 });
                float[] s = MiniJson.Floats(n, "scale", new float[] { 1, 1, 1 });
                tr[i].localPosition = new Vector3(-t[0], t[1], t[2]);
                tr[i].localRotation = new Quaternion(r[0], -r[1], -r[2], r[3]);
                tr[i].localScale = new Vector3(s[0], s[1], s[2]);
            }
            for (int i = 0; i < nodes.Count; i++) if (!hasParent[i]) tr[i].SetParent(root.transform, false);

            // Materials: these models are flat-coloured (baseColorFactor, linear values).
            List<object> mats = MiniJson.Arr(c.Json, "materials");
            var images = new Dictionary<int, Texture2D>();
            var materials = new Material[Mathf.Max(1, mats.Count)];
            materials[0] = Mats.Lit(Color.grey);
            for (int i = 0; i < mats.Count; i++)
            {
                var m = MiniJson.Obj(mats[i]);
                float[] col = { 0.8f, 0.8f, 0.8f, 1f };
                float metal = 0f, rough = 0.92f; Texture2D baseTex = null;
                if (m.TryGetValue("pbrMetallicRoughness", out object pbr))
                {
                    var pm = MiniJson.Obj(pbr);
                    col = MiniJson.Floats(pm, "baseColorFactor", col);
                    metal = MiniJson.Num(pm, "metallicFactor", 0f);
                    rough = MiniJson.Num(pm, "roughnessFactor", 0.92f);
                    if (pm.TryGetValue("baseColorTexture", out object bt)) baseTex = LoadTexture(c, MiniJson.Int(MiniJson.Obj(bt), "index"), images);
                }
                string alphaMode = MiniJson.Str(m, "alphaMode", "OPAQUE");
                if (alphaMode == "BLEND") materials[i] = new Material(Mats.Glass());           // windows and lamp covers
                else
                {
                    Color tint = new Color(col[0], col[1], col[2], 1f).gamma;
                    // Models made for phones keep rough, matt surfaces; paint and chrome come from the metallic factor.
                    materials[i] = new Material(Mats.Lit(tint, Mathf.Clamp01(1f - rough) * 0.9f, metal));
                    if (baseTex != null) { materials[i].SetTexture("_BaseMap", baseTex); materials[i].SetColor("_BaseColor", tint); }
                }
                if (m.TryGetValue("name", out object mname)) materials[i].name = mname as string ?? "";
            }

            List<object> meshes = MiniJson.Arr(c.Json, "meshes"), skins = MiniJson.Arr(c.Json, "skins");
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = MiniJson.Obj(nodes[i]);
                int mi = MiniJson.Int(n, "mesh");
                if (mi < 0) continue;
                Mesh mesh = BuildMesh(c, MiniJson.Obj(meshes[mi]), out Material[] used, materials);
                int si = MiniJson.Int(n, "skin");
                if (si >= 0)
                {
                    var skin = MiniJson.Obj(skins[si]);
                    List<object> joints = MiniJson.Arr(skin, "joints");
                    var bones = new Transform[joints.Count];
                    for (int j = 0; j < bones.Length; j++) bones[j] = tr[(int)(double)joints[j]];
                    float[] ibm = ReadFloats(c, MiniJson.Int(skin, "inverseBindMatrices"), out _);
                    var bind = new Matrix4x4[bones.Length];
                    for (int j = 0; j < bones.Length; j++)
                    {
                        var m = new Matrix4x4();
                        for (int col = 0; col < 4; col++)
                            for (int row = 0; row < 4; row++)
                            {
                                float v = ibm[j * 16 + col * 4 + row];
                                if ((row == 0) != (col == 0)) v = -v;          // S*M*S with S = diag(-1, 1, 1, 1)
                                m[row, col] = v;
                            }
                        bind[j] = m;
                    }
                    mesh.bindposes = bind;
                    // A skinned mesh is placed by its bones alone; reset the node so its own scale does not distort bounds.
                    tr[i].SetParent(root.transform, false);
                    tr[i].localPosition = Vector3.zero; tr[i].localRotation = Quaternion.identity; tr[i].localScale = Vector3.one;
                    var smr = tr[i].gameObject.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = mesh; smr.bones = bones; smr.sharedMaterials = used;
                    int sk = MiniJson.Int(skin, "skeleton");
                    smr.rootBone = sk >= 0 ? tr[sk] : bones[0];
                    smr.updateWhenOffscreen = true;
                    smr.quality = SkinQuality.Bone2;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                }
                else
                {
                    tr[i].gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                    tr[i].gameObject.AddComponent<MeshRenderer>().sharedMaterials = used;
                }
            }

            List<object> anims = MiniJson.Arr(c.Json, "animations");
            if (anims.Count > 0)
            {
                var animation = root.AddComponent<Animation>();
                animation.playAutomatically = false;
                var paths = new string[nodes.Count];
                for (int i = 0; i < nodes.Count; i++) paths[i] = PathOf(tr[i], root.transform);
                foreach (object ao in anims)
                {
                    AnimationClip clip = BuildClip(c, MiniJson.Obj(ao), paths);
                    animation.AddClip(clip, clip.name);
                }
            }
            return root;
        }

        // A texture embedded in the .glb (PNG or JPEG), decoded once per image.
        static Texture2D LoadTexture(Ctx c, int textureIndex, Dictionary<int, Texture2D> cache)
        {
            List<object> textures = MiniJson.Arr(c.Json, "textures"), imgs = MiniJson.Arr(c.Json, "images");
            if (textureIndex < 0 || textureIndex >= textures.Count) return null;
            int src = MiniJson.Int(MiniJson.Obj(textures[textureIndex]), "source");
            if (src < 0 || src >= imgs.Count) return null;
            if (cache.TryGetValue(src, out Texture2D t)) return t;
            var img = MiniJson.Obj(imgs[src]);
            int vi = MiniJson.Int(img, "bufferView");
            if (vi < 0) return cache[src] = null;                       // external files are not supported
            var view = MiniJson.Obj(c.Views[vi]);
            int off = c.BinStart + MiniJson.Int(view, "byteOffset", 0), len = MiniJson.Int(view, "byteLength", 0);
            var bytes = new byte[len];
            Buffer.BlockCopy(c.Bin, off, bytes, 0, len);
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = MiniJson.Str(img, "name", "tex" + src), wrapMode = TextureWrapMode.Repeat };
            if (!t.LoadImage(bytes, true)) { Debug.LogWarning("Yol: texture " + src + " could not be decoded"); t = null; }
            return cache[src] = t;
        }

        static string PathOf(Transform t, Transform root)
        {
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null && p != root; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        // "HumanArmature|Man_Walk" -> "Walk"
        public static string ShortName(string n)
        {
            int bar = n.LastIndexOf('|');
            if (bar >= 0) n = n.Substring(bar + 1);
            if (n.StartsWith("Man_")) n = n.Substring(4);
            return n;
        }

        static AnimationClip BuildClip(Ctx c, Dictionary<string, object> anim, string[] paths)
        {
            var clip = new AnimationClip { name = ShortName(MiniJson.Str(anim, "name", "clip")), legacy = true, wrapMode = WrapMode.Loop };
            List<object> samplers = MiniJson.Arr(anim, "samplers");
            foreach (object co in MiniJson.Arr(anim, "channels"))
            {
                var ch = MiniJson.Obj(co);
                var target = MiniJson.Obj(ch["target"]);
                int node = MiniJson.Int(target, "node");
                string path = MiniJson.Str(target, "path");
                if (node < 0) continue;
                var sampler = MiniJson.Obj(samplers[MiniJson.Int(ch, "sampler")]);
                float[] times = ReadFloats(c, MiniJson.Int(sampler, "input"), out _);
                float[] vals = ReadFloats(c, MiniJson.Int(sampler, "output"), out int comps);
                bool cubic = MiniJson.Str(sampler, "interpolation", "LINEAR") == "CUBICSPLINE";
                int stride = cubic ? comps * 3 : comps, first = cubic ? comps : 0;
                if (path == "rotation")
                {
                    var k = new Keyframe[4][];
                    for (int a = 0; a < 4; a++) k[a] = new Keyframe[times.Length];
                    Quaternion prev = Quaternion.identity;
                    for (int i = 0; i < times.Length; i++)
                    {
                        int o = i * stride + first;
                        var q = new Quaternion(vals[o], -vals[o + 1], -vals[o + 2], vals[o + 3]);
                        if (i > 0 && Quaternion.Dot(prev, q) < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        prev = q;
                        k[0][i] = new Keyframe(times[i], q.x); k[1][i] = new Keyframe(times[i], q.y); k[2][i] = new Keyframe(times[i], q.z); k[3][i] = new Keyframe(times[i], q.w);
                    }
                    string[] props = { "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w" };
                    for (int a = 0; a < 4; a++) clip.SetCurve(paths[node], typeof(Transform), props[a], Linear(k[a]));
                }
                else if (path == "translation" || path == "scale")
                {
                    var k = new Keyframe[3][];
                    for (int a = 0; a < 3; a++) k[a] = new Keyframe[times.Length];
                    for (int i = 0; i < times.Length; i++)
                    {
                        int o = i * stride + first;
                        float x = path == "translation" ? -vals[o] : vals[o];
                        k[0][i] = new Keyframe(times[i], x); k[1][i] = new Keyframe(times[i], vals[o + 1]); k[2][i] = new Keyframe(times[i], vals[o + 2]);
                    }
                    string p = path == "translation" ? "localPosition" : "localScale";
                    string[] props = { p + ".x", p + ".y", p + ".z" };
                    for (int a = 0; a < 3; a++) clip.SetCurve(paths[node], typeof(Transform), props[a], Linear(k[a]));
                }
            }
            clip.EnsureQuaternionContinuity();
            return clip;
        }

        static AnimationCurve Linear(Keyframe[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                float inT = i > 0 ? (keys[i].value - keys[i - 1].value) / Mathf.Max(1e-5f, keys[i].time - keys[i - 1].time) : 0;
                float outT = i < keys.Length - 1 ? (keys[i + 1].value - keys[i].value) / Mathf.Max(1e-5f, keys[i + 1].time - keys[i].time) : 0;
                keys[i].inTangent = inT; keys[i].outTangent = outT;
            }
            return new AnimationCurve(keys);
        }

        static Mesh BuildMesh(Ctx c, Dictionary<string, object> meshDef, out Material[] used, Material[] materials)
        {
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>(); var subs = new List<int[]>(); var mats = new List<Material>();
            foreach (object po in MiniJson.Arr(meshDef, "primitives"))
            {
                var prim = MiniJson.Obj(po);
                if (MiniJson.Int(prim, "mode", 4) != 4) continue;
                var attr = MiniJson.Obj(prim["attributes"]);
                int baseV = verts.Count;
                float[] pos = ReadFloats(c, MiniJson.Int(attr, "POSITION"), out _);
                int count = pos.Length / 3;
                for (int i = 0; i < count; i++) verts.Add(new Vector3(-pos[3 * i], pos[3 * i + 1], pos[3 * i + 2]));
                float[] nrm = attr.ContainsKey("NORMAL") ? ReadFloats(c, MiniJson.Int(attr, "NORMAL"), out _) : null;
                for (int i = 0; i < count; i++) normals.Add(nrm != null ? new Vector3(-nrm[3 * i], nrm[3 * i + 1], nrm[3 * i + 2]) : Vector3.up);
                float[] uv = attr.ContainsKey("TEXCOORD_0") ? ReadFloats(c, MiniJson.Int(attr, "TEXCOORD_0"), out _) : null;
                for (int i = 0; i < count; i++) uvs.Add(uv != null ? new Vector2(uv[2 * i], 1f - uv[2 * i + 1]) : Vector2.zero);
                if (attr.ContainsKey("JOINTS_0") && attr.ContainsKey("WEIGHTS_0"))
                {
                    float[] j = ReadFloats(c, MiniJson.Int(attr, "JOINTS_0"), out _), w = ReadFloats(c, MiniJson.Int(attr, "WEIGHTS_0"), out _);
                    for (int i = 0; i < count; i++)
                    {
                        float sum = w[4 * i] + w[4 * i + 1] + w[4 * i + 2] + w[4 * i + 3];
                        if (sum < 1e-6f) sum = 1;
                        weights.Add(new BoneWeight
                        {
                            boneIndex0 = (int)j[4 * i], boneIndex1 = (int)j[4 * i + 1], boneIndex2 = (int)j[4 * i + 2], boneIndex3 = (int)j[4 * i + 3],
                            weight0 = w[4 * i] / sum, weight1 = w[4 * i + 1] / sum, weight2 = w[4 * i + 2] / sum, weight3 = w[4 * i + 3] / sum
                        });
                    }
                }
                int[] tri;
                if (prim.ContainsKey("indices"))
                {
                    float[] idx = ReadFloats(c, MiniJson.Int(prim, "indices"), out _);
                    tri = new int[idx.Length];
                    for (int i = 0; i + 2 < idx.Length; i += 3) { tri[i] = baseV + (int)idx[i]; tri[i + 1] = baseV + (int)idx[i + 2]; tri[i + 2] = baseV + (int)idx[i + 1]; }
                }
                else
                {
                    tri = new int[count];
                    for (int i = 0; i + 2 < count; i += 3) { tri[i] = baseV + i; tri[i + 1] = baseV + i + 2; tri[i + 2] = baseV + i + 1; }
                }
                subs.Add(tri);
                int mi = MiniJson.Int(prim, "material", 0);
                mats.Add(materials[Mathf.Clamp(mi, 0, materials.Length - 1)]);
            }
            var mesh = new Mesh { name = MiniJson.Str(meshDef, "name", "mesh") };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            if (weights.Count == verts.Count) mesh.boneWeights = weights.ToArray();
            mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            used = mats.ToArray();
            return mesh;
        }

        // Reads any accessor as floats (integers are converted; normalized integers are scaled to 0..1).
        static float[] ReadFloats(Ctx c, int accessor, out int comps)
        {
            var a = MiniJson.Obj(c.Accessors[accessor]);
            int count = MiniJson.Int(a, "count", 0), ctype = MiniJson.Int(a, "componentType");
            string type = MiniJson.Str(a, "type");
            comps = type == "SCALAR" ? 1 : type == "VEC2" ? 2 : type == "VEC3" ? 3 : type == "VEC4" ? 4 : type == "MAT4" ? 16 : type == "MAT3" ? 9 : 4;
            bool norm = a.TryGetValue("normalized", out object nv) && nv is bool nb && nb;
            int size = ctype == 5126 || ctype == 5125 ? 4 : ctype == 5123 || ctype == 5122 ? 2 : 1;
            var o = new float[count * comps];
            int vi = MiniJson.Int(a, "bufferView");
            if (vi < 0) return o;
            var view = MiniJson.Obj(c.Views[vi]);
            int stride = MiniJson.Int(view, "byteStride", 0);
            if (stride == 0) stride = size * comps;
            int start = c.BinStart + MiniJson.Int(view, "byteOffset", 0) + MiniJson.Int(a, "byteOffset", 0);
            for (int i = 0; i < count; i++)
                for (int k = 0; k < comps; k++)
                {
                    int p = start + i * stride + k * size;
                    float v;
                    switch (ctype)
                    {
                        case 5126: v = BitConverter.ToSingle(c.Bin, p); break;
                        case 5125: v = BitConverter.ToUInt32(c.Bin, p); break;
                        case 5123: v = BitConverter.ToUInt16(c.Bin, p); if (norm) v /= 65535f; break;
                        case 5122: v = BitConverter.ToInt16(c.Bin, p); if (norm) v = Mathf.Max(v / 32767f, -1f); break;
                        case 5121: v = c.Bin[p]; if (norm) v /= 255f; break;
                        default: v = (sbyte)c.Bin[p]; if (norm) v = Mathf.Max(v / 127f, -1f); break;
                    }
                    o[i * comps + k] = v;
                }
            return o;
        }
    }
}
