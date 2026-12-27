namespace RTSWorld.World
{
    public enum DetailLevel
    {
        Strategic, // LOD0: 집단군, 군단
        Regional,  // LOD1: 사단, 여단
        Local,     // LOD2: 대대
        Tactical,  // LOD3: 중대, 소대, 분대, 조 (3D)
    }
}
