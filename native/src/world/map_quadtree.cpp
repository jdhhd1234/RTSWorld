#include "map_quadtree.hpp"

#include <algorithm>

constexpr double SPLIT_PIXELS = 720.0; // 타일 한 변이 화면에서 이보다 크면 넷으로 나눈다
constexpr double CULL_MARGIN = 60.0;   // 화면 밖 높은 건물의 윗부분까지 그린다

void MapQuadtree::select(const GroundView& view, const std::unordered_map<std::uint64_t, TileRecord>& tiles)
{
    drawn.clear();
    wanted.clear();
    visited.clear();
    visit(TileId{}, view, tiles);
    // 거친 타일을 먼저 읽어야 화면에 빈 곳이 빨리 사라진다.
    std::stable_sort(wanted.begin(), wanted.end(), [](const TileId& a, const TileId& b)
    {
        return a.zoom < b.zoom;
    });
}

const std::vector<TileId>& MapQuadtree::getDrawn() const
{
    return drawn;
}

const std::vector<TileId>& MapQuadtree::getWanted() const
{
    return wanted;
}

const std::vector<std::uint64_t>& MapQuadtree::getVisited() const
{
    return visited;
}

void MapQuadtree::visit(const TileId& tile, const GroundView& view, const std::unordered_map<std::uint64_t, TileRecord>& tiles)
{
    const auto found = tiles.find(projection.tileKey(tile));
    if (found == tiles.end() || found->second.state == TileState::Waiting)
    {
        wanted.push_back(tile);
        return;
    }
    visited.push_back(found->first);
    if (found->second.state == TileState::Missing)
    {
        return;
    }
    if (tile.zoom >= MAX_TILE_ZOOM || !needsDetail(tile, view))
    {
        drawn.push_back(tile);
        return;
    }

    // 자식이 하나라도 준비되지 않았으면 부모를 밑에 깔아 빈 곳을 막는다.
    bool covered = true;
    for (int i = 0; i < 4; ++i)
    {
        TileId child;
        child.zoom = tile.zoom + 1;
        child.x = tile.x * 2 + i % 2;
        child.y = tile.y * 2 + i / 2;
        if (!view.isVisible(projection.tileRect(child), CULL_MARGIN))
        {
            continue;
        }
        const auto record = tiles.find(projection.tileKey(child));
        if (record == tiles.end() || record->second.state != TileState::Ready)
        {
            covered = false;
        }
        visit(child, view, tiles);
    }
    if (!covered)
    {
        drawn.push_back(tile);
    }
}

bool MapQuadtree::needsDetail(const TileId& tile, const GroundView& view) const
{
    const WorldRect rect = projection.tileRect(tile);
    const double meters = (rect.maxX - rect.minX) * view.getState().metersPerUnit;
    return meters * view.pixelsPerMeter(view.distanceTo(rect)) > SPLIT_PIXELS;
}
