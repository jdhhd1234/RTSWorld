namespace RTSWorld.View
{
    // 한자리에서 같은 연기를 계속 내는 것. 불타는 차량, 연막탄, 식지 않은 잔해에 쓴다.
    public struct VfxEmitter
    {
        public VfxPuff Puff;
        public float Interval;
        public float Wait;
        public float TimeLeft;
        public float Jitter; // 이 반지름 안의 아무 곳에서나 나온다
    }
}
