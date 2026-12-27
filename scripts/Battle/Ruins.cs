using System;
using System.Collections.Generic;
using Godot;

namespace RTSWorld.Battle
{
    // 폭발이 건물을 부수는 규칙. 부재의 내구도와 하중, 잔해는 C++ RuinSystem이 계산한다.
    public sealed class Ruins
    {
        private const float HitHeight = 2.2f; // 폭발이 벽을 때리는 높이
        private const float HitRise = 0.16f;  // 큰 폭발일수록 높은 층까지 때린다
        private const float Toughness = 230.0f;
        private const float ToughnessPerMeter = 9.0f;
        private const float DebrisDamage = 300.0f;
        private const int BoxFields = 6;

        private readonly GodotObject map;
        private readonly Mesh[] buildingMeshes;
        private readonly List<RuinData> sites = new List<RuinData>();
        private readonly Dictionary<Vector3I, int> siteOfBuilding = new Dictionary<Vector3I, int>();

        public Ruins(GodotObject worldMap, Mesh[] meshes)
        {
            map = worldMap;
            buildingMeshes = meshes;
            Core = ClassDB.Instantiate("RuinSystem").AsGodotObject();
        }

        // 자리마다 원점에 등록하므로 이 안의 좌표는 건물 중심에서 잰 미터다.
        public GodotObject Core { get; }

        public List<RuinData> Sites
        {
            get { return sites; }
        }

        // 이번 프레임에 절반 넘게 무너진 건물 번호
        public List<int> Collapsed { get; } = new List<int>();

        // 새 전장으로 옮긴 뒤, 이미 부서진 건물의 장애물을 남은 벽과 잔해로 바꾼다.
        public void Enter(BattleGround ground)
        {
            foreach (RuinData site in sites)
            {
                site.Obstacles.Clear();
            }
            for (int i = 0; i < ground.Buildings.Count; i++)
            {
                BuildingData building = ground.Buildings[i];
                if (siteOfBuilding.TryGetValue(building.Key, out int site))
                {
                    building.Ruin = site;
                    ground.Buildings[i] = building;
                    sites[site].Obstacles.Add(building.Obstacle);
                    UpdateObstacles(site, ground);
                }
            }
        }

        public void Blast(BattleGround ground, Vector3 at, float radius, float damage)
        {
            for (int i = 0; i < ground.Buildings.Count; i++)
            {
                BuildingData building = ground.Buildings[i];
                Vector3 local = at - new Vector3(building.X, 0.0f, building.Z);
                if (DistanceTo(building, local) >= radius)
                {
                    continue;
                }
                if (building.Ruin < 0)
                {
                    building.Ruin = Open(building, ground.Frame);
                    ground.Buildings[i] = building;
                }
                Vector3 hit = local + Vector3.Up * Math.Max(HitHeight, radius * HitRise);
                Core.Call("hit_site", building.Ruin, hit, radius, damage);
            }
        }

        // 피로를 쌓고 잔해를 떨어뜨린다. 무너지는 건물 둘레의 좀비는 깔린다.
        public void Advance(BattleGround ground, float delta)
        {
            Collapsed.Clear();
            Core.Call("step", delta);
            foreach (int id in Core.Call("take_collapsed").AsInt32Array())
            {
                Collapsed.Add(id);
                Vector3 at = GetFieldPosition(sites[id], ground.Frame);
                float reach = Math.Max(sites[id].Bounds.Size.X, sites[id].Bounds.Size.Z) * 0.6f;
                ground.Crowd.Call("add_strike", at, at, reach, DebrisDamage, false, false);
            }
            foreach (int id in Core.Call("take_ground_changed").AsInt32Array())
            {
                UpdateObstacles(id, ground);
            }
        }

        public Vector3 GetFieldPosition(RuinData site, BattleFrame frame)
        {
            return new Vector3(frame.ToFieldX(site.WorldX), 0.0f, frame.ToFieldZ(site.WorldZ));
        }

        private int Open(BuildingData building, BattleFrame frame)
        {
            RuinData site = new RuinData();
            site.WorldX = frame.ToWorldX(building.X);
            site.WorldZ = frame.ToWorldZ(building.Z);
            site.Heading = building.Heading;
            site.Bounds = building.Bounds;
            site.MeshIndex = building.Model;
            site.Key = building.Key;
            site.Obstacles = new List<int> { building.Obstacle };
            // 지도의 건물은 저마다 배율이 달라 모델을 나눠 쓸 수 없다.
            site.Model = Core.Call("add_model", ScaleSurfaces(buildingMeshes[building.Model], building.Scale)).AsInt32();
            Transform3D placement = new Transform3D(new Basis(Vector3.Up, building.Heading), Vector3.Zero);
            float toughness = Toughness + ToughnessPerMeter * building.Bounds.Size.Y;
            int id = Core.Call("add_site", placement, building.Bounds, toughness).AsInt32();
            Core.Call("attach_body", id, site.Model);
            sites.Add(site);
            siteOfBuilding.Add(building.Key, id);
            map.Call("hide_building", building.Key.X, building.Key.Y, building.Key.Z);
            return id;
        }

        private Godot.Collections.Array ScaleSurfaces(Mesh mesh, Vector3 scale)
        {
            Godot.Collections.Array surfaces = new Godot.Collections.Array();
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
                Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] *= scale;
                }
                for (int i = 0; i < normals.Length; i++)
                {
                    normals[i] = (normals[i] / scale).Normalized();
                }
                arrays[(int)Mesh.ArrayType.Vertex] = points;
                arrays[(int)Mesh.ArrayType.Normal] = normals;
                surfaces.Add(arrays);
            }
            return surfaces;
        }

        private float DistanceTo(BuildingData building, Vector3 local)
        {
            Vector3 inside = new Basis(Vector3.Up, -building.Heading) * local - building.Bounds.GetCenter();
            float x = Math.Max(Math.Abs(inside.X) - building.Bounds.Size.X * 0.5f, 0.0f);
            float z = Math.Max(Math.Abs(inside.Z) - building.Bounds.Size.Z * 0.5f, 0.0f);
            return MathF.Sqrt(x * x + z * z);
        }

        // 건물 전체를 막던 상자를 1층에 남은 벽과 기둥, 높은 잔해로 바꾼다.
        private void UpdateObstacles(int id, BattleGround ground)
        {
            RuinData site = sites[id];
            Vector3 center = GetFieldPosition(site, ground.Frame);
            if (!ground.Frame.Area.HasPoint(new Vector2(center.X, center.Z)))
            {
                return;
            }
            foreach (int obstacle in site.Obstacles)
            {
                ground.Crowd.Call("remove_obstacle", obstacle);
            }
            site.Obstacles.Clear();
            float[] boxes = Core.Call("get_ground_boxes", id).AsFloat32Array();
            for (int i = 0; i < boxes.Length; i += BoxFields)
            {
                Vector3 at = center + new Vector3(boxes[i], 0.0f, boxes[i + 1]);
                Vector2 size = new Vector2(boxes[i + 2], boxes[i + 3]);
                site.Obstacles.Add(ground.Crowd.Call("add_obstacle", at, size, boxes[i + 4], false, boxes[i + 5]).AsInt32());
            }
        }
    }
}
