using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WorldCreator.Scenery
{
    /// <summary>The evening: one low warm sun, the sky, the haze and a gentle grade.</summary>
    public static class Atmosphere
    {
        public static void Build(Camera camera)
        {
            // Low sun from the left, slightly behind the viewer: long shadows across the walls.
            Vector3 toSun = new Vector3(-0.85f, 0.36f, -0.34f).normalized;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Rgb(0xffbe80);
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.transform.rotation = Quaternion.LookRotation(-toSun);

            Set("_SkyTop", 0x5b4a80);
            Set("_SkyMid", 0xa8708f);
            Set("_SkyHorizon", 0xffa850);
            Set("_Dusk", 0xc08496);
            Set("_Mist", 0xae829a);
            Set("_ShadeSky", 0x8a75ac);
            Set("_ShadeGround", 0x5a426a);
            Shader.SetGlobalVector("_SunColor", (Vector4)(Rgb(0xffc486).linear * 1.6f));
            Shader.SetGlobalVector("_SunDirection", toSun);
            Shader.SetGlobalFloat("_FogStart", 48f);
            Shader.SetGlobalFloat("_FogDensity", 0.006f);

            RenderSettings.skybox = new Material(Resources.Load<Shader>("Sky"));
            RenderSettings.sun = sun;
            RenderSettings.fog = false; // the shaders do their own coloured haze

            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            Grade();
        }

        private static void Grade()
        {
            var volume = new GameObject("Grade").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.65f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            var tone = profile.Add<ColorAdjustments>();
            tone.contrast.Override(8f);
            tone.saturation.Override(6f);
            volume.sharedProfile = profile;
        }

        private static Color Rgb(int hex) =>
            new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        private static void Set(string name, int hex) => Shader.SetGlobalVector(name, (Vector4)Rgb(hex).linear);
    }
}
