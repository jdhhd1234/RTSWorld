using System;
using System.Threading.Tasks;
using Godot;
using RTSWorld.Battle;

namespace RTSWorld.Tests
{
    // 실제 게임 화면에서 마우스와 키로 병사를 골라 보내고, 싸움과 포격, 전장 이동을 확인한다. 실패하면 종료 코드가 1이다.
    // godot --path . --disable-vsync res://tests/battle_run.tscn -- 그림을 저장할 폴더
    public sealed partial class BattleRun : Node
    {
        private const double ViewHeight = 480.0;
        private const float TimeScale = 3.0f;
        private const double FightSeconds = 75.0; // 게임 시간
        private const double WaitLimit = 20.0;

        private Main main;
        private string folder = "";
        private int failures;
        private int deadTeam = -1;

        private BattleSimulation Battle
        {
            get { return main.Battle.Battle; }
        }

        public override async void _Ready()
        {
            folder = OS.GetCmdlineUserArgs()[0];
            main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
            AddChild(main);
            try
            {
                await Run();
            }
            catch (Exception error)
            {
                failures++;
                GD.PrintErr(error);
            }
            GD.Print($"battle run: {failures} failure(s)");
            GetTree().Quit(Math.Min(failures, 1));
        }

        private async Task Run()
        {
            main.Camera.JumpTo(-97.72, 31.10, ViewHeight);
            ulong start = Time.GetTicksMsec();
            while (!main.Battle.IsOpen && Time.GetTicksMsec() - start < WaitLimit * 1000.0)
            {
                await NextFrame();
            }
            Check(main.Battle.IsOpen, $"전장이 열린다 ({Time.GetTicksMsec() - start} ms)");
            GD.Print($"     병사와 괴생명체 {Battle.Fighters.Length}, 차량 {Battle.Vehicles.Length}, 건물 {Battle.Ground.Buildings.Count}, 장애물 {Battle.Ground.Crowd.Call("get_obstacle_count")}");
            await WaitSeconds(3.0);
            await Save("battle_1_open");

            await TestSmoke();
            await TestOrders();
            await TestRuins();
            await TestLosses();
            await TestMove();
        }

        // 고른 병사가 연막탄을 던지면 연막 너머가 보이지 않고, 시간이 지나면 다시 보인다.
        private async Task TestSmoke()
        {
            int thrower = Array.FindIndex(Battle.Fighters, IsLivingSoldier);
            FighterData soldier = Battle.Fighters[thrower];
            Look(soldier.X, soldier.Z - 15.0f, 70.0);
            await WaitSeconds(0.3);
            Vector2 aim = ToScreen(soldier.X, soldier.Z - 25.0f);
            main.Battle.ThrowSmoke(aim);
            Check(Battle.Smokes.Grenades.Count == 0, "고른 병사가 없으면 연막탄을 던지지 않는다");
            Battle.Fighters[thrower].IsSelected = true;
            main.Battle.ThrowSmoke(aim);
            Vector3 from = new Vector3(soldier.X, 0.0f, soldier.Z);
            Vector3 beyond = from + Vector3.Forward * 50.0f;
            Check(!Battle.Ground.Crowd.Call("is_hidden", from, beyond).AsBool(), "연막탄이 떨어지기 전에는 보인다");
            await WaitSeconds(SmokeScreen.FlightTime + 4.0);
            Check(Battle.Ground.Crowd.Call("is_hidden", from, beyond).AsBool(), "연막이 시야를 가린다");
            Check(!Battle.Ground.Crowd.Call("is_hidden", from, from + Vector3.Back * 50.0f).AsBool(), "연막이 없는 쪽은 보인다");
            await Save("battle_0_smoke");
            Engine.TimeScale = TimeScale;
            await WaitSeconds(SmokeScreen.Duration);
            Engine.TimeScale = 1.0;
            Check(!Battle.Ground.Crowd.Call("is_hidden", from, beyond).AsBool(), "연막이 걷히면 다시 보인다");
            Battle.Fighters[thrower].IsSelected = false;
            main.Camera.JumpTo(-97.72, 31.10, ViewHeight);
            await WaitSeconds(0.5);
        }

