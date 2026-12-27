using Godot;

namespace RTSWorld.View
{
    // 전투 효과가 함께 쓰는 재질과 텍스처.
    public static class EffectMaterials
    {
        public static StandardMaterial3D Create(BaseMaterial3D.BlendModeEnum blend)
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.BlendMode = blend;
            material.VertexColorUseAsAlbedo = true;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            material.DisableReceiveShadows = true;
            return material;
        }

        // 가운데가 짙고 가장자리로 사라지는 원
        public static GradientTexture2D CreateSoftDisc()
        {
            Gradient gradient = new Gradient();
            gradient.SetColor(0, Colors.White);
            gradient.SetColor(1, new Color(1.0f, 1.0f, 1.0f, 0.0f));
            gradient.AddPoint(0.4f, new Color(1.0f, 1.0f, 1.0f, 0.8f));
            GradientTexture2D texture = new GradientTexture2D();
            texture.Gradient = gradient;
            texture.Fill = GradientTexture2D.FillEnum.Radial;
            texture.FillFrom = new Vector2(0.5f, 0.5f);
            texture.FillTo = new Vector2(1.0f, 0.5f);
            return texture;
        }
    }
}
