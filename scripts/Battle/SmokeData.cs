namespace RTSWorld.Battle
{
    // 던진 연막탄 하나. 좌표는 전장 좌표(미터)다.
    public struct SmokeData
    {
        public float FromX;
        public float FromZ;
        public float X;
        public float Z;
        public float FlightLeft; // 0보다 크면 아직 날아가는 중이다
        public float TimeLeft;   // 떨어진 뒤 연막이 남은 시간
    }
}
