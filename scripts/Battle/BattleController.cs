using System;
using System.Threading.Tasks;
using Godot;
using RTSWorld.UI;
using RTSWorld.View;
using RTSWorld.World;

namespace RTSWorld.Battle
{
    // LOD3로 들여다본 전선에 전장을 열고, 마우스와 키 입력을 병사의 명령으로 바꾼다.
    // 전장은 한 번에 하나다. 카메라가 벗어나면 새 자리에 다시 열고 겹치는 곳의 싸움은 이어 간다.
    public sealed partial class BattleController : Node3D
    {
        private const double OpenHeight = 1500.0; // 화면 세로가 이보다 좁아야 전장을 연다
        private const float FollowMargin = 170.0f; // 카메라가 전장 끝에 이만큼 다가가면 옮긴다
        private const float SearchInterval = 0.5f;
        private const float DragThreshold = 6.0f; // 픽셀
        private const float PickPixels = 18.0f;
        private const float MinPickRadius = 1.5f;

        private readonly BattleView view = new BattleView();
        private readonly RuinView ruinView = new RuinView();
        private GodotObject map;
        private GodotObject forces;
        private MapCamera camera;
        private BattleOverlay overlay;
        private UnitData[] units;
        private CampSites camps;
        private Aabb[] propBounds;
        private Aabb[] buildingBounds;
        private Aabb[] rockBounds;
        private BattleSelection selection;
        private Task<BattleGround> loading;
        private float searchWait;
        private Vector2 leftStart;
        private Vector2 rightStart;
        private bool isLeftDown;

        public BattleSimulation Battle { get; private set; }

        public bool IsOpen
        {
            get { return Battle != null && Battle.Ground != null; }
        }

        public BattleSelection Selection
        {
            get { return selection; }
        }

        public VfxPlayer Effects
        {
            get { return view.Effects; }
        }

        public Vector3 FieldOrigin
        {
            get { return view.Position; }
        }

        public void Setup(GodotObject worldMap, GodotObject forceField, MapCamera mapCamera, UnitData[] allUnits, CampBuilder campBuilder, SceneryView scenery, ModelLibrary library, BattleOverlay battleOverlay)
        {
            map = worldMap;
            forces = forceField;
            camera = mapCamera;
            units = allUnits;
            overlay = battleOverlay;
            propBounds = scenery.PropBounds;
            rockBounds = scenery.OutcropBounds;
            camps.Templates = campBuilder.Layouts.ToArray();
            camps.Positions = campBuilder.GetPositions();
            camps.Layouts = campBuilder.GetSiteLayouts();
            camps.Headings = campBuilder.GetHeadings();
            buildingBounds = new Aabb[scenery.BuildingMeshes.Length];
            for (int i = 0; i < buildingBounds.Length; i++)
            {
                buildingBounds[i] = scenery.BuildingMeshes[i].GetAabb();
            }

            AddChild(view);
            AddChild(ruinView);
            view.Setup(library);
            Ruins ruins = new Ruins(map, scenery.BuildingMeshes);
            ruinView.Setup(ruins, scenery.BuildingMeshes);
            Battle = new BattleSimulation(units, forces, ruins, view.Clips);
            selection = new BattleSelection(Battle);
            view.Connect(Battle);
        }

        public void Advance(DetailLevel level, float delta)
        {
            bool isTactical = level == DetailLevel.Tactical;
            Visible = isTactical;
            if (loading != null && loading.IsCompleted)
            {
                Enter(loading.Result);
                loading = null;
            }
            if (isTactical && loading == null)
            {
                searchWait -= delta;
                if (searchWait <= 0.0f)
                {
                    searchWait = SearchInterval;
                    OpenNearCamera();
                }
            }
            string status = "";
            if (IsOpen)
            {
                Battle.Advance(delta);
                if (isTactical)
                {
                    view.Refresh(camera, delta);
                    view.ShowCollapses();
                    ruinView.Refresh(camera.FocusX, camera.FocusZ, map.Call("meters_per_unit", camera.FocusZ).AsDouble());
                    status = DescribeBattle();
                }
            }
            overlay.Refresh(status, delta);
        }

        // 처리한 입력이면 true. 우클릭 드래그는 카메라가 쓰므로 거의 움직이지 않은 클릭만 명령으로 본다.
        public bool HandleInput(InputEvent input)
        {
            if (!IsOpen || !Visible)
            {
                return false;
            }
            if (input is InputEventMouseButton button)
            {
                return HandleButton(button);
            }
            if (input is InputEventMouseMotion motion && isLeftDown)
            {
                if (leftStart.DistanceTo(motion.Position) > DragThreshold)
                {
                    overlay.ShowBox(GetDragBox(motion.Position));
                }
                return true;
            }
            if (input is InputEventKey key && key.Pressed && !key.Echo)
            {
                return HandleKey(key.PhysicalKeycode);
            }
            return false;
        }

        // 지도를 닫기 전에 부른다. 지도 파일을 읽는 중이면 끝날 때까지 기다린다.
        public void Close()
        {
            loading?.Wait();
        }

        public void CallFire(Vector2 screen)
        {
            Vector3 point = GetFieldPoint(screen);
            if (Battle.Gunner.CallFire(Battle.Vehicles, point))
            {
                view.Markers.ShowGoal(point);
                overlay.ShowNotice("포격 요청 접수.");
                return;
            }
            overlay.ShowNotice("쏠 수 있는 전차(250 m)나 곡사포(2 km)가 없습니다.");
        }

