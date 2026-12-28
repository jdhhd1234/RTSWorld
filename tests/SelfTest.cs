using System;
using System.Collections.Generic;
using Godot;
using RTSWorld.View;
using RTSWorld.World;

namespace RTSWorld.Tests
{
    // 좌표계, 쿼드트리, 부대 편성, 지도 파일 읽기, 건물 모델과 캠프 배치를 검사한다. 실패하면 종료 코드가 1이다.
    // godot --headless --path . res://tests/self_test.tscn
    public sealed partial class SelfTest : Node
    {
        private const int TimeoutFrames = 1200;

        private const int BuildingModelCount = 17;

        private readonly List<MultiMesh> targets = new List<MultiMesh>();
        private GodotObject map;
        private GodotObject clearedMap;
        private int failures;
        private int frames;
        private NatureView nature;

        public override void _Ready()
        {
            map = ClassDB.Instantiate("WorldMap").AsGodotObject();
            TestProjection();
            TestBadFiles();
            TestForces();
            bool isOpen = map.Call("open", ProjectSettings.GlobalizePath("res://mapdata/us.pmtiles")).AsBool();
            Check(isOpen, "전국 지도 파일을 연다");
            Shader shader = new Shader();
            map.Call("setup", GetViewport().World3D.Scenario, shader.GetRid(), shader.GetRid());
            // 같은 곳에 캠프 자리를 넓게 잡은 지도에는 건물이 없어야 한다.
            clearedMap = ClassDB.Instantiate("WorldMap").AsGodotObject();
            clearedMap.Call("open", ProjectSettings.GlobalizePath("res://mapdata/us.pmtiles"));
            clearedMap.Call("setup", GetViewport().World3D.Scenario, shader.GetRid(), shader.GetRid());
            clearedMap.Call("set_clear_zones", new double[] { map.Call("to_world_x", -97.728).AsDouble(), map.Call("to_world_z", 31.117).AsDouble(), 5000.0 });
            AddBuildingTargets(map);
            AddBuildingTargets(clearedMap);
            nature = new NatureView();
            AddChild(nature);
            nature.Setup(map, new ModelLibrary());
            LookAtKilleen(clearedMap);
            LookAtKilleen(map);
            TestCamps();
            TestRocks();
        }

        private void TestRocks()
        {
            // 화면에 나오는 능선이 전장의 장애물로도 나와야 하므로 언제 읽어도 같은 자리여야 한다.
            const int Steps = 4;
            const double Spacing = 1000.0;
            int count = 0;
            bool isSame = true;
            bool isKnown = true;
            for (int i = 0; i < Steps * Steps; i++)
            {
                double x = map.Call("to_world_x", -97.80).AsDouble() + i % Steps * Spacing;
                double z = map.Call("to_world_z", 31.25).AsDouble() + i / Steps * Spacing;
                float[] first = map.Call("survey_ground", x, z).AsGodotDictionary()["rocks"].AsFloat32Array();
                float[] second = clearedMap.Call("survey_ground", x, z).AsGodotDictionary()["rocks"].AsFloat32Array();
                isSame &= first.AsSpan().SequenceEqual(second);
                for (int rock = 0; rock < first.Length; rock += 5)
                {
                    count++;
                    isKnown &= (int)first[rock + 4] < nature.OutcropBounds.Count;
                }
            }
            Check(count > 0 && isSame, $"바위 능선의 자리가 항상 같다 ({count}곳)");
            Check(isKnown, "바위 능선마다 모델과 크기가 있다");
        }

        private void LookAtKilleen(GodotObject target)
        {
            // 킬린 시내를 가까이서 본다: 뿌리부터 zoom 14까지 모두 읽어야 한다.
            target.Call("set_view", map.Call("to_world_x", -97.728), map.Call("to_world_z", 31.117), 400.0, 1.5, 0.7, 1.6, 900.0, 1.0);
        }

        public override void _Process(double delta)
        {
            frames++;
            map.Call("update");
            clearedMap.Call("update");
            bool isLoading = map.Call("get_waiting_count").AsInt32() + clearedMap.Call("get_waiting_count").AsInt32() > 0;
            if (isLoading && frames < TimeoutFrames)
            {
                return;
            }
            Check(!isLoading, "zoom 0에서 14까지 타일을 모두 읽는다");
            Check(map.Call("get_drawn_count").AsInt32() is > 0 and < 10, "가까이서는 타일 몇 장만 그린다");
            map.Call("update_scenery", 1000.0, 1000.0);
            clearedMap.Call("update_scenery", 1000.0, 1000.0);
            int buildings = map.Call("get_building_count").AsInt32();
            int cleared = clearedMap.Call("get_building_count").AsInt32();
            Check(buildings > 10, $"지도 건물에 맞는 모델을 고른다 ({buildings}채)");
            Check(cleared == 0, "캠프 자리에는 건물이 없다");
            int trees = map.Call("get_tree_count").AsInt32();
            int plants = map.Call("get_nature_count").AsInt32();
            Check(trees > 0 && plants > trees, $"나무와 그 밖의 자연물을 놓는다 ({trees}그루, 모두 {plants}개)");
            Check(clearedMap.Call("get_nature_count").AsInt32() == 0, "모델을 넣지 않으면 자연물도 없다");
            map.Call("close");
            clearedMap.Call("close");
            GD.Print($"self test: {failures} failure(s)");
            GetTree().Quit(Math.Min(failures, 1));
        }

        private void AddBuildingTargets(GodotObject target)
        {
            for (int model = 0; model < BuildingModelCount; model++)
            {
                target.Call("set_building_target", model, CreateTarget(200).GetRid(), 200);
            }
        }

