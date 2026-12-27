#pragma once

#include "geo_projection.hpp"
#include "ground_view.hpp"

#include <unordered_map>
#include <vector>

// 지도 쿼드트리를 위에서부터 내려가며 화면에 그릴 타일과 읽어야 할 타일을 고른다.
class MapQuadtree
{
public:
    void select(const GroundView& view, const std::unordered_map<std::uint64_t, TileRecord>& tiles);
    const std::vector<TileId>& getDrawn() const;
    const std::vector<TileId>& getWanted() const;
    const std::vector<std::uint64_t>& getVisited() const;

private:
    void visit(const TileId& tile, const GroundView& view, const std::unordered_map<std::uint64_t, TileRecord>& tiles);
    bool needsDetail(const TileId& tile, const GroundView& view) const;

    GeoProjection projection;
    std::vector<TileId> drawn;
    std::vector<TileId> wanted;
    std::vector<std::uint64_t> visited;
};
