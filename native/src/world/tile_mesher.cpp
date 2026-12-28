#include "tile_mesher.hpp"

#include "../../third_party/earcut.hpp"

#include <algorithm>
#include <array>
#include <cmath>

constexpr float TREE_SPACING = 12.0f;     // 미터
constexpr float SPARSE_TREE_SPACING = 13.5f; // 위성 식생 자료의 숲. 타일 전체가 숲이어도 MAX_TREES를 넘지 않는다
constexpr std::size_t MAX_TREES = 32000;  // 타일 하나의 상한
constexpr float CASING_PIXELS = 0.8f;
constexpr float CASING_METERS = 1.2f;
constexpr float MAX_MITER = 2.0f;
constexpr int MIN_CLEARING_ZOOM = 12;
constexpr int CLEARING_CORNERS = 28;
constexpr float CROP_MARGIN = 0.01f;

TileContent TileMesher::build(const TileId& tile, const godot::PackedByteArray& data, const std::vector<MapFeature>& cover, const std::vector<ClearZone>& zones) const
{
    TileContent content;
    if (data.is_empty())
    {
        return content;
    }
    content.found = true;
    std::vector<MapFeature> features = reader.read(data.ptr(), static_cast<std::size_t>(data.size()));
    if (tile.zoom > LANDCOVER_ZOOM)
    {
        for (const MapFeature& feature : cover)
        {
            features.push_back(cropToTile(feature, tile));
        }
    }
    const WorldRect rect = projection.tileRect(tile);
    const double tileMeters = (rect.maxX - rect.minX) * projection.metersPerUnit((rect.minZ + rect.maxZ) * 0.5);

    // 순서별로 모았다가 이어 붙이면 한 메시 안에서 아래 층부터 그려진다.
    std::map<int, MeshBuffers> layers;
    const bool hasTrees = tile.zoom == MAX_TILE_ZOOM;
    std::vector<ClearZone> nearZones;
    if (tile.zoom >= MIN_CLEARING_ZOOM)
    {
        nearZones = findZones(zones, rect, tileMeters);
    }
    content.blocked.assign(BLOCK_CELLS * BLOCK_CELLS, 0);
    std::vector<std::uint8_t>& blocked = content.blocked;
    for (const MapFeature& feature : features)
    {
        if (feature.layer == MapLayer::Places)
        {
            addPlace(content.places, feature, rect);
        }
        else if (feature.layer == MapLayer::Buildings)
        {
            if (tile.zoom < MAX_TILE_ZOOM || feature.geometry != GeometryKind::Polygon)
            {
                continue;
            }
            addBuildings(content, feature, tileMeters, nearZones);
        }
        else if (feature.geometry == GeometryKind::Polygon)
        {
            const AreaStyle area = style.areaStyle(feature);
            if (!area.visible)
            {
                continue;
            }
            for (const std::vector<std::vector<TilePoint>>& polygon : splitPolygons(feature))
            {
                addArea(layers[area.order * 2], polygon, 0.0f, area.color);
                if (hasTrees && area.wooded)
                {
                    float spacing = TREE_SPACING;
                    if (feature.layer == MapLayer::Landcover)
                    {
                        spacing = SPARSE_TREE_SPACING;
                    }
                    addTrees(content.trees, polygon, spacing / static_cast<float>(tileMeters));
                }
                else if (hasTrees && style.isOpenLand(feature))
                {
                    std::uint8_t mask = BLOCK_TREES;
                    if (feature.layer == MapLayer::Water || feature.kind == "runway" || feature.kind == "taxiway")
                    {
                        mask = BLOCK_ALL;
                    }
                    blockArea(blocked, polygon, mask);
                }
                if (hasTrees && feature.layer == MapLayer::Water)
                {
                    content.water.push_back(polygon);
                }
            }
        }
        else if (feature.geometry == GeometryKind::Line)
        {
            const LineStyle line = style.lineStyle(feature, tile.zoom);
            if (!line.visible)
            {
                continue;
            }
            const float halfWidth = line.meters * 0.5f / static_cast<float>(tileMeters);
            for (const std::vector<TilePoint>& part : feature.parts)
            {
                if (hasTrees && line.meters > 0.0f)
                {
                    blockLine(blocked, part, BLOCK_ALL);
                    if (feature.layer == MapLayer::Roads)
                    {
                        TileRoad road;
                        road.points = part;
                        road.width = line.meters;
                        content.roads.push_back(road);
                    }
                }
                if (line.cased)
                {
                    const float casingWidth = halfWidth + CASING_METERS / static_cast<float>(tileMeters);
                    addLine(layers[line.order * 2], part, line.pixels * 0.5f + CASING_PIXELS, casingWidth, line.color.darkened(0.45f));
                }
                addLine(layers[line.order * 2 + 1], part, line.pixels * 0.5f, halfWidth, line.color);
            }
        }
    }

    for (const ClearZone& zone : nearZones)
    {
        const std::vector<TilePoint> outline = outlineZone(zone);
        addArea(layers[style.clearingOrder(zone.radius * tileMeters) * 2 + 1], {outline}, 0.0f, style.clearingColor());
        blockArea(blocked, {outline}, BLOCK_ALL);
    }
    removeBlockedTrees(content.trees, blocked);
    if (hasTrees)
    {
        nature.plan(content, tile, tileMeters);
    }
    else
    {
        blocked.clear();
    }

    addBackground(content.ground);
    for (const auto& layer : layers)
    {
        append(content.ground, layer.second);
    }
    return content;
}