        private MultiMesh CreateTarget(int capacity)
        {
            MultiMesh multimesh = new MultiMesh();
            multimesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            multimesh.UseCustomData = true;
            multimesh.InstanceCount = capacity;
            targets.Add(multimesh);
            return multimesh;
        }

        private void TestCamps()
        {
            CampBuilder camps = new CampBuilder();
            GodotObject props = ClassDB.Instantiate("PropField").AsGodotObject();
            props.Call("set_map", map);
            for (int kind = 0; kind < Enum.GetValues<PropKind>().Length; kind++)
            {
                props.Call("add_kind", CreateTarget(500).GetRid(), 500, 3.0);
            }
            int last = -1;
            foreach (CampLayout layout in camps.Layouts)
            {
                last = props.Call("add_layout", layout.GetKinds(), layout.GetValues()).AsInt32();
            }
            Check(last == camps.Layouts.Count - 1, "캠프 배치를 등록한다");

            UnitData battalion = new UnitData();
            battalion.Echelon = Echelon.Battalion;
            battalion.X = map.Call("to_world_x", -97.728).AsDouble();
            battalion.Z = map.Call("to_world_z", 31.117).AsDouble();
            camps.Build(new UnitData[] { battalion });
            props.Call("set_sites", camps.GetPositions(), camps.GetSiteLayouts(), camps.GetHeadings());
            props.Call("draw");
            int expected = camps.Layouts[camps.GetSiteLayouts()[0]].Count;
            Check(props.Call("get_count").AsInt32() == expected, $"대대 기지의 소품을 모두 그린다 ({expected}개)");
            Check(camps.GetClearZones().Length == 3, "기지마다 빈터를 하나 잡는다");
        }

        private void TestProjection()
        {
            double x = map.Call("to_world_x", -97.7278).AsDouble();
            double z = map.Call("to_world_z", 31.1171).AsDouble();
            Check(Math.Abs(map.Call("to_longitude", x).AsDouble() + 97.7278) < 1e-10, "경도 왕복");
            Check(Math.Abs(map.Call("to_latitude", z).AsDouble() - 31.1171) < 1e-10, "위도 왕복");
            Check(Math.Abs(x + 10879008.9) < 1.0, "경도가 EPSG:3857 값과 같다");

            // 1만 km 떨어진 곳에서도 1mm 이동이 사라지지 않는다. float이라면 1m 단위로 뭉개진다.
            double moved = map.Call("to_world_x", map.Call("to_longitude", x + 0.001).AsDouble()).AsDouble();
            Check(Math.Abs(moved - x - 0.001) < 1e-5, "먼 곳에서 1mm 정밀도");
            Check((float)(x + 0.001) == (float)x, "float으로는 같은 이동이 사라진다");

            // 북위 60도에서 Web Mercator는 정확히 두 배로 늘어난다.
            double north = map.Call("to_world_z", 60.0).AsDouble();
            Check(Math.Abs(map.Call("meters_per_unit", north).AsDouble() - 0.5) < 1e-9, "위도에 따른 미터 보정");
        }

        private void TestBadFiles()
        {
            GodotObject broken = ClassDB.Instantiate("WorldMap").AsGodotObject();
            Check(!broken.Call("open", ProjectSettings.GlobalizePath("res://none.pmtiles")).AsBool(), "없는 파일은 거부한다");
            Check(!broken.Call("open", ProjectSettings.GlobalizePath("res://icon.svg")).AsBool(), "지도가 아닌 파일은 거부한다");
        }

        private void TestForces()
        {
            UnitData[] units = new ScenarioBuilder(map).Build();
            double[] positions = new double[units.Length * 2];
            byte[] echelons = new byte[units.Length];
            byte[] branches = new byte[units.Length];
            int[] counts = new int[9];
            for (int i = 0; i < units.Length; i++)
            {
                positions[i * 2] = units[i].X;
                positions[i * 2 + 1] = units[i].Z;
                echelons[i] = (byte)units[i].Echelon;
                branches[i] = (byte)units[i].Branch;
                counts[echelons[i]]++;
            }
            Check(counts[0] == 6 && counts[1] == 18 && counts[4] == 648 && counts[8] == 46656, "집단군부터 조까지 편성 수");

            GodotObject forces = ClassDB.Instantiate("ForceField").AsGodotObject();
            bool isSet = forces.Call("set_units", positions, echelons, branches, new float[units.Length]).AsBool();
            Check(isSet, "부대를 등록한다");

            Random random = new Random(7);
            bool isSame = true;
            for (int round = 0; round < 60; round++)
            {
                int echelon = round % 9;
                UnitData center = units[random.Next(units.Length)];
                double reach = Math.Pow(10.0, 1.0 + random.NextDouble() * 5.0);
                int[] found = forces.Call("find_in_rect", echelon, center.X - reach, center.Z - reach, center.X + reach, center.Z + reach).AsInt32Array();
                Array.Sort(found);
                List<int> expected = FindSlowly(units, echelon, center, reach);
                isSame = isSame && found.AsSpan().SequenceEqual(expected.ToArray());
            }
            Check(isSame, "쿼드트리 검색이 전체 검색과 같다");
        }

        private List<int> FindSlowly(UnitData[] units, int echelon, UnitData center, double reach)
        {
            List<int> found = new List<int>();
            for (int i = 0; i < units.Length; i++)
            {
                if ((int)units[i].Echelon == echelon
                    && units[i].X >= center.X - reach && units[i].X <= center.X + reach
                    && units[i].Z >= center.Z - reach && units[i].Z <= center.Z + reach)
                {
                    found.Add(i);
                }
            }
            return found;
        }

        private void Check(bool condition, string name)
        {
            if (condition)
            {
                GD.Print($"ok   {name}");
                return;
            }
            failures++;
            GD.PrintErr($"FAIL {name}");
        }
    }
}
