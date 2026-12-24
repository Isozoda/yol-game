using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // "Парвоз": a smooth drone / bird flight over the village, one unbroken path through the main places.
    // It only moves the camera (the follow camera is switched off meanwhile); the world keeps living underneath.
    public sealed class DroneFlight : MonoBehaviour
    {
        public static DroneFlight Instance { get; private set; }
        public bool Active { get; private set; }
        public float StartOffset; public bool High; public float SpeedScale = 1f; public string NearName = ""; public float NearDist = 9999f;
        readonly List<string> _names = new List<string>();
                              // metres along the route (for captures)

        World _w; Camera _cam; Canvas _hud; GameObject _exit;
        readonly List<Vector2> _route = new List<Vector2>();      // map coordinates, sampled finely
        readonly List<float> _cum = new List<float>();
        readonly Dictionary<Vector2, string> _nameOf = new Dictionary<Vector2, string>();
        static string StopName(PlaceData p)
        {
            switch (p.kind)
            {
                case "school": return "Мактаб";
                case "hospital": return "Беморхона";
                case "mosque": return string.IsNullOrEmpty(p.name) ? "Масҷид" : p.name;
                case "stadium": return "Варзишгоҳ";
                case "shop": return p.name == "Магазин" ? "Магазин" : "Мағозаи " + (p.name == "Odil" ? "Одил" : p.name == "Акай Хизрали" ? "акаи Хизрали" : p.name);
            }
            return p.name == "Хонаи мо" ? "Хонаи ман" : p.name == "Аэропорт" ? "Фурудгоҳ" : p.name;
        }
        readonly List<Vector2> _stops = new List<Vector2>();
        Vector2 _centre;
        float _s, _v, _vVel, _alt, _altVel, _yaw, _yawVel, _pitch, _pitchVel, _roll, _rollVel, _yawPrev, _t;
        bool _init;

        public static DroneFlight Create(World w, Transform parent)
        {
            var go = new GameObject("DroneFlight"); go.transform.SetParent(parent, false);
            var d = go.AddComponent<DroneFlight>(); d._w = w; Instance = d; d.BuildRoute();
            return d;
        }

        // ---- route: the important places, in a loop around the village, joined by a centripetal Catmull-Rom curve ----
        void BuildRoute()
        {
            var want = new List<Vector2>();
            Vector2 home = Vector2.zero; bool haveHome = false;
            foreach (var p in _w.Map.places)
            {
                bool key = p.kind == "school" || p.kind == "hospital" || p.kind == "mosque" || p.kind == "stadium" || p.kind == "shop" && p.name != "Ларёк"
                           || p.name == "Хонаи мо" || p.name == "Ҷамоати деҳоти Ёл" || p.name == "Дидбонгоҳи сарҳадӣ" || p.name == "Аэропорт";
                if (!key) continue;
                var q = new Vector2(p.x, p.z); want.Add(q); _nameOf[q] = StopName(p);
                if (p.name == "Хонаи мо") { home = q; haveHome = true; }
            }
            if (want.Count < 3) return;
            foreach (var q in want) _centre += q; _centre /= want.Count;
            want.Sort((a, b) => Mathf.Atan2(a.y - _centre.y, a.x - _centre.x).CompareTo(Mathf.Atan2(b.y - _centre.y, b.x - _centre.x)));
            if (haveHome) { int i0 = 0; float bd = 1e9f; for (int i = 0; i < want.Count; i++) { float d = (want[i] - home).sqrMagnitude; if (d < bd) { bd = d; i0 = i; } } want.AddRange(want.GetRange(0, i0)); want.RemoveRange(0, i0); }
            // pull the outermost points slightly inwards so the camera crosses over the village rather than skirting round it
            _stops.AddRange(want);
            int n = want.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = want[(i + n - 1) % n], p1 = want[i], p2 = want[(i + 1) % n], p3 = want[(i + 2) % n];
                float d01 = Mathf.Sqrt((p1 - p0).magnitude), d12 = Mathf.Sqrt((p2 - p1).magnitude), d23 = Mathf.Sqrt((p3 - p2).magnitude);
                if (d01 < 1e-3f) d01 = 1; if (d12 < 1e-3f) d12 = 1; if (d23 < 1e-3f) d23 = 1;
                Vector2 m1 = (p1 - p0) / d01 - (p2 - p0) / (d01 + d12) + (p2 - p1) / d12; m1 *= d12;
                Vector2 m2 = (p2 - p1) / d12 - (p3 - p1) / (d12 + d23) + (p3 - p2) / d23; m2 *= d12;
                int steps = Mathf.Max(8, Mathf.CeilToInt((p2 - p1).magnitude / 12f));
                for (int k = 0; k < steps; k++)
                {
                    float t = k / (float)steps, t2 = t * t, t3 = t2 * t;
                    _route.Add((2 * t3 - 3 * t2 + 1) * p1 + (t3 - 2 * t2 + t) * m1 + (-2 * t3 + 3 * t2) * p2 + (t3 - t2) * m2);
                }
            }
            float acc = 0; _cum.Add(0);
            for (int i = 1; i <= _route.Count; i++) { acc += (_route[i % _route.Count] - _route[i - 1]).magnitude; _cum.Add(acc); }
        }

        public float RouteLength => Length;
        float Length => _cum.Count > 0 ? _cum[_cum.Count - 1] : 0f;
        Vector2 At(float s)
        {
            float L = Length; s = ((s % L) + L) % L;
            int lo = 0, hi = _cum.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (_cum[mid] <= s) lo = mid; else hi = mid; }
            float t = (s - _cum[lo]) / Mathf.Max(1e-4f, _cum[hi] - _cum[lo]);
            return Vector2.Lerp(_route[lo % _route.Count], _route[hi % _route.Count], t);
        }
        float NearestStop(Vector2 p, out Vector2 stop)
        {
            float best = 1e9f; stop = _centre;
            foreach (var q in _stops) { float d = (q - p).magnitude; if (d < best) { best = d; stop = q; } }
            return best;
        }
        float Ground(Vector2 p) => _w.Heights.Sample(p.x, p.y) - YolSpace.BaseH;

        public void Begin()
        {
            if (_route.Count < 8 || Active) return;
            Active = true; _init = false; _t = 0;
            _cam = YolGame.Instance.Cam.GetComponent<Camera>();
            YolGame.Instance.Cam.enabled = false;
            var hud = GameObject.Find("HUD"); _hud = hud != null ? hud.GetComponent<Canvas>() : null;
            if (_hud != null) _hud.enabled = false;
            if (_exit == null) MakeExit();
            _exit.SetActive(string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("YOL_CAPTURE_DIR")));
            _w.EnterFreeRoam();                     // the village keeps living while we fly
            _s = StartOffset; _v = 6f; _vVel = 0;
        }

        public void End()
        {
            if (!Active) return;
            Active = false; if (_exit != null) _exit.SetActive(false);
            if (_hud != null) _hud.enabled = true;
            YolGame.Instance.Cam.enabled = true;
            _cam.nearClipPlane = 0.3f;
            MenuUi.Instance.ShowGarage();
        }

        void MakeExit()
        {
            _exit = new GameObject("DroneExit", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = _exit.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 500;
            var sc = _exit.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1600, 720); sc.matchWidthOrHeight = 0.5f;
            Button b = GarageUi.MakeButton(_exit.transform, "✕  ХАТМ", new Color(0, 0, 0, 0.45f), 34, out Text _);
            var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1); rt.anchoredPosition = new Vector2(-30, -30); rt.sizeDelta = new Vector2(220, 70);
            b.onClick.AddListener(End);
        }

        void LateUpdate()
        {
            if (!Active || _w == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f); _t += dt;
            var kb = Keyboard.current; if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) { End(); return; }
            Vector2 p = At(_s); float dMin = NearestStop(p, out Vector2 stop);

            // speed: cruise between places, slow down gently when passing one
            float vTarget = Mathf.Lerp(9f, 24f, Mathf.SmoothStep(0f, 1f, dMin / 170f)) * SpeedScale;
            _v = Mathf.SmoothDamp(_v, vTarget, ref _vVel, 1.6f);
            _s += _v * dt; p = At(_s);
            dMin = NearestStop(p, out stop);
            NearDist = dMin; NearName = _nameOf.TryGetValue(stop, out string nn) ? nn : "";

            // height: stay clear of the terrain ahead, come lower near a place
            float ahead = Ground(p);
            for (int k = 1; k <= 4; k++) ahead = Mathf.Max(ahead, Ground(At(_s + k * 30f)));
            float clearance = High ? Mathf.Lerp(75f, 115f, Mathf.SmoothStep(0f, 1f, dMin / 200f)) : Mathf.Lerp(24f, 52f, Mathf.SmoothStep(0f, 1f, dMin / 200f));
            float altTarget = ahead + clearance;
            if (!_init) _alt = altTarget;
            _alt = Mathf.SmoothDamp(_alt, altTarget, ref _altVel, 1.8f);

            // where to look: ahead along the path, drifting towards the nearest place when close, and a little towards the village centre otherwise
            Vector2 T = (At(_s + 25f) - p).normalized;
            Vector2 lookAhead = p + T * (High ? 260f : 90f);
            float near = 1f - Mathf.SmoothStep(0f, 1f, dMin / 150f);
            Vector2 look = Vector2.Lerp(lookAhead, _centre, 0.28f * (1f - near));
            look = Vector2.Lerp(look, stop, 0.85f * near);
            Vector3 camPos = new Vector3(p.x, _alt, -p.y);
            Vector3 lookPos = new Vector3(look.x, Ground(look) + 3f, -look.y);
            Vector3 dir = lookPos - camPos;
            float yawT = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitchT = Mathf.Clamp(Mathf.Atan2(-dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg, High ? 4f : 9f, High ? 24f : 42f);
            if (!_init) { _yaw = yawT; _pitch = pitchT; _yawPrev = _yaw; _init = true; }
            _yaw = Mathf.SmoothDampAngle(_yaw, yawT, ref _yawVel, 1.3f);
            _pitch = Mathf.SmoothDamp(_pitch, pitchT, ref _pitchVel, 1.1f);
            float yawRate = Mathf.DeltaAngle(_yawPrev, _yaw) / Mathf.Max(dt, 1e-3f); _yawPrev = _yaw;
            _roll = Mathf.SmoothDamp(_roll, Mathf.Clamp(-yawRate * 0.55f, -11f, 11f), ref _rollVel, 0.6f);

            _cam.transform.SetPositionAndRotation(camPos, Quaternion.Euler(_pitch, _yaw, _roll));
            _cam.nearClipPlane = 0.6f;
        }
    }
}
