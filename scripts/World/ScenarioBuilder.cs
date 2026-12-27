using System;
using System.Collections.Generic;
using Godot;

namespace RTSWorld.World
{
    // 기본 시나리오: 미국 세 전선에서 연방군과 괴생명체가 마주 본다.
    public sealed class ScenarioBuilder
    {
        private const double FrontGap = 180.0; // 전선에서 가장 앞선 조까지의 미터
        private const double Jitter = 0.12;
        private const int Seed = 20261227;
        private const int SupportSquad = 2; // 기계화 소대에서 전차가 맡는 분대

        // 색인은 상위 부대의 Echelon. 하위 부대 수와 간격(미터)이다.
        private static readonly int[] ChildCounts = { 3, 3, 3, 4, 4, 3, 3, 2 };
        private static readonly double[] ChildSpacing =
            { 330000.0, 105000.0, 30000.0, 12000.0, 1700.0, 520.0, 150.0, 45.0 };
        private static readonly double[] ChildDepth =
            { 230000.0, 80000.0, 20000.0, 6000.0, 1300.0, 380.0, 110.0, 30.0 };

        private static readonly Branch[] BattalionBranches =
            { Branch.Mechanized, Branch.Armor, Branch.Infantry, Branch.Artillery };
        private static readonly Branch[] BrigadeBranches =
            { Branch.Armor, Branch.Mechanized, Branch.Infantry };

        private readonly GodotObject map;
        private readonly Random random = new Random(Seed);
        private readonly List<UnitData> units = new List<UnitData>();

        private FrontLine front;
        private double originX;
        private double originZ;
        private double metersPerUnit;

        public ScenarioBuilder(GodotObject map)
        {
            this.map = map;
        }

        public UnitData[] Build()
        {
            units.Clear();
            // 텍사스(킬린), 캔자스, 조지아
            AddFront(1, -97.72, 31.10, -Math.PI * 0.5);
            AddFront(2, -96.80, 38.90, -Math.PI * 0.5);
            AddFront(3, -84.00, 34.90, 0.0);
            return units.ToArray();
        }

        private void AddFront(int number, double longitude, double latitude, double heading)
        {
            front.Number = number;
            front.Longitude = longitude;
            front.Latitude = latitude;
            front.Heading = heading;
            front.IsHostile = false;
            AddArmyGroup();
            front.Heading = heading + Math.PI;
            front.IsHostile = true;
            AddArmyGroup();
        }

        private void AddArmyGroup()
        {
            originX = map.Call("to_world_x", front.Longitude).AsDouble();
            originZ = map.Call("to_world_z", front.Latitude).AsDouble();
            metersPerUnit = map.Call("meters_per_unit", originZ).AsDouble();

            Branch branch = Branch.Mechanized;
            if (front.IsHostile)
            {
                branch = Branch.Creature;
            }
            AddUnit(Echelon.ArmyGroup, branch, front.Number, 0.0, FrontGap);
        }

        // side는 전선을 따라, depth는 전선 뒤로 잰 미터다. 만든 부대의 번호를 돌려준다.
        private int AddUnit(Echelon echelon, Branch branch, int number, double side, double depth)
        {
            double sin = Math.Sin(front.Heading);
            double cos = Math.Cos(front.Heading);
            double lateral = side;
            if (!front.IsHostile)
            {
                // 마주 보면 좌우가 반대이므로 한쪽을 뒤집어야 같은 전선을 맡는다.
                lateral = -side;
            }
            UnitData unit = new UnitData();
            unit.Number = number;
            unit.Echelon = echelon;
            unit.Branch = branch;
            unit.IsHostile = front.IsHostile;
            unit.Heading = (float)front.Heading;
            unit.X = originX + (cos * lateral - sin * depth) / metersPerUnit;
            unit.Z = originZ + (-sin * lateral - cos * depth) / metersPerUnit;
            int index = units.Count;
            units.Add(unit);
            if (echelon == Echelon.Team)
            {
                return index;
            }

            // 상위 부대는 직속 하위 부대들의 가운데에 표시한다.
            int count = ChildCounts[(int)echelon];
            double sumX = 0.0;
            double sumZ = 0.0;
            for (int i = 0; i < count; i++)
            {
                int child = AddChild(echelon, branch, i, count, side, depth);
                sumX += units[child].X;
                sumZ += units[child].Z;
            }
            unit.X = sumX / count;
            unit.Z = sumZ / count;
            if (echelon == Echelon.ArmyGroup)
            {
                // 집단군 사령부는 후방에 둔다. 가운데에 두면 최전선 군단의 기호를 밀어낸다.
                unit.X -= sin * ChildDepth[0] / metersPerUnit;
                unit.Z -= cos * ChildDepth[0] / metersPerUnit;
            }
            units[index] = unit;
            return index;
        }

        private int AddChild(Echelon parent, Branch branch, int index, int count, double side, double depth)
        {
            // 둘은 앞에, 나머지는 뒤에 선다. 첫째는 항상 전선 중앙을 지킨다.
            double spacing = ChildSpacing[(int)parent];
            double childSide = side + index % 2 * spacing;
            double childDepth = depth;
            if (index >= 2)
            {
                childDepth += ChildDepth[(int)parent];
                if (count == 3)
                {
                    childSide = side + spacing * 0.5;
                }
            }
            if (index > 0)
            {
                childSide += (random.NextDouble() - 0.5) * 2.0 * Jitter * spacing;
                childDepth += random.NextDouble() * Jitter * ChildDepth[(int)parent];
            }

            Echelon echelon = parent + 1;
            Branch childBranch = branch;
            if (!front.IsHostile && echelon == Echelon.Brigade)
            {
                childBranch = BrigadeBranches[index];
            }
            if (!front.IsHostile && echelon == Echelon.Battalion)
            {
                childBranch = BattalionBranches[index];
            }
            if (branch == Branch.Mechanized && echelon == Echelon.Squad && index == SupportSquad)
            {
                childBranch = Branch.Armor; // 병사 가까이에서 화력을 지원한다
            }
            return AddUnit(echelon, childBranch, index + 1, childSide, childDepth);
        }
    }
}
