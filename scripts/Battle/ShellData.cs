namespace RTSWorld.Battle
{
    // 날아가는 포탄. 도착하면 폭발한다. 좌표는 전장 좌표(미터)다.
    public struct ShellData
    {
        public float FromX;
        public float FromZ;
        public float X;
        public float Z;
        public float Radius;
        public float Damage;
        public float TimeLeft;
    }
}
