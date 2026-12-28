#include "ground_survey.hpp"

#include "../map/water_map.hpp"
#include "../map_area.hpp"

#include <algorithm>
#include <cmath>

constexpr double FIELD_CENTER_X = MAP_ORIGIN_X + MAP_SIZE_X * 0.5;
constexpr double FIELD_CENTER_Z = MAP_ORIGIN_Z + MAP_SIZE_Z * 0.5;

GroundPlan GroundSurvey::survey(TileLoader& loader, const WorldPoint& center) const
{
    GroundPlan plan;
    const double metersPerUnit = projection.metersPerUnit(center.z);
    const double halfX = MAP_SIZE_X * 0.5 / metersPerUnit;
    const double halfZ = MAP_SIZE_Z * 0.5 / metersPerUnit;
    TileId origin;
    origin.zoom = MAX_TILE_ZOOM;
    const WorldRect first = projection.tileRect(origin);
    const double size = projection.tileSize(MAX_TILE_ZOOM);
    const int minX = static_cast<int>(std::floor((center.x - halfX - first.minX) / size));
    const int maxX = static_cast<int>(std::floor((center.x + halfX - first.minX) / size));
    const int minY = static_cast<int>(std::floor((center.z - halfZ - first.minZ) / size));
    const int maxY = static_cast<int>(std::floor((center.z + halfZ - first.minZ) / size));

    MapGrid grid;
    std::vector<std::vector<MapPoint>> water;
    for (int y = minY; y <= maxY; ++y)
    {
        for (int x = minX; x <= maxX; ++x)
        {
            TileId tile;
            tile.zoom = MAX_TILE_ZOOM;
            tile.x = x;
            tile.y = y;
            const TileContent content = loader.readTile(tile);
            const WorldRect rect = projection.tileRect(tile);
            addWalls(plan, content, rect, center, metersPerUnit);
            addBuildings(plan, content, tile, rect, center, metersPerUnit);
            addRocks(plan, content, rect, center, metersPerUnit);
            for (const TileRoad& road : content.roads)
            {
                paintRoad(grid, toField(road.points, rect, center, metersPerUnit), road.width);
            }
            for (const std::vector<std::vector<TilePoint>>& polygon : content.water)
            {
                water.push_back(toField(polygon[0], rect, center, metersPerUnit));
                for (std::size_t hole = 1; hole < polygon.size(); ++hole)
                {
                    paintIsland(grid, toField(polygon[hole], rect, center, metersPerUnit));
                }
            }
        }
    }
    plan.water = WaterMap().findBoxes(grid, water);
    return plan;
}

MapPoint GroundSurvey::toField(const TilePoint& point, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const
{
    MapPoint field;
    const double x = rect.minX + point.x * (rect.maxX - rect.minX);
    const double z = rect.minZ + point.z * (rect.maxZ - rect.minZ);
    field.x = static_cast<float>(FIELD_CENTER_X + (x - center.x) * metersPerUnit);
    field.z = static_cast<float>(FIELD_CENTER_Z + (z - center.z) * metersPerUnit);
    return field;
}

std::vector<MapPoint> GroundSurvey::toField(const std::vector<TilePoint>& ring, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const
{
    std::vector<MapPoint> points;
    for (const TilePoint& point : ring)
    {
        points.push_back(toField(point, rect, center, metersPerUnit));
    }
    return points;
}

bool GroundSurvey::isInField(const MapPoint& point) const
{
    return point.x >= MAP_ORIGIN_X && point.x < MAP_ORIGIN_X + MAP_SIZE_X && point.z >= MAP_ORIGIN_Z && point.z < MAP_ORIGIN_Z + MAP_SIZE_Z;
}

void GroundSurvey::addWalls(GroundPlan& plan, const TileContent& content, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const
{
    for (const TileWall& wall : content.walls)
    {
        const MapPoint from = toField(wall.from, rect, center, metersPerUnit);
        const MapPoint to = toField(wall.to, rect, center, metersPerUnit);
        const float dx = to.x - from.x;
        const float dz = to.z - from.z;
        const MapPoint middle{ (from.x + to.x) * 0.5f, (from.z + to.z) * 0.5f };
        if (isInField(middle))
        {
            plan.walls.insert(plan.walls.end(), { middle.x, middle.z, std::hypot(dx, dz), std::atan2(-dz, dx), wall.height });
        }
    }
}

void GroundSurvey::addBuildings(GroundPlan& plan, const TileContent& content, const TileId& tile, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const
{
    for (std::size_t i = 0; i < content.buildingSpots.size(); ++i)
    {
        const BuildingSpot& spot = content.buildingSpots[i];
        const MapPoint at = toField(spot.center, rect, center, metersPerUnit);
        if (isInField(at))
        {
            plan.buildings.insert(plan.buildings.end(),
                { at.x, at.z, spot.heading, spot.scaleX, spot.scaleY, spot.scaleZ, static_cast<float>(spot.model),
                    static_cast<float>(tile.x), static_cast<float>(tile.y), static_cast<float>(i) });
        }
    }
}

void GroundSurvey::addRocks(GroundPlan& plan, const TileContent& content, const WorldRect& rect, const WorldPoint& center, double metersPerUnit) const
{
    for (const RockSpot& rock : content.rocks)
    {
        const MapPoint at = toField(rock.center, rect, center, metersPerUnit);
        if (isInField(at))
        {
            plan.rocks.insert(plan.rocks.end(), { at.x, at.z, rock.heading, rock.scale, static_cast<float>(rock.kind) });
        }
    }
}

void GroundSurvey::paintRoad(MapGrid& grid, const std::vector<MapPoint>& points, float width) const
{
    for (std::size_t i = 0; i + 1 < points.size(); ++i)
    {
        const float dx = points[i + 1].x - points[i].x;
        const float dz = points[i + 1].z - points[i].z;
        MapBox box;
        box.center = MapPoint{ (points[i].x + points[i + 1].x) * 0.5f, (points[i].z + points[i + 1].z) * 0.5f };
        box.halfX = width * 0.5f;
        box.halfZ = std::hypot(dx, dz) * 0.5f;
        box.yaw = std::atan2(dx, dz);
        grid.paintBox(box, TAKEN_ROAD);
    }
}

void GroundSurvey::paintIsland(MapGrid& grid, const std::vector<MapPoint>& shore) const
{
    // 가로줄마다 물가와 만나는 x를 구해 그 사이를 칠한다.
    std::vector<float> crossings;
    for (int row = MAP_ORIGIN_Z; row < MAP_ORIGIN_Z + MAP_SIZE_Z; ++row)
    {
        const float z = static_cast<float>(row) + 0.5f;
        crossings.clear();
        for (std::size_t i = 0; i < shore.size(); ++i)
        {
            const MapPoint& a = shore[i];
            const MapPoint& b = shore[(i + 1) % shore.size()];
            if ((a.z <= z) != (b.z <= z))
            {
                crossings.push_back(a.x + (z - a.z) / (b.z - a.z) * (b.x - a.x));
            }
        }
        std::sort(crossings.begin(), crossings.end());
        for (std::size_t i = 0; i + 1 < crossings.size(); i += 2)
        {
            MapRect strip;
            strip.x0 = std::max(crossings[i], static_cast<float>(MAP_ORIGIN_X));
            strip.x1 = std::min(crossings[i + 1], static_cast<float>(MAP_ORIGIN_X + MAP_SIZE_X));
            strip.z0 = static_cast<float>(row);
            strip.z1 = z;
            if (strip.x1 > strip.x0)
            {
                grid.paintRect(strip, TAKEN_ROAD);
            }
        }
    }
}
