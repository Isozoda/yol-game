using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Low-poly poplars and fruit trees, merged into one mesh per map tile.
    // Their positions come from satellite greenness (see MapBuilder/Trees.cs) — not surveyed trees.
    public static class TreeBuilder
    {
        const int Tiles = 8;

        public static void Build(World world, Transform parent)
        {
            float[] t = world.Map.trees;
            var root = new GameObject("Trees");
            root.transform.SetParent(parent, false);
            if (t.Length < 4) return;
            var tiles = new MeshBuilder[Tiles * Tiles];
            float half = world.Heights.Half;
            for (int i = 0; i + 3 < t.Length; i += 4)
            {
                float x = t[i], z = t[i + 1];
                int tx = Mathf.Clamp((int)((x + half) / (2 * half) * Tiles), 0, Tiles - 1), tz = Mathf.Clamp((int)((z + half) / (2 * half) * Tiles), 0, Tiles - 1);
                MeshBuilder mb = tiles[tz * Tiles + tx] ?? (tiles[tz * Tiles + tx] = new MeshBuilder());
                Vector3 b = YolSpace.ToUnity(x, z, world.Heights.Sample(x, z) - 0.25f);
                uint h = Rng.Hash((int)(x * 10), (int)(z * 10), 77);
                float turn = (h & 0xFF) / 255f * Mathf.PI * 2f;
                int shade = (int)((h >> 8) & 3);
                if (t[i + 2] < 0.5f) Poplar(mb, b, t[i + 3], turn, shade);
                else FruitTree(mb, b, t[i + 3], turn, shade);
            }
            Material mat = Mats.Palette();
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i] != null) tiles[i].ToObject("trees_" + i, mat, root.transform, !Application.isMobilePlatform);   // no tree shadows on phones
        }

        static void Poplar(MeshBuilder mb, Vector3 b, float height, float turn, int shade)
        {
            Quaternion rot = Quaternion.Euler(0, turn * Mathf.Rad2Deg, 0);
            Vector2 trunk = ProcTextures.PaletteUv(shade & 1), leaf = ProcTextures.PaletteUv(4 + shade);
            float r = height * 0.085f;
            mb.Tube(b, rot, 0.16f, 0.11f, height * 0.22f + 0.25f, 5, trunk, false);
            Vector3 c = b + Vector3.up * (height * 0.18f);
            mb.Tube(c, rot, r * 0.55f, r, height * 0.22f, 6, leaf, false);
            mb.Tube(c + Vector3.up * (height * 0.22f), rot, r, r * 0.8f, height * 0.30f, 6, leaf, false);
            mb.Tube(c + Vector3.up * (height * 0.52f), rot, r * 0.8f, 0.03f, height * 0.30f, 6, leaf, false);
        }

        static void FruitTree(MeshBuilder mb, Vector3 b, float height, float turn, int shade)
        {
            Quaternion rot = Quaternion.Euler(0, turn * Mathf.Rad2Deg, 0);
            Vector2 trunk = ProcTextures.PaletteUv(shade & 1), leaf = ProcTextures.PaletteUv(8 + shade);
            float trunkH = height * 0.42f, r = height * 0.42f;
            mb.Tube(b, rot, 0.15f, 0.10f, trunkH + 0.25f, 5, trunk, false);
            mb.Ellipsoid(b + Vector3.up * (trunkH + r * 0.62f), new Vector3(r, r * 0.74f, r * 0.94f), 7, 4, leaf);
        }
    }
}
