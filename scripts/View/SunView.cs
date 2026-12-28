using System;
using Godot;

namespace RTSWorld.View
{
    // 해, 하늘빛, 안개, 색조. 전술화면은 아르마처럼 채도가 낮은 햇빛과 푸른 연무로 비추고, 지도는 색이 그대로 읽히게 고르게 비춘다.
    public sealed partial class SunView : Node3D
    {
        private const float SunElevation = 40.0f;
        private const float SunHeading = -38.0f;
        private const float MapElevation = 52.0f;
        // 땅이 사진에서 밝은 지도 색으로 바뀌는 높이(미터). 그만큼 빛을 줄인다.
        private const double PhotoHeight = 450.0;
        private const double PaintedHeight = 2000.0;
        private const float PhotoSunEnergy = 1.75f;
        private const float PaintedSunEnergy = 0.95f;
        private const float PhotoSkyEnergy = 1.05f;
        private const float PaintedSkyEnergy = 0.45f;

        private readonly DirectionalLight3D sun = new DirectionalLight3D();
        private readonly Godot.Environment environment = new Godot.Environment();
        private bool isTactical;

        public void Setup()
        {
            AddChild(sun);
            sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
            sun.DirectionalShadowBlendSplits = true;

            // 카메라가 늘 아래를 보므로 하늘은 화면에 나오지 않고 그늘의 색과 반사에만 쓰인다.
            ProceduralSkyMaterial dome = new ProceduralSkyMaterial();
            dome.SkyTopColor = new Color(0.20f, 0.38f, 0.68f);
            dome.SkyHorizonColor = new Color(0.66f, 0.74f, 0.82f);
            dome.GroundHorizonColor = new Color(0.55f, 0.53f, 0.46f);
            dome.GroundBottomColor = new Color(0.24f, 0.21f, 0.15f);
            Sky sky = new Sky();
            sky.SkyMaterial = dome;
            environment.Sky = sky;
            environment.BackgroundMode = Godot.Environment.BGMode.Color;
            environment.BackgroundColor = new Color(0.30f, 0.45f, 0.55f);

            environment.GlowIntensity = 0.5f;
            environment.GlowBloom = 0.0f;
            environment.GlowHdrThreshold = 1.3f;
            environment.FogMode = Godot.Environment.FogModeEnum.Depth;
            environment.FogLightColor = new Color(0.50f, 0.58f, 0.66f);
            environment.FogDensity = 0.5f;
            environment.FogSunScatter = 0.1f;
            environment.AdjustmentSaturation = 0.72f;
            environment.AdjustmentContrast = 1.0f;

            WorldEnvironment node = new WorldEnvironment();
            node.Environment = environment;
            AddChild(node);
            Apply();
        }

        public void Refresh(bool isTacticalNow, double viewHeight, double eyeDistance)
        {
            if (isTactical != isTacticalNow)
            {
                isTactical = isTacticalNow;
                Apply();
            }
            if (isTactical)
            {
                sun.DirectionalShadowMaxDistance = (float)Math.Min(eyeDistance * 2.5, 2500.0);
                float painted = (float)Math.Clamp((viewHeight - PhotoHeight) / (PaintedHeight - PhotoHeight), 0.0, 1.0);
                sun.LightEnergy = Mathf.Lerp(PhotoSunEnergy, PaintedSunEnergy, painted);
                environment.AmbientLightEnergy = Mathf.Lerp(PhotoSkyEnergy, PaintedSkyEnergy, painted);
                // 어느 높이에서나 화면 위쪽만 살짝 뿌옇게 한다.
                environment.FogDepthBegin = (float)eyeDistance * 0.9f;
                environment.FogDepthEnd = (float)eyeDistance * 3.5f;
            }
        }

        private void Apply()
        {
            sun.ShadowEnabled = isTactical;
            environment.GlowEnabled = isTactical;
            environment.FogEnabled = isTactical;
            environment.AdjustmentEnabled = isTactical;
            if (isTactical)
            {
                sun.RotationDegrees = new Vector3(-SunElevation, SunHeading, 0.0f);
                sun.LightColor = new Color(1.0f, 0.94f, 0.83f);
                environment.AmbientLightSource = Godot.Environment.AmbientSource.Sky;
                environment.TonemapMode = Godot.Environment.ToneMapper.Aces;
                environment.TonemapWhite = 6.0f;
                return;
            }
            sun.RotationDegrees = new Vector3(-MapElevation, SunHeading, 0.0f);
            sun.LightColor = new Color(1.0f, 0.97f, 0.90f);
            sun.LightEnergy = 0.95f;
            environment.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            environment.AmbientLightColor = new Color(0.80f, 0.86f, 0.95f);
            environment.AmbientLightEnergy = 0.45f;
            environment.TonemapMode = Godot.Environment.ToneMapper.Linear;
        }
    }
}
