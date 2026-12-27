using Godot;

namespace RTSWorld.View
{
    // 같은 메시로 그리는 효과 묶음. 프레임마다 Begin 뒤에 Add로 다시 채운다.
    public sealed class EffectLayer
    {
        private readonly MultiMesh multimesh = new MultiMesh();
        private int count;

        public EffectLayer(Node3D parent, Mesh mesh, int capacity)
        {
            multimesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            multimesh.UseColors = true;
            multimesh.UseCustomData = true;
            multimesh.Mesh = mesh;
            multimesh.InstanceCount = capacity;
            multimesh.VisibleInstanceCount = 0;
            MultiMeshInstance3D instance = new MultiMeshInstance3D();
            instance.Multimesh = multimesh;
            instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            instance.CustomAabb = new Aabb(new Vector3(-20000.0f, -100.0f, -20000.0f), new Vector3(40000.0f, 400.0f, 40000.0f));
            parent.AddChild(instance);
        }

        public void Begin()
        {
            count = 0;
        }

        public void Add(Transform3D transform, Color color, Color custom)
        {
            if (count >= multimesh.InstanceCount)
            {
                return;
            }
            multimesh.SetInstanceTransform(count, transform);
            multimesh.SetInstanceColor(count, color);
            multimesh.SetInstanceCustomData(count, custom);
            count++;
        }

        public void End()
        {
            multimesh.VisibleInstanceCount = count;
        }
    }
}
