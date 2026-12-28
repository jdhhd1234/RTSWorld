namespace RTSWorld.View
{
    // 플립북 한 장의 파일과 격자.
    public struct VfxSheetData
    {
        public string File;
        public int Columns;
        public int Rows;
        public float Aspect;  // 한 장면의 가로 / 세로
        public bool HasAlpha; // 없으면 검은 바탕의 불이다
        public bool IsRooted; // 아래쪽이 제자리에 붙는 불길이나 연기 기둥
    }
}