void TileMesher::addBuildings(TileContent& content, const MapFeature& feature, double tileMeters, const std::vector<ClearZone>& zones) const
{
    for (const std::vector<std::vector<TilePoint>>& polygon : splitPolygons(feature))
    {
        TilePoint center;
        for (const TilePoint& point : polygon[0])
        {
            center.x += point.x / static_cast<float>(polygon[0].size());
            center.z += point.z / static_cast<float>(polygon[0].size());
        }
        if (isCleared(center, zones))
        {
            continue;
        }
        blockArea(content.blocked, polygon, BLOCK_ALL);
        // 타일 경계의 건물은 두 타일에 모두 들어 있으므로 한쪽만 그린다.
        if (!isInside(center))
        {
            continue;
        }
        const double area = std::abs(ringArea(polygon[0])) * tileMeters * tileMeters;
        const float height = style.buildingHeight(feature.height, area);
        const std::size_t firstVertex = content.buildings.vertices.size();
        addBuilding(content.buildings, polygon, height / static_cast<float>(tileMeters), style.buildingColor(center.x, center.z));

        BuildingSpot spot;
        if (polygon.size() == 1 && fitter.fit(polygon[0], area, tileMeters, height, feature.height > 0.0f, spot))
        {
            content.buildingSpots.push_back(spot);
            // 셰이더가 모델과 같은 거리에서 이 상자를 숨기도록 표시와 중심을 넣는다.
            for (std::size_t i = firstVertex; i < content.buildings.vertices.size(); ++i)
            {
                content.buildings.widths[i] = godot::Vector2(1.0f, 0.0f);
                content.buildings.directions[i] = godot::Vector2(spot.center.x, spot.center.z);
            }
            continue;
        }
        for (const std::vector<TilePoint>& ring : polygon)
        {
            for (std::size_t i = 0; i < ring.size(); ++i)
            {
                TileWall wall;
                wall.from = ring[i];
                wall.to = ring[(i + 1) % ring.size()];
                wall.height = height;
                content.walls.push_back(wall);
            }
        }
    }
}

std::vector<ClearZone> TileMesher::findZones(const std::vector<ClearZone>& zones, const WorldRect& rect, double tileMeters) const
{
    std::vector<ClearZone> found;
    const double size = rect.maxX - rect.minX;
    for (const ClearZone& zone : zones)
    {
        ClearZone local;
        local.center.x = (zone.center.x - rect.minX) / size;
        local.center.z = (zone.center.z - rect.minZ) / size;
        local.radius = zone.radius / tileMeters;
        const double margin = local.radius * 1.1;
        if (local.center.x > -margin && local.center.x < 1.0 + margin && local.center.z > -margin && local.center.z < 1.0 + margin)
        {
            found.push_back(local);
        }
    }
    return found;
}

