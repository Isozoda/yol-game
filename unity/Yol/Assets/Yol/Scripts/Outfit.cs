using System.Collections.Generic;
using UnityEngine;

namespace Yol.Game
{
    // Clothes for the people of Yol: a doppi (the Tajik embroidered skullcap) for men, a bright headscarf and an
    // atlas-silk dress for women. The Quaternius models are plain, so the colours are swapped per person and the
    // caps and scarves are small meshes that follow the head.
    public sealed class Outfit : MonoBehaviour
    {
        Transform _head, _root;
        Transform _cap;
        float _lift, _scale;

        static readonly Color[] Shirts =
        {
            new Color(0.93f, 0.93f, 0.95f), new Color(0.35f, 0.50f, 0.68f), new Color(0.55f, 0.62f, 0.50f), new Color(0.78f, 0.72f, 0.60f),
            new Color(0.30f, 0.34f, 0.42f), new Color(0.62f, 0.30f, 0.26f)
        };
        static readonly Color[] Trousers = { new Color(0.10f, 0.10f, 0.12f), new Color(0.22f, 0.22f, 0.26f), new Color(0.30f, 0.26f, 0.20f), new Color(0.14f, 0.20f, 0.30f) };
        // Atlas silk: strong colours that sit well together (dress, trim, scarf).
        static readonly Color[][] Atlas =
        {
            new[] { new Color(0.80f, 0.10f, 0.45f), new Color(0.10f, 0.62f, 0.62f), new Color(0.95f, 0.75f, 0.20f), new Color(0.85f, 0.15f, 0.35f) },
            new[] { new Color(0.15f, 0.30f, 0.80f), new Color(0.95f, 0.55f, 0.10f), new Color(0.95f, 0.85f, 0.35f), new Color(0.20f, 0.40f, 0.85f) },
            new[] { new Color(0.55f, 0.15f, 0.70f), new Color(0.25f, 0.75f, 0.45f), new Color(0.95f, 0.80f, 0.30f), new Color(0.60f, 0.20f, 0.75f) },
            new[] { new Color(0.85f, 0.25f, 0.12f), new Color(0.95f, 0.80f, 0.15f), new Color(0.98f, 0.92f, 0.60f), new Color(0.90f, 0.30f, 0.15f) },
            new[] { new Color(0.05f, 0.55f, 0.35f), new Color(0.90f, 0.30f, 0.55f), new Color(0.95f, 0.85f, 0.45f), new Color(0.10f, 0.60f, 0.40f) },
        };

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        static Material Tint(Material src, Color c)
        {
            string key = src.name + (Color32)c;
            if (Cache.TryGetValue(key, out Material m)) return m;
            m = new Material(src) { name = src.name };
            m.SetColor("_BaseColor", c);
            return Cache[key] = m;
        }

        // The plain models wear shorts and have bare arms. This moves the skin of the legs, arms and feet
        // into their own parts, so they can be dressed: long sleeves, long trousers, shoes. It also smooths
        // the faceted shading.
        sealed class Cut { public Mesh Mesh; public int Parts; }
        static readonly Dictionary<string, Cut> Cuts = new Dictionary<string, Cut>();
        const int Sleeves = 0, Legs = 1, Shoes = 2, Extra = 3;

