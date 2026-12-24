using UnityEngine;
using UnityEngine.UI;
using Yol.Core;

namespace Yol.Game
{
    // What the driver sees in the cabin view: leather, wood, dials, a screen and a turning wheel.
    // It is only built (and shown) for the car being driven from inside.
    public sealed class CarInterior
    {
        // Left-hand drive. The camera sits here, in the car's local space.
        public static readonly Vector3 Eye = new Vector3(-0.40f, 1.30f, -0.32f);

        public GameObject Root;
        public Transform Wheel, Needle, RevNeedle;
        public Text Screen;

        public static CarInterior Build(Transform car, Color paint, bool luxury)
        {
            var it = new CarInterior { Root = new GameObject("Interior") };
            it.Root.transform.SetParent(car, false);
            Transform root = it.Root.transform;
            Quaternion id = Quaternion.identity;
            float hl = CarSim.HalfLength, hw = CarSim.HalfWidth;

            var leather = new MeshBuilder(); var black = new MeshBuilder(); var wood = new MeshBuilder(); var chrome = new MeshBuilder();
            var liner = new MeshBuilder(); var body = new MeshBuilder(); var blue = new MeshBuilder(); var white = new MeshBuilder();
            var glow = new MeshBuilder(); var mirror = new MeshBuilder();

            // Bonnet seen through the windscreen, floor and bulkhead.
            Vector2[] bonnet = { new Vector2(0.92f, 0.60f), new Vector2(0.92f, 0.95f), new Vector2(1.60f, 0.86f), new Vector2(hl - 0.03f, 0.74f), new Vector2(hl, 0.45f) };
            CarParts.Sweep(body, bonnet, y => y > 0.92f ? hw - 0.08f : hw);
            black.Box(new Vector3(0, 0.40f, -0.25f), new Vector3(hw * 2f, 0.06f, 2.4f), id, Vector2.zero);

            // Dashboard.
            black.Box(new Vector3(0, 0.86f, 0.72f), new Vector3(hw * 2f - 0.04f, 0.20f, 0.42f), id, Vector2.zero);
            black.Box(new Vector3(0, 0.74f, 0.52f), new Vector3(hw * 2f - 0.10f, 0.12f, 0.04f), id, Vector2.zero);
            wood.Box(new Vector3(0, 0.875f, 0.505f), new Vector3(hw * 2f - 0.10f, 0.055f, 0.012f), id, Vector2.zero);
            chrome.Box(new Vector3(0, 0.842f, 0.500f), new Vector3(hw * 2f - 0.10f, 0.008f, 0.012f), id, Vector2.zero);
            foreach (float x in new[] { -0.74f, 0.22f, 0.74f })          // air vents
            {
                chrome.Box(new Vector3(x, 0.93f, 0.505f), new Vector3(0.13f, 0.065f, 0.012f), id, Vector2.zero);
                black.Box(new Vector3(x, 0.93f, 0.497f), new Vector3(0.115f, 0.050f, 0.012f), id, Vector2.zero);
                chrome.Box(new Vector3(x, 0.93f, 0.489f), new Vector3(0.115f, 0.006f, 0.006f), id, Vector2.zero);
            }
            // Instrument hood and the two dials, seen through the top of the wheel.
            black.Box(new Vector3(Eye.x, 1.068f, 0.575f), new Vector3(0.42f, 0.018f, 0.11f), id, Vector2.zero);
            black.Box(new Vector3(Eye.x, 0.985f, 0.57f), new Vector3(0.40f, 0.13f, 0.10f), id, Vector2.zero);
            Quaternion toDriver = Quaternion.Euler(0, 180, 0);
            foreach (float x in new[] { -0.092f, 0.092f })
            {
                var c = new Vector3(Eye.x + x, 0.99f, 0.515f);
                CarParts.Disc(chrome, c, toDriver, 0.058f, 0.068f, 0, 360, 24);
                for (int i = 0; i <= 10; i++)
                    CarParts.Disc(white, c + Vector3.back * 0.002f, toDriver, 0.044f, 0.055f, -42 + i * 26.4f - 1.4f, -42 + i * 26.4f + 1.4f, 1);
            }

            // Centre console with the gear lever.
            black.Box(new Vector3(0, 0.60f, 0.02f), new Vector3(0.30f, 0.24f, 0.98f), id, Vector2.zero);
            wood.Box(new Vector3(0, 0.725f, 0.02f), new Vector3(0.24f, 0.012f, 0.80f), id, Vector2.zero);
            chrome.Tube(new Vector3(0, 0.72f, 0.14f), Quaternion.Euler(-14, 0, 0), 0.018f, 0.016f, 0.12f, 8, Vector2.zero);
            black.Ellipsoid(new Vector3(0, 0.855f, 0.108f), new Vector3(0.032f, 0.042f, 0.032f), 10, 6, Vector2.zero);
            CarParts.Torus(chrome, new Vector3(0, 0.74f, -0.12f), 0.030f, 0.008f, 16, 6);
            leather.Box(new Vector3(0, 0.76f, -0.36f), new Vector3(0.24f, 0.08f, 0.30f), id, Vector2.zero);   // armrest

            // Doors, window sills and pillars.
            foreach (float x in new[] { -1f, 1f })
            {
                leather.Box(new Vector3(x * (hw - 0.02f), 0.72f, -0.30f), new Vector3(0.06f, 0.44f, 1.90f), id, Vector2.zero);
                black.Box(new Vector3(x * (hw - 0.03f), 0.965f, -0.28f), new Vector3(0.09f, 0.055f, 1.95f), id, Vector2.zero);
                wood.Box(new Vector3(x * (hw - 0.055f), 0.88f, -0.20f), new Vector3(0.012f, 0.05f, 1.50f), id, Vector2.zero);
                black.Box(new Vector3(x * (hw - 0.08f), 0.74f, -0.25f), new Vector3(0.09f, 0.05f, 0.55f), id, Vector2.zero);
                chrome.Box(new Vector3(x * (hw - 0.06f), 0.82f, 0.18f), new Vector3(0.015f, 0.022f, 0.13f), id, Vector2.zero);
                CarParts.Beam(black, new Vector3(x * (hw - 0.05f), 0.96f, 0.90f), new Vector3(x * (hw - 0.20f), 1.46f, 0.08f), 0.05f, 0.07f);
                CarParts.Beam(black, new Vector3(x * (hw - 0.05f), 0.96f, -0.55f), new Vector3(x * (hw - 0.20f), 1.46f, -0.55f), 0.06f, 0.09f);
                body.Box(new Vector3(x * (hw + 0.14f), 1.01f, 0.72f), new Vector3(0.16f, 0.09f, 0.09f), id, Vector2.zero);       // side mirrors
                mirror.Box(new Vector3(x * (hw + 0.14f), 1.01f, 0.672f), new Vector3(0.135f, 0.068f, 0.008f), id, Vector2.zero);
            }
            // Roof, windscreen header and mirror.
            liner.Box(new Vector3(0, 1.485f, -0.45f), new Vector3(hw * 2f - 0.34f, 0.03f, 1.05f), id, Vector2.zero);
            black.Box(new Vector3(0, 1.462f, 0.085f), new Vector3(hw * 2f - 0.34f, 0.045f, 0.06f), id, Vector2.zero);
            black.Box(new Vector3(0.04f, 1.42f, 0.14f), new Vector3(0.17f, 0.055f, 0.035f), id, Vector2.zero);
            mirror.Box(new Vector3(0.04f, 1.42f, 0.120f), new Vector3(0.155f, 0.043f, 0.006f), id, Vector2.zero);

            // Seats with stitched strips, and the rear bench.
            foreach (float x in new[] { -0.40f, 0.40f })
            {
                leather.Box(new Vector3(x, 0.56f, -0.42f), new Vector3(0.50f, 0.14f, 0.50f), id, Vector2.zero);
                leather.Box(new Vector3(x, 0.87f, -0.72f), new Vector3(0.50f, 0.62f, 0.13f), Quaternion.Euler(-8, 0, 0), Vector2.zero);
                leather.Box(new Vector3(x, 1.25f, -0.79f), new Vector3(0.24f, 0.16f, 0.10f), id, Vector2.zero);
                foreach (float o in new[] { -0.17f, 0.17f })
                    black.Box(new Vector3(x + o, 0.87f, -0.645f), new Vector3(0.012f, 0.56f, 0.012f), Quaternion.Euler(-8, 0, 0), Vector2.zero);
            }
            leather.Box(new Vector3(0, 0.56f, -1.12f), new Vector3(1.50f, 0.16f, 0.45f), id, Vector2.zero);
            leather.Box(new Vector3(0, 0.84f, -1.38f), new Vector3(1.50f, 0.52f, 0.14f), Quaternion.Euler(-14, 0, 0), Vector2.zero);

            // Blue ambient light line, the luxury touch.
            if (luxury)
            {
                glow.Box(new Vector3(0, 0.815f, 0.497f), new Vector3(hw * 2f - 0.10f, 0.006f, 0.006f), id, Vector2.zero);
                foreach (float x in new[] { -1f, 1f }) glow.Box(new Vector3(x * (hw - 0.058f), 0.845f, -0.20f), new Vector3(0.006f, 0.008f, 1.50f), id, Vector2.zero);
            }

            // Centre screen.
            chrome.Box(new Vector3(0.0f, 1.045f, 0.535f), new Vector3(0.34f, 0.175f, 0.022f), id, Vector2.zero);
            black.Box(new Vector3(0.0f, 1.045f, 0.527f), new Vector3(0.325f, 0.160f, 0.022f), id, Vector2.zero);
            it.Screen = ScreenText(root, new Vector3(0.0f, 1.045f, 0.514f), new Vector2(0.31f, 0.15f));

            Material hide = Mats.Lit(luxury ? new Color(0.46f, 0.24f, 0.13f) : new Color(0.30f, 0.28f, 0.27f), 0.35f);
            CarParts.Add(root, "leather", leather, hide, false);
            CarParts.Add(root, "black", black, CarParts.Black, false);
            CarParts.Add(root, "wood", wood, Mats.Lit(luxury ? new Color(0.24f, 0.12f, 0.05f) : new Color(0.15f, 0.15f, 0.16f), 0.75f), false);
            CarParts.Add(root, "chrome", chrome, CarParts.Chrome, false);
            CarParts.Add(root, "liner", liner, Mats.Lit(new Color(0.78f, 0.73f, 0.64f), 0.05f), false);
            CarParts.Add(root, "bonnet", body, CarParts.Paint(paint), false);
            CarParts.Add(root, "white", white, Mats.Unlit(new Color(0.92f, 0.94f, 0.97f)), false);
            CarParts.Add(root, "glow", glow, Mats.Unlit(new Color(0.15f, 0.55f, 1f)), false);
            CarParts.Add(root, "mirror", mirror, Mats.Lit(new Color(0.55f, 0.68f, 0.80f), 0.95f, 0.8f), false);

            if (luxury)
            {
                var badgeBlack = new MeshBuilder(); var badgeWhite = new MeshBuilder();
                CarParts.Badge(badgeBlack, blue, badgeWhite, new Vector3(0, 0.793f, 1.84f), Quaternion.LookRotation(new Vector3(0, 1f, 0.30f).normalized, Vector3.forward), 0.085f);
                CarParts.Add(root, "badge", badgeBlack, CarParts.Black, false);
                CarParts.Add(root, "badgeBlue", blue, CarParts.Blue, false);
                CarParts.Add(root, "badgeWhite", badgeWhite, CarParts.White, false);
            }

            it.BuildWheel(root, luxury);
            it.Needle = BuildNeedle(root, new Vector3(Eye.x - 0.092f, 0.99f, 0.508f));
            it.RevNeedle = BuildNeedle(root, new Vector3(Eye.x + 0.092f, 0.99f, 0.508f));
            return it;
        }

