namespace RTSWorld.View
{
    // tools/bake_nature.py가 만든 파일 하나의 쓰임새.
    public struct NatureModel
    {
        public NatureGroup Group;
        public string File;
        public string[] Variants;
        public float Scale;
        public float Brightness; // 그림판에는 하늘 그늘이 구워져 있어 밝혀 준다
        public int Capacity; // 변형 하나가 화면에 나올 수 있는 최대 수
    }
}
