namespace RTSWorld.Battle
{
    // 전장에 서 있는 아군 차량 한 대.
    public struct VehicleData
    {
        public int Team;
        public int Slot;
        public VehicleKind Kind;
        public bool IsAlive;

        // 전장 좌표(미터)
        public float X;
        public float Z;
        public float Heading;
        public float Health;
        public float Reload; // 다음 사격까지 남은 초
    }
}