        void BuildWheel(Transform root, bool luxury)
        {
            var column = new GameObject("Column").transform;
            column.SetParent(root, false);
            column.localPosition = new Vector3(Eye.x, 0.855f, 0.34f);
            column.localRotation = Quaternion.Euler(18, 0, 0);
            Wheel = new GameObject("Wheel").transform;
            Wheel.SetParent(column, false);

            var rim = new MeshBuilder(); var trim = new MeshBuilder(); var blue = new MeshBuilder(); var white = new MeshBuilder();
            CarParts.Torus(rim, Vector3.zero, 0.175f, 0.020f, 36, 10);
            foreach (float x in new[] { -1f, 1f })
            {
                rim.Box(new Vector3(x * 0.10f, -0.012f, 0), new Vector3(0.14f, 0.040f, 0.025f), Quaternion.identity, Vector2.zero);
                trim.Box(new Vector3(x * 0.10f, -0.012f, -0.015f), new Vector3(0.12f, 0.008f, 0.004f), Quaternion.identity, Vector2.zero);
            }
            rim.Box(new Vector3(0, -0.105f, 0), new Vector3(0.050f, 0.13f, 0.025f), Quaternion.identity, Vector2.zero);
            rim.Ellipsoid(Vector3.zero, new Vector3(0.062f, 0.052f, 0.030f), 16, 8, Vector2.zero);
            rim.Box(Vector3.forward * 0.12f, new Vector3(0.05f, 0.05f, 0.24f), Quaternion.identity, Vector2.zero);
            Quaternion face = Quaternion.Euler(0, 180, 0);
            if (luxury) CarParts.Badge(trim, blue, white, new Vector3(0, 0, -0.032f), face, 0.033f);
            CarParts.Add(Wheel, "rim", rim, CarParts.Black, false);
            CarParts.Add(Wheel, "trim", trim, CarParts.Chrome, false);
            CarParts.Add(Wheel, "blue", blue, CarParts.Blue, false);
            CarParts.Add(Wheel, "white", white, CarParts.White, false);
        }

