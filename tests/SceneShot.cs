using System.Globalization;
using Godot;
using RTSWorld.World;

namespace RTSWorld.Tests
{
    // 지정한 위치의 게임 화면을 PNG로 저장한다.
    // godot --path . res://tests/scene_shot.tscn -- out.png 경도 위도 화면높이(미터) [병과 번호] [규모 번호]
    // 병과 번호를 주면 경위도 대신 그 병과의 첫 조(규모 번호를 주면 그 규모의 첫 부대)를 비춘다.
    public sealed partial class SceneShot : Node
    {
        private const int MinFrames = 40;
        private const int MaxFrames = 900;
        private const int MeasuredFrames = 200;

        private Main main;
        private string path = "";
        private int frames;
        private int measured;
        private ulong startTime;

        public override void _Ready()
        {
            string[] arguments = OS.GetCmdlineUserArgs();
            path = arguments[0];
            main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
            AddChild(main);
            main.Camera.JumpTo(Parse(arguments[1]), Parse(arguments[2]), Parse(arguments[3]));
            if (arguments.Length > 4)
            {
                Echelon echelon = Echelon.Team;
                if (arguments.Length > 5)
                {
                    echelon = (Echelon)int.Parse(arguments[5], CultureInfo.InvariantCulture);
                }
                FocusOnBranch((Branch)int.Parse(arguments[4], CultureInfo.InvariantCulture), echelon);
            }
        }

        private void FocusOnBranch(Branch branch, Echelon echelon)
        {
            foreach (UnitData unit in main.Units)
            {
                if (unit.Echelon == echelon && unit.Branch == branch)
                {
                    main.Camera.FocusOn(unit);
                    return;
                }
            }
        }

        public override void _Process(double delta)
        {
            frames++;
            bool isLoading = main.Map.Call("get_waiting_count").AsInt32() > 0;
            if (frames < MinFrames || (isLoading && frames < MaxFrames))
            {
                return;
            }
            if (measured == 0)
            {
                startTime = Time.GetTicksUsec();
            }
            measured++;
            if (measured <= MeasuredFrames)
            {
                return;
            }
            double milliseconds = (Time.GetTicksUsec() - startTime) / 1000.0 / MeasuredFrames;
            GetViewport().GetTexture().GetImage().SavePng(path);
            GD.Print($"saved {path} loaded after {frames - measured} frames, {milliseconds:0.00} ms/frame");
            GetTree().Quit();
        }

        private double Parse(string text)
        {
            return double.Parse(text, CultureInfo.InvariantCulture);
        }
    }
}
