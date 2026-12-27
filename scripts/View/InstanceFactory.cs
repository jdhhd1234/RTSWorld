using Godot;

namespace RTSWorld.View
{
    // C++가 채우는 MultiMesh를 만들어 장면에 붙인다.
    public sealed class InstanceFactory
    {
        public MultiMesh Create(Node3D parent, Mesh mesh, int capacity, bool hasShadow)
        {
            MultiMesh multimesh = new MultiMesh();
            multimesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            multimesh.UseCustomData = true;
            multimesh.Mesh = mesh;
            multimesh.InstanceCount = capacity;
            multimesh.VisibleInstanceCount = 0;
            MultiMeshInstance3D instance = new MultiMeshInstance3D();
            instance.Multimesh = multimesh;
            // 화면 밖 개체는 C++가 이미 뺐으므로 엔진의 컬링을 끈다.
            instance.CustomAabb = new Aabb(new Vector3(-20000.0f, -100.0f, -20000.0f), new Vector3(40000.0f, 400.0f, 40000.0f));
            if (!hasShadow)
            {
                instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
            parent.AddChild(instance);
            return multimesh;
        }
    }
}
