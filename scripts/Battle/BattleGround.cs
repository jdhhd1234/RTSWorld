using System;
using System.Collections.Generic;
using Godot;
using RTSWorld.View;
using RTSWorld.World;

namespace RTSWorld.Battle
{
    // 전장 하나의 장애물: 지도의 물과 건물, 캠프와 진지의 소품.
    public sealed class BattleGround
    {
        private const int WaterFields = 4;
        private const int WallFields = 5;
        private const int BuildingFields = 10;
        private const int RockFields = 5;
        private const float RockFill = 0.85f; // 능선은 상자의 모서리까지 차지 않는다
        private const float WallThickness = 0.6f;
        private const float WaterHeight = 0.5f;

        private readonly List<BuildingData> buildings = new List<BuildingData>();

        public BattleGround(BattleFrame frame)
        {
            Frame = frame;
            Crowd = ClassDB.Instantiate("CrowdSystem").AsGodotObject();
        }

        public BattleFrame Frame { get; }

        public GodotObject Crowd { get; }

        public List<BuildingData> Buildings
        {
            get { return buildings; }
        }

        // 지도 파일을 읽어 오래 걸리므로 다른 스레드에서 부른다. 장면 트리는 건드리지 않는다.
        public void Build(GodotObject map, double worldX, double worldZ, CampSites camps, Aabb[] propBounds, Aabb[] buildingBounds, Aabb[] rockBounds)
        {
            Godot.Collections.Dictionary survey = map.Call("survey_ground", worldX, worldZ).AsGodotDictionary();
            AddWater(survey["water"].AsFloat32Array());
            AddWalls(survey["walls"].AsFloat32Array());
            AddBuildings(survey["buildings"].AsFloat32Array(), buildingBounds);
            AddRocks(survey["rocks"].AsFloat32Array(), rockBounds);
            AddProps(camps, propBounds);
        }

        private void AddWater(float[] values)
        {
            for (int i = 0; i < values.Length; i += WaterFields)
            {
                AddBox(new Vector3(values[i], 0.0f, values[i + 1]), new Vector2(values[i + 2], values[i + 3]), 0.0f, WaterHeight);
            }
        }

        private void AddWalls(float[] values)
        {
            for (int i = 0; i < values.Length; i += WallFields)
            {
                AddBox(new Vector3(values[i], 0.0f, values[i + 1]), new Vector2(values[i + 2], WallThickness), values[i + 3], values[i + 4]);
            }
        }

        private void AddBuildings(float[] values, Aabb[] bounds)
        {
            for (int i = 0; i < values.Length; i += BuildingFields)
            {
                BuildingData building = new BuildingData();
                building.X = values[i];
                building.Z = values[i + 1];
                building.Heading = values[i + 2];
                building.Scale = new Vector3(values[i + 3], values[i + 4], values[i + 5]);
                building.Model = (int)values[i + 6];
                building.Key = new Vector3I((int)values[i + 7], (int)values[i + 8], (int)values[i + 9]);
                building.Bounds = new Aabb(bounds[building.Model].Position * building.Scale, bounds[building.Model].Size * building.Scale);
                building.Ruin = -1;
                Vector3 center = new Vector3(building.X, 0.0f, building.Z)
                    + new Basis(Vector3.Up, building.Heading) * building.Bounds.GetCenter();
                building.Obstacle = AddBox(center, new Vector2(building.Bounds.Size.X, building.Bounds.Size.Z), building.Heading, building.Bounds.Size.Y);
                buildings.Add(building);
            }
        }

        private void AddRocks(float[] values, Aabb[] bounds)
        {
            for (int i = 0; i < values.Length; i += RockFields)
            {
                int kind = (int)values[i + 4];
                if (kind >= bounds.Length)
                {
                    continue; // 모델이 없어 화면에도 나오지 않는다
                }
                Vector3 size = bounds[kind].Size * values[i + 3];
                AddBox(new Vector3(values[i], 0.0f, values[i + 1]), new Vector2(size.X, size.Z) * RockFill, values[i + 2], size.Y);
            }
        }

        private void AddProps(CampSites camps, Aabb[] bounds)
        {
            for (int site = 0; site < camps.Layouts.Length; site++)
            {
                float x = Frame.ToFieldX(camps.Positions[site * 2]);
                float z = Frame.ToFieldZ(camps.Positions[site * 2 + 1]);
                if (!Frame.Area.HasPoint(new Vector2(x, z)))
                {
                    continue;
                }
                CampLayout layout = camps.Templates[camps.Layouts[site]];
                int[] kinds = layout.GetKinds();
                float[] values = layout.GetValues();
                Basis facing = new Basis(Vector3.Up, camps.Headings[site]);
                for (int i = 0; i < kinds.Length; i++)
                {
                    Vector3 position = new Vector3(x, 0.0f, z) + facing * new Vector3(values[i * 3], 0.0f, values[i * 3 + 1]);
                    AddProp((PropKind)kinds[i], position, camps.Headings[site] + values[i * 3 + 2], bounds[kinds[i]]);
                }
            }
        }

        private void AddProp(PropKind kind, Vector3 position, float yaw, Aabb bounds)
        {
            if (kind == PropKind.BaseGate || kind == PropKind.Debris)
            {
                return; // 지나다닐 수 있다
            }
            if (kind == PropKind.StreetLamp || kind == PropKind.DeadTree)
            {
                Crowd.Call("add_post", position, 0.5f);
                return;
            }
            Vector3 center = position + new Basis(Vector3.Up, yaw) * bounds.GetCenter();
            AddBox(center, new Vector2(bounds.Size.X, bounds.Size.Z), yaw, bounds.Size.Y);
        }

        private int AddBox(Vector3 center, Vector2 size, float yaw, float height)
        {
            return Crowd.Call("add_obstacle", center, size, yaw, false, height).AsInt32();
        }
    }
}
