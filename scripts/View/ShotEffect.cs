using Godot;

namespace RTSWorld.View
{
    // 한 발의 화면 효과.
    public struct ShotEffect
    {
        public Vector3 Start;
        public Vector3 End;
        public bool IsHit;
        public float Age;
        public float TravelTime;
        public int FlashFrame;
        public float Spin;
    }
}
