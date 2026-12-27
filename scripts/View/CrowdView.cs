using Godot;

namespace RTSWorld.View
{
    // 전장의 병사와 괴생명체를 그린다. LOD, 컬링, 동작은 CrowdSystem이 정하고 여기서는 버퍼만 옮긴다.
    public sealed partial class CrowdView : Node3D
    {
        private const int LodCount = 5;
        private const int CustomFields = 4; // 동작 하나의 값 수
        private const int PoseCount = 17;

        // FighterKind와 순서가 같아야 한다.
        private static readonly string[] Models =
            { "infantry", "engineer", "zombie", "civilian", "boomer", "flybat", "fester" };

        private readonly MultiMesh[,] targets = new MultiMesh[Models.Length, LodCount];

        // 종류마다 CrowdSystem.set_unit_clips에 넘길 표. 구운 메시가 없으면 비어 있다.
        public float[][] Clips { get; } = new float[Models.Length][];

        public void Setup(ModelLibrary library)
        {
            InstanceFactory factory = new InstanceFactory();
            for (int kind = 0; kind < Models.Length; kind++)
            {
                Clips[kind] = System.Array.Empty<float>();
                for (int lod = 0; lod < LodCount; lod++)
                {
                    Mesh mesh = library.LoadUnit(Models[kind], lod);
                    if (lod == 0 && mesh.HasMeta("clips"))
                    {
                        float[] clips = mesh.GetMeta("clips").AsFloat32Array();
                        if (clips.Length == PoseCount * CustomFields)
                        {
                            Clips[kind] = clips;
                        }
                    }
                    targets[kind, lod] = factory.Create(this, mesh, 0, true);
                }
            }
        }

        public void Refresh(GodotObject crowd, Camera3D camera, float screenHeight, Vector3 origin, float delta)
        {
            crowd.Call("update_render", camera, screenHeight, delta, origin);
            for (int kind = 0; kind < Models.Length; kind++)
            {
                for (int lod = 0; lod < LodCount; lod++)
                {
                    MultiMesh target = targets[kind, lod];
                    int count = crowd.Call("get_visible_count", kind, lod).AsInt32();
                    if (count > 0)
                    {
                        int capacity = crowd.Call("get_capacity", kind, lod).AsInt32();
                        if (target.InstanceCount != capacity)
                        {
                            target.InstanceCount = capacity;
                        }
                        // C# 배열로 바꾸지 않고 그대로 넘긴다.
                        target.Set(MultiMesh.PropertyName.Buffer, crowd.Call("get_buffer", kind, lod));
                    }
                    target.VisibleInstanceCount = count;
                }
            }
        }
    }
}
