#include "nature_drawer.hpp"

#include <algorithm>
#include <cmath>

constexpr float TREE_FADE_START = 0.75f; // 이 비율부터 나무를 줄여 갑자기 사라지지 않게 한다
constexpr double TREE_HEIGHT = 9.5;
constexpr double NEAR_TREE_PIXELS = 110.0;
constexpr double MIDDLE_TREE_PIXELS = 26.0;
constexpr float ISLAND_TREE_SCALE = 1.9f;
constexpr int GRASS_CELLS = 1024;        // 타일 한 변을 나눈 수. 한 칸이 2미터쯤 된다
constexpr int STONE_CELLS = 160;         // 한 칸이 13미터쯤 된다
constexpr float GRASS_MIN_PIXELS = 11.0f; // 1미터가 이보다 작게 보이면 그리지 않는다
constexpr float STONE_MIN_PIXELS = 2.4f;
constexpr int GRASS_PATCH = 6;           // 풀밭의 짙고 옅은 얼룩 크기(칸)
constexpr float STONE_CHANCE = 0.09f;
constexpr float SHRUB_CHANCE = 0.14f;
constexpr float TURN = 6.2831853f;

void NatureDrawer::setTarget(int kind, const godot::RID& multimesh, int capacity)
{
    buffers[kind].setTarget(multimesh, capacity);
}

void NatureDrawer::begin()
{
    for (InstanceBuffer& buffer : buffers)
    {
        buffer.clear();
    }
}

void NatureDrawer::addTile(const TileRecord& record, const GroundView& view, double treeDistance)
{
    const WorldRect rect = projection.tileRect(record.id);
    if (!record.trees.empty() && view.distanceTo(rect) < treeDistance)
    {
        addTrees(record, rect, view, treeDistance);
    }
    if (!record.blocked.empty())
    {
        addScatter(record, rect, view, GRASS_CELLS, GRASS_MIN_PIXELS, true);
        addScatter(record, rect, view, STONE_CELLS, STONE_MIN_PIXELS, false);
    }
}

void NatureDrawer::finish()
{
    for (InstanceBuffer& buffer : buffers)
    {
        buffer.upload();
    }
}

int NatureDrawer::getTreeCount() const
{
    int count = 0;
    for (int kind = 0; kind < static_cast<int>(NatureKind::Grass); ++kind)
    {
        count += buffers[kind].getCount();
    }
    return count;
}

int NatureDrawer::getCount() const
{
    int count = 0;
    for (const InstanceBuffer& buffer : buffers)
    {
        count += buffer.getCount();
    }
    return count;
}

void NatureDrawer::add(NatureKind kind, const InstancePose& pose)
{
    buffers[static_cast<int>(kind)].add(pose);
}

float NatureDrawer::hash(int x, int z, int salt) const
{
    std::uint32_t value = static_cast<std::uint32_t>(x) * 374761393u + static_cast<std::uint32_t>(z) * 668265263u + static_cast<std::uint32_t>(salt) * 2246822519u;
    value = (value ^ (value >> 13)) * 1274126177u;
    value ^= value >> 16;
    return static_cast<float>(value & 0xffffu) / 65536.0f;
}

void NatureDrawer::addTrees(const TileRecord& record, const WorldRect& rect, const GroundView& view, double maxDistance)
{
    const ViewState& state = view.getState();
    const double size = rect.maxX - rect.minX;
    for (std::size_t i = 0; i < record.trees.size(); ++i)
    {
        WorldPoint point;
        point.x = rect.minX + record.trees[i].x * size;
        point.z = rect.minZ + record.trees[i].z * size;
        const WorldRect place = view.rectAt(point);
        const double distance = view.distanceTo(place);
        if (distance > maxDistance || !view.isVisible(place, 15.0))
        {
            continue;
        }
        const int seed = static_cast<int>(i);
        const float random = hash(seed, record.id.x, record.id.y);
        const float fade = static_cast<float>(1.0 - distance / maxDistance) / (1.0f - TREE_FADE_START);
        InstancePose pose;
        pose.x = static_cast<float>((point.x - state.focus.x) * state.metersPerUnit);
        pose.z = static_cast<float>((point.z - state.focus.z) * state.metersPerUnit);
        pose.heading = random * TURN;
        pose.scale = (0.8f + 0.5f * random) * std::min(fade, 1.0f);
        const float choice = hash(seed, record.id.y, 5);
        if (choice < 0.12f)
        {
            add(NatureKind::CedarElm, pose);
            continue;
        }
        if (choice < 0.24f)
        {
            add(NatureKind::LiveOak, pose);
            continue;
        }
        pose.scale *= ISLAND_TREE_SCALE;
        const double pixels = view.pixelsPerMeter(distance) * TREE_HEIGHT;
        NatureKind kind = NatureKind::TreeFar;
        if (pixels > MIDDLE_TREE_PIXELS)
        {
            kind = NatureKind::TreeMiddle;
        }
        if (pixels > NEAR_TREE_PIXELS)
        {
            kind = NatureKind::TreeNear;
        }
        add(kind, pose);
    }
}

