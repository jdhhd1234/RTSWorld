using System.Collections.Generic;
using Godot;

namespace RTSWorld.Battle
{
    // 한 번이라도 맞은 건물. 전장을 옮겨도 남으므로 세계 좌표로 기억한다.
    public struct RuinData
    {
        public double WorldX;
        public double WorldZ;
        public float Heading;
        public Aabb Bounds;
        public int Model;     // RuinSystem의 모델 번호
        public int MeshIndex; // SceneryView의 건물 모델 번호. 재질을 가져온다
        public Vector3I Key;
        public List<int> Obstacles; // 지금 전장에 등록한 장애물
    }
}
