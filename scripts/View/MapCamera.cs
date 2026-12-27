using System;
using Godot;
using RTSWorld.World;

namespace RTSWorld.View
{
    // 초점(세계 좌표, double)과 화면이 덮는 높이로 카메라를 정한다.
    // 초점이 항상 Godot 원점이므로 세계가 아무리 커도 화면 근처 좌표는 작다.
    public sealed partial class MapCamera : Camera3D
    {
        public const double MinViewHeight = 15.0;
        public const double MaxViewHeight = 7000000.0;
        public const double TacticalHeight = 6000.0;
        public const double LocalHeight = 70000.0;
        public const double RegionalHeight = 600000.0;

        private const double FieldOfView = 40.0;
        private const double TiltedHeight = 1500.0; // 이보다 가까우면 끝까지 기울인다
        private const double TiltedPitch = 42.0;
        private const double FlatViewUnits = 1000.0; // 2D 지도에서 화면 세로의 Godot 단위
        private const double ZoomStep = 1.22;
        private const double ZoomSpeed = 12.0;
        private const double KeyPanSpeed = 0.9; // 초당 화면 높이의 배수

        private GodotObject map;
        private double targetHeight = 5000000.0;
        private Vector2 zoomAnchor;

        public double FocusX { get; private set; }
        public double FocusZ { get; private set; }
        public double ViewHeight { get; private set; } = 5000000.0;
        public double RenderScale { get; private set; } = 1.0;
        public double EyeDistance { get; private set; } = 1.0;

        public void Setup(GodotObject worldMap)
        {
            map = worldMap;
            Fov = (float)FieldOfView;
            Current = true;
        }

        public void JumpTo(double longitude, double latitude, double height)
        {
            FocusX = map.Call("to_world_x", longitude).AsDouble();
            FocusZ = map.Call("to_world_z", latitude).AsDouble();
            ViewHeight = Math.Clamp(height, MinViewHeight, MaxViewHeight);
            targetHeight = ViewHeight;
            Apply();
        }

        public void FocusOn(UnitData unit)
        {
            FocusX = unit.X;
            FocusZ = unit.Z;
        }

        public void ZoomTo(double height)
        {
            targetHeight = Math.Clamp(height, MinViewHeight, MaxViewHeight);
            zoomAnchor = GetViewport().GetVisibleRect().Size * 0.5f;
        }

        public DetailLevel GetDetailLevel()
        {
            if (ViewHeight < TacticalHeight)
            {
                return DetailLevel.Tactical;
            }
            if (ViewHeight < LocalHeight)
            {
                return DetailLevel.Local;
            }
            if (ViewHeight < RegionalHeight)
            {
                return DetailLevel.Regional;
            }
            return DetailLevel.Strategic;
        }

        public void HandleInput(InputEvent input)
        {
            if (input is InputEventMouseButton button && button.Pressed)
            {
                if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    targetHeight = Math.Max(targetHeight / ZoomStep, MinViewHeight);
                    zoomAnchor = button.Position;
                }
                if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    targetHeight = Math.Min(targetHeight * ZoomStep, MaxViewHeight);
                    zoomAnchor = button.Position;
                }
            }
            if (input is InputEventMouseMotion motion
                && (motion.ButtonMask & (MouseButtonMask.Middle | MouseButtonMask.Right)) != 0)
            {
                // 잡은 지점이 커서를 따라오게 한다.
                double[] before = GetGroundPoint(motion.Position - motion.Relative);
                double[] after = GetGroundPoint(motion.Position);
                Move(before[0] - after[0], before[1] - after[1]);
            }
        }

        public void Advance(double delta)
        {
            Vector2 direction = Vector2.Zero;
            if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left))
            {
                direction.X -= 1.0f;
            }
            if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right))
            {
                direction.X += 1.0f;
            }
            if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up))
            {
                direction.Y -= 1.0f;
            }
            if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down))
            {
                direction.Y += 1.0f;
            }
            double step = KeyPanSpeed * ViewHeight * delta / map.Call("meters_per_unit", FocusZ).AsDouble();
            Move(direction.X * step, direction.Y * step);

            if (Math.Abs(targetHeight / ViewHeight - 1.0) > 0.0005)
            {
                double[] before = GetGroundPoint(zoomAnchor);
                double weight = 1.0 - Math.Exp(-ZoomSpeed * delta);
                ViewHeight *= Math.Pow(targetHeight / ViewHeight, weight);
                Apply();
                double[] after = GetGroundPoint(zoomAnchor);
                Move(before[0] - after[0], before[1] - after[1]);
            }
            Apply();
        }

        // 화면 위치가 가리키는 지면의 세계 좌표 {x, z}.
        public double[] GetGroundPoint(Vector2 screen)
        {
            Vector3 origin = ProjectRayOrigin(screen);
            Vector3 direction = ProjectRayNormal(screen);
            double reach = -origin.Y / Math.Min(direction.Y, -0.01f);
            double scale = RenderScale * map.Call("meters_per_unit", FocusZ).AsDouble();
            return new double[]
            {
                FocusX + (origin.X + direction.X * reach) / scale,
                FocusZ + (origin.Z + direction.Z * reach) / scale,
            };
        }

        private void Move(double x, double z)
        {
            FocusX = Math.Clamp(FocusX + x, map.Call("to_world_x", -179.0).AsDouble(), map.Call("to_world_x", -60.0).AsDouble());
            FocusZ = Math.Clamp(FocusZ + z, map.Call("to_world_z", 72.0).AsDouble(), map.Call("to_world_z", 17.0).AsDouble());
        }

        private double GetPitch()
        {
            // 3D 화면에 들어오면 수직에서 서서히 기울어 2D 지도와 끊김 없이 이어진다.
            double weight = Math.Log(TacticalHeight / ViewHeight) / Math.Log(TacticalHeight / TiltedHeight);
            weight = Mathf.SmoothStep(0.0, 1.0, Math.Clamp(weight, 0.0, 1.0));
            return Mathf.DegToRad(Mathf.Lerp(90.0, TiltedPitch, weight));
        }

        private void Apply()
        {
            RenderScale = 1.0;
            if (GetDetailLevel() != DetailLevel.Tactical)
            {
                RenderScale = FlatViewUnits / ViewHeight;
            }
            double pitch = GetPitch();
            double fov = Mathf.DegToRad(FieldOfView);
            EyeDistance = ViewHeight / (2.0 * Math.Tan(fov * 0.5));
            double distance = EyeDistance * RenderScale;
            Position = new Vector3(0.0f, (float)(distance * Math.Sin(pitch)), (float)(distance * Math.Cos(pitch)));
            Rotation = new Vector3((float)-pitch, 0.0f, 0.0f);
            Near = (float)(distance * 0.02);
            Far = (float)(distance * 5.0);

            Vector2 size = GetViewport().GetVisibleRect().Size;
            double pixels = GetViewport().GetTexture().GetSize().Y;
            map.Call("set_view", FocusX, FocusZ, ViewHeight, pitch, fov, (double)size.X / size.Y, pixels, RenderScale);
        }
    }
}
