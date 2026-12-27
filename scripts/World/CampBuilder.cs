using System.Collections.Generic;

namespace RTSWorld.World
{
    // 부대마다 어떤 진지, 캠프, 기지를 세울지 정한다.
    public sealed class CampBuilder
    {
        private const double CampRadius = 44.0;
        private const double BaseRadius = 108.0;
        private const double PostRadius = 11.0;

        // Branch 순서의 조 진지 배치 번호
        private readonly int[] postLayouts = new int[4];
        private readonly List<CampLayout> layouts = new List<CampLayout>();
        private readonly List<double> positions = new List<double>();
        private readonly List<int> siteLayouts = new List<int>();
        private readonly List<float> headings = new List<float>();
        private readonly List<double> clearZones = new List<double>();
        private int campLayout;
        private int baseLayout;
        private int ruinLayout;
        private int nestLayout;

        public CampBuilder()
        {
            postLayouts[(int)Branch.Infantry] = AddLayout(CreateRiflePost());
            postLayouts[(int)Branch.Armor] = AddLayout(CreateTankPost());
            postLayouts[(int)Branch.Mechanized] = AddLayout(CreateRiflePost());
            postLayouts[(int)Branch.Artillery] = AddLayout(CreateGunPit());
            CampLayout camp = CreateCamp();
            campLayout = AddLayout(camp);
            baseLayout = AddLayout(CreateBase());
            ruinLayout = AddLayout(CreateRuin(camp));
            nestLayout = AddLayout(CreateNest());
        }

        public List<CampLayout> Layouts
        {
            get { return layouts; }
        }

        public void Build(UnitData[] units)
        {
            positions.Clear();
            siteLayouts.Clear();
            headings.Clear();
            clearZones.Clear();
            for (int i = 0; i < units.Length; i++)
            {
                AddSites(units[i]);
            }
        }

        // 자리마다 x, z (세계 좌표)
        public double[] GetPositions()
        {
            return positions.ToArray();
        }

        public int[] GetSiteLayouts()
        {
            return siteLayouts.ToArray();
        }

        public float[] GetHeadings()
        {
            return headings.ToArray();
        }

        // 건물과 나무를 비울 원마다 x, z, 반지름(미터)
        public double[] GetClearZones()
        {
            return clearZones.ToArray();
        }

        private void AddSites(UnitData unit)
        {
            if (unit.IsHostile)
            {
                if (unit.Echelon == Echelon.Company)
                {
                    AddSite(unit, ruinLayout, CampRadius);
                }
                if (unit.Echelon == Echelon.Squad)
                {
                    AddSite(unit, nestLayout, 0.0);
                }
                return;
            }
            if (unit.Echelon == Echelon.Battalion)
            {
                AddSite(unit, baseLayout, BaseRadius);
            }
            if (unit.Echelon == Echelon.Company)
            {
                AddSite(unit, campLayout, CampRadius);
            }
            if (unit.Echelon == Echelon.Team)
            {
                AddSite(unit, postLayouts[(int)unit.Branch], PostRadius);
            }
        }

        private void AddSite(UnitData unit, int layout, double clearRadius)
        {
            positions.Add(unit.X);
            positions.Add(unit.Z);
            siteLayouts.Add(layout);
            headings.Add(unit.Heading);
            if (clearRadius > 0.0)
            {
                clearZones.Add(unit.X);
                clearZones.Add(unit.Z);
                clearZones.Add(clearRadius);
            }
        }

        private int AddLayout(CampLayout layout)
        {
            layouts.Add(layout);
            return layouts.Count - 1;
        }

        // 조 진지의 자리는 native/src/world/element_drawer.cpp의 병사와 차량 자리에 맞춘다.
        private CampLayout CreateRiflePost()
        {
            CampLayout post = new CampLayout();
            post.Add(PropKind.Sandbags, -1.6, 5.6, 0.0);
            post.Add(PropKind.Sandbags, 1.6, 5.6, 0.0);
            post.Add(PropKind.Sandbags, -5.2, 1.7, 0.0);
            post.Add(PropKind.Sandbags, 5.2, 2.2, 0.0);
            post.Add(PropKind.Sandbags, -7.4, 0.0, 90.0);
            post.Add(PropKind.Sandbags, 7.4, 0.5, 90.0);
            post.Add(PropKind.CrateStack, -1.5, -4.6, 15.0);
            return post;
        }

        private CampLayout CreateTankPost()
        {
            CampLayout post = new CampLayout();
            post.AddRow(PropKind.Sandbags, -4.8, 7.5, 4.8, 7.5, 3.2);
            post.AddRow(PropKind.GabionWall, -5.0, -2.0, -5.0, 7.0, 3.0);
            post.AddRow(PropKind.GabionWall, 5.0, -2.0, 5.0, 7.0, 3.0);
            post.Add(PropKind.Barrels, 6.6, -4.0, 0.0);
            return post;
        }