bool TileMesher::isCleared(const TilePoint& point, const std::vector<ClearZone>& zones) const
{
    for (const ClearZone& zone : zones)
    {
        if (std::hypot(point.x - zone.center.x, point.z - zone.center.z) < zone.radius)
        {
            return true;
        }
    }
    return false;
}

std::vector<TilePoint> TileMesher::outlineZone(const ClearZone& zone) const
{
    std::vector<TilePoint> ring;
    for (int i = 0; i < CLEARING_CORNERS; ++i)
    {
        const double angle = 6.283185307 * i / CLEARING_CORNERS;
        const double radius = zone.radius * (1.0 + 0.05 * std::sin(angle * 5.0) + 0.04 * std::sin(angle * 9.0 + 1.0));
        TilePoint point;
        point.x = static_cast<float>(zone.center.x + std::cos(angle) * radius);
        point.z = static_cast<float>(zone.center.z + std::sin(angle) * radius);
        ring.push_back(point);
    }
    return ring;
}

std::vector<MapFeature> TileMesher::readLandcover(const godot::PackedByteArray& data) const
{
    std::vector<MapFeature> cover;
    if (data.is_empty())
    {
        return cover;
    }
    for (MapFeature& feature : reader.read(data.ptr(), static_cast<std::size_t>(data.size())))
    {
        if (feature.layer == MapLayer::Landcover)
        {
            cover.push_back(std::move(feature));
        }
    }
    return cover;
}

MapFeature TileMesher::cropToTile(const MapFeature& feature, const TileId& tile) const
{
    MapFeature cropped;
    cropped.layer = feature.layer;
    cropped.geometry = feature.geometry;
    cropped.kind = feature.kind;
    const int span = 1 << (tile.zoom - LANDCOVER_ZOOM);
    const float scale = static_cast<float>(span);
    const float offsetX = static_cast<float>(tile.x % span);
    const float offsetZ = static_cast<float>(tile.y % span);
    for (const std::vector<TilePoint>& part : feature.parts)
    {
        std::vector<TilePoint> ring = part;
        for (TilePoint& point : ring)
        {
            point.x = point.x * scale - offsetX;
            point.z = point.z * scale - offsetZ;
        }
        ring = clipRing(ring, true, -CROP_MARGIN, 1.0f);
        ring = clipRing(ring, true, 1.0f + CROP_MARGIN, -1.0f);
        ring = clipRing(ring, false, -CROP_MARGIN, 1.0f);
        ring = clipRing(ring, false, 1.0f + CROP_MARGIN, -1.0f);
        if (ring.size() >= 3)
        {
            cropped.parts.push_back(ring);
        }
    }
    return cropped;
}

std::vector<TilePoint> TileMesher::clipRing(const std::vector<TilePoint>& ring, bool alongX, float limit, float sign) const
{
    // 직선 하나로 자른다. sign이 1이면 limit보다 큰 쪽을, -1이면 작은 쪽을 남긴다.
    std::vector<TilePoint> result;
    for (std::size_t i = 0; i < ring.size(); ++i)
    {
        const TilePoint& a = ring[i];
        const TilePoint& b = ring[(i + 1) % ring.size()];
        float distanceA = (a.z - limit) * sign;
        float distanceB = (b.z - limit) * sign;
        if (alongX)
        {
            distanceA = (a.x - limit) * sign;
            distanceB = (b.x - limit) * sign;
        }
        if (distanceA >= 0.0f)
        {
            result.push_back(a);
        }
        if ((distanceA >= 0.0f) != (distanceB >= 0.0f))
        {
            const float weight = distanceA / (distanceA - distanceB);
            TilePoint crossing;
            crossing.x = a.x + (b.x - a.x) * weight;
            crossing.z = a.z + (b.z - a.z) * weight;
            result.push_back(crossing);
        }
    }
    return result;
}

double TileMesher::ringArea(const std::vector<TilePoint>& ring) const
{
    double area = 0.0;
    for (std::size_t i = 0; i < ring.size(); ++i)
    {
        const TilePoint& a = ring[i];
        const TilePoint& b = ring[(i + 1) % ring.size()];
        area += static_cast<double>(a.x) * b.z - static_cast<double>(b.x) * a.z;
    }
    return area * 0.5;
}