        // 고른 병사 가운데 가장 가까운 병사가 연막탄을 던진다.
        public void ThrowSmoke(Vector2 screen)
        {
            Vector3 point = GetFieldPoint(screen);
            if (Battle.Smokes.Throw(Battle.Fighters, point))
            {
                view.Markers.ShowGoal(point);
                overlay.ShowNotice("연막탄 투척.");
                return;
            }
            overlay.ShowNotice("45 m 안에 연막탄을 던질 수 있는 고른 병사가 없습니다.");
        }

        private bool HandleKey(Key key)
        {
            if (key == Key.F)
            {
                CallFire(GetViewport().GetMousePosition());
                return true;
            }
            if (key == Key.G)
            {
                ThrowSmoke(GetViewport().GetMousePosition());
                return true;
            }
            return false;
        }

        private bool HandleButton(InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed)
                {
                    isLeftDown = true;
                    leftStart = button.Position;
                }
                else if (isLeftDown)
                {
                    isLeftDown = false;
                    overlay.HideBox();
                    Select(button.Position, button.ShiftPressed);
                }
                return true;
            }
            if (button.ButtonIndex != MouseButton.Right)
            {
                return false;
            }
            if (button.Pressed)
            {
                rightStart = button.Position;
                return false;
            }
            if (rightStart.DistanceTo(button.Position) > DragThreshold || selection.CountSelected() == 0)
            {
                return false;
            }
            view.Markers.ShowGoal(selection.Order(GetFieldPoint(button.Position), GetPickRadius()));
            return true;
        }

        private void Select(Vector2 release, bool isAdditive)
        {
            if (leftStart.DistanceTo(release) <= DragThreshold)
            {
                selection.PickNearest(GetFieldPoint(release), GetPickRadius(), isAdditive);
                return;
            }
            selection.PickInRect(GetDragBox(release), camera, view.Position, isAdditive);
        }

        private Rect2 GetDragBox(Vector2 corner)
        {
            return new Rect2(leftStart, corner - leftStart).Abs();
        }

        private Vector3 GetFieldPoint(Vector2 screen)
        {
            double[] world = camera.GetGroundPoint(screen);
            BattleFrame frame = Battle.Ground.Frame;
            return new Vector3(frame.ToFieldX(world[0]), 0.0f, frame.ToFieldZ(world[1]));
        }

        private float GetPickRadius()
        {
            double metersPerPixel = camera.ViewHeight / GetViewport().GetVisibleRect().Size.Y;
            return Math.Max(MinPickRadius, (float)(PickPixels * metersPerPixel));
        }

        private void OpenNearCamera()
        {
            if (camera.ViewHeight > OpenHeight)
            {
                return;
            }
            if (IsOpen)
            {
                BattleFrame current = Battle.Ground.Frame;
                Vector2 focus = new Vector2(current.ToFieldX(camera.FocusX), current.ToFieldZ(camera.FocusZ));
                if (current.Area.Grow(-FollowMargin).HasPoint(focus))
                {
                    return;
                }
            }
            double worldX = camera.FocusX;
            double worldZ = camera.FocusZ;
            BattleFrame frame = new BattleFrame(worldX, worldZ, map.Call("meters_per_unit", worldZ).AsDouble());
            if (!HasSoldiers(frame))
            {
                return;
            }
            loading = Task.Run(() => LoadGround(frame, worldX, worldZ));
        }

        private BattleGround LoadGround(BattleFrame frame, double worldX, double worldZ)
        {
            BattleGround ground = new BattleGround(frame);
            ground.Build(map, worldX, worldZ, camps, propBounds, buildingBounds, rockBounds);
            return ground;
        }

        private bool HasSoldiers(BattleFrame frame)
        {
            int[] teams = forces.Call(
                "find_in_rect", (int)Echelon.Team,
                frame.ToWorldX(frame.Area.Position.X), frame.ToWorldZ(frame.Area.Position.Y),
                frame.ToWorldX(frame.Area.End.X), frame.ToWorldZ(frame.Area.End.Y)).AsInt32Array();
            foreach (int team in teams)
            {
                if (!units[team].IsHostile && !units[team].IsDestroyed)
                {
                    return true;
                }
            }
            return false;
        }

        private void Enter(BattleGround ground)
        {
            if (IsOpen)
            {
                BattleFrame previous = Battle.Ground.Frame;
                view.ShiftOrigin(new Vector3(
                    ground.Frame.ToFieldX(previous.ToWorldX(0.0f)), 0.0f, ground.Frame.ToFieldZ(previous.ToWorldZ(0.0f))));
            }
            Battle.Enter(ground);
        }

        private string DescribeBattle()
        {
            int soldiers = 0;
            int creatures = 0;
            foreach (FighterData fighter in Battle.Fighters)
            {
                if (fighter.IsAlive && fighter.IsHostile)
                {
                    creatures++;
                }
                if (fighter.IsAlive && !fighter.IsHostile)
                {
                    soldiers++;
                }
            }
            return $"선택 {selection.CountSelected()}명  |  아군 {soldiers}  괴생명체 {creatures}  |  사살 {Battle.KillCount}  전사 {Battle.LossCount}";
        }
    }
}
