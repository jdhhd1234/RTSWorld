using System;
using System.Collections.Generic;
using Godot;

namespace RTSWorld.Battle
{
    // 제자리를 지키는 아군 차량: 가까운 괴생명체를 스스로 쏘고, 부르면 지정한 곳을 포격한다.
    public sealed class VehicleGunner
    {
        public const float ShellSpeed = 260.0f;

        // VehicleKind 순서
        private static readonly float[] FullHealth = { 1200.0f, 700.0f, 400.0f, 250.0f };
        private static readonly float[] AutoRange = { 120.0f, 100.0f, 0.0f, 0.0f };
        private static readonly float[] AutoReload = { 5.0f, 0.4f, 0.0f, 0.0f };
        private static readonly float[] AutoRadius = { 5.0f, 1.2f, 0.0f, 0.0f };
        private static readonly float[] AutoDamage = { 420.0f, 70.0f, 0.0f, 0.0f };
        private static readonly float[] SupportRange = { 250.0f, 0.0f, 2000.0f, 0.0f };
        private static readonly float[] SupportRadius = { 6.5f, 0.0f, 10.0f, 0.0f };
        private static readonly float[] SupportDamage = { 480.0f, 0.0f, 620.0f, 0.0f };
        private static readonly Vector2[] BodySize =
            { new Vector2(3.6f, 7.8f), new Vector2(3.2f, 6.6f), new Vector2(3.0f, 7.0f), new Vector2(2.6f, 7.0f) };

        private const float SupportReload = 6.0f;
        private const float SupportMinRange = 15.0f;
        private const float HowitzerFlight = 2.5f; // 초
        private const float SearchPause = 0.5f;
        private const float MuzzleHeight = 2.2f;
        private const float WreckRadius = 7.5f;
        private const float WreckDamage = 320.0f;

        private readonly List<ShellData> shells = new List<ShellData>();
        private readonly List<int> targets = new List<int>(); // set_vehicles에 넣은 순서의 차량 번호

        // 지난 전투 단계에 쏜 곳과 맞은 곳(전장 좌표)이 번갈아 들어 있다.
        public List<Vector3> CannonShots { get; } = new List<Vector3>();

        public List<Vector3> GunShots { get; } = new List<Vector3>();

        // 지난 전투 단계에 포탄이 떨어진 곳과 부서진 차량의 자리
        public List<Vector3> Explosions { get; } = new List<Vector3>();

        public List<Vector3> Wrecks { get; } = new List<Vector3>();

        public static float GetFullHealth(VehicleKind kind)
        {
            return FullHealth[(int)kind];
        }

        public void Clear()
        {
            shells.Clear();
        }

        public void PlaceBodies(GodotObject crowd, VehicleData[] vehicles)
        {
            List<float> values = new List<float>();
            targets.Clear();
            for (int i = 0; i < vehicles.Length; i++)
            {
                if (!vehicles[i].IsAlive)
                {
                    continue;
                }
                Vector2 size = BodySize[(int)vehicles[i].Kind];
                targets.Add(i);
                values.Add(vehicles[i].X);
                values.Add(vehicles[i].Z);
                values.Add(vehicles[i].Heading);
                values.Add(size.X);
                values.Add(size.Y);
            }
            float[] bodies = values.ToArray();
            crowd.Call("set_bodies", bodies);
            crowd.Call("set_vehicles", bodies);
        }

        // CrowdSystem의 전투 단계 바로 앞에 부른다.
        public void Fire(GodotObject crowd, VehicleData[] vehicles, float delta)
        {
            CannonShots.Clear();
            GunShots.Clear();
            Explosions.Clear();
            Wrecks.Clear();
            for (int i = 0; i < vehicles.Length; i++)
            {
                if (!vehicles[i].IsAlive)
                {
                    continue;
                }
                vehicles[i].Reload = Math.Max(0.0f, vehicles[i].Reload - delta);
                if (vehicles[i].Reload <= 0.0f && AutoRange[(int)vehicles[i].Kind] > 0.0f)
                {
                    FireAtNearest(crowd, ref vehicles[i]);
                }
            }
            LandShells(crowd, delta);
        }

