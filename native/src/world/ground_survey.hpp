#pragma once

#include "../map/map_grid.hpp"
#include "geo_projection.hpp"
#include "tile_loader.hpp"

// 전장 좌표(map_area.hpp, 미터)로 옮긴 장애물. 값의 순서는 WorldMap::surveyGround에 적혀 있다.
struct GroundPlan
{
    std::vector<float> water;
    std::vector<float> walls;
    std::vector<float> buildings;
    std::vector<float> rocks;
};

// 지도 타일에서 전장의 물, 벽, 건물을 읽는다. 다리를 비우는 일은 맵 생성기의 WaterMap이 한다.
class GroundSurvey
{
public:
    // center는 전장 한가운데의 세계 좌표다.
    GroundPlan survey(TileLoader& loader, const WorldPoint& center) const;

private:
    MapPoint toField(const TilePoint& point, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const;
    std::vector<MapPoint> toField(const std::vector<TilePoint>& ring, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const;
    bool isInField(const MapPoint& point) const;
    void addWalls(GroundPlan& plan, const TileContent& content, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const;
    void addBuildings(GroundPlan& plan, const TileContent& content, const TileId& tile, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const;
    void addRocks(GroundPlan& plan, const TileContent& content, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const;
    void paintRoad(MapGrid& grid, const std::vector<MapPoint>& points, float width) const;
    // 섬을 길처럼 칠해 물에서 뺀다.
    void paintIsland(MapGrid& grid, const std::vector<MapPoint>& shore) const;

    GeoProjection projection;
};