        static Cut Restyle(SkinnedMeshRenderer r)
        {
            Mesh src = r.sharedMesh;
            string key = src.GetInstanceID().ToString();
            if (Cuts.TryGetValue(key, out Cut done)) return done;
            var baked = new Mesh();
            r.BakeMesh(baked);
            Vector3[] pos = baked.vertices;
            Matrix4x4 toRoot = r.transform.root.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int v = 0; v < pos.Length; v++) pos[v] = toRoot.MultiplyPoint3x4(pos[v]);
            Destroy(baked);
            BoneWeight[] w = src.boneWeights;
            var part = new int[pos.Length];
            for (int v = 0; v < pos.Length; v++)
            {
                string bone = r.bones[w[v].boneIndex0].name;
                part[v] = bone.StartsWith("Foot") ? Shoes : bone.Contains("Leg") ? Legs : bone.Contains("Arm") || bone.StartsWith("Shoulder") ? Sleeves : -1;
            }
            var mesh = Instantiate(src);
            int n = src.subMeshCount;
            var keep = new List<int>[n]; var moved = new List<int>[Extra];
            for (int k = 0; k < Extra; k++) moved[k] = new List<int>();
            Material[] ms = r.sharedMaterials;
            for (int sm = 0; sm < n; sm++)
            {
                keep[sm] = new List<int>();
                string name = sm < ms.Length && ms[sm] != null ? ms[sm].name : "";
                int[] t = src.GetTriangles(sm);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int to = -1;
                    if (name.StartsWith("Skin") || name.StartsWith("Socks"))
                    {
                        int a = part[t[i]], b = part[t[i + 1]], c = part[t[i + 2]];
                        to = a == b || a == c ? a : b == c ? b : -1;
                    }
                    var list = to < 0 ? keep[sm] : moved[to];
                    list.Add(t[i]); list.Add(t[i + 1]); list.Add(t[i + 2]);
                }
            }
            mesh.subMeshCount = n + Extra;
            for (int sm = 0; sm < n; sm++) mesh.SetTriangles(keep[sm], sm);
            for (int k = 0; k < Extra; k++) mesh.SetTriangles(moved[k], n + k);
            Smooth(mesh);
            return Cuts[key] = new Cut { Mesh = mesh, Parts = n };
        }

        // Vertices that share a place get one shared normal (soft shading instead of facets).
        static void Smooth(Mesh m)
        {
            Vector3[] p = m.vertices, nr = m.normals;
            if (nr.Length != p.Length) return;
            var sum = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < p.Length; i++) { sum.TryGetValue(p[i], out Vector3 s); sum[p[i]] = s + nr[i]; }
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 s = sum[p[i]].normalized;
                if (Vector3.Dot(s, nr[i]) > 0.35f) nr[i] = s;       // sharp edges stay sharp
            }
            m.normals = nr;
        }

        // 'look' picks the clothes; the player passes -1: navy shirt, black trousers.
        public static void Dress(GameObject person, bool woman, int look, float height, bool school = false)
        {
            var o = person.AddComponent<Outfit>();
            o._root = person.transform.parent;
            o._scale = height / 1.75f;
            int a = look < 0 ? 0 : look;
            bool real = person.name == "eric" || person.name == "nathan" || person.name == "carla";
            if (real)                                      // photo-textured scanned man: no recolouring, only the skullcap
            {
                foreach (Transform t in person.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("head_0")) { o._head = t; break; }
                if (o._head != null && look != 99)
                {
                    GameObject dp = person.name == "carla" ? Scarf(Atlas[a % Atlas.Length][3], Atlas[a % Atlas.Length][2]) : Doppi();
                    dp.transform.SetParent(o._root, false);
                    o._cap = dp.transform; o._cap.localScale = Vector3.one * o._scale * 1.05f; o._lift = person.name == "carla" ? 0.135f : 0.12f;
                }
                return;
            }
            Color[] set = Atlas[a % Atlas.Length];
            Color top = woman ? set[1] : look < 0 ? new Color(0.09f, 0.16f, 0.32f) : Shirts[a % Shirts.Length];
            Color bottom = woman ? set[1] * 0.6f : look < 0 ? Trousers[0] : Trousers[(a / 2) % Trousers.Length];
            if (school)                                                      // school uniform: boys a dark suit and trousers, girls a burgundy dress
            {
                if (woman) { set = new[] { set[0], new Color(0.40f, 0.06f, 0.11f), new Color(0.95f, 0.95f, 0.95f), new Color(0.97f, 0.97f, 0.97f) }; top = set[1]; bottom = new Color(0.15f, 0.12f, 0.12f); }
                else { top = new Color(0.06f, 0.07f, 0.12f); bottom = new Color(0.05f, 0.05f, 0.07f); }
            }
            foreach (Renderer r in person.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue;
                    string n = ms[i].name;
                    if (n.StartsWith("Skin")) ms[i] = Tint(ms[i], new Color(0.86f, 0.63f, 0.47f));
                    if (woman)
                    {
                        if (n.StartsWith("Red")) ms[i] = Tint(ms[i], new Color(0.06f, 0.04f, 0.035f));      // her hair
                        else if (n.StartsWith("LimeGreen")) ms[i] = Tint(ms[i], set[1]);                   // the dress
                        else if (n.StartsWith("Gold")) ms[i] = Tint(ms[i], set[2]);                         // the belt
                    }
                    else
                    {
                        if (n.StartsWith("Shirt")) ms[i] = Tint(ms[i], top);
                        else if (n.StartsWith("Pants")) ms[i] = Tint(ms[i], bottom);
                        else if (n.StartsWith("Hair")) ms[i] = Tint(ms[i], new Color(0.07f, 0.05f, 0.04f));
                    }
                }
                if (r is SkinnedMeshRenderer smr && ms.Length > 0 && ms[0] != null)
                {
                    smr.sharedMaterials = ms;
                    Cut cut = Restyle(smr);
                    var all = new Material[cut.Parts + Extra];
                    for (int i = 0; i < cut.Parts; i++) all[i] = ms[Mathf.Min(i, ms.Length - 1)];
                    Material any = ms[0];
                    all[cut.Parts + Sleeves] = Tint(any, top);
                    all[cut.Parts + Legs] = Tint(any, bottom);                        // women: trousers under the dress
                    all[cut.Parts + Shoes] = Tint(any, new Color(0.05f, 0.04f, 0.04f));
                    smr.sharedMesh = cut.Mesh;
                    smr.sharedMaterials = all;
                }
                else r.sharedMaterials = ms;
            }

            Transform head = null;
            foreach (Transform t in person.GetComponentsInChildren<Transform>(true)) if (t.name == "Head") { head = t; break; }
            if (head == null) return;
            o._head = head;
            GameObject cap = woman ? Scarf(school ? new Color(0.97f, 0.97f, 0.97f) : Atlas[a % Atlas.Length][3], school ? new Color(0.40f, 0.06f, 0.11f) : Atlas[a % Atlas.Length][2]) : Doppi();
            cap.transform.SetParent(o._root, false);
            o._cap = cap.transform;
            o._cap.localScale = Vector3.one * o._scale;
            o._lift = woman ? 0.14f : 0.145f;
        }

        // Black skullcap with white embroidered diamonds on its four sides.
        static GameObject Doppi()
        {
            var cap = new GameObject("Doppi").transform;
            var black = new MeshBuilder(); var white = new MeshBuilder();
            black.Blob(new Vector3(0, 0.015f, 0), new Vector3(0.112f, 0.075f, 0.118f), 14, 6, Vector2.zero, 3, 0f);
            black.Tube(new Vector3(0, -0.03f, 0), Quaternion.identity, 0.114f, 0.117f, 0.05f, 16, Vector2.zero);
            for (int k = 0; k < 4; k++)
            {
                Quaternion q = Quaternion.Euler(0, k * 90f + 45f, 0);       // one over each temple and behind, none sticking out ahead
                white.Box(q * new Vector3(0, -0.004f, 0.1148f), new Vector3(0.017f, 0.017f, 0.002f), q * Quaternion.Euler(0, 0, 45f), Vector2.zero);
            }
            CarParts.Add(cap, "cap", black, Mats.Lit(new Color(0.03f, 0.03f, 0.04f), 0.3f), false);
            CarParts.Add(cap, "embroidery", white, Mats.Lit(new Color(0.95f, 0.95f, 0.92f), 0.2f), false);
            return cap.gameObject;
        }

        // Headscarf: covers the hair and falls behind the shoulders; the face stays open.
        static GameObject Scarf(Color cloth, Color trim)
        {
            var sc = new GameObject("Scarf").transform;
            var a = new MeshBuilder(); var b = new MeshBuilder();
            a.Blob(new Vector3(0, 0.035f, -0.022f), new Vector3(0.112f, 0.072f, 0.118f), 18, 10, Vector2.zero, 11, 0.01f);
            a.Box(new Vector3(0, -0.035f, -0.112f), new Vector3(0.11f, 0.13f, 0.022f), Quaternion.Euler(14f, 0, 0), Vector2.zero);     // the tied ends
            b.Box(new Vector3(0, 0.052f, 0.082f), new Vector3(0.15f, 0.014f, 0.03f), Quaternion.Euler(-35f, 0, 0), Vector2.zero);      // trim over the forehead
            CarParts.Add(sc, "cloth", a, Mats.Lit(cloth, 0.15f), false);
            CarParts.Add(sc, "trim", b, Mats.Lit(trim, 0.2f), false);
            return sc.gameObject;
        }

        void OnDisable() { if (_cap != null) _cap.gameObject.SetActive(false); }      // the person was hidden (went into school, a house): the cap goes too
        void OnEnable() { if (_cap != null) _cap.gameObject.SetActive(true); }

        void LateUpdate()
        {
            if (_cap == null || _head == null) return;
            bool show = gameObject.activeInHierarchy;
            if (_cap.gameObject.activeSelf != show) _cap.gameObject.SetActive(show);
            // Keep the cap level whatever the head bone does: only follow its position.
            _cap.position = _head.position + _root.up * (_lift * _scale);
            _cap.rotation = _root.rotation;
        }

    }
}