        static Transform BuildNeedle(Transform root, Vector3 at)
        {
            var pivot = new GameObject("Needle").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = at;
            var mb = new MeshBuilder();
            mb.Box(new Vector3(0, 0.022f, 0), new Vector3(0.005f, 0.052f, 0.003f), Quaternion.identity, Vector2.zero);
            CarParts.Add(pivot, "arm", mb, Mats.Unlit(new Color(1f, 0.25f, 0.10f)), false);
            return pivot;
        }

        static Text ScreenText(Transform root, Vector3 at, Vector2 size)
        {
            var go = new GameObject("Screen", typeof(Canvas));
            go.transform.SetParent(root, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size * 1000f;
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = at;
            rt.localRotation = Quaternion.identity;        // read looking along +Z, as the driver does
            Text t = Hud.Label(go.transform, "", 46, TextAnchor.MiddleCenter, new Color(0.75f, 0.90f, 1f));
            var trt = t.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            return t;
        }

        int _shown = -1;

        public void Update(CarSim sim)
        {
            // Same lock-to-speed curve as CarSim, so the wheel matches what the driver turns.
            float speed = Mathf.Abs(sim.ForwardSpeed);
            float lockMax = Mathf.Lerp(0.60f, 0.10f, Mathf.Min(1f, speed / 28f));
            Wheel.localRotation = Quaternion.Euler(0, 0, -Mathf.Clamp(sim.SteerAngle / lockMax, -1f, 1f) * SteeringWheel.MaxAngle);
            float kmh = sim.SpeedKmh;
            Needle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(132f, -132f, kmh / 200f));
            float revs = kmh < 1f ? 0.1f : 0.22f + 0.55f * Mathf.Repeat(kmh, 32f) / 32f;        // decorative, steps like gear changes
            RevNeedle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(132f, -132f, revs));
            int round = Mathf.RoundToInt(kmh);
            if (round != _shown) { _shown = round; Screen.text = round + " км/соат\n<size=30>BMW · Ёл</size>"; }
        }
    }
}
