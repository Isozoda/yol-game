using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Outside of the cars: the player's BMW-style sports saloon and the plain village sedans.
    public static class CarExterior
    {
        static readonly Quaternion Id = Quaternion.identity;

        public static void Bmw(Transform root, Color paint)
        {
            var body = new MeshBuilder(); var glass = new MeshBuilder(); var black = new MeshBuilder(); var chrome = new MeshBuilder();
            var lamp = new MeshBuilder(); var tail = new MeshBuilder(); var blue = new MeshBuilder(); var white = new MeshBuilder();
            float hl = CarSim.HalfLength, hw = CarSim.HalfWidth;

            // Long bonnet, short boot, low roof.
            Vector2[] lower = { new Vector2(-hl, 0.38f), new Vector2(-hl, 0.86f), new Vector2(-1.86f, 0.97f), new Vector2(-1.30f, 1.00f), new Vector2(0.80f, 0.96f), new Vector2(1.60f, 0.86f), new Vector2(hl - 0.03f, 0.74f), new Vector2(hl, 0.38f) };
            CarParts.Sweep(body, lower, y => y > 0.92f ? hw - 0.08f : hw);
            Vector2[] cabin = { new Vector2(-1.46f, 0.98f), new Vector2(-0.84f, 1.40f), new Vector2(-0.06f, 1.42f), new Vector2(0.86f, 0.95f) };
            CarParts.Sweep(glass, cabin, y => y > 1.2f ? hw - 0.22f : hw - 0.09f);
            Vector2[] roof = { new Vector2(-0.94f, 1.39f), new Vector2(-0.72f, 1.46f), new Vector2(-0.14f, 1.47f), new Vector2(0.06f, 1.40f) };
            CarParts.Sweep(body, roof, y => y > 1.43f ? hw - 0.30f : hw - 0.20f);

            foreach (float x in new[] { -1f, 1f })
            {
                float low = x * (hw - 0.085f), high = x * (hw - 0.215f);
                CarParts.Beam(body, new Vector3(low, 0.96f, 0.84f), new Vector3(high, 1.40f, 0.0f), 0.04f, 0.06f);
                CarParts.Beam(black, new Vector3(low, 0.98f, -0.36f), new Vector3(high, 1.43f, -0.40f), 0.05f, 0.08f);
                CarParts.Beam(body, new Vector3(low, 0.98f, -1.38f), new Vector3(high, 1.39f, -0.86f), 0.05f, 0.09f);
                chrome.Box(new Vector3(x * (hw - 0.075f), 0.985f, -0.30f), new Vector3(0.015f, 0.025f, 2.20f), Id, Vector2.zero);   // window line
                body.Box(new Vector3(x * (hw + 0.09f), 1.05f, 0.62f), new Vector3(0.20f, 0.11f, 0.11f), Id, Vector2.zero);          // mirrors
                black.Box(new Vector3(x * (hw + 0.01f), 0.40f, 0), new Vector3(0.05f, 0.14f, 2.0f), Id, Vector2.zero);              // side skirts
                chrome.Box(new Vector3(x * (hw + 0.008f), 0.86f, 0.0f), new Vector3(0.016f, 0.03f, 0.17f), Id, Vector2.zero);       // handles
                chrome.Box(new Vector3(x * (hw + 0.008f), 0.86f, -0.82f), new Vector3(0.016f, 0.03f, 0.17f), Id, Vector2.zero);
                foreach (float z in new[] { 1f, -1f })
                    CarParts.Disc(black, new Vector3(x * (hw + 0.006f), 0.34f, z * CarSim.Wheelbase * 0.5f), Quaternion.Euler(0, x * 90f, 0), 0f, 0.43f, 0, 180, 10);

                // Slim headlights with two bright rings each.
                black.Box(new Vector3(x * 0.58f, 0.67f, hl), new Vector3(0.40f, 0.14f, 0.03f), Id, Vector2.zero);
                foreach (float o in new[] { -0.09f, 0.09f })
                    CarParts.Disc(lamp, new Vector3(x * 0.58f + o, 0.67f, hl + 0.018f), Id, 0.030f, 0.058f, 0, 360, 14);
                // Wrap-around tail lights.
                tail.Box(new Vector3(x * 0.60f, 0.79f, -hl - 0.008f), new Vector3(0.42f, 0.10f, 0.02f), Id, Vector2.zero);
                tail.Box(new Vector3(x * (hw + 0.004f), 0.79f, -hl + 0.12f), new Vector3(0.012f, 0.10f, 0.22f), Id, Vector2.zero);
                black.Box(new Vector3(x * 0.62f, 0.47f, hl + 0.01f), new Vector3(0.34f, 0.12f, 0.02f), Id, Vector2.zero);           // air intakes
                CarParts.Disc(chrome, new Vector3(x * 0.52f, 0.43f, -hl - 0.012f), Quaternion.Euler(0, 180, 0), 0.035f, 0.065f, 0, 360, 14);   // exhausts
            }
            // The two-part grille.
            foreach (float x in new[] { -0.165f, 0.165f })
            {
                chrome.Box(new Vector3(x, 0.64f, hl + 0.004f), new Vector3(0.31f, 0.21f, 0.02f), Id, Vector2.zero);
                black.Box(new Vector3(x, 0.64f, hl + 0.012f), new Vector3(0.27f, 0.17f, 0.02f), Id, Vector2.zero);
                for (int i = -2; i <= 2; i++) chrome.Box(new Vector3(x + i * 0.05f, 0.64f, hl + 0.022f), new Vector3(0.012f, 0.15f, 0.006f), Id, Vector2.zero);
            }
            black.Box(new Vector3(0, 0.43f, hl + 0.008f), new Vector3(0.70f, 0.14f, 0.02f), Id, Vector2.zero);
            black.Box(new Vector3(0, 0.30f, 0), new Vector3(hw * 2f - 0.10f, 0.16f, hl * 2f - 0.30f), Id, Vector2.zero);
            white.Box(new Vector3(0, 0.43f, hl + 0.025f), new Vector3(0.46f, 0.11f, 0.01f), Id, Vector2.zero);                       // plates
            white.Box(new Vector3(0, 0.66f, -hl - 0.012f), new Vector3(0.46f, 0.11f, 0.01f), Id, Vector2.zero);

            // Badges on the nose (lying on the sloping bonnet) and on the boot.
            Quaternion onNose = Quaternion.LookRotation(new Vector3(0, 1f, 0.30f).normalized, Vector3.forward);
            CarParts.Badge(black, blue, white, new Vector3(0, 0.793f, 1.84f), onNose, 0.085f);
            CarParts.Badge(black, blue, white, new Vector3(0, 0.82f, -hl - 0.016f), Quaternion.Euler(0, 180, 0), 0.075f);

            CarParts.Add(root, "body", body, CarParts.Paint(paint), true);
            CarParts.Add(root, "glass", glass, CarParts.Glass, true);
            CarParts.Add(root, "black", black, CarParts.Black, true);
            CarParts.Add(root, "chrome", chrome, CarParts.Chrome, false);
            CarParts.Add(root, "lamps", lamp, Mats.Unlit(new Color(0.92f, 0.97f, 1f)), false);
            CarParts.Add(root, "tail", tail, Mats.Unlit(new Color(0.80f, 0.04f, 0.04f)), false);
            CarParts.Add(root, "blue", blue, CarParts.Blue, false);
            CarParts.Add(root, "white", white, CarParts.White, false);
        }

        public static void Sedan(Transform root, Color paint)
        {
            var body = new MeshBuilder(); var glass = new MeshBuilder(); var black = new MeshBuilder(); var chrome = new MeshBuilder();
            var lamp = new MeshBuilder(); var tail = new MeshBuilder(); var plate = new MeshBuilder();
            float hl = CarSim.HalfLength, hw = CarSim.HalfWidth;
            Vector2[] lower = { new Vector2(-hl, 0.42f), new Vector2(-hl, 0.84f), new Vector2(-hl + 0.12f, 0.94f), new Vector2(0.80f, 0.95f), new Vector2(hl - 0.10f, 0.80f), new Vector2(hl, 0.66f), new Vector2(hl - 0.04f, 0.40f) };
            CarParts.Sweep(body, lower, y => y > 0.9f ? hw - 0.07f : hw);
            Vector2[] cabin = { new Vector2(-1.68f, 0.94f), new Vector2(-1.22f, 1.43f), new Vector2(0.18f, 1.43f), new Vector2(0.86f, 0.94f) };
            CarParts.Sweep(glass, cabin, y => y > 1.2f ? hw - 0.20f : hw - 0.09f);
            Vector2[] roof = { new Vector2(-1.27f, 1.42f), new Vector2(-1.14f, 1.50f), new Vector2(0.08f, 1.50f), new Vector2(0.23f, 1.42f) };
            CarParts.Sweep(body, roof, y => y > 1.46f ? hw - 0.28f : hw - 0.18f);
            foreach (float x in new[] { -1f, 1f })
            {
                float low = x * (hw - 0.085f), high = x * (hw - 0.195f);
                CarParts.Beam(body, new Vector3(low, 0.95f, 0.84f), new Vector3(high, 1.44f, 0.18f), 0.05f, 0.075f);
                CarParts.Beam(body, new Vector3(low, 0.95f, -0.34f), new Vector3(high, 1.44f, -0.40f), 0.05f, 0.085f);
                CarParts.Beam(body, new Vector3(low, 0.95f, -1.62f), new Vector3(high, 1.44f, -1.22f), 0.05f, 0.13f);
                body.Box(new Vector3(x * (hw + 0.07f), 1.04f, 0.66f), new Vector3(0.16f, 0.12f, 0.09f), Id, Vector2.zero);
                foreach (float z in new[] { 1f, -1f })
                    CarParts.Disc(black, new Vector3(x * (hw + 0.006f), 0.33f, z * CarSim.Wheelbase * 0.5f), Quaternion.Euler(0, x * 90f, 0), 0f, 0.43f, 0, 180, 8);
                lamp.Box(new Vector3(x * 0.58f, 0.66f, hl + 0.005f), new Vector3(0.30f, 0.14f, 0.04f), Id, Vector2.zero);
                tail.Box(new Vector3(x * 0.63f, 0.74f, -hl - 0.005f), new Vector3(0.24f, 0.16f, 0.04f), Id, Vector2.zero);
            }
            black.Box(new Vector3(0, 0.65f, hl), new Vector3(0.70f, 0.15f, 0.04f), Id, Vector2.zero);
            chrome.Box(new Vector3(0, 0.45f, hl), new Vector3(hw * 2f + 0.05f, 0.12f, 0.14f), Id, Vector2.zero);
            chrome.Box(new Vector3(0, 0.46f, -hl), new Vector3(hw * 2f + 0.05f, 0.12f, 0.14f), Id, Vector2.zero);
            plate.Box(new Vector3(0, 0.45f, hl + 0.075f), new Vector3(0.46f, 0.11f, 0.01f), Id, Vector2.zero);
            plate.Box(new Vector3(0, 0.66f, -hl - 0.01f), new Vector3(0.46f, 0.11f, 0.01f), Id, Vector2.zero);
            black.Box(new Vector3(0, 0.34f, 0), new Vector3(hw * 2f - 0.12f, 0.16f, hl * 2f - 0.35f), Id, Vector2.zero);

            CarParts.Add(root, "body", body, CarParts.Paint(paint), true);
            CarParts.Add(root, "glass", glass, CarParts.Glass, true);
            CarParts.Add(root, "black", black, CarParts.Black, true);
            CarParts.Add(root, "chrome", chrome, CarParts.Chrome, false);
            CarParts.Add(root, "plates", plate, CarParts.White, false);
            CarParts.Add(root, "lamps", lamp, Mats.Unlit(new Color(1f, 0.97f, 0.85f)), false);
            CarParts.Add(root, "tail", tail, Mats.Unlit(new Color(0.75f, 0.05f, 0.05f)), false);
        }

        // A generic sport motorcycle (not any maker's design): tank, tail cowl, engine, forks, bars, exhaust.
        public static void Moto(Transform root, Color paint)
        {
            var body = new MeshBuilder(); var black = new MeshBuilder(); var chrome = new MeshBuilder(); var lamp = new MeshBuilder(); var tail = new MeshBuilder();
            Vector2 uv = Vector2.zero;
            body.Ellipsoid(new Vector3(0, 0.98f, 0.22f), new Vector3(0.20f, 0.16f, 0.36f), 14, 8, uv);             // tank
            body.Ellipsoid(new Vector3(0, 0.93f, -0.50f), new Vector3(0.15f, 0.12f, 0.40f), 12, 7, uv);            // tail cowl
            body.Ellipsoid(new Vector3(0, 0.94f, 0.72f), new Vector3(0.19f, 0.20f, 0.20f), 12, 7, uv);             // fairing
            body.Box(new Vector3(0, 0.62f, 0.83f), new Vector3(0.12f, 0.03f, 0.40f), Quaternion.Euler(-8, 0, 0), uv);   // front mudguard
            black.Box(new Vector3(0, 1.07f, -0.12f), new Vector3(0.26f, 0.08f, 0.62f), Quaternion.identity, uv);   // seat
            black.Box(new Vector3(0, 0.55f, 0.02f), new Vector3(0.30f, 0.36f, 0.52f), Quaternion.identity, uv);    // engine
            black.Box(new Vector3(0, 0.62f, -0.88f), new Vector3(0.10f, 0.03f, 0.40f), Quaternion.Euler(10, 0, 0), uv);   // rear mudguard
            CarParts.Beam(black, new Vector3(-0.38f, 1.12f, 0.46f), new Vector3(0.38f, 1.12f, 0.46f), 0.035f, 0.035f);   // handlebars
            foreach (float x in new[] { -1f, 1f })
            {
                CarParts.Beam(black, new Vector3(x * 0.09f, 1.06f, 0.50f), new Vector3(x * 0.09f, 0.34f, 0.80f), 0.05f, 0.05f);    // forks
                CarParts.Beam(black, new Vector3(x * 0.10f, 0.50f, -0.20f), new Vector3(x * 0.10f, 0.34f, -0.78f), 0.05f, 0.05f);  // swing arm
                chrome.Box(new Vector3(x * 0.22f, 0.40f, -0.40f), new Vector3(0.06f, 0.06f, 0.95f), Quaternion.Euler(-4, 0, 0), uv);      // exhaust
            }
            lamp.Ellipsoid(new Vector3(0, 0.98f, 0.90f), new Vector3(0.10f, 0.08f, 0.04f), 10, 6, uv);
            tail.Box(new Vector3(0, 0.96f, -0.92f), new Vector3(0.16f, 0.06f, 0.03f), Quaternion.identity, uv);
            CarParts.Add(root, "body", body, CarParts.Paint(paint), true);
            CarParts.Add(root, "black", black, CarParts.Black, true);
            CarParts.Add(root, "chrome", chrome, CarParts.Chrome, false);
            CarParts.Add(root, "lamps", lamp, Mats.Unlit(new Color(1f, 0.97f, 0.85f)), false);
            CarParts.Add(root, "tail", tail, Mats.Unlit(new Color(0.75f, 0.05f, 0.05f)), false);
        }

        // A tall boxy off-road wagon (a generic shape; it is not any maker's design).
        public static void Suv(Transform root, Color paint)
        {
            var body = new MeshBuilder(); var glass = new MeshBuilder(); var black = new MeshBuilder(); var chrome = new MeshBuilder();
            var lamp = new MeshBuilder(); var tail = new MeshBuilder(); var plate = new MeshBuilder();
            float hl = CarSim.HalfLength, hw = CarSim.HalfWidth;
            Vector2[] lower = { new Vector2(-hl, 0.50f), new Vector2(-hl, 1.05f), new Vector2(-hl + 0.08f, 1.16f), new Vector2(1.00f, 1.18f), new Vector2(hl - 0.06f, 1.04f), new Vector2(hl, 0.86f), new Vector2(hl - 0.04f, 0.50f) };
            CarParts.Sweep(body, lower, y => y > 1.1f ? hw - 0.06f : hw);
            Vector2[] cabin = { new Vector2(-1.86f, 1.16f), new Vector2(-1.80f, 1.80f), new Vector2(0.62f, 1.80f), new Vector2(1.00f, 1.16f) };
            CarParts.Sweep(glass, cabin, y => y > 1.45f ? hw - 0.16f : hw - 0.08f);
            Vector2[] roof = { new Vector2(-1.84f, 1.79f), new Vector2(-1.78f, 1.89f), new Vector2(0.56f, 1.89f), new Vector2(0.64f, 1.79f) };
            CarParts.Sweep(body, roof, y => y > 1.85f ? hw - 0.22f : hw - 0.14f);
            foreach (float x in new[] { -1f, 1f })
            {
                float low = x * (hw - 0.08f), high = x * (hw - 0.17f);
                CarParts.Beam(body, new Vector3(low, 1.17f, 1.0f), new Vector3(high, 1.80f, 0.64f), 0.05f, 0.08f);
                CarParts.Beam(body, new Vector3(low, 1.17f, -0.45f), new Vector3(high, 1.80f, -0.50f), 0.05f, 0.09f);
                CarParts.Beam(body, new Vector3(low, 1.17f, -1.88f), new Vector3(high, 1.80f, -1.82f), 0.05f, 0.12f);
                body.Box(new Vector3(x * (hw + 0.08f), 1.32f, 0.72f), new Vector3(0.16f, 0.14f, 0.10f), Id, Vector2.zero);       // mirrors
                black.Box(new Vector3(x * (hw + 0.012f), 0.52f, 0), new Vector3(0.04f, 0.10f, 2.3f), Id, Vector2.zero);          // sills
                foreach (float z in new[] { 1f, -1f })
                    CarParts.Disc(black, new Vector3(x * (hw + 0.006f), 0.36f, z * CarSim.Wheelbase * 0.5f), Quaternion.Euler(0, x * 90f, 0), 0f, 0.50f, 0, 180, 8);
                lamp.Box(new Vector3(x * 0.60f, 0.88f, hl + 0.005f), new Vector3(0.30f, 0.20f, 0.04f), Id, Vector2.zero);
                tail.Box(new Vector3(x * 0.64f, 0.98f, -hl - 0.005f), new Vector3(0.22f, 0.30f, 0.04f), Id, Vector2.zero);
            }
            black.Box(new Vector3(0, 0.90f, hl), new Vector3(0.80f, 0.20f, 0.04f), Id, Vector2.zero);
            black.Box(new Vector3(0, 0.55f, hl + 0.03f), new Vector3(hw * 2f + 0.05f, 0.18f, 0.14f), Id, Vector2.zero);
            black.Box(new Vector3(0, 0.56f, -hl - 0.02f), new Vector3(hw * 2f + 0.05f, 0.18f, 0.14f), Id, Vector2.zero);
            chrome.Box(new Vector3(0, 1.98f, -0.55f), new Vector3(hw * 1.5f, 0.05f, 1.9f), Id, Vector2.zero);                 // roof rack
            plate.Box(new Vector3(0, 0.55f, hl + 0.11f), new Vector3(0.46f, 0.11f, 0.01f), Id, Vector2.zero);
            plate.Box(new Vector3(0, 0.80f, -hl - 0.03f), new Vector3(0.46f, 0.11f, 0.01f), Id, Vector2.zero);
            black.Box(new Vector3(0, 0.38f, 0), new Vector3(hw * 2f - 0.12f, 0.16f, hl * 2f - 0.35f), Id, Vector2.zero);

            CarParts.Add(root, "body", body, CarParts.Paint(paint), true);
            CarParts.Add(root, "glass", glass, CarParts.Glass, true);
            CarParts.Add(root, "black", black, CarParts.Black, true);
            CarParts.Add(root, "chrome", chrome, CarParts.Chrome, false);
            CarParts.Add(root, "plates", plate, CarParts.White, false);
            CarParts.Add(root, "lamps", lamp, Mats.Unlit(new Color(1f, 0.97f, 0.85f)), false);
            CarParts.Add(root, "tail", tail, Mats.Unlit(new Color(0.75f, 0.05f, 0.05f)), false);
        }
    }
}
