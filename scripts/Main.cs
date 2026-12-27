using System;
using System.Globalization;
using Godot;
using RTSWorld.Battle;
using RTSWorld.UI;
using RTSWorld.View;
using RTSWorld.World;

namespace RTSWorld
{
    // 지도, 부대, 카메라, 화면 표시를 만들고 프레임마다 순서대로 갱신한다.
    public sealed partial class Main : Node3D
    {
        private const string MapPath = "res://mapdata/us.pmtiles";
        private const string FontPath = "res://assets/fonts/NanumGothic-Regular.ttf";

        private GodotObject map;
        private GodotObject forces;
        private Shader groundShader;
        private ShaderMaterial buildingMaterial;
        private DirectionalLight3D sun;
        private MapCamera camera;
        private TacticalView tactical;
        private SceneryView scenery;
        private GodotObject props;
        private MapOverlay overlay;
        private Hud hud;
        private BattleOverlay battleOverlay;
        private BattleController battle;
        private UnitData[] units = Array.Empty<UnitData>();
        private double seconds;
        private bool isReady;

        public MapCamera Camera
        {
            get { return camera; }
        }

        public BattleController Battle
        {
            get { return battle; }
        }

        public GodotObject Map
        {
            get { return map; }
        }

        public GodotObject Forces
        {
            get { return forces; }
        }

        public UnitData[] Units
        {
            get { return units; }
        }

        public override void _Ready()
        {
            Font font = ThemeDB.FallbackFont;
            if (ResourceLoader.Exists(FontPath))
            {
                font = GD.Load<Font>(FontPath);
            }
            hud = new Hud();
            hud.Setup(font);
            overlay = new MapOverlay();
            CanvasLayer canvas = new CanvasLayer();
            battleOverlay = new BattleOverlay();
            battleOverlay.Setup(font);
            canvas.AddChild(overlay);
            canvas.AddChild(battleOverlay);
            canvas.AddChild(hud);
            AddChild(canvas);

            map = ClassDB.Instantiate("WorldMap").AsGodotObject();
            forces = ClassDB.Instantiate("ForceField").AsGodotObject();
            props = ClassDB.Instantiate("PropField").AsGodotObject();
            if (map == null || forces == null || props == null)
            {
                hud.ShowError("C++ 확장을 불러오지 못했습니다.\n프로젝트 폴더에서 .\\build.ps1을 실행하세요.");
                return;
            }
            if (!map.Call("open", GetMapFile()).AsBool())
            {
                hud.ShowError($"지도 파일을 열지 못했습니다: {GetMapFile()}\n프로젝트 폴더에서 .\\tools\\fetch_map.ps1을 실행하세요.");
                return;
            }
            CreateWorld(font);
            isReady = true;
        }

        public override void _Process(double delta)
        {
            if (!isReady)
            {
                return;
            }
            seconds += delta;
            camera.Advance(delta);
            map.Call("update");
            DetailLevel level = camera.GetDetailLevel();
            battle.Advance(level, (float)delta);
            tactical.Refresh(level == DetailLevel.Tactical, seconds);
            scenery.Refresh(level == DetailLevel.Tactical, camera.GlobalPosition);
            sun.ShadowEnabled = level == DetailLevel.Tactical;
            sun.DirectionalShadowMaxDistance = (float)Math.Min(camera.EyeDistance * 2.5, 2500.0);
            overlay.QueueRedraw();
            RefreshHud(level);
        }

        public override void _UnhandledInput(InputEvent input)
        {
            if (!isReady)
            {
                return;
            }
            if (battle.HandleInput(input))
            {
                return;
            }
            camera.HandleInput(input);
            if (input is InputEventKey key && key.Pressed && !key.Echo)
            {
                JumpToLevel(key.PhysicalKeycode);
            }
        }

        public override void _ExitTree()
        {
            // 타일은 셰이더와 재질을 쓰므로 그것들보다 먼저 지운다.
            isReady = false;
            battle?.Close();
            map?.Call("close");
        }

        private string GetMapFile()
        {
            // 내보낸 게임에서는 res://에 넣지 않고 실행 파일 옆의 mapdata 폴더에서 읽는다.
            if (OS.HasFeature("editor"))
            {
                return ProjectSettings.GlobalizePath(MapPath);
            }
            return OS.GetExecutablePath().GetBaseDir().PathJoin("mapdata/us.pmtiles");
        }

        private void CreateWorld(Font font)
        {
            groundShader = GD.Load<Shader>("res://shaders/map_ground.gdshader");
            buildingMaterial = new ShaderMaterial();
            buildingMaterial.Shader = GD.Load<Shader>("res://shaders/map_building.gdshader");
            map.Call("setup", GetWorld3D().Scenario, groundShader.GetRid(), buildingMaterial.GetRid());

            units = new ScenarioBuilder(map).Build();
            SendUnits();
            CampBuilder camps = new CampBuilder();
            camps.Build(units);
            map.Call("set_clear_zones", camps.GetClearZones());

            camera = new MapCamera();
            AddChild(camera);
            camera.Setup(map);
            camera.JumpTo(-96.0, 38.5, 3600000.0);

            ModelLibrary library = new ModelLibrary();
            tactical = new TacticalView();
            AddChild(tactical);
            tactical.Setup(forces, library);
            scenery = new SceneryView();
            AddChild(scenery);
            scenery.Setup(map, props, buildingMaterial, camps, library);
            battle = new BattleController();
            AddChild(battle);
            battle.Setup(map, forces, camera, units, camps, scenery, library, battleOverlay);
            CreateLight();
            overlay.Setup(map, forces, camera, units, font);
        }

