using System.Collections.Generic;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Farm animals (cows, goats, sheep) drawn as simple low-poly bodies, and the pupils / shepherd as people.
    // The animals are generated for the game: they are not the real animals of any real family.
    public sealed class AnimalView : MonoBehaviour
    {
        static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();
        Animal _a; Transform _body; MeshRenderer _mr; MeshFilter _mf; Camera _cam; float _phase;
        Transform[] _legs; bool _near; float _swing; GameObject _ram;
        static GameObject _ramTpl; static bool _ramTried;

        // Realistic woolly ram (Sketchfab, CC BY, see docs/ASSET_LICENSES.md): a static mesh, so it only bobs and tilts while walking.
        static GameObject MakeRam(Transform parent)
        {
            if (_ramTpl == null && !_ramTried)
            {
                _ramTried = true;
                var ta = Resources.Load<TextAsset>("Animals/ram");
                if (ta != null) { try { _ramTpl = GlbLoader.Load(ta.bytes, "ram"); _ramTpl.SetActive(false); Object.DontDestroyOnLoad(_ramTpl); } catch (System.Exception e) { Debug.LogWarning("Ram: " + e.Message); } }
            }
            if (_ramTpl == null) return null;
            var g = Object.Instantiate(_ramTpl, parent, false); g.name = "ram"; g.SetActive(true);
            var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { Object.Destroy(g); return null; }
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float sc = 1.35f; g.transform.localScale = Vector3.one * sc; g.transform.localRotation = Quaternion.Euler(0, 180, 0);
            g.transform.localPosition = new Vector3(0, -(b.min.y - parent.position.y) * sc, 0);
            foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        public static void CreateAll(World w, Transform parent)
        {
            var group = new GameObject("Animals").transform; group.SetParent(parent, false);
            foreach (Herd h in w.Herds) foreach (Animal a in h.Animals)
            {
                var go = new GameObject(a.Kind == 0 ? "Cow" : a.Kind == 1 ? "Goat" : a.Kind == 3 ? "Donkey" : "Sheep");
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = MeshFor(a.Kind);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mats.Lit(ColourFor(a), 0.1f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var v = go.AddComponent<AnimalView>(); v._mf = go.GetComponent<MeshFilter>(); v._a = a; v._body = go.transform; v._mr = mr; v._phase = a.Look * 0.9f;
                if (a.Kind == 2 && a.Look % 4 == 0) { v._ram = MakeRam(go.transform); if (v._ram != null) mr.enabled = false; }
            }
        }

        static Color ColourFor(Animal a)
        {
            if (a.Kind == 0) { Color[] c = { new Color(0.10f, 0.09f, 0.09f), new Color(0.45f, 0.26f, 0.15f), new Color(0.82f, 0.78f, 0.70f), new Color(0.30f, 0.20f, 0.14f), new Color(0.62f, 0.50f, 0.38f), new Color(0.18f, 0.15f, 0.13f) }; return c[a.Look % 6]; }
            if (a.Kind == 3) { Color[] d = { new Color(0.42f, 0.38f, 0.34f), new Color(0.55f, 0.50f, 0.45f), new Color(0.30f, 0.27f, 0.25f) }; return d[a.Look % 3]; }
            if (a.Kind == 1) { Color[] c = { new Color(0.12f, 0.1f, 0.09f), new Color(0.50f, 0.34f, 0.22f), new Color(0.88f, 0.85f, 0.80f), new Color(0.35f, 0.28f, 0.22f), new Color(0.68f, 0.58f, 0.46f), new Color(0.2f, 0.17f, 0.15f) }; return c[a.Look % 6]; }
            Color[] s = { new Color(0.86f, 0.83f, 0.76f), new Color(0.80f, 0.76f, 0.68f), new Color(0.90f, 0.88f, 0.83f), new Color(0.55f, 0.47f, 0.38f), new Color(0.84f, 0.80f, 0.72f), new Color(0.74f, 0.70f, 0.62f) };
            return s[a.Look % 6];
        }

        static Mesh MeshFor(int kind, bool legs = true)
        {
            int key = kind + (legs ? 0 : 100);
            if (Meshes.TryGetValue(key, out Mesh m)) return m;
            var mb = new MeshBuilder(); Vector2 uv = Vector2.zero;
            float k = kind == 0 ? 1f : kind == 1 ? 0.58f : kind == 3 ? 0.8f : 0.62f;          // size relative to a cow
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z) * k;
            Vector3 R(float x, float y, float z) => new Vector3(x, y, z) * k;
            bool woolly = kind == 2;
            // body: chest and hindquarters as two rounded volumes, belly between them
            mb.Ellipsoid(P(0, 1.02f, 0.30f), R(0.40f, 0.42f, 0.55f) * (woolly ? 1.12f : 1f), 14, 8, uv);
            mb.Ellipsoid(P(0, 1.00f, -0.30f), R(0.38f, 0.40f, 0.55f) * (woolly ? 1.12f : 1f), 14, 8, uv);
            // neck and head (head lower and longer, with a snout)
            mb.Ellipsoid(P(0, 1.22f, 0.84f), R(0.17f, 0.24f, 0.30f), 10, 6, uv);
            mb.Ellipsoid(P(0, 1.18f, 1.18f), R(0.14f, 0.16f, 0.24f), 10, 6, uv);
            mb.Ellipsoid(P(0, 1.10f, 1.42f), R(0.09f, 0.09f, 0.12f), 8, 5, uv);
            // ears
            foreach (float sx in new[] { -1f, 1f })
            {
                bool donkey = kind == 3;
                mb.Box(P(sx * 0.15f, 1.36f, 1.10f), R(0.05f, donkey ? 0.32f : 0.10f, 0.14f), Quaternion.Euler(donkey ? -8 : -10, 0, sx * (donkey ? 14 : 55)), uv);
            }
            // legs: tapered, with a thicker top
            if (legs) foreach (var (sx, sz) in new[] { (-1, 1), (1, 1), (-1, -1), (1, -1) })
            {
                mb.Tube(P(sx * 0.21f, 0f, sz * 0.52f), Quaternion.identity, 0.045f * k, 0.065f * k, 0.80f * k, 7, uv);
                mb.Ellipsoid(P(sx * 0.21f, 0.80f, sz * 0.52f), R(0.10f, 0.14f, 0.12f), 7, 5, uv);
            }
            mb.Tube(P(0, 0.93f, -0.82f), Quaternion.Euler(18, 0, 0), 0.035f * k, 0.02f * k, 0.50f * k, 6, uv);          // tail
            if (kind == 0)
            {
                foreach (float sx in new[] { -1f, 1f }) mb.Box(P(sx * 0.19f, 1.38f, 1.04f), R(0.20f, 0.04f, 0.04f), Quaternion.Euler(0, 0, sx * 25), uv);       // horns
                mb.Ellipsoid(P(0, 0.62f, -0.55f), R(0.13f, 0.10f, 0.14f), 8, 5, uv);                                                                            // udder
            }
            if (kind == 1)
            {
                foreach (float sx in new[] { -1f, 1f }) mb.Box(P(sx * 0.07f, 1.52f, 1.02f), R(0.03f, 0.26f, 0.03f), Quaternion.Euler(-28, 0, sx * 8), uv);        // horns
                mb.Box(P(0, 0.96f, 1.30f), R(0.04f, 0.12f, 0.04f), Quaternion.identity, uv);                                                                    // beard
            }
            return Meshes[key] = mb.ToMesh("animal" + key);
        }

        static Mesh LegMesh(int kind)
        {
            int key = 200 + kind;
            if (Meshes.TryGetValue(key, out Mesh m)) return m;
            var mb = new MeshBuilder(); Vector2 uv = Vector2.zero;
            float k = kind == 0 ? 1f : kind == 1 ? 0.58f : kind == 3 ? 0.8f : 0.62f;
            mb.Tube(new Vector3(0, -0.80f, 0) * k, Quaternion.identity, 0.045f * k, 0.065f * k, 0.80f * k, 7, uv);
            mb.Ellipsoid(Vector3.zero, new Vector3(0.10f, 0.14f, 0.12f) * k, 7, 5, uv);
            return Meshes[key] = mb.ToMesh("leg" + kind);
        }

        void BuildLegs()
        {
            float k = _a.Kind == 0 ? 1f : _a.Kind == 1 ? 0.58f : _a.Kind == 3 ? 0.8f : 0.62f;
            _legs = new Transform[4]; int i = 0;
            foreach (var (sx, sz) in new[] { (-1, 1), (1, 1), (-1, -1), (1, -1) })
            {
                var go = new GameObject("Leg"); go.transform.SetParent(_body, false);
                go.transform.localPosition = new Vector3(sx * 0.21f, 0.80f, sz * 0.52f) * k;
                go.AddComponent<MeshFilter>().sharedMesh = LegMesh(_a.Kind);
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mr.sharedMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _legs[i++] = go.transform;
            }
        }

        void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            bool show = _a.Visible;
            Vector3 p = YolSpace.ToUnity(_a.M.Pos, _a.M.Y);
            if (show && _cam != null && (p - _cam.transform.position).sqrMagnitude > 160f * 160f) show = false;     // far animals are not drawn
            if (_ram != null) { if (_ram.activeSelf != show) _ram.SetActive(show); }
            else if (_mr.enabled != show) _mr.enabled = show;
            if (!show) { if (_near) { _near = false; _mf.sharedMesh = MeshFor(_a.Kind, true); if (_legs != null) foreach (var l in _legs) l.gameObject.SetActive(false); } return; }
            if (_ram != null)
            {
                _phase += Time.deltaTime * (_a.M.Moving ? 7f : 0.8f);
                float rb = _a.M.Moving ? Mathf.Abs(Mathf.Sin(_phase)) * 0.045f : 0f;
                float rg = !_a.M.Moving && _a.Phase == 2 ? 18f + Mathf.Sin(_phase * 0.6f) * 6f : 0f;
                _body.SetPositionAndRotation(p + Vector3.up * rb, YolSpace.Rot(_a.M.Heading) * Quaternion.Euler(rg, 0, _a.Down > 0 ? 90f : _a.M.Moving ? Mathf.Sin(_phase) * 2.5f : 0f));
                return;
            }
            bool near = (p - _cam.transform.position).sqrMagnitude < 45f * 45f;
            if (near != _near)
            {
                _near = near;
                if (near && _legs == null) BuildLegs();
                _mf.sharedMesh = MeshFor(_a.Kind, !near);
                if (_legs != null) foreach (var l in _legs) l.gameObject.SetActive(near);
            }
            _phase += Time.deltaTime * (_a.M.Moving ? 7f : 0.8f);
            float bob = _a.M.Moving ? Mathf.Abs(Mathf.Sin(_phase)) * 0.045f : 0f;
            float graze = !_a.M.Moving && _a.Phase == 2 ? 18f + Mathf.Sin(_phase * 0.6f) * 6f : 0f;      // head down: tilt forward while grazing
            if (_near && _legs != null)
            {
                _swing = Mathf.MoveTowards(_swing, _a.M.Moving ? 1f : 0f, Time.deltaTime * 4f);
                float ang = Mathf.Sin(_phase) * 30f * _swing;
                _legs[0].localRotation = Quaternion.Euler(ang, 0, 0); _legs[3].localRotation = Quaternion.Euler(ang, 0, 0);        // diagonal pairs, like a walking animal
                _legs[1].localRotation = Quaternion.Euler(-ang, 0, 0); _legs[2].localRotation = Quaternion.Euler(-ang, 0, 0);
            }
            _body.SetPositionAndRotation(p + Vector3.up * bob, YolSpace.Rot(_a.M.Heading) * Quaternion.Euler(graze, 0, _a.Down > 0 ? 90f : _a.M.Moving ? Mathf.Sin(_phase) * 2.5f : 0f));
        }
    }
}