bool TileMesher::isInside(const TilePoint& point) const
{
    return point.x >= 0.0f && point.x < 1.0f && point.z >= 0.0f && point.z < 1.0f;
}

std::vector<std::vector<std::vector<TilePoint>>> TileMesher::splitPolygons(const MapFeature& feature) const
{
    // MVT 규칙: 넓이가 양수면 바깥 고리, 음수면 바로 앞 고리의 구멍이다.
    std::vector<std::vector<std::vector<TilePoint>>> polygons;
    for (const std::vector<TilePoint>& ring : feature.parts)
    {
        if (ring.size() < 3)
        {
            continue;
        }
        if (ringArea(ring) > 0.0)
        {
            polygons.push_back({ring});
        }
        else if (!polygons.empty())
        {
            polygons.back().push_back(ring);
        }
    }
    return polygons;
}

std::vector<std::uint32_t> TileMesher::triangulate(const std::vector<std::vector<TilePoint>>& polygon) const
{
    std::vector<std::vector<std::array<float, 2>>> rings;
    for (const std::vector<TilePoint>& ring : polygon)
    {
        std::vector<std::array<float, 2>>& points = rings.emplace_back();
        for (const TilePoint& point : ring)
        {
            points.push_back({point.x, point.z});
        }
    }
    return mapbox::earcut<std::uint32_t>(rings);
}

void TileMesher::addVertex(MeshBuffers& mesh, const godot::Vector3& position, const godot::Vector3& normal, const godot::Color& color) const
{
    mesh.vertices.push_back(position);
    mesh.normals.push_back(normal);
    mesh.widths.emplace_back(0.0f, 0.0f);
    mesh.directions.emplace_back(0.0f, 0.0f);
    mesh.colors.push_back(color);
}

void TileMesher::addBackground(MeshBuffers& mesh) const
{
    std::vector<TilePoint> ring(4);
    ring[1].x = 1.0f;
    ring[2].x = 1.0f;
    ring[2].z = 1.0f;
    ring[3].z = 1.0f;
    addArea(mesh, {ring}, 0.0f, style.oceanColor());
}

void TileMesher::addArea(MeshBuffers& mesh, const std::vector<std::vector<TilePoint>>& polygon, float height, const godot::Color& color) const
{
    const std::int32_t base = static_cast<std::int32_t>(mesh.vertices.size());
    for (const std::uint32_t index : triangulate(polygon))
    {
        mesh.indices.push_back(base + static_cast<std::int32_t>(index));
    }
    for (const std::vector<TilePoint>& ring : polygon)
    {
        for (const TilePoint& point : ring)
        {
            addVertex(mesh, godot::Vector3(point.x, height, point.z), godot::Vector3(0.0f, 1.0f, 0.0f), color);
        }
    }
}

void TileMesher::addLine(MeshBuffers& mesh, const std::vector<TilePoint>& line, float halfPixels, float halfWidth, const godot::Color& color) const
{
    std::vector<TilePoint> points;
    for (const TilePoint& point : line)
    {
        if (points.empty() || points.back().x != point.x || points.back().z != point.z)
        {
            points.push_back(point);
        }
    }
    if (points.size() < 2)
    {
        return;
    }

    const std::int32_t base = static_cast<std::int32_t>(mesh.vertices.size());
    const std::size_t last = points.size() - 1;
    for (std::size_t i = 0; i <= last; ++i)
    {
        // 앞뒤 선분의 법선을 평균 내어 꺾인 곳도 굵기가 같게 한다.
        godot::Vector2 before;
        godot::Vector2 after;
        if (i > 0)
        {
            before = godot::Vector2(points[i - 1].z - points[i].z, points[i].x - points[i - 1].x).normalized();
        }
        if (i < last)
        {
            after = godot::Vector2(points[i].z - points[i + 1].z, points[i + 1].x - points[i].x).normalized();
        }
        godot::Vector2 miter = (before + after).normalized();
        const float cosine = std::max(miter.dot(before), miter.dot(after));
        miter *= std::min(1.0f / std::max(cosine, 0.01f), MAX_MITER);

        for (int side = 0; side < 2; ++side)
        {
            const float sign = static_cast<float>(side * 2 - 1);
            addVertex(mesh, godot::Vector3(points[i].x, 0.0f, points[i].z), godot::Vector3(0.0f, 1.0f, 0.0f), color);
            mesh.widths.back() = godot::Vector2(halfPixels, halfWidth);
            mesh.directions.back() = miter * sign;
        }
        if (i < last)
        {
            const std::int32_t first = base + static_cast<std::int32_t>(i) * 2;
            for (const std::int32_t offset : {0, 1, 2, 1, 3, 2})
            {
                mesh.indices.push_back(first + offset);
            }
        }
    }
}