        private async Task TestOrders()
        {
            Vector2 size = GetViewport().GetVisibleRect().Size;
            await Drag(size * 0.02f, size * 0.98f);
            int selected = main.Battle.Selection.CountSelected();
            Check(selected > 0, $"드래그로 병사를 고른다 ({selected}명)");
            int walker = Array.FindIndex(Battle.Fighters, IsSelected);
            FighterData before = Battle.Fighters[walker];

            int enemy = FindNearestEnemy(before);
            FighterData target = Battle.Fighters[enemy];
            await Click(ToScreen(target.X, target.Z), MouseButton.Right);
            Check(Battle.Fighters[walker].HasOrder, "우클릭으로 공격 명령을 내린다");
            Engine.TimeScale = TimeScale;
            await WaitSeconds(6.0);
            FighterData after = Battle.Fighters[walker];
            float walked = new Vector2(after.X - before.X, after.Z - before.Z).Length();
            Check(walked > 15.0f || !after.IsAlive, $"병사가 걸어간다 ({walked:0} m)");
            ulong start = Time.GetTicksUsec();
            ulong frame = Engine.GetProcessFrames();
            bool isSaved = false;
            for (double waited = 0.0; waited < FightSeconds; waited += 1.0)
            {
                await WaitSeconds(1.0);
                int shooter = Array.FindIndex(Battle.Fighters, IsSelected);
                if (!isSaved && Battle.KillCount > 0 && shooter >= 0)
                {
                    isSaved = true;
                    Look(Battle.Fighters[shooter].X, Battle.Fighters[shooter].Z, 90.0);
                    await WaitSeconds(1.0);
                    await Save("battle_2_fight");
                }
            }
            double milliseconds = (Time.GetTicksUsec() - start) / 1000.0 / (Engine.GetProcessFrames() - frame);
            Engine.TimeScale = 1.0;
            Check(Battle.KillCount > 0, $"괴생명체를 죽인다 (사살 {Battle.KillCount}, 전사 {Battle.LossCount}, {milliseconds:0.00} ms/frame)");
            int front = Array.FindIndex(Battle.Fighters, IsSelected);
            if (front >= 0)
            {
                Look(Battle.Fighters[front].X, Battle.Fighters[front].Z, 45.0);
                await WaitSeconds(1.5);
                await Save("battle_3_close");
            }
        }

        private async Task TestRuins()
        {
            int gun = -1;
            int building = -1;
            for (int i = 0; i < Battle.Vehicles.Length && building < 0; i++)
            {
                if (Battle.Vehicles[i].IsAlive && Battle.Vehicles[i].Kind == VehicleKind.Tank)
                {
                    gun = i;
                    building = FindBuilding(Battle.Vehicles[i]);
                }
            }
            if (building < 0)
            {
                Check(false, "전차 사거리 안에 건물이 있다");
                return;
            }
            BuildingData aim = Battle.Ground.Buildings[building];
            Look(aim.X, aim.Z, 90.0);
            await WaitSeconds(1.5);
            await Save("battle_4_intact");
            for (int shot = 0; shot < 4; shot++)
            {
                Battle.Vehicles[gun].Reload = 0.0f;
                main.Battle.CallFire(ToScreen(aim.X, aim.Z));
                await WaitSeconds(1.2);
            }
            await Save("battle_5_ruin");
            await WaitSeconds(5.0);
            await Save("battle_6_rubble");
            int ruin = Battle.Ground.Buildings[building].Ruin;
            float health = 1.0f;
            if (ruin >= 0)
            {
                health = Battle.Ruins.Core.Call("get_health", ruin).AsSingle();
            }
            Check(health < 0.9f, $"포격이 건물을 부순다 (남은 내구도 {health:0.00})");
        }

        // 죽은 병사는 부대의 손실로 남고, 전멸한 조는 지도에서 사라진다.
        private async Task TestLosses()
        {
            int team = Battle.Fighters[Array.FindIndex(Battle.Fighters, IsLivingSoldier)].Team;
            int size = 0;
            int before = Battle.LossCount;
            foreach (FighterData fighter in Battle.Fighters)
            {
                if (fighter.Team == team && fighter.IsAlive)
                {
                    Vector3 at = new Vector3(fighter.X, 0.0f, fighter.Z);
                    Battle.Ground.Crowd.Call("add_strike", at, at, 1.0f, 5000.0f, false, true);
                    size++;
                }
            }
            await WaitSeconds(1.5);
            // 조에 딸린 차량까지 부서져야 전멸이다.
            int wrecks = 0;
            int vehicles = 0;
            foreach (VehicleData vehicle in Battle.Vehicles)
            {
                if (vehicle.Team == team)
                {
                    Vector3 at = new Vector3(vehicle.X, 0.0f, vehicle.Z);
                    Battle.Ground.Crowd.Call("add_strike", at, at, 3.0f, 5000.0f, false, true);
                    vehicles++;
                }
            }
            Check(main.Units[team].IsDestroyed == (vehicles == 0), "차량이 남은 조는 전멸이 아니다");
            await WaitSeconds(1.5);
            foreach (VehicleData vehicle in Battle.Vehicles)
            {
                if (vehicle.Team == team && !vehicle.IsAlive)
                {
                    wrecks++;
                }
            }
            Check(wrecks == vehicles, $"차량이 부서진다 ({wrecks}/{vehicles})");
            Check(Battle.LossCount - before >= size, $"병사가 죽으면 전사로 센다 ({Battle.LossCount - before}/{size})");
            Check(main.Forces.Call("get_losses", team).AsInt32() != 0, "손실이 부대에 남는다");
            Check(main.Units[team].IsDestroyed, "전멸한 조를 표시한다");
            deadTeam = team;
        }