        private CampLayout CreateGunPit()
        {
            CampLayout pit = new CampLayout();
            pit.AddRow(PropKind.Sandbags, -4.8, 7.0, 4.8, 7.0, 3.2);
            pit.AddRow(PropKind.Sandbags, -7.2, -3.0, -7.2, 5.0, 2.7);
            pit.AddRow(PropKind.Sandbags, 7.2, -3.0, 7.2, 5.0, 2.7);
            pit.Add(PropKind.CrateStack, -5.0, -7.0, 0.0);
            pit.Add(PropKind.CrateStack, -5.2, -9.0, 20.0);
            pit.Add(PropKind.CrateStack, 6.0, -6.5, 80.0);
            return pit;
        }

        // 중대 캠프: 모래주머니와 개비온으로 두른 천막과 차량
        private CampLayout CreateCamp()
        {
            CampLayout camp = new CampLayout();
            camp.AddRow(PropKind.Sandbags, -24.0, 24.0, 24.0, 24.0, 3.2);
            camp.AddRow(PropKind.GabionWall, -27.0, -20.0, -27.0, 22.0, 3.0);
            camp.AddRow(PropKind.GabionWall, 27.0, -20.0, 27.0, 22.0, 3.0);
            camp.AddRow(PropKind.Sandbags, -26.0, -23.0, -7.0, -23.0, 3.2);
            camp.AddRow(PropKind.Sandbags, 7.0, -23.0, 26.0, -23.0, 3.2);
            camp.Add(PropKind.GabionCorner, -27.0, 24.0, 0.0);
            camp.Add(PropKind.GabionCorner, 27.0, 24.0, 0.0);
            camp.Add(PropKind.Watchtower, -21.0, 19.0, 0.0);
            camp.Add(PropKind.Watchtower, 21.0, 19.0, 0.0);
            for (int i = 0; i < 3; i++)
            {
                camp.Add(PropKind.Tent, -18.0, 9.0 - i * 9.5, 90.0);
                camp.Add(PropKind.Tent, -8.5, 9.0 - i * 9.5, 90.0);
            }
            camp.Add(PropKind.Truck, 21.0, 4.0, 180.0);
            camp.Add(PropKind.Truck, 16.0, 4.0, 180.0);
            camp.Add(PropKind.PatrolVehicle, 19.0, -9.0, 160.0);
            camp.Add(PropKind.CrateStack, 6.0, 16.0, 0.0);
            camp.Add(PropKind.CrateStack, 8.6, 16.4, 12.0);
            camp.Add(PropKind.CrateStack, 7.0, 13.6, 90.0);
            camp.Add(PropKind.Barrels, 11.5, 15.0, 0.0);
            camp.Add(PropKind.Barrels, 13.4, 15.6, 40.0);
            camp.Add(PropKind.ConcreteBarrier, -4.0, -29.0, 0.0);
            camp.Add(PropKind.ConcreteBarrier, 4.0, -34.0, 0.0);
            return camp;
        }

