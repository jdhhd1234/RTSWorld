using Godot;

namespace RTSWorld.View
{
    // 화면에 떠 있는 플립북 하나.
    public struct VfxPuff
    {
        public VfxSheet Sheet;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Drag;       // 초당 속도가 주는 비율
        public float Age;        // 0보다 작으면 그만큼 뒤에 나타난다
        public float Life;
        public float StartSize;  // 그림의 높이(미터)
        public float EndSize;
        public float FrameRate;  // 0이면 사는 동안 처음부터 끝까지 한 번 튼다
        public float FirstFrame;
        public float Spin;       // 0~1. 도는 그림의 각도, 선 그림의 좌우
        public float Heat;       // 불꽃을 더 밝히는 정도
        public float FadeIn;     // 초
        public float FadeOut;
        public Color Color;      // 알파는 불투명도
    }
}