        private void SendUnits()
        {
            double[] positions = new double[units.Length * 2];
            byte[] echelons = new byte[units.Length];
            byte[] branches = new byte[units.Length];
            float[] headings = new float[units.Length];
            for (int i = 0; i < units.Length; i++)
            {
                positions[i * 2] = units[i].X;
                positions[i * 2 + 1] = units[i].Z;
                echelons[i] = (byte)units[i].Echelon;
                branches[i] = (byte)units[i].Branch;
                headings[i] = units[i].Heading;
            }
            forces.Call("set_map", map);
            forces.Call("set_units", positions, echelons, branches, headings);
        }

        private void CreateLight()
        {
            sun = new DirectionalLight3D();
            sun.RotationDegrees = new Vector3(-52.0f, -38.0f, 0.0f);
            sun.LightColor = new Color(1.0f, 0.97f, 0.90f);
            sun.LightEnergy = 0.95f;
            AddChild(sun);

            Godot.Environment environment = new Godot.Environment();
            environment.BackgroundMode = Godot.Environment.BGMode.Color;
            environment.BackgroundColor = new Color(0.30f, 0.45f, 0.55f);
            environment.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            environment.AmbientLightColor = new Color(0.80f, 0.86f, 0.95f);
            environment.AmbientLightEnergy = 0.45f;
            WorldEnvironment node = new WorldEnvironment();
            node.Environment = environment;
            AddChild(node);
        }

        private void JumpToLevel(Key key)
        {
            if (key == Key.Key1)
            {
                camera.ZoomTo(3600000.0);
            }
            if (key == Key.Key2)
            {
                camera.FocusOn(FindNearest(Echelon.Division));
                camera.ZoomTo(250000.0);
            }
            if (key == Key.Key3)
            {
                camera.FocusOn(FindNearest(Echelon.Battalion));
                camera.ZoomTo(30000.0);
            }
            if (key == Key.Key4)
            {
                camera.FocusOn(FindNearest(Echelon.Squad));
                camera.ZoomTo(200.0);
            }
            if (key == Key.Key5)
            {
                camera.FocusOn(FindNearestBase());
                camera.ZoomTo(190.0);
            }
            if (key == Key.Key6)
            {
                camera.FocusOn(FindNearestSoldiers());
                camera.ZoomTo(220.0);
            }
        }

        private UnitData FindNearestSoldiers()
        {
            UnitData nearest = new UnitData();
            double best = double.MaxValue;
            for (int i = 0; i < units.Length; i++)
            {
                double x = units[i].X - camera.FocusX;
                double z = units[i].Z - camera.FocusZ;
                bool isCandidate = units[i].Echelon == Echelon.Team && units[i].Branch == Branch.Mechanized && !units[i].IsDestroyed;
                if (isCandidate && x * x + z * z < best)
                {
                    best = x * x + z * z;
                    nearest = units[i];
                }
            }
            return nearest;
        }

        // 군사기지는 아군 대대마다 하나씩 있다.
        private UnitData FindNearestBase()
        {
            return FindNearest(Echelon.Battalion, false);
        }

        private UnitData FindNearest(Echelon echelon)
        {
            return FindNearest(echelon, true);
        }

        private UnitData FindNearest(Echelon echelon, bool includesHostile)
        {
            UnitData nearest = new UnitData();
            double best = double.MaxValue;
            for (int i = 0; i < units.Length; i++)
            {
                double x = units[i].X - camera.FocusX;
                double z = units[i].Z - camera.FocusZ;
                double distance = x * x + z * z;
                bool isCandidate = units[i].Echelon == echelon && (includesHostile || !units[i].IsHostile);
                if (isCandidate && distance < best)
                {
                    best = distance;
                    nearest = units[i];
                }
            }
            return nearest;
        }

        private void RefreshHud(DetailLevel level)
        {
            double[] cursor = camera.GetGroundPoint(GetViewport().GetMousePosition());
            double latitude = map.Call("to_latitude", cursor[1]).AsDouble();
            double longitude = map.Call("to_longitude", cursor[0]).AsDouble();
            string position = string.Format(
                CultureInfo.InvariantCulture,
                "위도 {0:F6}  경도 {1:F6}  |  X {2:F2}  Z {3:F2}",
                latitude, longitude, cursor[0], cursor[1]);
            string statistics = $"{Engine.GetFramesPerSecond():0} FPS  |  타일 {map.Call("get_drawn_count")}  대기 {map.Call("get_waiting_count")}  |  기호 {overlay.VisibleUnitCount}";
            if (level == DetailLevel.Tactical)
            {
                statistics += $"  |  3D 개체 {forces.Call("get_element_count")}  건물 {map.Call("get_building_count")}  자연물 {map.Call("get_nature_count")}  소품 {scenery.PropCount}";
            }
            hud.Refresh(level, position, statistics, camera.ViewHeight / hud.Size.Y);
        }
    }
}
