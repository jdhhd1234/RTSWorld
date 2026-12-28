namespace RTSWorld.Battle
{
    // 전장에 나온 병사나 괴생명체 하나. 배열의 색인이 CrowdSystem의 무리 번호다.
    public struct FighterData
    {
        public int Team; // UnitData 배열의 색인
        public int Slot; // 조 안에서의 자리
        public FighterKind Kind;
        public bool IsHostile;
        public bool IsAlive;
        public bool IsSelected;

        // 전장 좌표(미터)
        public float X;
        public float Z;
        public float Heading;
        public float Health;

        public bool HasOrder;
        public float GoalX;
        public float GoalZ;

        public float SmokeWait; // 연막탄을 다시 던질 수 있을 때까지(초)
    }
}
