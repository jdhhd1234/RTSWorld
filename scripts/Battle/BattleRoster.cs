using System.Collections.Generic;
using Godot;
using RTSWorld.World;

namespace RTSWorld.Battle
{
    // 전장에 들어온 조를 병사와 차량으로 풀고, 움직임과 손실을 부대에 되돌려 적는다.
    public sealed class BattleRoster
    {
        private const int ElementFields = 3;
        private const int FirstVehicle = 5;
        private const float Margin = 15.0f;

        // ElementKind의 병사와 괴생명체 순서
        private static readonly FighterKind[] FighterKinds =
            { FighterKind.Infantry, FighterKind.Engineer, FighterKind.Zombie, FighterKind.Boomer, FighterKind.Fester };

        private readonly UnitData[] units;
        private readonly GodotObject forces;
        private readonly List<int> teams = new List<int>();

        public BattleRoster(UnitData[] allUnits, GodotObject forceField)
        {
            units = allUnits;
            forces = forceField;
        }

        public FighterData[] Fighters { get; private set; } = System.Array.Empty<FighterData>();

        public VehicleData[] Vehicles { get; private set; } = System.Array.Empty<VehicleData>();

        // frame 안의 조를 모두 불러온다. 이미 싸우던 조는 있던 자리와 체력, 명령을 그대로 이어 간다.
        public void Enlist(BattleFrame frame, BattleFrame previous)
        {
            FighterData[] oldFighters = Fighters;
            VehicleData[] oldVehicles = Vehicles;
            HashSet<int> carried = new HashSet<int>();
            if (previous != null)
            {
                Rebase(oldFighters, oldVehicles, previous, frame);
                CollectInside(oldFighters, oldVehicles, frame.Area, carried);
            }

            List<FighterData> fighters = new List<FighterData>();
            List<VehicleData> vehicles = new List<VehicleData>();
            foreach (FighterData fighter in oldFighters)
            {
                if (carried.Contains(fighter.Team))
                {
                    fighters.Add(ClampInside(fighter, frame.Area));
                }
            }
            foreach (VehicleData vehicle in oldVehicles)
            {
                if (carried.Contains(vehicle.Team))
                {
                    vehicles.Add(vehicle);
                }
            }

            teams.Clear();
            teams.AddRange(carried);
            Rect2 area = frame.Area.Grow(-Margin);
            int[] found = forces.Call(
                "find_in_rect", (int)Echelon.Team,
                frame.ToWorldX(area.Position.X), frame.ToWorldZ(area.Position.Y),
                frame.ToWorldX(area.End.X), frame.ToWorldZ(area.End.Y)).AsInt32Array();
            foreach (int team in found)
            {
                if (!carried.Contains(team) && !units[team].IsDestroyed)
                {
                    teams.Add(team);
                    AddTeam(team, frame, fighters, vehicles);
                }
            }
            Fighters = fighters.ToArray();
            Vehicles = vehicles.ToArray();
            forces.Call("set_engaged", teams.ToArray());
        }

        // 조의 위치와 손실을 부대에 적고, 상위 부대를 살아 있는 하위 부대의 가운데로 옮긴다.
        public void WriteBack(BattleFrame frame)
        {
            Dictionary<int, Vector3> sums = new Dictionary<int, Vector3>(); // x 합, 수, z 합
            Dictionary<int, int> losses = new Dictionary<int, int>();
            foreach (int team in teams)
            {
                sums[team] = Vector3.Zero;
                losses[team] = forces.Call("get_losses", team).AsInt32();
            }
            foreach (FighterData fighter in Fighters)
            {
                if (fighter.IsAlive)
                {
                    sums[fighter.Team] += new Vector3(fighter.X, 1.0f, fighter.Z);
                }
                else
                {
                    losses[fighter.Team] |= 1 << fighter.Slot;
                }
            }
            foreach (VehicleData vehicle in Vehicles)
            {
                if (!vehicle.IsAlive)
                {
                    losses[vehicle.Team] |= 1 << vehicle.Slot;
                }
                else if (sums[vehicle.Team].Y == 0.0f)
                {
                    // 병사가 남아 있으면 조의 위치는 병사들이 정한다.
                    sums[vehicle.Team] = new Vector3(vehicle.X, 1.0f, vehicle.Z);
                }
            }

            SortedSet<int> changed = new SortedSet<int>();
            foreach (int team in teams)
            {
                Vector3 sum = sums[team];
                forces.Call("set_losses", team, losses[team]);
                units[team].IsDestroyed = sum.Y == 0.0f;
                if (sum.Y > 0.0f)
                {
                    units[team].X = frame.ToWorldX(sum.X / sum.Y);
                    units[team].Z = frame.ToWorldZ(sum.Z / sum.Y);
                }
                changed.Add(team);
            }
            RollUp(changed, Echelon.Squad);
            RollUp(changed, Echelon.Platoon);
            RollUp(changed, Echelon.Company);
            SendPositions(changed);
        }

