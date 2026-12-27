namespace RTSWorld.World
{
    // 집단군 하나가 맡는 전선. 정면 중앙의 경위도와 바라보는 방향으로 정한다.
    public struct FrontLine
    {
        public double Longitude;
        public double Latitude;
        public double Heading; // 라디안. 0이면 남쪽을 본다
        public int Number;
        public bool IsHostile;
    }
}
