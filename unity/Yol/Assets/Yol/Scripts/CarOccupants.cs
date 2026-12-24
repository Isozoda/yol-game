using UnityEngine;

namespace Yol.Game
{
    // The people seen through the windows: a driver (left-hand drive) and sometimes a passenger, with a seat each.
    public static class CarOccupants
    {
        static readonly Color[] Skin = { new Color(0.80f, 0.62f, 0.47f), new Color(0.70f, 0.52f, 0.38f), new Color(0.86f, 0.70f, 0.56f), new Color(0.62f, 0.45f, 0.33f) };
        static readonly Color[] Shirt = { new Color(0.50f, 0.56f, 0.50f), new Color(0.82f, 0.82f, 0.80f), new Color(0.25f, 0.33f, 0.50f), new Color(0.42f, 0.30f, 0.24f), new Color(0.20f, 0.20f, 0.22f), new Color(0.70f, 0.55f, 0.30f) };
        static readonly Color[] Hair = { new Color(0.05f, 0.04f, 0.04f), new Color(0.09f, 0.07f, 0.05f), new Color(0.30f, 0.28f, 0.26f) };

        // x: -0.40 is the driver's side, +0.40 the passenger's.
        public static GameObject Person(Transform parent, float x, bool driver, int look, bool cap)
        {
            var root = new GameObject(driver ? "Driver" : "Passenger").transform;
            root.SetParent(parent, false);
            var skin = new MeshBuilder(); var hair = new MeshBuilder(); var shirt = new MeshBuilder(); var seat = new MeshBuilder();
            look = Mathf.Abs(look);
            float z = -0.42f, headY = 1.28f;
            Quaternion id = Quaternion.identity;

            seat.Box(new Vector3(x, 0.96f, z - 0.02f), new Vector3(0.46f, 0.14f, 0.50f), id, Vector2.zero);                        // cushion
            seat.Box(new Vector3(x, 1.18f, z - 0.30f), new Vector3(0.46f, 0.56f, 0.12f), Quaternion.Euler(-8f, 0, 0), Vector2.zero);   // back
            seat.Box(new Vector3(x, 1.50f - 0.12f, z - 0.33f), new Vector3(0.20f, 0.14f, 0.09f), id, Vector2.zero);                  // head rest

            shirt.Box(new Vector3(x, 1.08f, z - 0.12f), new Vector3(0.44f, 0.50f, 0.24f), Quaternion.Euler(-6f, 0, 0), Vector2.zero);
            skin.Box(new Vector3(x, 1.24f - 0.02f, z - 0.07f), new Vector3(0.10f, 0.10f, 0.10f), id, Vector2.zero);                  // neck
            skin.Blob(new Vector3(x, headY, z - 0.04f), new Vector3(0.095f, 0.12f, 0.10f), 10, 7, Vector2.zero, (uint)(look * 31 + 5), 0.02f);
            hair.Blob(new Vector3(x, headY + 0.045f, z - 0.075f), new Vector3(0.102f, 0.095f, 0.105f), 10, 6, Vector2.zero, (uint)(look * 17 + 9), 0.05f);
            if (cap) shirt.Box(new Vector3(x, headY + 0.085f, z - 0.03f), new Vector3(0.21f, 0.04f, 0.23f), id, Vector2.zero);       // a flat cap
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 shoulder = new Vector3(x + s * 0.25f, 1.22f, z - 0.12f);
                Vector3 hand = driver ? new Vector3(x + s * 0.17f, 1.06f, z + 0.38f) : new Vector3(x + s * 0.20f, 0.98f, z + 0.14f);
                CarParts.Beam(shirt, shoulder, hand, 0.09f, 0.09f);
                skin.Box(hand, new Vector3(0.08f, 0.08f, 0.08f), id, Vector2.zero);
            }
            CarParts.Add(root, "seat", seat, Mats.Lit(new Color(0.07f, 0.07f, 0.08f), 0.2f), false);
            CarParts.Add(root, "shirt", shirt, Mats.Lit(Shirt[look % Shirt.Length], 0.1f), false);
            CarParts.Add(root, "skin", skin, Mats.Lit(Skin[(look / 2) % Skin.Length], 0.25f), false);
            CarParts.Add(root, "hair", hair, Mats.Lit(Hair[(look / 3) % Hair.Length], 0.15f), false);
            return root.gameObject;
        }
    }
}
