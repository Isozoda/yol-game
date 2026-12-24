using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Yol.Game
{
    // Sun with shadows, procedural sky, distance haze, and the post-processing volume.
    public static class EnvironmentBuilder
    {
        public static Light Build(Transform parent)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(31f, 62f, 0f);        // late-afternoon sun in the west-south-west: long shadows across the valley
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.90f, 0.73f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.6f; sun.shadowNormalBias = 0.6f;

            var horizon = new Color(0.82f, 0.84f, 0.86f);
            Material sky = Mats.Sky();
            sky.SetTexture("_MainTex", ProcTextures.Sky(-sunGo.transform.forward, horizon, Application.isMobilePlatform ? 768 : 1536));
            sky.SetFloat("_Exposure", 1f);
            sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));       // the shader's neutral tint
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.70f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.60f, 0.55f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.30f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.75f, 0.79f, 0.87f);
            RenderSettings.fogDensity = 0.00013f;                              // mountains 10 km away stay visible, hazy

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = Application.isMobilePlatform ? 90f : 180f;
                urp.shadowCascadeCount = Application.isMobilePlatform ? 2 : 4;
            }

            var volGo = new GameObject("PostProcessing");
            volGo.transform.SetParent(parent, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.25f); bloom.threshold.Override(1.0f); bloom.scatter.Override(0.6f);
            var ca = profile.Add<ColorAdjustments>(); ca.postExposure.Override(0.2f); ca.contrast.Override(10f); ca.saturation.Override(18f);
            var wb = profile.Add<WhiteBalance>(); wb.temperature.Override(6f);
            var vig = profile.Add<Vignette>(); vig.intensity.Override(0.22f); vig.smoothness.Override(0.5f); Vignette = vig;
            vol.sharedProfile = profile;
            return sun;
        }

        // Evening light for the walled places (showroom and yards); daylight again outside.
        static bool _evening;
        public static bool IsEvening => _evening;
        public static Vignette Vignette;
        public static void Evening(bool on)
        {
            if (on == _evening) return;
            _evening = on;
            Light sun = RenderSettings.sun;
            sun.intensity = on ? 0.55f : 1.5f;
            sun.color = on ? new Color(0.78f, 0.84f, 1f) : new Color(1f, 0.90f, 0.73f);
            sun.transform.rotation = on ? Quaternion.Euler(52f, 25f, 0f) : Quaternion.Euler(31f, 62f, 0f);
            RenderSettings.ambientSkyColor = on ? new Color(0.40f, 0.43f, 0.52f) : new Color(0.60f, 0.70f, 0.90f);
            RenderSettings.ambientEquatorColor = on ? new Color(0.36f, 0.34f, 0.33f) : new Color(0.60f, 0.55f, 0.48f);
            RenderSettings.ambientGroundColor = on ? new Color(0.20f, 0.18f, 0.16f) : new Color(0.36f, 0.30f, 0.22f);
            RenderSettings.fog = !on;
            Camera cam = Camera.main;
            if (cam != null) cam.farClipPlane = on ? 220f : 32000f;       // the hills far below the yards stay out of sight
            if (cam != null) { cam.clearFlags = on ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox; cam.backgroundColor = new Color(0.05f, 0.07f, 0.12f); }
        }

        public static Camera BuildCamera(Transform parent)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 32000f; cam.fieldOfView = 60f;
            cam.clearFlags = CameraClearFlags.Skybox;
            go.AddComponent<AudioListener>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            return cam;
        }
    }
}
