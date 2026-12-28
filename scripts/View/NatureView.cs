using System.Collections.Generic;
using Godot;

namespace RTSWorld.View
{
    // 나무, 풀, 바위 모델을 읽어 C++ NatureDrawer에 넘긴다. 어디에 놓을지는 C++가 정한다.
    public sealed partial class NatureView : Node3D
    {
        private const string Folder = "nature_ph/";
        private const float TreeNearPixels = 350.0f;
        private const float NearPixels = 110.0f;
        private const int FirstCapacity = 16; // C++가 필요한 만큼 늘린다
        private const int MaxMeshes = 3;
        private const float LeafBrightness = 0.82f; // 그림판과 달리 하늘 그늘이 구워져 있지 않다
        private const float FlatRatio = 1.5f; // 높이의 이만큼보다 넓으면 풀밭처럼 눕혀 그린다

        private readonly InstanceFactory factory = new InstanceFactory();
        // C++는 RID만 알고 있으므로 여기서 붙들어 둔다.
        private readonly List<MultiMesh> targets = new List<MultiMesh>();

        // 바위 능선 모델의 크기. 전장의 장애물이 쓴다.
        public List<Aabb> OutcropBounds { get; } = new List<Aabb>();

        public void Setup(GodotObject map, ModelLibrary library)
        {
            List<NatureModel> models = new NatureCatalog().Models;
            foreach (NatureModel model in models)
            {
                if (!library.HasModel($"{Folder}{model.File}"))
                {
                    // 바위의 종류 번호가 밀리지 않도록 하나라도 없으면 모두 그리지 않는다.
                    GD.PushWarning($"자연물 모델이 없다: {model.File}. tools/fetch_nature.py와 tools/bake_nature.py로 만든다.");
                    return;
                }
            }
            foreach (NatureModel model in models)
            {
                foreach (string variant in model.Variants)
                {
                    AddVariant(map, library, model, variant);
                }
            }
        }

        private void AddVariant(GodotObject map, ModelLibrary library, NatureModel model, string variant)
        {
            string file = $"{Folder}{model.File}";
            bool hasShadow = model.Group != NatureGroup.Grass && model.Group != NatureGroup.Moss && model.Group != NatureGroup.Fern;
            Mesh near = library.LoadPart(file, $"{variant}_lod0", false);
            Mesh board = library.LoadPart(file, $"{variant}_impostor", true);
            float nearPixels = NearPixels;
            float size = near.GetAabb().GetLongestAxisSize();
            float hasBoard = 0.0f;
            if (model.Group == NatureGroup.Conifer || model.Group == NatureGroup.Broadleaf)
            {
                nearPixels = TreeNearPixels;
            }
            Godot.Collections.Array<Rid> rids = new Godot.Collections.Array<Rid>();
            List<int> capacities = new List<int>();
            for (int lod = 0; lod < MaxMeshes; lod++)
            {
                Mesh mesh = library.LoadPart(file, $"{variant}_lod{lod}", false);
                if (mesh != null)
                {
                    SetBrightness(mesh, model.Brightness * LeafBrightness);
                    AddTarget(mesh, model.Capacity, hasShadow, rids, capacities);
                }
            }
            if (board != null)
            {
                hasBoard = 1.0f;
                AddTarget(CreateBoard(board, model.Brightness), model.Capacity, hasShadow, rids, capacities);
            }
            map.Call("add_nature_model", (int)model.Group, rids, capacities.ToArray(), new Vector4(size, model.Scale, nearPixels, hasBoard));
            if (model.Group == NatureGroup.Outcrop)
            {
                OutcropBounds.Add(near.GetAabb());
            }
        }

        private void AddTarget(Mesh mesh, int capacity, bool hasShadow, Godot.Collections.Array<Rid> rids, List<int> capacities)
        {
            MultiMesh target = factory.Create(this, mesh, FirstCapacity, hasShadow);
            targets.Add(target);
            rids.Add(target.GetRid());
            capacities.Add(capacity);
        }

        private void SetBrightness(Mesh mesh, float brightness)
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.SurfaceGetMaterial(surface) is ShaderMaterial leaf)
                {
                    leaf.SetShaderParameter("brightness", brightness);
                }
            }
        }

        private Mesh CreateBoard(Mesh board, float brightness)
        {
            Aabb bounds = board.GetAabb();
            float height = bounds.GetCenter().Y * 2.0f;
            ShaderMaterial material = new ShaderMaterial();
            material.Shader = GD.Load<Shader>("res://shaders/impostor.gdshader");
            if (board.SurfaceGetMaterial(0) is BaseMaterial3D source)
            {
                material.SetShaderParameter("albedo_texture", source.AlbedoTexture);
                material.SetShaderParameter("normal_texture", source.NormalTexture);
            }
            material.SetShaderParameter("middle", bounds.GetCenter().Y);
            material.SetShaderParameter("brightness", brightness);
            if (bounds.Size.X > height * FlatRatio)
            {
                material.SetShaderParameter("is_flat", 1.0f);
            }
            Mesh result = (Mesh)board.Duplicate();
            result.SurfaceSetMaterial(0, material);
            return result;
        }
    }
}
