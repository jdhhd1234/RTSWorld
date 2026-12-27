using Godot;

namespace RTSWorld.View
{
    // LOD3의 병사와 차량을 그리는 MultiMesh를 준비한다. 채우는 일은 C++가 한다.
    public sealed partial class TacticalView : Node3D
    {
        private const int LodCount = 5;

        // native/src/world/force_data.hpp의 ElementKind와 순서가 같아야 한다.
        private static readonly string[] UnitModels =
            { "infantry", "engineer", "zombie", "boomer", "fester" };
        public static readonly string[] VehicleModels =
            { "vehicles/m1a2", "vehicles/bradley", "vehicles/howitzer", "vehicles/military_truck" };

        private readonly InstanceFactory factory = new InstanceFactory();
        private GodotObject forces;

        public void Setup(GodotObject forceField, ModelLibrary library)
        {
            forces = forceField;
            for (int kind = 0; kind < UnitModels.Length; kind++)
            {
                for (int lod = 0; lod < LodCount; lod++)
                {
                    Mesh mesh = library.LoadUnit(UnitModels[kind], lod);
                    if (lod == 0 && mesh.HasMeta("clips"))
                    {
                        // 첫 줄이 대기 동작이다: 시작 프레임, 프레임 수, 기준 속도, 반복
                        float[] clips = mesh.GetMeta("clips").AsFloat32Array();
                        forces.Call("set_idle_clip", kind, clips[0], clips[1]);
                    }
                    AddElement(kind, lod, mesh);
                }
            }
            for (int i = 0; i < VehicleModels.Length; i++)
            {
                AddElement(UnitModels.Length + i, 0, library.LoadModel(VehicleModels[i], new Vector3(3.5f, 2.6f, 7.5f)));
            }
        }

        public void Refresh(bool isTactical, double seconds)
        {
            Visible = isTactical;
            if (!isTactical)
            {
                return;
            }
            forces.Call("draw_elements", seconds);
        }

        private void AddElement(int kind, int lod, Mesh mesh)
        {
            int capacity = forces.Call("get_element_capacity", kind, lod).AsInt32();
            MultiMesh multimesh = factory.Create(this, mesh, capacity, true);
            forces.Call("set_element_target", kind, lod, multimesh.GetRid());
        }
    }
}
