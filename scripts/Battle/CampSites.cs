using RTSWorld.World;

namespace RTSWorld.Battle
{
    // 소품이 놓인 자리의 목록. 전장을 만들 때마다 다시 읽는다.
    public struct CampSites
    {
        public CampLayout[] Templates;
        public double[] Positions; // 자리마다 x, z(세계 좌표)
        public int[] Layouts;
        public float[] Headings;
    }
}
