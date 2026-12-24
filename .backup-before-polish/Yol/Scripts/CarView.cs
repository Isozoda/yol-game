using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Draws one CarSim: a small boxy hatchback built from primitives (an original design).
    public sealed class CarView : MonoBehaviour
    {
        public CarSim Sim;
        Transform[] _wheels;      // FL, FR, RL, RR
        Transform[] _steer;       // pivots of the two front wheels

        static readonly Color[] Paints =
        {
            new Color(0.80f, 0.12f, 0.10f), new Color(0.92f, 0.92f, 0.90f), new Color(0.13f, 0.30f, 0.55f), new Color(0.85f, 0.70f, 0.20f), new Color(0.25f, 0.45f, 0.28f)
        };

        public static CarView Create(CarSim sim, Transform parent)
        {
            var go = new GameObject("Car");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CarView>();
            v.Sim = sim;
            v.BuildModel(Paints[Mathf.Abs(sim.Paint) % Paints.Length]);
            v.LateUpdate();
            return v;
        }

        void BuildModel(Color paint)
        {
            const float wheelR = 0.33f;
            var body = new MeshBuilder(); var glass = new MeshBuilder(); var dark = new MeshBuilder(); var lamp = new MeshBuilder(); var tail = new MeshBuilder();
            Quaternion id = Quaternion.identity;
            float len = CarSim.HalfLength * 2f, wid = CarSim.HalfWidth * 2f;
            body.Box(new Vector3(0, 0.62f, 0), new Vector3(wid, 0.52f, len), id, Vector2.zero);                      // lower body
            body.Box(new Vector3(0, 0.93f, 1.25f), new Vector3(wid - 0.08f, 0.12f, 1.35f), id, Vector2.zero);       // bonnet
            body.Box(new Vector3(0, 1.38f, -0.35f), new Vector3(wid - 0.22f, 0.06f, 1.95f), id, Vector2.zero);      // roof
            glass.Box(new Vector3(0, 1.12f, -0.35f), new Vector3(wid - 0.16f, 0.50f, 2.15f), id, Vector2.zero);     // cabin glass
            foreach (float z in new[] { 0.70f, -0.35f, -1.40f })                                                     // pillars
                foreach (float x in new[] { -1f, 1f })
                    body.Box(new Vector3(x * (wid * 0.5f - 0.09f), 1.12f, z), new Vector3(0.09f, 0.52f, 0.10f), id, Vector2.zero);
            dark.Box(new Vector3(0, 0.42f, len * 0.5f - 0.02f), new Vector3(wid + 0.04f, 0.16f, 0.16f), id, Vector2.zero);   // bumpers
            dark.Box(new Vector3(0, 0.42f, -len * 0.5f + 0.02f), new Vector3(wid + 0.04f, 0.16f, 0.16f), id, Vector2.zero);
            dark.Box(new Vector3(0, 0.30f, 0), new Vector3(wid - 0.2f, 0.14f, len - 0.5f), id, Vector2.zero);              // underbody
            foreach (float x in new[] { -1f, 1f })
            {
                lamp.Box(new Vector3(x * 0.58f, 0.70f, len * 0.5f), new Vector3(0.28f, 0.16f, 0.05f), id, Vector2.zero);
                tail.Box(new Vector3(x * 0.60f, 0.72f, -len * 0.5f), new Vector3(0.24f, 0.14f, 0.05f), id, Vector2.zero);
            }
            Part("body", body, Mats.Lit(paint, 0.55f, 0.1f));
            Part("glass", glass, Mats.Lit(new Color(0.08f, 0.11f, 0.14f), 0.85f));
            Part("trim", dark, Mats.Lit(new Color(0.07f, 0.07f, 0.08f), 0.2f));
            Part("lamps", lamp, Mats.Unlit(new Color(1f, 0.97f, 0.85f)));
            Part("tail", tail, Mats.Unlit(new Color(0.75f, 0.05f, 0.05f)));

            var wheel = new MeshBuilder(); var hub = new MeshBuilder();
            Quaternion side = Quaternion.Euler(0, 0, 90f);                                                          // tube axis along X
            wheel.Tube(new Vector3(0.11f, 0, 0), side, wheelR, wheelR, 0.22f, 14, Vector2.zero);
            wheel.Tube(new Vector3(-0.11f, 0, 0), Quaternion.Euler(0, 0, -90f), wheelR, wheelR, 0.22f, 14, Vector2.zero);   // second pass only for the other cap
            hub.Box(Vector3.zero, new Vector3(0.24f, 0.36f, 0.09f), id, Vector2.zero);                              // spoke bar: shows the wheel turning
            Mesh wheelMesh = wheel.ToMesh("wheel"), hubMesh = hub.ToMesh("hub");
            Material tyre = Mats.Lit(new Color(0.05f, 0.05f, 0.05f), 0.15f), rim = Mats.Lit(new Color(0.65f, 0.66f, 0.68f), 0.6f, 0.6f);
            _wheels = new Transform[4]; _steer = new Transform[2];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2; float sx = i % 2 == 0 ? -1f : 1f;
                var pivot = new GameObject("wheelPivot" + i).transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(sx * CarSim.Track * 0.5f, wheelR, (front ? 1f : -1f) * CarSim.Wheelbase * 0.5f);
                if (front) _steer[i] = pivot;
                var w = new GameObject("wheel").transform;
                w.SetParent(pivot, false);
                w.gameObject.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
                w.gameObject.AddComponent<MeshRenderer>().sharedMaterial = tyre;
                var h = new GameObject("hub");
                h.transform.SetParent(w, false);
                h.AddComponent<MeshFilter>().sharedMesh = hubMesh;
                h.AddComponent<MeshRenderer>().sharedMaterial = rim;
                _wheels[i] = w;
            }
        }

        void Part(string name, MeshBuilder mb, Material mat)
        {
            GameObject go = mb.ToObject(name, mat, transform);
            go.isStatic = false;
        }

        void LateUpdate()
        {
            if (Sim == null) return;
            transform.SetPositionAndRotation(YolSpace.ToUnity(Sim.Pos, Sim.Y),
                Quaternion.Euler(-Sim.Pitch * Mathf.Rad2Deg, Sim.Heading * Mathf.Rad2Deg, -Sim.Roll * Mathf.Rad2Deg));
            if (_wheels == null) return;
            for (int i = 0; i < 2; i++) _steer[i].localRotation = Quaternion.Euler(0, Sim.SteerAngle * Mathf.Rad2Deg, 0);
            Quaternion spin = Quaternion.Euler(Sim.WheelSpin * Mathf.Rad2Deg, 0, 0);
            for (int i = 0; i < 4; i++) _wheels[i].localRotation = spin;
        }
    }
}
