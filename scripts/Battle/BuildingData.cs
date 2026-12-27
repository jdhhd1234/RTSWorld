using Godot;

namespace RTSWorld.Battle
{
    // 전장의 부술 수 있는 건물 한 채.
    public struct BuildingData
    {
        // 전장 좌표(미터)
        public float X;
        public float Z;
        public float Heading;
        public Vector3 Scale;
        public int Model;

        // 지도에서 이 건물을 가리키는 값
        public Vector3I Key; // 타일 x, 타일 y, 타일 안의 번호

        public Aabb Bounds;  // 배율을 적용한 모델의 크기
        public int Obstacle; // CrowdSystem의 장애물 번호
        public int Ruin;     // Ruins의 번호. 멀쩡하면 -1
    }
}