void TileMesher::addBuilding(MeshBuffers& mesh, const std::vector<std::vector<TilePoint>>& polygon, float height, const godot::Color& color) const
{
    addArea(mesh, polygon, height, color.lightened(0.12f));
    for (const std::vector<TilePoint>& ring : polygon)
    {
        for (std::size_t i = 0; i < ring.size(); ++i)
        {
            const TilePoint& a = ring[i];
            const TilePoint& b = ring[(i + 1) % ring.size()];
            const godot::Vector3 normal = godot::Vector3(b.z - a.z, 0.0f, a.x - b.x).normalized();
            const std::int32_t base = static_cast<std::int32_t>(mesh.vertices.size());
            addVertex(mesh, godot::Vector3(a.x, 0.0f, a.z), normal, color);
            addVertex(mesh, godot::Vector3(b.x, 0.0f, b.z), normal, color);
            addVertex(mesh, godot::Vector3(a.x, height, a.z), normal, color);
            addVertex(mesh, godot::Vector3(b.x, height, b.z), normal, color);
            for (const std::int32_t offset : {0, 1, 2, 1, 3, 2})
            {
                mesh.indices.push_back(base + offset);
            }
        }
    }
}

std::vector<GridCell> TileMesher::scanPolygon(const std::vector<std::vector<TilePoint>>& polygon, float spacing) const
{
    std::vector<GridCell> cells;
    float minZ = 1.0f;
    float maxZ = 0.0f;
    for (const TilePoint& point : polygon[0])
    {
        minZ = std::min(minZ, point.z);
        maxZ = std::max(maxZ, point.z);
    }
    // 가로줄마다 경계와 만나는 x를 구해 그 사이의 칸만 고른다.
    std::vector<float> crossings;
    const int firstRow = static_cast<int>(std::ceil(std::max(minZ, 0.0f) / spacing));
    const int lastRow = static_cast<int>(std::floor(std::min(maxZ, 0.9999f) / spacing));
    for (int row = firstRow; row <= lastRow; ++row)
    {
        const float z = static_cast<float>(row) * spacing;
        crossings.clear();
        for (const std::vector<TilePoint>& ring : polygon)
        {
            for (std::size_t i = 0; i < ring.size(); ++i)
            {
                const TilePoint& a = ring[i];
                const TilePoint& b = ring[(i + 1) % ring.size()];
                if ((a.z <= z) != (b.z <= z))
                {
                    crossings.push_back(a.x + (z - a.z) / (b.z - a.z) * (b.x - a.x));
                }
            }
        }
        std::sort(crossings.begin(), crossings.end());
        for (std::size_t i = 0; i + 1 < crossings.size(); i += 2)
        {
            GridCell cell;
            cell.row = row;
            const int lastColumn = static_cast<int>(std::floor(std::min(crossings[i + 1], 0.9999f) / spacing));
            for (cell.column = static_cast<int>(std::ceil(std::max(crossings[i], 0.0f) / spacing)); cell.column <= lastColumn; ++cell.column)
            {
                cells.push_back(cell);
            }
        }
    }
    return cells;
}