        // 카메라를 옮겨 전장을 다시 열어도 병사의 세계 좌표와 손실이 이어진다.
        private async Task TestMove()
        {
            int losses = Battle.LossCount;
            BattleFrame old = Battle.Ground.Frame;
            int index = Array.FindIndex(Battle.Fighters, IsLivingSoldier);
            FighterData soldier = Battle.Fighters[index];
            double x = old.ToWorldX(soldier.X);
            double z = old.ToWorldZ(soldier.Z);
            // 병사와 가까운 쪽 가장자리로 가야 새 전장에도 그 병사가 들어온다.
            Look(soldier.X, Math.Sign(soldier.Z) * (old.Area.End.Y - 120.0f), 200.0);
            ulong start = Time.GetTicksMsec();
            while (Battle.Ground.Frame == old && Time.GetTicksMsec() - start < WaitLimit * 1000.0)
            {
                await NextFrame();
            }
            Check(Battle.Ground.Frame != old, "카메라를 따라 전장을 옮긴다");
            double best = double.MaxValue;
            foreach (FighterData fighter in Battle.Fighters)
            {
                if (fighter.Team == soldier.Team && fighter.Slot == soldier.Slot)
                {
                    double dx = Battle.Ground.Frame.ToWorldX(fighter.X) - x;
                    double dz = Battle.Ground.Frame.ToWorldZ(fighter.Z) - z;
                    best = Math.Sqrt(dx * dx + dz * dz);
                }
            }
            Check(best < 5.0, $"옮긴 뒤에도 병사가 제자리에 있다 ({best:0.0})");
            Check(Battle.LossCount - losses < 5, "옮기면서 병사를 잃지 않는다");
            Check(!Array.Exists(Battle.Fighters, IsRevived), "전멸한 조는 되살아나지 않는다");
            await WaitSeconds(1.0);
            await Save("battle_7_moved");
        }

        private int FindBuilding(VehicleData vehicle)
        {
            for (int i = 0; i < Battle.Ground.Buildings.Count; i++)
            {
                BuildingData building = Battle.Ground.Buildings[i];
                float distance = new Vector2(building.X - vehicle.X, building.Z - vehicle.Z).Length();
                if (building.Ruin < 0 && distance > 40.0f && distance < 230.0f)
                {
                    return i;
                }
            }
            return -1;
        }

        private int FindNearestEnemy(FighterData from)
        {
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < Battle.Fighters.Length; i++)
            {
                FighterData fighter = Battle.Fighters[i];
                float distance = new Vector2(fighter.X - from.X, fighter.Z - from.Z).Length();
                if (fighter.IsHostile && fighter.IsAlive && distance < best)
                {
                    best = distance;
                    nearest = i;
                }
            }
            return nearest;
        }

        private bool IsSelected(FighterData fighter)
        {
            return fighter.IsSelected;
        }

        private bool IsRevived(FighterData fighter)
        {
            return fighter.Team == deadTeam && fighter.IsAlive;
        }

        private bool IsLivingSoldier(FighterData fighter)
        {
            return fighter.IsAlive && !fighter.IsHostile;
        }

        private void Look(float x, float z, double height)
        {
            BattleFrame frame = Battle.Ground.Frame;
            main.Camera.JumpTo(
                main.Map.Call("to_longitude", frame.ToWorldX(x)).AsDouble(),
                main.Map.Call("to_latitude", frame.ToWorldZ(z)).AsDouble(), height);
        }

        private Vector2 ToScreen(float x, float z)
        {
            return main.Camera.UnprojectPosition(main.Battle.FieldOrigin + new Vector3(x, 0.0f, z));
        }

        private async Task Drag(Vector2 from, Vector2 to)
        {
            PushButton(from, MouseButton.Left, true);
            InputEventMouseMotion motion = new InputEventMouseMotion();
            motion.Position = to;
            motion.GlobalPosition = to;
            motion.ButtonMask = MouseButtonMask.Left;
            GetViewport().PushInput(motion);
            await NextFrame();
            PushButton(to, MouseButton.Left, false);
            await NextFrame();
        }

        private async Task Click(Vector2 position, MouseButton index)
        {
            PushButton(position, index, true);
            await NextFrame();
            PushButton(position, index, false);
            await NextFrame();
        }

        private void PushButton(Vector2 position, MouseButton index, bool isPressed)
        {
            InputEventMouseButton button = new InputEventMouseButton();
            button.Position = position;
            button.GlobalPosition = position;
            button.ButtonIndex = index;
            button.Pressed = isPressed;
            GetViewport().PushInput(button);
        }

        private async Task NextFrame()
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        private async Task WaitSeconds(double seconds)
        {
            await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        }

        private async Task Save(string name)
        {
            await NextFrame();
            GetViewport().GetTexture().GetImage().SavePng($"{folder}/{name}.png");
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
