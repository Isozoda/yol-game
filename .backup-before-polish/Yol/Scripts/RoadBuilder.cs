using System.Collections.Generic;
using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Road ribbons draped on the terrain, and the utility line along the main road.
    public static class RoadBuilder
    {
        const float Step = 2.5f;

        public static void Build(World world, Transform parent)
        {
            var root = new GameObject("Roads");
            root.transform.SetParent(parent, false);
            var builders = new Dictionary<Surface, MeshBuilder>
            {
                { Surface.Asphalt, new MeshBuilder() }, { Surface.Gravel, new MeshBuilder() }, { Surface.Dirt, new MeshBuilder() }
            };
            foreach (Road r in world.Roads.Roads)
            {
                Surface s = r.Surface == Surface.OffRoad ? Surface.Dirt : r.Surface;
                // Better roads lie a little higher, so crossings do not flicker.
                float lift = s == Surface.Asphalt ? 0.16f : s == Surface.Gravel ? 0.12f : 0.08f;
                Ribbon(builders[s], r, world.Heights, lift);
            }
            builders[Surface.Asphalt].ToObject("asphalt", Mats.Textured("asphalt", ProcTextures.Asphalt(), Color.white, 0.12f), root.transform, false);
            builders[Surface.Gravel].ToObject("gravel", Mats.Textured("gravel", ProcTextures.Gravel(), Color.white), root.transform, false);
            builders[Surface.Dirt].ToObject("dirt", Mats.Textured("dirt", ProcTextures.Dirt(), Color.white), root.transform, false);
            Poles(world, root.transform);
        }

        static void Ribbon(MeshBuilder mb, Road r, HeightField hf, float lift)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(r.Length / Step) + 1);
            int start = mb.V.Count;
            const int across = 5;                                   // vertices across, so the ribbon follows cross slopes
            for (int i = 0; i < n; i++)
            {
                float s = r.Length * i / (n - 1);
                System.Numerics.Vector2 c = r.PointAt(s, out System.Numerics.Vector2 t);
                // Average the tangent a little so corners are mitred instead of pinched.
                r.PointAt(Mathf.Max(0, s - Step * 0.5f), out System.Numerics.Vector2 t0);
                r.PointAt(Mathf.Min(r.Length, s + Step * 0.5f), out System.Numerics.Vector2 t1);
                System.Numerics.Vector2 tt = t0 + t1;
                if (tt.LengthSquared() > 1e-4f) t = System.Numerics.Vector2.Normalize(tt);
                var side = new System.Numerics.Vector2(-t.Y, t.X);
                for (int k = 0; k < across; k++)
                {
                    float u = k / (float)(across - 1);
                    System.Numerics.Vector2 p = c + side * ((u - 0.5f) * r.Width);
                    System.Numerics.Vector3 nn = hf.Normal(p.X, p.Y, 2f);
                    mb.Add(YolSpace.ToUnity(p, hf.Sample(p.X, p.Y) + lift), new Vector3(nn.X, nn.Y, -nn.Z), new Vector2(u, s / Mathf.Max(3f, r.Width)));
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < across - 1; k++)
                {
                    int a = start + i * across + k, b = a + 1, d = a + across, e = d + 1;
                    mb.Tri(a, d, e); mb.Tri(a, e, b);
                    mb.Tri(a, e, d); mb.Tri(a, b, e);               // double-sided: the map's Z flip must not hide a road
                }
        }

        static void Poles(World world, Transform parent)
        {
            if (world.Poles.Count == 0) return;
            var mb = new MeshBuilder();
            var wires = new MeshBuilder();
            Vector2 wood = ProcTextures.PaletteUv(0), metal = ProcTextures.PaletteUv(12), dark = ProcTextures.PaletteUv(13);
            const float height = 8.5f, arm = 1.1f;
            Vector3[] prevTips = null; int prevRoad = -1; Vector3 prevPos = Vector3.zero;
            foreach (Pole p in world.Poles)
            {
                Vector3 b = YolSpace.ToUnity(p.Pos, world.Heights.Sample(p.Pos.X, p.Pos.Y) - 0.3f);
                Quaternion rot = YolSpace.Rot(p.Heading);
                mb.Tube(b, Quaternion.identity, 0.14f, 0.10f, height + 0.3f, 6, wood);
                Vector3 top = b + Vector3.up * (height - 0.4f);
                mb.Box(top, new Vector3(arm * 2f, 0.10f, 0.10f), rot, wood);
                var tips = new Vector3[3];
                for (int i = 0; i < 3; i++)
                {
                    tips[i] = top + rot * new Vector3((i - 1) * arm * 0.9f, 0.18f, 0);
                    mb.Tube(tips[i] - Vector3.up * 0.13f, Quaternion.identity, 0.035f, 0.035f, 0.13f, 5, metal);
                }
                if (prevTips != null && prevRoad == p.Road && Vector3.Distance(prevPos, b) < World.PoleSpacing * 1.6f)
                    for (int i = 0; i < 3; i++) Wire(wires, prevTips[i], tips[i], dark);
                prevTips = tips; prevRoad = p.Road; prevPos = b;
            }
            mb.ToObject("poles", Mats.Palette(), parent);
            wires.ToObject("wires", Mats.Unlit(new Color(0.07f, 0.07f, 0.08f)), parent, false);
        }

        // A sagging wire as two crossed thin strips, so it is visible from every side.
        static void Wire(MeshBuilder mb, Vector3 a, Vector3 b, Vector2 uv)
        {
            const int seg = 8; const float w = 0.025f;
            float sag = Vector3.Distance(a, b) * 0.022f;
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized).normalized * w;
            Vector3 prev = a;
            for (int i = 1; i <= seg; i++)
            {
                float t = i / (float)seg;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1 - t));
                Strip(mb, prev, p, Vector3.up * w, uv);
                Strip(mb, prev, p, side, uv);
                prev = p;
            }
        }

        static void Strip(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 off, Vector2 uv)
        {
            int s = mb.Add(a - off, Vector3.up, uv); mb.Add(a + off, Vector3.up, uv); mb.Add(b + off, Vector3.up, uv); mb.Add(b - off, Vector3.up, uv);
            mb.Tri(s, s + 1, s + 2); mb.Tri(s, s + 2, s + 3); mb.Tri(s, s + 2, s + 1); mb.Tri(s, s + 3, s + 2);
        }
    }
}
