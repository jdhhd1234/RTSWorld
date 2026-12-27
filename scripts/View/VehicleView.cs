using Godot;
using RTSWorld.Battle;

namespace RTSWorld.View
{
    // 전장의 차량을 그린다. 부서진 차량은 검게 탄 채 남는다.
    public sealed partial class VehicleView : Node3D
    {
        private const int Capacity = 300;

        private static readonly Color CharColor = new Color(0.16f, 0.14f, 0.13f);

        private MultiMesh[] intact;
        private MultiMesh[] wrecked;

        public void Setup(ModelLibrary library)
        {
            string[] models = TacticalView.VehicleModels;
            InstanceFactory factory = new InstanceFactory();
            intact = new MultiMesh[models.Length];
            wrecked = new MultiMesh[models.Length];
            StandardMaterial3D burnt = new StandardMaterial3D();
            burnt.AlbedoColor = CharColor;
            burnt.Roughness = 1.0f;
            for (int kind = 0; kind < models.Length; kind++)
            {
                Mesh mesh = library.LoadModel(models[kind], new Vector3(3.5f, 2.6f, 7.5f));
                intact[kind] = factory.Create(this, mesh, Capacity, true);
                Mesh burntMesh = (Mesh)mesh.Duplicate();
                for (int surface = 0; surface < burntMesh.GetSurfaceCount(); surface++)
                {
                    burntMesh.SurfaceSetMaterial(surface, burnt);
                }
                wrecked[kind] = factory.Create(this, burntMesh, Capacity, true);
            }
        }

        public void Refresh(VehicleData[] vehicles)
        {
            for (int kind = 0; kind < intact.Length; kind++)
            {
                intact[kind].VisibleInstanceCount = 0;
                wrecked[kind].VisibleInstanceCount = 0;
            }
            foreach (VehicleData vehicle in vehicles)
            {
                MultiMesh target = intact[(int)vehicle.Kind];
                if (!vehicle.IsAlive)
                {
                    target = wrecked[(int)vehicle.Kind];
                }
                int index = target.VisibleInstanceCount;
                if (index < Capacity)
                {
                    target.VisibleInstanceCount = index + 1;
                    target.SetInstanceTransform(index, new Transform3D(new Basis(Vector3.Up, vehicle.Heading), new Vector3(vehicle.X, 0.0f, vehicle.Z)));
                }
            }
        }
    }
}
