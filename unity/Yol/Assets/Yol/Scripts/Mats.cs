using System.Collections.Generic;
using UnityEngine;

namespace Yol.Game
{
    // All materials start from assets in Resources/Materials (made by Yol > Setup Project).
    // That keeps their shader variants in an iOS build; Shader.Find alone would get stripped.
    public static class Mats
    {
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        static readonly int Metallic = Shader.PropertyToID("_Metallic");

        public const string LitShader = "Universal Render Pipeline/Lit";
        public const string UnlitShader = "Universal Render Pipeline/Unlit";
        public const string SkyShader = "Skybox/Panoramic";

        static Material Base(string asset, string shader)
        {
            Material m = Resources.Load<Material>("Materials/" + asset);
            if (m != null) return new Material(m);
            Shader s = Shader.Find(shader);
            if (s == null) { Debug.LogError("Yol: shader missing: " + shader + " — run Yol > Setup Project"); s = Shader.Find("Sprites/Default"); }
            return new Material(s);
        }

        public static Material Lit(Color color, float smoothness = 0.05f, float metallic = 0f)
        {
            string key = "lit" + (Color32)color + smoothness + "/" + metallic;
            if (Cache.TryGetValue(key, out Material m)) return m;
            m = Base("YolLit", LitShader);
            m.SetColor(BaseColor, color); m.SetFloat(Smoothness, smoothness); m.SetFloat(Metallic, metallic);
            m.enableInstancing = true;
            return Cache[key] = m;
        }

        // See-through window glass (asset made by Yol > Setup Project); falls back to dark opaque glass.
        public static Material Glass()
        {
            if (Cache.TryGetValue("glass", out Material m)) return m;
            Material src = Resources.Load<Material>("Materials/YolGlass");
            m = src != null ? new Material(src) : Lit(new Color(0.10f, 0.16f, 0.22f), 0.92f, 0.3f);
            return Cache["glass"] = m;
        }

        public static Material Textured(string key, Texture tex, Color tint, float smoothness = 0.03f)
        {
            key = "tex" + key + (Color32)tint;
            if (Cache.TryGetValue(key, out Material m)) return m;
            m = Base("YolLit", LitShader);
            m.SetTexture(BaseMap, tex); m.SetColor(BaseColor, tint); m.SetFloat(Smoothness, smoothness);
            return Cache[key] = m;
        }

        public static Material Unlit(Color color)
        {
            string key = "unlit" + (Color32)color;
            if (Cache.TryGetValue(key, out Material m)) return m;
            m = Base("YolUnlit", UnlitShader);
            m.SetColor(BaseColor, color);
            return Cache[key] = m;
        }

        // Satellite photo + fine detail texture (URP Lit detail variant; the mesh must have tangents).
        public static Material Terrain(Texture ground, float detailTilesX, float detailTilesY)
        {
            Material m = Base("YolTerrain", LitShader);
            m.SetTexture(BaseMap, ground);
            m.SetColor(BaseColor, new Color(1.10f, 1.13f, 1.0f));   // lift the flat satellite colour a little
            m.SetFloat(Smoothness, 0f);
            if (m.GetTexture("_DetailAlbedoMap") == null) m.SetTexture("_DetailAlbedoMap", ProcTextures.Detail());
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(detailTilesX, detailTilesY));
            m.EnableKeyword("_DETAIL_MULX2");
            return m;
        }

        public static Material Sky() => Base("YolSky", SkyShader);

        static Texture2D _palette;
        public static Material Palette()
        {
            if (_palette == null) _palette = ProcTextures.PaletteTexture();
            return Textured("palette", _palette, Color.white, 0f);
        }
    }
}
