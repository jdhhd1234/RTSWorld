using System.Collections.Generic;
using Godot;
using RTSWorld.World;

namespace RTSWorld.View
{
    // LOD3의 배경: 건물 모델, 자연물, 캠프와 진지, 지면 텍스처.
    public sealed partial class SceneryView : Node3D
    {
        private const double TreeDistance = 1500.0;
        private const double BuildingDistance = 1200.0;
        private const string GroundTextureRoot = "res://assets/textures/ground/";

        // native/src/world/nature_drawer.hpp의 NatureKind와 순서가 같아야 한다.
        private static readonly string[] NatureModels =
        {
            "island_tree_lod0", "island_tree_lod1", "island_tree_lod2", "cedar_elm", "live_oak",
            "grass_patch", "rock_moss_a", "rock_moss_b", "rock_moss_c", "shrub"
        };
        private static readonly int[] NatureCapacities =
            { 600, 4000, 12000, 3000, 3000, 3000, 400, 400, 400, 1500 };
        private const int GrassKind = 5;

        // native/src/world/building_fitter.cpp의 MODELS와 순서가 같아야 한다.
        private static readonly string[] BuildingModels =
        {
            "house_a", "house_b", "ranch_house", "rowhouse", "rowhouse_b", "motel",
            "apartment", "apartment_b", "brick_block", "shop", "supermarket", "warehouse",
            "warehouse_b", "school", "office", "tower", "skyscraper"
        };
        private const int BuildingCapacity = 1500;

        // PropKind와 순서가 같아야 한다.
        private static readonly string[] PropModels =
        {
            "props/sandbags", "props/sandbag_corner", "props/gabion_wall", "props/gabion_corner",
            "props/wall_segment", "props/base_gate", "props/concrete_barrier", "props/watchtower",
            "props/military_tent", "props/crate_stack", "props/barrel_cluster", "props/street_lamp",
            "props/water_tower", "buildings/command_post", "buildings/barracks", "buildings/field_hospital",
            "buildings/supply_depot", "buildings/hangar", "vehicles/military_truck", "vehicles/patrol_vehicle",
            "vehicles/stryker", "vehicles/engineer_vehicle", "vehicles/transport_heli", "props/wrecked_car",
            "vehicles/wrecked_bus", "vehicles/wrecked_police_car", "props/debris_pile", "props/tree_dead",
            "buildings/fort_hq"
        };
        private const int PropCapacity = 2000;

        private ModelLibrary library;
        private readonly InstanceFactory factory = new InstanceFactory();
        // C++ 재질은 RID만 알고 있으므로 텍스처가 지워지지 않게 붙들어 둔다.
        private readonly List<ImageTexture> groundTextures = new List<ImageTexture>();
        private GodotObject map;
        private GodotObject props;
        private ShaderMaterial buildingMaterial;
        private double buildingDistance = BuildingDistance;

        // 소품과 건물 모델의 크기. 전장의 장애물과 건물 붕괴가 쓴다.
        public Aabb[] PropBounds { get; } = new Aabb[PropModels.Length];

        public Mesh[] BuildingMeshes { get; } = new Mesh[BuildingModels.Length];

        public int PropCount
        {
            get { return props.Call("get_count").AsInt32(); }
        }

        public void Setup(GodotObject worldMap, GodotObject propField, ShaderMaterial building, CampBuilder camps, ModelLibrary models)
        {
            library = models;
            map = worldMap;
            props = propField;
            buildingMaterial = building;
            SetupNature();
            SetupBuildings();
            SetupProps(camps);
            SetupGround();
            SetGroundDetail(Visible);
        }

        public void Refresh(bool isTactical, Vector3 cameraPosition)
        {
            if (Visible != isTactical)
            {
                Visible = isTactical;
                SetGroundDetail(isTactical);
            }
            double distance = 0.0;
            if (isTactical)
            {
                distance = buildingDistance;
                map.Call("update_scenery", TreeDistance, distance);
                props.Call("draw");
            }
            // 모델로 바뀐 상자를 셰이더가 같은 거리에서 숨긴다.
            buildingMaterial.SetShaderParameter("model_distance", distance);
            buildingMaterial.SetShaderParameter("eye_position", cameraPosition);
        }

        private void SetGroundDetail(bool isTactical)
        {
            float strength = 0.0f;
            if (isTactical)
            {
                strength = 1.0f;
            }
            map.Call("set_ground_parameter", "detail_strength", strength);
        }

        private void SetupNature()
        {
            for (int kind = 0; kind < NatureModels.Length; kind++)
            {
                string name = $"nature/{NatureModels[kind]}";
                if (!library.HasModel(name))
                {
                    continue;
                }
                Mesh mesh = library.LoadModel(name, Vector3.One);
                MultiMesh multimesh = factory.Create(this, mesh, NatureCapacities[kind], kind != GrassKind);
                map.Call("set_nature_target", kind, multimesh.GetRid(), NatureCapacities[kind]);
            }
        }

        private void SetupBuildings()
        {
            for (int model = 0; model < BuildingModels.Length; model++)
            {
                string name = $"buildings/{BuildingModels[model]}";
                BuildingMeshes[model] = library.LoadModel(name, Vector3.One);
                if (!library.HasModel(name))
                {
                    // 하나라도 없으면 그 자리가 비므로 모두 상자로 그린다.
                    buildingDistance = 0.0;
                    continue;
                }
                MultiMesh multimesh = factory.Create(this, BuildingMeshes[model], BuildingCapacity, true);
                map.Call("set_building_target", model, multimesh.GetRid(), BuildingCapacity);
            }
        }

        private void SetupProps(CampBuilder camps)
        {
            props.Call("set_map", map);
            for (int kind = 0; kind < PropModels.Length; kind++)
            {
                Mesh mesh = library.LoadModel(PropModels[kind], new Vector3(2.5f, 1.2f, 1.0f));
                MultiMesh multimesh = factory.Create(this, mesh, PropCapacity, true);
                PropBounds[kind] = mesh.GetAabb();
                props.Call("add_kind", multimesh.GetRid(), PropCapacity, mesh.GetAabb().Size.Y);
            }
            foreach (CampLayout layout in camps.Layouts)
            {
                props.Call("add_layout", layout.GetKinds(), layout.GetValues());
            }
            props.Call("set_sites", camps.GetPositions(), camps.GetSiteLayouts(), camps.GetHeadings());
        }

        private void SetupGround()
        {
            foreach (string name in new string[] { "grass", "dirt", "concrete", "asphalt" })
            {
                string path = $"{GroundTextureRoot}{name}.png";
                if (!ResourceLoader.Exists(path))
                {
                    continue;
                }
                // 원본에는 밉맵이 없어 멀리서 반짝이므로 여기서 만든다.
                Image image = GD.Load<Texture2D>(path).GetImage();
                image.GenerateMipmaps();
                ImageTexture texture = ImageTexture.CreateFromImage(image);
                map.Call("set_ground_parameter", $"{name}_texture", texture.GetRid());
                groundTextures.Add(texture);
            }
        }
    }
}