        // 대대 기지: 담장, 정문, 감시탑 안에 지휘소와 본부, 막사, 격납고가 있다. 정문은 후방이다.
        private CampLayout CreateBase()
        {
            CampLayout fort = new CampLayout();
            fort.AddRow(PropKind.WallSegment, -78.0, 60.0, 78.0, 60.0, 6.0);
            fort.AddRow(PropKind.WallSegment, -78.0, -60.0, -78.0, 60.0, 6.0);
            fort.AddRow(PropKind.WallSegment, 78.0, -60.0, 78.0, 60.0, 6.0);
            fort.AddRow(PropKind.WallSegment, -78.0, -60.0, -6.0, -60.0, 6.0);
            fort.AddRow(PropKind.WallSegment, 6.0, -60.0, 78.0, -60.0, 6.0);
            fort.Add(PropKind.BaseGate, 0.0, -60.0, 0.0);
            fort.Add(PropKind.ConcreteBarrier, -5.4, -60.0, 0.0);
            fort.Add(PropKind.ConcreteBarrier, 5.4, -60.0, 0.0);
            AddBaseDefences(fort);

            fort.Add(PropKind.CommandPost, 0.0, 40.0, 180.0);
            fort.Add(PropKind.Headquarters, -50.0, 40.0, 180.0);
            fort.Add(PropKind.SupplyDepot, 34.0, 40.0, 180.0);
            fort.Add(PropKind.WaterTower, 62.0, 42.0, 0.0);
            fort.Add(PropKind.Hangar, 54.0, -34.0, -90.0);
            fort.Add(PropKind.TransportHelicopter, 54.0, 4.0, -90.0);
            for (int i = 0; i < 4; i++)
            {
                fort.Add(PropKind.Barracks, -62.0, -44.0 + i * 17.0, 90.0);
                fort.Add(PropKind.Tent, -40.0, -44.0 + i * 11.0, 90.0);
                fort.Add(PropKind.Tent, -29.0, -44.0 + i * 11.0, 90.0);
                fort.Add(PropKind.Truck, 14.0 + i * 5.0, -48.0, 0.0);
                fort.Add(PropKind.StreetLamp, -8.0, -45.0 + i * 22.0, 0.0);
            }
            fort.Add(PropKind.Stryker, 15.0, -30.0, 0.0);
            fort.Add(PropKind.Stryker, 21.0, -30.0, 0.0);
            fort.Add(PropKind.Stryker, 27.0, -30.0, 0.0);
            fort.Add(PropKind.EngineerVehicle, 16.0, -14.0, 0.0);
            fort.Add(PropKind.PatrolVehicle, 23.0, -14.0, 0.0);
            fort.Add(PropKind.PatrolVehicle, -14.0, 24.0, 90.0);
            for (int i = 0; i < 5; i++)
            {
                fort.Add(PropKind.CrateStack, 26.0 + i * 3.2, 26.0, i * 7.0);
                fort.Add(PropKind.Barrels, 46.0 + i * 2.0, 28.0, i * 35.0);
            }
            return fort;
        }

        private void AddBaseDefences(CampLayout fort)
        {
            fort.Add(PropKind.Watchtower, -73.0, 55.0, 0.0);
            fort.Add(PropKind.Watchtower, 73.0, 55.0, 0.0);
            fort.Add(PropKind.Watchtower, -73.0, -55.0, 180.0);
            fort.Add(PropKind.Watchtower, 73.0, -55.0, 180.0);
            fort.AddRow(PropKind.Sandbags, -13.0, -67.0, -6.5, -67.0, 3.2);
            fort.AddRow(PropKind.Sandbags, 6.5, -67.0, 13.0, -67.0, 3.2);
            fort.Add(PropKind.ConcreteBarrier, -3.0, -74.0, 0.0);
            fort.Add(PropKind.ConcreteBarrier, 3.0, -81.0, 0.0);
            fort.AddRow(PropKind.Sandbags, -10.0, 29.0, -4.0, 29.0, 3.0);
            fort.AddRow(PropKind.Sandbags, 4.0, 29.0, 10.0, 29.0, 3.0);
            fort.AddRow(PropKind.GabionWall, -30.0, 67.0, 30.0, 67.0, 3.0);
        }

        // 괴생명체가 휩쓴 캠프
        private CampLayout CreateRuin(CampLayout camp)
        {
            CampLayout ruin = new CampLayout();
            ruin.AddDamaged(camp, 3);
            ruin.Add(PropKind.Debris, -3.0, 4.0, 20.0);
            ruin.Add(PropKind.Debris, 9.0, -6.0, 75.0);
            ruin.Add(PropKind.Debris, -16.0, 16.0, 130.0);
            ruin.Add(PropKind.FieldHospital, 14.0, 12.0, 200.0);
            ruin.Add(PropKind.WreckedBus, 4.0, -14.0, 65.0);
            ruin.Add(PropKind.WreckedPoliceCar, 1.0, 9.0, 200.0);
            ruin.Add(PropKind.DeadTree, -31.0, -12.0, 0.0);
            ruin.Add(PropKind.DeadTree, 32.0, 8.0, 90.0);
            return ruin;
        }

        private CampLayout CreateNest()
        {
            CampLayout nest = new CampLayout();
            nest.Add(PropKind.WreckedCar, -14.0, 8.0, 35.0);
            nest.Add(PropKind.WreckedCar, 17.0, -6.0, 110.0);
            nest.Add(PropKind.WreckedPoliceCar, 5.0, 19.0, 70.0);
            nest.Add(PropKind.Debris, -8.0, -13.0, 0.0);
            nest.Add(PropKind.Debris, 12.0, 11.0, 50.0);
            nest.Add(PropKind.Debris, -21.0, -4.0, 100.0);
            nest.Add(PropKind.DeadTree, -24.0, 15.0, 0.0);
            nest.Add(PropKind.DeadTree, 25.0, 6.0, 80.0);
            nest.Add(PropKind.DeadTree, 2.0, -23.0, 160.0);
            return nest;
        }
    }
}