        // 전투 단계 뒤에 부른다. 물리거나 폭발에 휘말린 차량을 다치게 한다.
        public void TakeDamage(GodotObject crowd, VehicleData[] vehicles)
        {
            float[] bites = crowd.Call("get_vehicle_bites").AsFloat32Array();
            float[] blasts = crowd.Call("get_vehicle_blasts").AsFloat32Array();
            for (int i = 0; i < Math.Min(targets.Count, bites.Length); i++)
            {
                ref VehicleData vehicle = ref vehicles[targets[i]];
                vehicle.Health -= bites[i] + blasts[i];
                if (vehicle.Health > 0.0f || !vehicle.IsAlive)
                {
                    continue;
                }
                vehicle.IsAlive = false;
                Vector3 at = new Vector3(vehicle.X, 0.0f, vehicle.Z);
                crowd.Call("add_strike", at, at, WreckRadius, WreckDamage, true, true);
                Wrecks.Add(at);
            }
        }

        // 쏠 수 있는 가장 가까운 전차나 곡사포가 at을 포격한다. 없으면 false
        public bool CallFire(VehicleData[] vehicles, Vector3 at)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < vehicles.Length; i++)
            {
                float distance = new Vector2(at.X - vehicles[i].X, at.Z - vehicles[i].Z).Length();
                bool isReady = vehicles[i].IsAlive && vehicles[i].Reload <= 0.0f;
                bool isInRange = distance >= SupportMinRange && distance <= SupportRange[(int)vehicles[i].Kind];
                if (isReady && isInRange && distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            if (best < 0)
            {
                return false;
            }
            ref VehicleData gun = ref vehicles[best];
            gun.Reload = SupportReload;
            gun.Heading = MathF.Atan2(at.X - gun.X, at.Z - gun.Z);
            ShellData shell = new ShellData();
            shell.FromX = gun.X;
            shell.FromZ = gun.Z;
            shell.X = at.X;
            shell.Z = at.Z;
            shell.Radius = SupportRadius[(int)gun.Kind];
            shell.Damage = SupportDamage[(int)gun.Kind];
            shell.TimeLeft = bestDistance / ShellSpeed;
            if (gun.Kind == VehicleKind.Howitzer)
            {
                shell.TimeLeft = HowitzerFlight;
            }
            shells.Add(shell);
            return true;
        }

        // 포탄 하나를 바로 떨어뜨린다.
        public void Drop(Vector3 at, float radius, float damage)
        {
            ShellData shell = new ShellData();
            shell.FromX = at.X;
            shell.FromZ = at.Z;
            shell.X = at.X;
            shell.Z = at.Z;
            shell.Radius = radius;
            shell.Damage = damage;
            shells.Add(shell);
        }

        private void FireAtNearest(GodotObject crowd, ref VehicleData vehicle)
        {
            int kind = (int)vehicle.Kind;
            Vector3 from = new Vector3(vehicle.X, 0.0f, vehicle.Z);
            Vector2[] zombies = crowd.Call("get_zombies_near", from, AutoRange[kind]).AsVector2Array();
            if (zombies.Length == 0)
            {
                vehicle.Reload = SearchPause;
                return;
            }
            Vector2 nearest = zombies[0];
            Vector2 center = new Vector2(vehicle.X, vehicle.Z);
            foreach (Vector2 zombie in zombies)
            {
                if (center.DistanceSquaredTo(zombie) < center.DistanceSquaredTo(nearest))
                {
                    nearest = zombie;
                }
            }
            Vector3 at = new Vector3(nearest.X, 0.0f, nearest.Y);
            vehicle.Reload = AutoReload[kind];
            vehicle.Heading = MathF.Atan2(at.X - from.X, at.Z - from.Z);
            crowd.Call("add_strike", from, at, AutoRadius[kind], AutoDamage[kind], true, false);
            Vector3 muzzle = from + (at - from).Normalized() * BodySize[kind].Y * 0.6f + Vector3.Up * MuzzleHeight;
            List<Vector3> shots = GunShots;
            if (vehicle.Kind == VehicleKind.Tank)
            {
                shots = CannonShots;
                Explosions.Add(at);
            }
            shots.Add(muzzle);
            shots.Add(at + Vector3.Up);
        }

        private void LandShells(GodotObject crowd, float delta)
        {
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                ShellData shell = shells[i];
                shell.TimeLeft -= delta;
                shells[i] = shell;
                if (shell.TimeLeft > 0.0f)
                {
                    continue;
                }
                Vector3 at = new Vector3(shell.X, 0.0f, shell.Z);
                crowd.Call("add_strike", new Vector3(shell.FromX, 0.0f, shell.FromZ), at, shell.Radius, shell.Damage, true, true);
                Explosions.Add(at);
                shells.RemoveAt(i);
            }
        }
    }
}
