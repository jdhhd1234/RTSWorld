using System;
using System.Collections.Generic;
using Godot;

namespace RTSWorld.View
{
    // assets의 모델을 MultiMesh에 쓸 수 있는 메시 하나로 읽는다.
    public sealed class ModelLibrary
    {
        private const string ModelRoot = "res://assets/models/v2/";
        private const int LastUnitLod = 3;

        private readonly Dictionary<string, Mesh> models = new Dictionary<string, Mesh>();

        // 동작이 구워진 유닛 메시. lod가 파일보다 많으면 마지막 것을 쓴다.
        public Mesh LoadUnit(string name, int lod)
        {
            string path = $"{ModelRoot}units/baked/{name}_lod{Math.Min(lod, LastUnitLod)}.res";
            if (!ResourceLoader.Exists(path))
            {
                return CreatePlaceholder(new Vector3(0.6f, 1.8f, 0.6f));
            }
            return GD.Load<Mesh>(path);
        }

        public bool HasModel(string name)
        {
            return ResourceLoader.Exists($"{ModelRoot}{name}.glb");
        }

        public Mesh LoadModel(string name, Vector3 placeholderSize)
        {
            if (models.TryGetValue(name, out Mesh loaded))
            {
                return loaded;
            }
            string path = $"{ModelRoot}{name}.glb";
            if (!ResourceLoader.Exists(path))
            {
                return CreatePlaceholder(placeholderSize);
            }
            Node root = GD.Load<PackedScene>(path).Instantiate();
            ArrayMesh merged = new ArrayMesh();
            foreach (Node node in root.FindChildren("*", "MeshInstance3D", true, false))
            {
                MergeMesh(merged, (MeshInstance3D)node, root, name);
            }
            root.Free();
            models.Add(name, merged);
            return merged;
        }

        // 파일 안의 노드 하나만 메시로 읽는다. 그 노드가 없으면 null
        // keepsMaterial이면 잎 재질로 바꾸지 않고 파일의 재질을 그대로 둔다.
        public Mesh LoadPart(string name, string node, bool keepsMaterial)
        {
            string key = $"{name}/{node}";
            if (models.TryGetValue(key, out Mesh loaded))
            {
                return loaded;
            }
            Node root = GD.Load<PackedScene>($"{ModelRoot}{name}.glb").Instantiate();
            ArrayMesh part = null;
            if (root.FindChild(node, true, false) is MeshInstance3D source)
            {
                part = new ArrayMesh();
                MergeMesh(part, source, root, name);
                if (keepsMaterial)
                {
                    part.SurfaceSetMaterial(0, source.GetActiveMaterial(0));
                }
            }
            root.Free();
            models.Add(key, part);
            return part;
        }

        private void MergeMesh(ArrayMesh merged, MeshInstance3D source, Node root, string name)
        {
            Transform3D transform = source.Transform;
            Node parent = source.GetParent();
            while (parent != root && parent is Node3D parentSpatial)
            {
                transform = parentSpatial.Transform * transform;
                parent = parent.GetParent();
            }
            for (int surface = 0; surface < source.Mesh.GetSurfaceCount(); surface++)
            {
                Material material = source.GetActiveMaterial(surface);
                if (material is BaseMaterial3D plain && plain.AlbedoTexture == null)
                {
                    // 식물은 텍스처 없이 꼭짓점 색으로 칠해져 있다.
                    plain.VertexColorUseAsAlbedo = true;
                    plain.VertexColorIsSrgb = name.StartsWith("nature/");
                }
                if (material is BaseMaterial3D leaf && leaf.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)
                {
                    material = CreateFoliageMaterial(leaf);
                }
                SurfaceTool tool = new SurfaceTool();
                tool.AppendFrom(source.Mesh, surface, transform);
                tool.SetMaterial(material);
                tool.Commit(merged);
            }
        }

        private ShaderMaterial CreateFoliageMaterial(BaseMaterial3D leaf)
        {
            ShaderMaterial foliage = new ShaderMaterial();
            foliage.Shader = GD.Load<Shader>("res://shaders/foliage.gdshader");
            foliage.SetShaderParameter("albedo_texture", leaf.AlbedoTexture);
            return foliage;
        }

        // assets가 없는 저장소에서도 실행되도록 크기만 같은 상자를 쓴다.
        private Mesh CreatePlaceholder(Vector3 size)
        {
            BoxMesh box = new BoxMesh();
            box.Size = size;
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = new Color(0.36f, 0.40f, 0.28f);
            SurfaceTool tool = new SurfaceTool();
            tool.AppendFrom(box, 0, new Transform3D(Basis.Identity, new Vector3(0.0f, size.Y * 0.5f, 0.0f)));
            tool.SetMaterial(material);
            return tool.Commit();
        }
    }
}
