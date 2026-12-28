#pragma once

#include "geo_projection.hpp"
#include "ground_view.hpp"
#include "instance_buffer.hpp"
#include "nature_planner.hpp"

#include <array>

// 놓이는 곳이 같은 자연물의 묶음. scripts/View/NatureGroup.cs와 순서가 같아야 한다.
enum class NatureGroup : std::uint8_t
{
    Conifer,
    Broadleaf,
    Sapling,
    Shrub,
    Fern,
    Grass,
    Moss,
    Stone,
    Boulder,
    Log,
    Root,
    Litter,
    Outcrop
};
constexpr int NATURE_GROUP_COUNT = 13;

// 모델 하나. lods는 자세한 것부터이고 화면에서 nearPixels보다 작아지면 다음 것을 쓴다.
// hasBoard면 마지막 것은 그림판이고 FULL_DETAIL보다 먼 곳에만 쓴다.
struct NatureModel
{
    std::vector<InstanceBuffer> lods;
    float size = 1.0f; // 미터
    float scale = 1.0f;
    float nearPixels = 0.0f;
    bool hasBoard = false;
};

// 나무는 지도의 숲과 들판의 무리에, 나머지는 숲 바닥과 빈 땅에 뿌린다. 자리는 좌표로 정해져 항상 같다.
class NatureDrawer
{
public:
    void addModel(int group, const NatureModel& model);
    void begin();
    void addTile(const TileRecord& record, const GroundView& view, double treeDistance);
    void finish();
    int getTreeCount() const;
    int getCount() const;

private:
    void addTrees(const TileRecord& record, const WorldRect& rect, const GroundView& view, double maxDistance);
    void addRocks(const TileRecord& record, const WorldRect& rect, const GroundView& view);
    void addScatter(const TileRecord& record, const WorldRect& rect, const GroundView& view, int cells, float minPixels, bool isCover);
    // 칸에 놓을 묶음을 고른다. 비워 둘 칸이면 false
    bool chooseCover(const GridCell& cell, bool isWoods, NatureGroup& group) const;
    bool chooseObject(const GridCell& cell, std::uint8_t mask, NatureGroup& group) const;
    // choice(0~1)로 묶음 안의 모델을 고르고 거리에 맞는 메시에 넣는다.
    void add(NatureGroup group, float choice, double pixelsPerMeter, InstancePose pose);
    void addTo(NatureModel& model, double pixelsPerMeter, InstancePose& pose);
    int countIn(int group) const;

    GeoProjection projection;
    NaturePlanner planner;
    std::array<std::vector<NatureModel>, NATURE_GROUP_COUNT> groups;
};
