using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Engine hum made from code: a looping buzz whose pitch follows the car's speed.
    public sealed class EngineSound : MonoBehaviour
    {
        public World World;
        public GameInput Input;
        AudioSource _src;

        public static EngineSound Create(World world, GameInput input, Transform parent)
        {
            var go = new GameObject("EngineSound");
            go.transform.SetParent(parent, false);
            var e = go.AddComponent<EngineSound>();
            e.World = world; e.Input = input;
            e._src = go.AddComponent<AudioSource>();
            e._src.clip = MakeClip();
            e._src.loop = true; e._src.spatialBlend = 0f; e._src.volume = 0f;
            e._src.Play();
            return e;
        }

        // One second at 44.1 kHz with exactly 55 cycles, so the loop has no click.
        static AudioClip MakeClip()
        {
            const int rate = 44100; const float f = 55f;
            var d = new float[rate];
            var rng = new System.Random(7);
            for (int i = 0; i < rate; i++)
            {
                float t = i / (float)rate, s = 0;
                for (int h = 1; h <= 6; h++) s += Mathf.Sin(2 * Mathf.PI * f * h * t) / (h * 1.3f);
                s += (float)(rng.NextDouble() * 2 - 1) * 0.04f;
                d[i] = Mathf.Clamp(s * 0.45f, -1f, 1f);
            }
            var c = AudioClip.Create("engine", rate, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        void Update()
        {
            if (World == null || World.PlayerCar < 0) { _src.volume = Mathf.MoveTowards(_src.volume, 0f, Time.deltaTime * 2f); return; }
            CarSim c = World.Cars[World.PlayerCar];
            float speed = Mathf.Abs(c.ForwardSpeed);
            float load = Mathf.Clamp01(Mathf.Abs(Input != null ? Input.Throttle : 0f));
            _src.pitch = Mathf.Lerp(_src.pitch, 0.9f + speed / 30f * 2.4f + load * 0.25f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            _src.volume = Mathf.MoveTowards(_src.volume, 0.18f + load * 0.2f, Time.deltaTime * 1.5f);
        }
    }
}
