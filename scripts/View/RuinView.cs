using System.Collections.Generic;
using Godot;
using RTSWorld.Battle;

namespace RTSWorld.View
{
    // 부서지는 건물을 그린다. C++가 계산한 덩어리의 자리를 텍스처로 올리면 셰이더가 옮긴다.
    // 멀쩡한 건물은 지도가 그리다가 처음 맞을 때 이쪽으로 넘어온다.
    public sealed partial class RuinView : Node3D
    {
        private const string ShaderPath = "res://assets/shaders/ruin.gdshader";
        private const int TexelBytes = 16;
        private const float DebrisReach = 8.0f;

        private readonly List<MeshInstance3D> instances = new List<MeshInstance3D>();
        private readonly List<ImageTexture> textures = new List<ImageTexture>();
        private Ruins ruins;
        private Mesh[] sources;
        private int stateWidth;

        public void Setup(Ruins source, Mesh[] buildingMeshes)
        {
            ruins = source;
            sources = buildingMeshes;
            stateWidth = (int)ClassDB.ClassGetIntegerConstant("RuinSystem", "RUIN_STATE_WIDTH");
        }

        public void Refresh(double focusX, double focusZ, double metersPerUnit)
        {
            for (int id = instances.Count; id < ruins.Sites.Count; id++)
            {
                Open(id);
            }
            foreach (int id in ruins.Core.Call("take_changed").AsInt32Array())
            {
                Upload(id);
            }
            for (int id = 0; id < instances.Count; id++)
            {
                RuinData site = ruins.Sites[id];
                Vector3 position = new Vector3((float)((site.WorldX - focusX) * metersPerUnit), 0.0f, (float)((site.WorldZ - focusZ) * metersPerUnit));
                instances[id].Position = position;
            }
        }

        private void Open(int id)
        {
            RuinData site = ruins.Sites[id];
            Mesh source = sources[site.MeshIndex];
            ArrayMesh mesh = new ArrayMesh();
            Mesh.ArrayFormat format = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
            MeshInstance3D instance = new MeshInstance3D();
            // 마지막 표면은 부서져야 드러나는 콘크리트 속살이다.
            for (int surface = 0; surface <= source.GetSurfaceCount(); surface++)
            {
                Godot.Collections.Array arrays = ruins.Core.Call("get_model_arrays", site.Model, surface).AsGodotArray();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, format);
                mesh.SurfaceSetMaterial(surface, CreateMaterial(source, surface));
            }
            instance.Mesh = mesh;
            instance.Rotation = new Vector3(0.0f, site.Heading, 0.0f);
            // 잔해가 벽 밖으로 흩어져도 화면에서 잘리지 않게 한다.
            instance.CustomAabb = site.Bounds.Grow(DebrisReach);
            AddChild(instance);
            instances.Add(instance);
            textures.Add(null);
            Upload(id);
        }

        private Material CreateMaterial(Mesh source, int surface)
        {
            if (!ResourceLoader.Exists(ShaderPath))
            {
                return new StandardMaterial3D();
            }
            ShaderMaterial material = new ShaderMaterial();
            material.Shader = GD.Load<Shader>(ShaderPath);
            if (surface == source.GetSurfaceCount())
            {
                material.SetShaderParameter("concrete", true);
            }
            else if (source.SurfaceGetMaterial(surface) is BaseMaterial3D plain)
            {
                material.SetShaderParameter("albedo_tex", plain.AlbedoTexture);
                material.SetShaderParameter("albedo_color", plain.AlbedoColor);
            }
            return material;
        }

        private void Upload(int id)
        {
            byte[] bytes = ruins.Core.Call("get_state", id).AsByteArray();
            Image image = Image.CreateFromData(stateWidth, bytes.Length / (stateWidth * TexelBytes), false, Image.Format.Rgbaf, bytes);
            if (textures[id] != null)
            {
                textures[id].Update(image);
                return;
            }
            textures[id] = ImageTexture.CreateFromImage(image);
            for (int surface = 0; surface < instances[id].Mesh.GetSurfaceCount(); surface++)
            {
                if (instances[id].Mesh.SurfaceGetMaterial(surface) is ShaderMaterial material)
                {
                    material.SetShaderParameter("state_tex", textures[id]);
                }
            }
        }
    }
}
