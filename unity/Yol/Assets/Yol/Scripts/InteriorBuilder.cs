using System.Collections.Generic;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Draws the generated rooms (shop, house) far outside the map. They are NOT the real insides of any real building.
    public static class InteriorBuilder
    {
        static Material MatOf(int id)
        {
            switch (id)
            {
                case 0: return Mats.Lit(new Color(0.86f, 0.82f, 0.72f), 0.05f);
                case 1: return Mats.Lit(new Color(0.45f, 0.28f, 0.15f), 0.25f);
                case 2: return Mats.Lit(new Color(0.55f, 0.55f, 0.58f), 0.2f);
                case 3: return Mats.Lit(new Color(0.80f, 0.15f, 0.12f), 0.2f);
                case 4: return Mats.Lit(new Color(0.15f, 0.30f, 0.80f), 0.2f);
                case 5: return Mats.Lit(new Color(0.20f, 0.60f, 0.25f), 0.2f);
                case 6: return Mats.Lit(new Color(0.90f, 0.75f, 0.15f), 0.2f);
                case 7: return Mats.Lit(new Color(0.92f, 0.92f, 0.92f), 0.3f);
                case 8: return Mats.Lit(new Color(0.10f, 0.50f, 0.55f), 0.1f);
                case 9: return Mats.Lit(new Color(0.55f, 0.08f, 0.10f), 0.05f);
                case 10: return Mats.Lit(new Color(0.85f, 0.70f, 0.30f), 0.05f);
                case 11: return Mats.Lit(new Color(0.40f, 0.25f, 0.12f), 0.2f);
                case 12: return Mats.Lit(new Color(0.03f, 0.03f, 0.04f), 0.6f);
                case 13: return Mats.Unlit(new Color(1f, 0.92f, 0.65f));
                case 14: return Mats.Lit(new Color(0.50f, 0.32f, 0.18f), 0.2f);
                case 15: return Mats.Lit(new Color(0.30f, 0.18f, 0.10f), 0.2f);
                default: return Mats.Lit(new Color(0.55f, 0.40f, 0.26f), 0.15f);        // 16 floor
            }
        }

        public static void Build(World w, Transform root)
        {
            var group = new GameObject("Interiors").transform; group.SetParent(root, false);
            foreach (InteriorRoom r in w.Rooms)
            {
                var room = new GameObject(r.Kind == 0 ? "ShopRoom" : "HouseRoom").transform; room.SetParent(group, false);
                var parts = new Dictionary<int, MeshBuilder>();
                float baseY = w.Heights.Sample(r.Origin.X, r.Origin.Y);
                MeshBuilder For(int m) { if (!parts.TryGetValue(m, out var mb)) parts[m] = mb = new MeshBuilder(); return mb; }
                void Add(Vector2 localC, float W, float D, float H, float y0, int mat)
                {
                    var c = r.W(new System.Numerics.Vector2(localC.x, localC.y));
                    For(mat).Box(YolSpace.ToUnity(c, baseY + y0 + H * 0.5f), new Vector3(W, H, D), Quaternion.identity, Vector2.zero);
                }
                Add(Vector2.zero, r.HalfW * 2 + 1f, r.HalfD * 2 + 1f, 0.2f, -0.2f, 16);       // the floor, its top at ground level
                foreach (var b in r.Boxes) Add(new Vector2(b.C.X, b.C.Y), b.W, b.D, b.H, b.Y0, b.Mat);
                foreach (var kv in parts) CarParts.Add(room, "m" + kv.Key, kv.Value, MatOf(kv.Key), false);
                var lg = new GameObject("Light"); lg.transform.SetParent(room, false);
                lg.transform.position = YolSpace.ToUnity(r.Origin, baseY + 2.7f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 14f; l.intensity = 6f; l.color = new Color(1f, 0.92f, 0.78f); l.shadows = LightShadows.None;
            }
        }
    }
}
