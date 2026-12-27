#pragma once

#include "geo_projection.hpp"
#include "ground_view.hpp"
#include "instance_buffer.hpp"

#include <array>

// 자연물 모델. scripts/View/SceneryView.cs의 NatureModels와 순서가 같아야 한다.
enum class NatureKind : std::uint8_t
{
    TreeNear,
    TreeMiddle,
    TreeFar,
    CedarElm,
    LiveOak,
    Grass,
    RockA,
    RockB,
    RockC,
    Shrub
};
constexpr int NATURE_KIND_COUNT = 10;

// 나무는 지도의 숲에, 풀과 바위와 덤불은 빈 땅에 뿌린다. 자리는 좌표로 정해져 항상 같다.
class NatureDrawer
{
public:
    void setTarget(int kind, const godot::RID& multimesh, int capacity);
    void begin();
    void addTile(const TileRecord& record, const GroundView& view, double treeDistance);
    void finish();
    int getTreeCount() const;
    int getCount() const;

private:
    void addTrees(const TileRecord& record, const WorldRect& rect, const GroundView& view, double maxDistance);
    void addScatter(const TileRecord& record, const WorldRect& rect, const GroundView& view, int cells, float minPixels, bool isGrass);
    void placeGrass(const TileId& tile, const GridCell& cell, float fade, InstancePose& pose);
    void placeStone(const TileId& tile, const GridCell& cell, float fade, InstancePose& pose);
    void add(NatureKind kind, const InstancePose& pose);
    // 0~1의 고정된 난수
    float hash(int x, int z, int salt) const;

    GeoProjection projection;
    std::array<InstanceBuffer, NATURE_KIND_COUNT> buffers;
};
