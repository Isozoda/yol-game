using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Everything you hear while driving, made from code: the engine with gears, tyre squeal, wind, a rumble off the road,
    // and one-shot knocks. No sound files.
    public sealed class EngineSound : MonoBehaviour
    {
        public World World;
        public GameInput Input;
        AudioSource _engine, _squeal, _wind, _rumble, _shot, _siren;
        int _gear; float _dip, _rpm;
        static EngineSound _me;
        static AudioClip _thump, _tock, _win, _lose, _horn;

        // Gear changes at these speeds (m/s).
        static readonly float[] GearTop = { 7f, 13f, 19f, 26f, 60f };

        public static EngineSound Create(World world, GameInput input, Transform parent)
        {
            var go = new GameObject("EngineSound");
            go.transform.SetParent(parent, false);
            var e = go.AddComponent<EngineSound>();
            e.World = world; e.Input = input; _me = e;
            e._engine = Source(go, MakeEngine(), 0f);
            e._squeal = Source(go, MakeSqueal(), 0f);
            AudioClip noise = MakeNoise();
            e._wind = Source(go, noise, 0f);
            e._rumble = Source(go, noise, 0f); e._rumble.pitch = 0.35f;
            e._shot = go.AddComponent<AudioSource>(); e._shot.spatialBlend = 0f; e._shot.playOnAwake = false;
            e._siren = Source(go, MakeSiren(), 0f);
            _horn = MakeHorn(); _thump = MakeThump(); _tock = MakeTock(); _win = MakeArpeggio(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f); _lose = MakeArpeggio(new[] { 392f, 330f, 262f }, 0.16f);
            return e;
        }

        static AudioSource Source(GameObject go, AudioClip clip, float volume)
        {
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.spatialBlend = 0f; s.volume = volume; s.playOnAwake = false;
            s.Play();
            return s;
        }

        // ---- clips ----
        const int Rate = 44100;

        // Exactly 55 whole cycles in a second, so the loop has no click; harmonics and a little roughness.
        static AudioClip MakeEngine()
        {
            var d = new float[Rate]; var rng = new System.Random(7);
            for (int i = 0; i < Rate; i++)
            {
                float t = i / (float)Rate, s = 0;
                for (int h = 1; h <= 7; h++) s += Mathf.Sin(2 * Mathf.PI * 55f * h * t) / (h * 1.25f);
                s *= 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 11f * t);            // the firing throb
                s += (float)(rng.NextDouble() * 2 - 1) * 0.05f;
                d[i] = Mathf.Clamp(s * 0.42f, -1f, 1f);
            }
            return Clip("engine", d);
        }

        static AudioClip MakeSqueal()
        {
            var d = new float[Rate]; var rng = new System.Random(3);
            for (int i = 0; i < Rate; i++)
            {
                float t = i / (float)Rate;
                float wob = 1f + 0.5f * Mathf.Sin(2 * Mathf.PI * 7f * t);
                float s = Mathf.Sin(2 * Mathf.PI * 1480f * t + 2f * Mathf.Sin(2 * Mathf.PI * 3f * t)) * 0.4f
                        + Mathf.Sin(2 * Mathf.PI * 2210f * t) * 0.25f * wob
                        + (float)(rng.NextDouble() * 2 - 1) * 0.30f;
                d[i] = s * 0.5f;
            }
            return Clip("squeal", d);
        }

        // Soft noise, looped by cross-fading its ends.
        static AudioClip MakeNoise()
        {
            var raw = new float[Rate * 2]; var rng = new System.Random(11);
            float lp = 0, lp2 = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.18f; lp2 += (lp - lp2) * 0.35f;
                raw[i] = lp2 * 1.8f;
            }
            var d = new float[Rate];
            for (int i = 0; i < Rate; i++) { float f = i / (float)Rate; d[i] = raw[i] * (1f - f) + raw[i + Rate] * f; }
            return Clip("noise", d);
        }

        // A two-second wail between 700 and 1200 Hz; whole cycles, so it loops without a click.
        static AudioClip MakeSiren()
        {
            int n = Rate * 2; var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float phase = 2f * Mathf.PI * (950f * t - 250f / Mathf.PI * (Mathf.Cos(Mathf.PI * t) - 1f));
                d[i] = (Mathf.Sin(phase) + 0.35f * Mathf.Sin(2f * phase)) * 0.28f;
            }
            return Clip("siren", d);
        }

        public static void Siren(float volume) { if (_me != null) _me._siren.volume = Mathf.MoveTowards(_me._siren.volume, volume, Time.deltaTime * 2f); }

        static AudioClip MakeGun()
        {
            int n = (int)(Rate * 0.3f); var d = new float[n]; var rng = new System.Random(9);
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; d[i] = ((float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 28f) + Mathf.Sin(2 * Mathf.PI * 140f * t) * Mathf.Exp(-t * 20f) * 0.6f) * 0.8f; }
            return Clip("gun", d, false);
        }
        static AudioClip _gun;
        public static void Gun(float volume) { if (_me == null) return; if (_gun == null) _gun = MakeGun(); _me._shot.PlayOneShot(_gun, Mathf.Clamp01(volume)); }

        static AudioClip MakeThump()
        {
            int n = (int)(Rate * 0.35f); var d = new float[n]; var rng = new System.Random(5);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2 * Mathf.PI * (75f - 40f * t) * t) * Mathf.Exp(-t * 14f) + (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 45f) * 0.5f) * 0.9f;
            }
            return Clip("thump", d, false);
        }

        // Two-tone car horn.
        static AudioClip MakeHorn()
        {
            int n = (int)(Rate * 0.55f); var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, env = Mathf.Min(1f, t * 60f) * Mathf.Min(1f, (0.55f - t) * 25f);
                float s = Mathf.Sin(2 * Mathf.PI * 415f * t) + Mathf.Sin(2 * Mathf.PI * 523f * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 830f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 1046f * t);
                d[i] = Mathf.Clamp(s * 0.28f, -0.7f, 0.7f) * env;
            }
            return Clip("horn", d, false);
        }

        static AudioClip MakeTock()
        {
            int n = (int)(Rate * 0.14f); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; d[i] = (Mathf.Sin(2 * Mathf.PI * 520f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 1180f * t)) * Mathf.Exp(-t * 38f) * 0.6f; }
            return Clip("tock", d, false);
        }

        static AudioClip MakeArpeggio(float[] notes, float each)
        {
            int per = (int)(Rate * each), n = per * notes.Length + (int)(Rate * 0.25f);
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
                for (int i = 0; i < per + (int)(Rate * 0.25f) && k * per + i < n; i++)
                {
                    float t = i / (float)Rate;
                    d[k * per + i] += (Mathf.Sin(2 * Mathf.PI * notes[k] * t) + 0.3f * Mathf.Sin(4 * Mathf.PI * notes[k] * t)) * Mathf.Exp(-t * 6f) * 0.35f;
                }
            return Clip("tune", d, false);
        }

        static AudioClip Clip(string name, float[] data, bool loop = true)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        // ---- one-shots, called from the game ----
        public static void Thump(float strength) { if (_me != null) _me._shot.PlayOneShot(_thump, Mathf.Clamp01(strength)); }
        public static void Horn() { if (_me != null) _me._shot.PlayOneShot(_horn, 1f); }
        public static void Tock() { if (_me != null) _me._shot.PlayOneShot(_tock, 0.8f); }
        public static void Won() { if (_me != null) _me._shot.PlayOneShot(_win, 0.9f); }
        public static void Lost() { if (_me != null) _me._shot.PlayOneShot(_lose, 0.9f); }

        void Update()
        {
            float dt = Time.deltaTime;
            if (World == null || World.PlayerCar < 0 || World.Mode == GameMode.Menu)
            {
                foreach (AudioSource s in new[] { _engine, _squeal, _wind, _rumble }) s.volume = Mathf.MoveTowards(s.volume, 0f, dt * 3f);
                return;
            }
            CarSim c = World.Cars[World.PlayerCar];
            float v = c.Vel.Length(), speed = Mathf.Abs(c.ForwardSpeed);
            float load = Mathf.Clamp01(Mathf.Abs(Input != null ? Input.Throttle : 0f));

            // Gears: the revs climb inside a gear and fall back at each change.
            int gear = 0; while (gear < GearTop.Length - 1 && speed > GearTop[gear]) gear++;
            if (gear != _gear) { if (gear > _gear) _dip = 0.35f; _gear = gear; }
            _dip = Mathf.MoveTowards(_dip, 0f, dt * 1.8f);
            float lo = gear == 0 ? 0f : GearTop[gear - 1], hi = GearTop[gear];
            float want = 0.18f + 0.82f * Mathf.Clamp01((speed - lo) / Mathf.Max(1f, hi - lo)) + load * 0.12f - _dip;
            _rpm = Mathf.Lerp(_rpm, want, 1f - Mathf.Exp(-9f * dt));
            _engine.pitch = 0.7f + _rpm * 1.7f;
            _engine.volume = Mathf.MoveTowards(_engine.volume, 0.16f + load * 0.16f + _rpm * 0.08f, dt * 2f);

            bool skid = (c.Sliding && v > 3f) || (c.HandbrakeOn && v > 4f) || (c.Braking && c.ForwardSpeed > 12f);
            _squeal.pitch = 0.9f + Mathf.Clamp01(v / 25f) * 0.35f;
            _squeal.volume = Mathf.MoveTowards(_squeal.volume, skid ? Mathf.Clamp01(v / 14f) * 0.30f : 0f, dt * (skid ? 6f : 4f));
            _wind.pitch = 0.9f + v / 40f;
            _wind.volume = Mathf.MoveTowards(_wind.volume, Mathf.Pow(Mathf.Clamp01(v / 28f), 2f) * 0.22f, dt * 1.5f);
            _rumble.volume = Mathf.MoveTowards(_rumble.volume, c.Surface != Surface.Asphalt ? Mathf.Clamp01(v / 15f) * 0.28f : 0f, dt * 2f);
        }
    }
}
