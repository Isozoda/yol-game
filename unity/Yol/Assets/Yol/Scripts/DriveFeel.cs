using System.Collections.Generic;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // What you see and feel while driving: tyre marks, smoke and dust, the phone's buzz, the screen shake,
    // the darkened edges at speed. It only reads the car; it never changes how it drives.
    public sealed class DriveFeel : MonoBehaviour
    {
        public static DriveFeel Instance { get; private set; }
        public float Shake;                         // 0..1, set by knocks and falling off quickly

        World _w; GameInput _in;
        readonly List<TrailRenderer> _free = new List<TrailRenderer>();
        readonly List<(TrailRenderer t, float until)> _cooling = new List<(TrailRenderer, float)>();
        readonly TrailRenderer[] _mark = new TrailRenderer[2];
        ParticleSystem[] _smoke = new ParticleSystem[2]; readonly float[] _puff = new float[2];
        double _bumpSeen; int _hitsSeen, _stateSeen; bool _wasParking;
        Material _markMat;

        public static DriveFeel Create(World w, GameInput input, Transform parent)
        {
            var go = new GameObject("DriveFeel");
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<DriveFeel>();
            Instance = f; f._w = w; f._in = input;
            f._markMat = Mats.Unlit(new Color(0.03f, 0.03f, 0.035f));
            for (int i = 0; i < 2; i++) f._smoke[i] = f.MakeSmoke();
            return f;
        }

        ParticleSystem MakeSmoke()
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.maxParticles = 60; main.gravityModifier = -0.04f;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            Material m = Resources.Load<Material>("Materials/YolSmoke");
            r.sharedMaterial = m != null ? m : Mats.Unlit(new Color(0.8f, 0.8f, 0.8f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();                                            // always running; puffs are emitted by hand
            return ps;
        }

        TrailRenderer TakeMark()
        {
            for (int i = _cooling.Count - 1; i >= 0; i--)
                if (Time.time > _cooling[i].until) { _free.Add(_cooling[i].t); _cooling.RemoveAt(i); }
            TrailRenderer t;
            if (_free.Count > 0) { t = _free[_free.Count - 1]; _free.RemoveAt(_free.Count - 1); t.Clear(); }
            else if (transform.childCount < 40)
            {
                var go = new GameObject("Mark");
                go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.Euler(90, 0, 0);       // lies flat on the ground
                t = go.AddComponent<TrailRenderer>();
                t.alignment = LineAlignment.TransformZ; t.time = 14f; t.minVertexDistance = 0.25f;
                t.startWidth = t.endWidth = 0.20f; t.sharedMaterial = _markMat;
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.numCapVertices = 0;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
                t.colorGradient = fade;
            }
            else return null;
            t.emitting = true;
            return t;
        }

        void Release(int i)
        {
            if (_mark[i] == null) return;
            _mark[i].emitting = false;
            _cooling.Add((_mark[i], Time.time + 15f));
            _mark[i] = null;
        }

        void LateUpdate()
        {
            Shake = Mathf.MoveTowards(Shake, 0f, Time.deltaTime * 2.2f);
            bool active = _w != null && _w.PlayerCar >= 0 && _w.Mode != GameMode.Menu;
            if (!active)
            {
                Release(0); Release(1);
                
                if (EnvironmentBuilder.Vignette != null) EnvironmentBuilder.Vignette.intensity.value = 0.22f;
                return;
            }
            CarSim c = _w.Cars[_w.PlayerCar];
            float v = c.Vel.Length();
            Vector2 fwd = new Vector2(c.Forward.X, c.Forward.Y), right = new Vector2(c.Right.X, c.Right.Y);
            bool skid = v > 3f && (c.Sliding || c.HandbrakeOn || (c.Braking && c.ForwardSpeed > 11f));
            for (int i = 0; i < 2; i++)
            {
                var m = new System.Numerics.Vector2(c.Pos.X, c.Pos.Y) - c.Forward * (CarSim.Wheelbase * 0.5f) + c.Right * ((i == 0 ? -1f : 1f) * CarSim.Track * 0.5f);
                Vector3 p = YolSpace.ToUnity(m, c.Y) + Vector3.up * 0.04f;
                if (skid && _mark[i] == null) _mark[i] = TakeMark();
                if (!skid) Release(i);
                if (_mark[i] != null) _mark[i].transform.position = p;
                // Smoke while skidding; dust when driving fast off the tarmac.
                bool dust = !skid && c.Surface != Surface.Asphalt && v > 6f;
                var main = _smoke[i].main; var em = _smoke[i].emission;
                _smoke[i].transform.position = p + Vector3.up * 0.1f;
                main.startColor = skid ? new Color(0.92f, 0.92f, 0.94f, 0.9f) : new Color(0.66f, 0.55f, 0.42f, 0.7f);
                float rate = skid ? 45f : dust ? Mathf.Clamp(v * 1.6f, 0f, 26f) : 0f;
                _puff[i] += rate * Time.deltaTime;
                int n = (int)_puff[i]; _puff[i] -= n;
                if (n > 0)
                {
                    var ep = new ParticleSystem.EmitParams { startColor = skid ? new Color(0.92f, 0.92f, 0.94f, 0.9f) : new Color(0.66f, 0.55f, 0.42f, 0.7f) };
                    _smoke[i].Emit(ep, n);
                }
            }

            // Knocks: a buzz, a thud, and a shake of the screen.
            if (c.LastBump > _bumpSeen && _w.Time - c.LastBump < 0.25)
            {
                float strength = Mathf.Clamp01(v / 9f);
                Haptics.Pulse(Mathf.RoundToInt(Mathf.Lerp(25, 70, strength)), Mathf.RoundToInt(Mathf.Lerp(90, 230, strength)));
                EngineSound.Thump(0.35f + strength * 0.65f);
                Shake = Mathf.Max(Shake, 0.35f + 0.65f * strength);
            }
            _bumpSeen = c.LastBump;
            if (_w.Mode == GameMode.Parking)
            {
                if (_w.Hits > _hitsSeen) { Haptics.Pulse(55, 200); EngineSound.Tock(); Shake = Mathf.Max(Shake, 0.35f); }
                if (_w.SessionState != _stateSeen)
                {
                    if (_w.SessionState == 1) { Haptics.Pulse(60, 180); EngineSound.Won(); }
                    else if (_w.SessionState == 2) { Haptics.Pulse(220, 220); EngineSound.Lost(); }
                }
                _hitsSeen = _w.Hits; _stateSeen = _w.SessionState;
            }
            else { _hitsSeen = 0; _stateSeen = 0; }
            _wasParking = _w.Mode == GameMode.Parking;

            // The edges of the picture darken as you go faster.
            if (EnvironmentBuilder.Vignette != null)
                EnvironmentBuilder.Vignette.intensity.value = Mathf.Lerp(EnvironmentBuilder.Vignette.intensity.value, 0.22f + Mathf.Clamp01(v / 30f) * 0.20f, 1f - Mathf.Exp(-3f * Time.deltaTime));
        }
    }
}