namespace Yol.Game
{
    // Grey smoke from the bonnet of a crashed stolen car; thick and black once it is wrecked.
    public sealed class CarDamage : UnityEngine.MonoBehaviour
    {
        public Yol.Core.CarSim Sim;
        UnityEngine.ParticleSystem _ps;
        void Awake()
        {
            var go = new UnityEngine.GameObject("Smoke", typeof(UnityEngine.ParticleSystem));
            go.transform.SetParent(transform, false); go.transform.localPosition = new UnityEngine.Vector3(0, 1.05f, 1.5f);
            _ps = go.GetComponent<UnityEngine.ParticleSystem>();
            var main = _ps.main; main.loop = true; main.startLifetime = new UnityEngine.ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new UnityEngine.ParticleSystem.MinMaxCurve(0.6f, 1.4f); main.startSize = new UnityEngine.ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.simulationSpace = UnityEngine.ParticleSystemSimulationSpace.World; main.gravityModifier = -0.12f; main.maxParticles = 80;
            var sh = _ps.shape; sh.shapeType = UnityEngine.ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.25f; sh.rotation = new UnityEngine.Vector3(-90, 0, 0);
            var size = _ps.sizeOverLifetime; size.enabled = true; size.size = new UnityEngine.ParticleSystem.MinMaxCurve(1f, UnityEngine.AnimationCurve.Linear(0, 0.5f, 1, 2.4f));
            var col = _ps.colorOverLifetime; col.enabled = true;
            var g = new UnityEngine.Gradient();
            g.SetKeys(new[] { new UnityEngine.GradientColorKey(UnityEngine.Color.white, 0), new UnityEngine.GradientColorKey(UnityEngine.Color.white, 1) },
                      new[] { new UnityEngine.GradientAlphaKey(0f, 0f), new UnityEngine.GradientAlphaKey(0.8f, 0.15f), new UnityEngine.GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<UnityEngine.ParticleSystemRenderer>();
            var m = UnityEngine.Resources.Load<UnityEngine.Material>("Materials/YolSmoke");
            r.sharedMaterial = m != null ? m : Mats.Unlit(new UnityEngine.Color(0.5f, 0.5f, 0.5f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var em = _ps.emission; em.rateOverTime = 0;
            _ps.Play();
        }
        void LateUpdate()
        {
            if (Sim == null || _ps == null) return;
            float dmg = Sim.Owned || Sim.Ai || Sim.Police ? 0f : UnityEngine.Mathf.Clamp01((55f - Sim.Health) / 55f);
            var em = _ps.emission; em.rateOverTime = dmg * 22f + (Sim.Wrecked ? 10f : 0f);
            var main = _ps.main; main.startColor = Sim.Wrecked ? new UnityEngine.Color(0.12f, 0.12f, 0.12f, 1f) : new UnityEngine.Color(0.55f, 0.55f, 0.55f, 1f);
        }
    }
}
