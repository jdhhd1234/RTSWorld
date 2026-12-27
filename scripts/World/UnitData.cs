namespace RTSWorld.World
{
    public struct UnitData
    {
        public int Number; // 상위 부대 안에서의 번호
        public Echelon Echelon;
        public Branch Branch;
        public bool IsHostile;
        public bool IsDestroyed; // 전멸했다

        // 세계 좌표(Web Mercator 미터)
        public double X;
        public double Z;
        public float Heading; // 라디안. 0이면 남쪽을 본다
    }
}