        private void AddTeam(int team, BattleFrame frame, List<FighterData> fighters, List<VehicleData> vehicles)
        {
            float[] elements = forces.Call("get_elements", team).AsFloat32Array();
            int losses = forces.Call("get_losses", team).AsInt32();
            UnitData unit = units[team];
            for (int slot = 0; slot < elements.Length / ElementFields; slot++)
            {
                if ((losses >> slot & 1) != 0)
                {
                    continue;
                }
                int kind = (int)elements[slot * ElementFields];
                float x = frame.ToFieldX(unit.X) + elements[slot * ElementFields + 1];
                float z = frame.ToFieldZ(unit.Z) + elements[slot * ElementFields + 2];
                if (kind >= FirstVehicle)
                {
                    VehicleData vehicle = new VehicleData();
                    vehicle.Team = team;
                    vehicle.Slot = slot;
                    vehicle.Kind = (VehicleKind)(kind - FirstVehicle);
                    vehicle.IsAlive = true;
                    vehicle.X = x;
                    vehicle.Z = z;
                    vehicle.Heading = unit.Heading;
                    vehicle.Health = VehicleGunner.GetFullHealth(vehicle.Kind);
                    vehicles.Add(vehicle);
                    continue;
                }
                FighterData fighter = new FighterData();
                fighter.Team = team;
                fighter.Slot = slot;
                fighter.Kind = FighterKinds[kind];
                fighter.IsHostile = unit.IsHostile;
                fighter.IsAlive = true;
                fighter.X = x;
                fighter.Z = z;
                fighter.Heading = unit.Heading;
                fighters.Add(fighter);
            }
        }

        private void Rebase(FighterData[] fighters, VehicleData[] vehicles, BattleFrame from, BattleFrame to)
        {
            for (int i = 0; i < fighters.Length; i++)
            {
                fighters[i].X = to.ToFieldX(from.ToWorldX(fighters[i].X));
                fighters[i].Z = to.ToFieldZ(from.ToWorldZ(fighters[i].Z));
                fighters[i].GoalX = to.ToFieldX(from.ToWorldX(fighters[i].GoalX));
                fighters[i].GoalZ = to.ToFieldZ(from.ToWorldZ(fighters[i].GoalZ));
            }
            for (int i = 0; i < vehicles.Length; i++)
            {
                vehicles[i].X = to.ToFieldX(from.ToWorldX(vehicles[i].X));
                vehicles[i].Z = to.ToFieldZ(from.ToWorldZ(vehicles[i].Z));
            }
        }

        // 한 명이라도 새 전장 안에 있는 조는 통째로 남긴다.
        private void CollectInside(FighterData[] fighters, VehicleData[] vehicles, Rect2 area, HashSet<int> inside)
        {
            foreach (FighterData fighter in fighters)
            {
                if (fighter.IsAlive && area.HasPoint(new Vector2(fighter.X, fighter.Z)))
                {
                    inside.Add(fighter.Team);
                }
            }
            foreach (VehicleData vehicle in vehicles)
            {
                if (vehicle.IsAlive && area.HasPoint(new Vector2(vehicle.X, vehicle.Z)))
                {
                    inside.Add(vehicle.Team);
                }
            }
        }

        private FighterData ClampInside(FighterData fighter, Rect2 area)
        {
            fighter.X = Mathf.Clamp(fighter.X, area.Position.X + 1.0f, area.End.X - 1.0f);
            fighter.Z = Mathf.Clamp(fighter.Z, area.Position.Y + 1.0f, area.End.Y - 1.0f);
            fighter.GoalX = Mathf.Clamp(fighter.GoalX, area.Position.X + 1.0f, area.End.X - 1.0f);
            fighter.GoalZ = Mathf.Clamp(fighter.GoalZ, area.Position.Y + 1.0f, area.End.Y - 1.0f);
            return fighter;
        }

        private void RollUp(SortedSet<int> changed, Echelon echelon)
        {
            HashSet<int> parents = new HashSet<int>();
            foreach (int unit in changed)
            {
                int parent = unit;
                while (units[parent].Echelon > echelon)
                {
                    parent--; // 상위 부대는 항상 하위 부대보다 앞에 있다
                }
                parents.Add(parent);
            }
            foreach (int parent in parents)
            {
                double x = 0.0;
                double z = 0.0;
                int count = 0;
                for (int i = parent + 1; i < units.Length && units[i].Echelon > echelon; i++)
                {
                    if (units[i].Echelon == echelon + 1 && !units[i].IsDestroyed)
                    {
                        x += units[i].X;
                        z += units[i].Z;
                        count++;
                    }
                }
                units[parent].IsDestroyed = count == 0;
                if (count > 0)
                {
                    units[parent].X = x / count;
                    units[parent].Z = z / count;
                }
                changed.Add(parent);
            }
        }

        private void SendPositions(SortedSet<int> changed)
        {
            int[] numbers = new int[changed.Count];
            double[] positions = new double[changed.Count * 2];
            int next = 0;
            foreach (int unit in changed)
            {
                numbers[next] = unit;
                positions[next * 2] = units[unit].X;
                positions[next * 2 + 1] = units[unit].Z;
                next++;
            }
            forces.Call("move_units", numbers, positions);
        }
    }
}
