using System;
using System.Threading.Tasks;
using Godot;
using RTSWorld.Battle;

namespace RTSWorld.Tests
{
    // 폭발, 불타는 차량, 건물 붕괴, 연막을 한자리에서 일으켜 장면마다 그림으로 남긴다. 실패하면 종료 코드가 1이다.
    // godot --path . --disable-vsync res://tests/effect_shot.tscn -- 그림을 저장할 폴더
    public sealed partial class EffectShot : Node
    {
        private const int MaxShells = 60;

        private Main main;
        private string folder = "";
        private int failures;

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
            GD.Print($"effect shot: {failures} failure(s)");
            GetTree().Quit(Math.Min(failures, 1));
        }

        private async Task Run()
        {
            main.Camera.JumpTo(-97.72, 31.10, 400.0);
            for (int i = 0; i < 600 && !main.Battle.IsOpen; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            VehicleData tank = Array.Find(Battle.Vehicles, IsTank);
            Vector3 open = new Vector3(tank.X, 0.0f, tank.Z);

            await Look(open, 60.0);
            for (int i = -1; i <= 1; i++)
            {
                Battle.Gunner.Drop(open + new Vector3(i * 16.0f, 0.0f, -8.0f), 6.0f, 10.0f);
            }
            await SaveAt("fx_shell_1", 0.2);
            await SaveAt("fx_shell_2", 0.4);
            await SaveAt("fx_shell_3", 1.2);
            Battle.Gunner.Drop(open, 4.0f, 9000.0f);
            await SaveAt("fx_wreck_1", 0.45);
            await SaveAt("fx_wreck_2", 6.0);

            await TestCollapse();
        }

        private async Task TestCollapse()
        {
            int target = FindTallest();
            BuildingData building = Battle.Ground.Buildings[target];
            Vector3 at = new Vector3(building.X, 0.0f, building.Z);
            await Look(at, 110.0);
            bool isDown = false;
            int most = 0;
            for (int i = 0; i < MaxShells && !isDown; i++)
            {
                Battle.Ruins.Blast(Battle.Ground, at + new Vector3(i % 3 * 6.0f - 6.0f, 0.0f, i / 3 % 3 * 6.0f - 6.0f), 12.0f, 900.0f);
                for (int frame = 0; frame < 12 && !isDown; frame++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    isDown = Battle.Ruins.Collapsed.Count > 0;
                }
            }
            Check(isDown, $"포격으로 건물이 무너진다 (높이 {building.Bounds.Size.Y:0} m)");
            await SaveAt("fx_collapse_1", 0.6);
            most = main.Battle.Effects.Count;
            ulong start = Time.GetTicksUsec();
            ulong first = Engine.GetProcessFrames();
            await SaveAt("fx_collapse_2", 2.0);
            double milliseconds = (Time.GetTicksUsec() - start) / 1000.0 / (Engine.GetProcessFrames() - first);
            await SaveAt("fx_collapse_3", 9.0);
            Check(most > 10, $"붕괴 먼지가 나온다 ({most}개, {milliseconds:0.00} ms/frame)");
            await Wait(32.0);
            Check(main.Battle.Effects.Count < most, $"효과가 스스로 사라진다 (남은 것 {main.Battle.Effects.Count}개)");
        }

        private int FindTallest()
        {
            int best = 0;
            for (int i = 0; i < Battle.Ground.Buildings.Count; i++)
            {
                if (Battle.Ground.Buildings[i].Bounds.Size.Y > Battle.Ground.Buildings[best].Bounds.Size.Y)
                {
                    best = i;
                }
            }
            return best;
        }

        private bool IsTank(VehicleData vehicle)
        {
            return vehicle.IsAlive && vehicle.Kind == VehicleKind.Tank;
        }

        private async Task Look(Vector3 at, double height)
        {
            BattleFrame frame = Battle.Ground.Frame;
            main.Camera.JumpTo(
                main.Map.Call("to_longitude", frame.ToWorldX(at.X)).AsDouble(),
                main.Map.Call("to_latitude", frame.ToWorldZ(at.Z)).AsDouble(), height);
            await Wait(1.0);
        }

        private async Task Wait(double seconds)
        {
            await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        }

        private async Task SaveAt(string name, double wait)
        {
            await Wait(wait);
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
