using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Yol.Game;

namespace Yol.EditorTools
{
    // One-time project setup: material assets (so their shader variants survive an iOS build),
    // the empty start scene (with fog on, so fog variants survive too) and player settings.
    //   unity run <project> --execute-method Yol.EditorTools.YolSetup.Run   (or menu Yol > Setup Project)
    public static class YolSetup
    {
        public const string ScenePath = "Assets/Scenes/Yol.unity";

        [MenuItem("Yol/Setup Project")]
        public static void Run()
        {
            Directory.CreateDirectory("Assets/Resources/Materials");
            Directory.CreateDirectory("Assets/Scenes");

            // Detail texture as a real asset, so the terrain material keeps its detail keyword.
            const string detailPath = "Assets/Resources/Materials/yol_detail.png";
            File.WriteAllBytes(detailPath, ProcTextures.Detail(256).EncodeToPNG());
            AssetDatabase.ImportAsset(detailPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(detailPath);
            imp.sRGBTexture = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 4;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            var detail = AssetDatabase.LoadAssetAtPath<Texture2D>(detailPath);

            Shader lit = Shader.Find(Mats.LitShader), unlit = Shader.Find(Mats.UnlitShader), sky = Shader.Find(Mats.SkyShader);
            if (lit == null || unlit == null || sky == null) throw new System.Exception("URP shaders not found — is the Universal RP package installed?");

            var m = new Material(lit);
            m.SetFloat("_Smoothness", 0.05f);
            Save(m, "YolLit");

            m = new Material(lit);
            m.SetFloat("_Smoothness", 0f);
            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(600, 600));
            m.EnableKeyword("_DETAIL_MULX2");
            Save(m, "YolTerrain");

            MakeGlass(lit);
            MakeSmoke();
            Save(new Material(unlit), "YolUnlit");
            Save(new Material(sky), "YolSky");

            // Map textures: keep full size and good quality.
            foreach (string tex in new[] { "Assets/Resources/yol_ground.jpg", "Assets/Resources/yol_backdrop.jpg" })
            {
                if (!(AssetImporter.GetAtPath(tex) is TextureImporter ti)) { Debug.LogWarning("Yol: " + tex + " is missing — run MapBuilder"); continue; }
                ti.maxTextureSize = 2048; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8;
                ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.npotScale = TextureImporterNPOTScale.None;
                ti.SaveAndReimport();
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00011f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "Yol";
            PlayerSettings.productName = "Ёл";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Yol: setup done — scene " + ScenePath + ", materials in Assets/Resources/Materials.");
        }

        // Car windows: see-through, so the people inside show. Needs an asset so its transparent variant is kept in the build.
        public static void MakeGlass() { MakeGlass(Shader.Find(Mats.LitShader)); AssetDatabase.SaveAssets(); }

        static void MakeGlass(Shader lit)
        {
            var g = new Material(lit);
            g.SetFloat("_Surface", 1); g.SetFloat("_Blend", 0);
            g.SetFloat("_SrcBlend", 5); g.SetFloat("_DstBlend", 10); g.SetFloat("_ZWrite", 0);
            g.SetOverrideTag("RenderType", "Transparent");
            g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            g.renderQueue = 3000;
            g.SetShaderPassEnabled("ShadowCaster", false);
            g.SetColor("_BaseColor", new Color(0.12f, 0.18f, 0.24f, 0.30f));
            g.SetFloat("_Smoothness", 0.95f);
            Save(g, "YolGlass");
        }

        // Soft round puff for tyre smoke and dust: a transparent particle material with its own texture.
        static void MakeSmoke()
        {
            const string tex = "Assets/Resources/Materials/yol_puff.png";
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - n * 0.5f) * (x - n * 0.5f) + (y - n * 0.5f) * (y - n * 0.5f)) / (n * 0.5f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
                }
            File.WriteAllBytes(tex, t.EncodeToPNG());
            AssetDatabase.ImportAsset(tex, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(tex);
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) { Debug.LogWarning("Yol: particle shader not found; smoke falls back to a plain material"); return; }
            var m = new Material(sh);
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", Color.white);
            Save(m, "YolSmoke");
        }

        static void Save(Material m, string name)
        {
            string path = "Assets/Resources/Materials/" + name + ".mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
        }
    }
}