void NatureDrawer::addScatter(const TileRecord& record, const WorldRect& rect, const GroundView& view, int cells, float minPixels, bool isGrass)
{
    const double maxDistance = view.pixelsPerMeter(1.0) / minPixels;
    if (view.distanceTo(rect) > maxDistance)
    {
        return;
    }
    // 화면에 보이면서 충분히 가까운 칸만 돈다.
    const ViewState& state = view.getState();
    const WorldRect seen = view.visibleBounds();
    const double reach = maxDistance / state.metersPerUnit;
    const double cellSize = (rect.maxX - rect.minX) / cells;
    const int firstColumn = std::max(0, static_cast<int>((std::max(seen.minX, state.focus.x - reach) - rect.minX) / cellSize));
    const int lastColumn = std::min(cells - 1, static_cast<int>((std::min(seen.maxX, state.focus.x + reach) - rect.minX) / cellSize));
    const int firstRow = std::max(0, static_cast<int>((std::max(seen.minZ, state.focus.z - reach) - rect.minZ) / cellSize));
    const int lastRow = std::min(cells - 1, static_cast<int>((std::min(seen.maxZ, state.focus.z + reach) - rect.minZ) / cellSize));
    GridCell cell;
    for (cell.row = firstRow; cell.row <= lastRow; ++cell.row)
    {
        for (cell.column = firstColumn; cell.column <= lastColumn; ++cell.column)
        {
            const int blockRow = cell.row * BLOCK_CELLS / cells;
            const int blockColumn = cell.column * BLOCK_CELLS / cells;
            if ((record.blocked[blockRow * BLOCK_CELLS + blockColumn] & BLOCK_ALL) != 0)
            {
                continue;
            }
            WorldPoint point;
            point.x = rect.minX + (cell.column + hash(cell.column, cell.row, 1)) * cellSize;
            point.z = rect.minZ + (cell.row + hash(cell.column, cell.row, 2)) * cellSize;
            const WorldRect place = view.rectAt(point);
            const double distance = view.distanceTo(place);
            if (distance > maxDistance || !view.isVisible(place, 2.0))
            {
                continue;
            }
            const float fade = std::min(1.0f, static_cast<float>(1.0 - distance / maxDistance) * 5.0f);
            InstancePose pose;
            pose.x = static_cast<float>((point.x - state.focus.x) * state.metersPerUnit);
            pose.z = static_cast<float>((point.z - state.focus.z) * state.metersPerUnit);
            pose.heading = hash(cell.column, cell.row, 3) * TURN;
            if (isGrass)
            {
                placeGrass(record.id, cell, fade, pose);
            }
            else
            {
                placeStone(record.id, cell, fade, pose);
            }
        }
    }
}

void NatureDrawer::placeGrass(const TileId& tile, const GridCell& cell, float fade, InstancePose& pose)
{
    const float density = hash(cell.column / GRASS_PATCH + tile.x, cell.row / GRASS_PATCH + tile.y, 4);
    if (hash(cell.column, cell.row, 5) > density * 0.9f)
    {
        return;
    }
    pose.scale = (0.7f + 0.6f * hash(cell.column, cell.row, 6)) * fade;
    add(NatureKind::Grass, pose);
}

void NatureDrawer::placeStone(const TileId& tile, const GridCell& cell, float fade, InstancePose& pose)
{
    const float choice = hash(cell.column + tile.x, cell.row + tile.y, 7);
    const float random = hash(cell.column, cell.row, 8);
    if (choice < STONE_CHANCE)
    {
        pose.scale = (0.4f + 0.9f * random * random) * fade;
        const int variant = static_cast<int>(choice / STONE_CHANCE * 3.0f);
        add(static_cast<NatureKind>(static_cast<int>(NatureKind::RockA) + variant), pose);
        return;
    }
    if (choice < STONE_CHANCE + SHRUB_CHANCE)
    {
        pose.scale = (0.7f + 0.6f * random) * fade;
        add(NatureKind::Shrub, pose);
    }
}