void TileMesher::addTrees(std::vector<TilePoint>& trees, const std::vector<std::vector<TilePoint>>& polygon, float spacing) const
{
    for (const GridCell& cell : scanPolygon(polygon, spacing))
    {
        if (trees.size() >= MAX_TREES)
        {
            return;
        }
        const float angle = static_cast<float>(cell.column * 127 + cell.row * 311);
        TilePoint tree;
        tree.x = (static_cast<float>(cell.column) + 0.4f * std::sin(angle)) * spacing;
        tree.z = (static_cast<float>(cell.row) + 0.4f * std::cos(angle * 1.7f)) * spacing;
        trees.push_back(tree);
    }
}

void TileMesher::blockLine(std::vector<std::uint8_t>& blocked, const std::vector<TilePoint>& line, std::uint8_t mask) const
{
    for (std::size_t i = 0; i + 1 < line.size(); ++i)
    {
        const float dx = line[i + 1].x - line[i].x;
        const float dz = line[i + 1].z - line[i].z;
        const int steps = static_cast<int>(std::ceil(std::max(std::abs(dx), std::abs(dz)) * BLOCK_CELLS)) + 1;
        for (int step = 0; step <= steps; ++step)
        {
            const float weight = static_cast<float>(step) / static_cast<float>(steps);
            const int column = static_cast<int>((line[i].x + dx * weight) * BLOCK_CELLS);
            const int row = static_cast<int>((line[i].z + dz * weight) * BLOCK_CELLS);
            for (int cell = 0; cell < 9; ++cell)
            {
                const int x = column + cell % 3 - 1;
                const int z = row + cell / 3 - 1;
                if (x >= 0 && x < BLOCK_CELLS && z >= 0 && z < BLOCK_CELLS)
                {
                    blocked[z * BLOCK_CELLS + x] |= mask;
                }
            }
        }
    }
}

void TileMesher::blockArea(std::vector<std::uint8_t>& blocked, const std::vector<std::vector<TilePoint>>& polygon, std::uint8_t mask) const
{
    for (const GridCell& cell : scanPolygon(polygon, 1.0f / BLOCK_CELLS))
    {
        blocked[cell.row * BLOCK_CELLS + cell.column] |= mask;
    }
    // 격자보다 작은 건물도 놓치지 않도록 둘레를 함께 막는다.
    blockLine(blocked, polygon[0], mask);
}

void TileMesher::removeBlockedTrees(std::vector<TilePoint>& trees, const std::vector<std::uint8_t>& blocked) const
{
    const auto isBlocked = [this, &blocked](const TilePoint& tree)
    {
        if (!isInside(tree))
        {
            return true;
        }
        return blocked[static_cast<int>(tree.z * BLOCK_CELLS) * BLOCK_CELLS + static_cast<int>(tree.x * BLOCK_CELLS)] != 0;
    };
    trees.erase(std::remove_if(trees.begin(), trees.end(), isBlocked), trees.end());
}

void TileMesher::append(MeshBuffers& target, const MeshBuffers& source) const
{
    const std::int32_t base = static_cast<std::int32_t>(target.vertices.size());
    target.vertices.insert(target.vertices.end(), source.vertices.begin(), source.vertices.end());
    target.normals.insert(target.normals.end(), source.normals.begin(), source.normals.end());
    target.widths.insert(target.widths.end(), source.widths.begin(), source.widths.end());
    target.directions.insert(target.directions.end(), source.directions.begin(), source.directions.end());
    target.colors.insert(target.colors.end(), source.colors.begin(), source.colors.end());
    for (const std::int32_t index : source.indices)
    {
        target.indices.push_back(base + index);
    }
}

void TileMesher::addPlace(std::vector<PlaceLabel>& places, const MapFeature& feature, const WorldRect& rect) const
{
    const bool wanted = feature.kind == "locality" || feature.kind == "region";
    if (!wanted || feature.name.empty() || feature.parts[0].empty() || !isInside(feature.parts[0][0]))
    {
        return;
    }
    PlaceLabel place;
    place.name = godot::String::utf8(feature.name.c_str(), static_cast<int>(feature.name.size()));
    place.position.x = rect.minX + feature.parts[0][0].x * (rect.maxX - rect.minX);
    place.position.z = rect.minZ + feature.parts[0][0].z * (rect.maxZ - rect.minZ);
    place.rank = feature.populationRank;
    if (feature.kind == "region")
    {
        place.rank = 100;
    }
    places.push_back(place);
}
