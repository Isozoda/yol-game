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
            sunGo.transform.rotation = Quaternion.Euler(38f, 152f, 0f);       // afternoon sun from the south-west... light travels to the north-east
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.6f; sun.shadowNormalBias = 0.6f;

            Material sky = Mats.Sky();
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.85f);
            sky.SetColor("_SkyTint", new Color(0.50f, 0.55f, 0.60f));
            sky.SetColor("_GroundColor", new Color(0.62f, 0.58f, 0.52f));
            sky.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.66f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.50f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.25f, 0.20f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.70f, 0.77f, 0.86f);
            RenderSettings.fogDensity = 0.00011f;                              // mountains 10 km away stay visible, hazy

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = 160f;
                urp.shadowCascadeCount = Application.isMobilePlatform ? 2 : 4;
            }

            var volGo = new GameObject("PostProcessing");
            volGo.transform.SetParent(parent, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.25f); bloom.threshold.Override(1.0f); bloom.scatter.Override(0.6f);
            var ca = profile.Add<ColorAdjustments>(); ca.postExposure.Override(0.15f); ca.contrast.Override(12f); ca.saturation.Override(14f);
            var vig = profile.Add<Vignette>(); vig.intensity.Override(0.22f); vig.smoothness.Override(0.5f);
            vol.sharedProfile = profile;
            return sun;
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
