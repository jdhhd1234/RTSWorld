using Godot;

namespace RTSWorld.Battle
{
    // 전장 좌표(미터, float)와 세계 좌표(double)를 잇는다.
    // 전장의 크기는 C++ map_area.hpp가 정한다.
    public sealed class BattleFrame
    {
        private static readonly StringName CrowdClass = "CrowdSystem";

        private readonly double anchorX;
        private readonly double anchorZ;

        public BattleFrame(double worldX, double worldZ, double metersPerUnit)
        {
            anchorX = worldX;
            anchorZ = worldZ;
            MetersPerUnit = metersPerUnit;
            Area = new Rect2(
                ReadConstant("MAP_ORIGIN_X"), ReadConstant("MAP_ORIGIN_Z"),
                ReadConstant("MAP_SIZE_X"), ReadConstant("MAP_SIZE_Z"));
        }

        public double MetersPerUnit { get; }

        public Rect2 Area { get; }

        public float ToFieldX(double worldX)
        {
            return (float)(Area.GetCenter().X + (worldX - anchorX) * MetersPerUnit);
        }

        public float ToFieldZ(double worldZ)
        {
            return (float)(Area.GetCenter().Y + (worldZ - anchorZ) * MetersPerUnit);
        }

        public double ToWorldX(float x)
        {
            return anchorX + (x - Area.GetCenter().X) / MetersPerUnit;
        }

        public double ToWorldZ(float z)
        {
            return anchorZ + (z - Area.GetCenter().Y) / MetersPerUnit;
        }

        private static float ReadConstant(string name)
        {
            return ClassDB.ClassGetIntegerConstant(CrowdClass, name);
        }
    }
}
