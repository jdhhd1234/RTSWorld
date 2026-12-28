#pragma once

#include "building_fitter.hpp"
#include "geo_projection.hpp"
#include "map_style.hpp"
#include "nature_planner.hpp"
#include "vector_tile_reader.hpp"

#include <godot_cpp/variant/packed_byte_array.hpp>

#include <map>

constexpr int LANDCOVER_ZOOM = 7;

// 지도 타일 하나를 그릴 수 있는 메시, 나무 자리, 지명으로 바꾼다. 상태가 없어 스레드마다 하나씩 쓴다.
class TileMesher
{
public:
    // cover는 LANDCOVER_ZOOM 조상 타일의 식생. 식생 자료는 그 단계까지만 있어서 잘라 붙인다.
    TileContent build(const TileId& tile, const godot::PackedByteArray& data, const std::vector<MapFeature>& cover, const std::vector<ClearZone>& zones) const;
    std::vector<MapFeature> readLandcover(const godot::PackedByteArray& data) const;

private:
    double ringArea(const std::vector<TilePoint>& ring) const;
    bool isInside(const TilePoint& point) const;
    // 바깥 고리 하나와 그 구멍들로 나눈다.
    std::vector<std::vector<std::vector<TilePoint>>> splitPolygons(const MapFeature& feature) const;
    std::vector<std::uint32_t> triangulate(const std::vector<std::vector<TilePoint>>& polygon) const;
    // 조상 타일의 요소를 이 타일 좌표로 옮기고 타일 밖을 잘라낸다.
    MapFeature cropToTile(const MapFeature& feature, const TileId& tile) const;
    std::vector<TilePoint> clipRing(const std::vector<TilePoint>& ring, bool alongX, float limit, float sign) const;
    void addVertex(MeshBuffers& mesh, const godot::Vector3& position, const godot::Vector3& normal, const godot::Color& color) const;
    void addBackground(MeshBuffers& mesh) const;
    void addArea(MeshBuffers& mesh, const std::vector<std::vector<TilePoint>>& polygon, float height, const godot::Color& color) const;
    void addLine(MeshBuffers& mesh, const std::vector<TilePoint>& line, float halfPixels, float halfWidth, const godot::Color& color) const;
    void addBuilding(MeshBuffers& mesh, const std::vector<std::vector<TilePoint>>& polygon, float height, const godot::Color& color) const;
    // 다각형 안에 들어가는 격자점. 구멍은 빠진다.
    std::vector<GridCell> scanPolygon(const std::vector<std::vector<TilePoint>>& polygon, float spacing) const;
    void addBuildings(TileContent& content, const MapFeature& feature, double tileMeters, const std::vector<ClearZone>& zones) const;
    // 이 타일에 걸치는 구역만 타일 좌표로 바꾼다. radius도 타일 단위가 된다.
    std::vector<ClearZone> findZones(const std::vector<ClearZone>& zones, const WorldRect& rect, double tileMeters) const;
    bool isCleared(const TilePoint& point, const std::vector<ClearZone>& zones) const;
    // 가장자리가 고르지 않은 흙바닥
    std::vector<TilePoint> outlineZone(const ClearZone& zone) const;
    void addTrees(std::vector<TilePoint>& trees, const std::vector<std::vector<TilePoint>>& polygon, float spacing) const;
    // mask는 BLOCK_TREES나 BLOCK_ALL이다.
    void blockLine(std::vector<std::uint8_t>& blocked, const std::vector<TilePoint>& line, std::uint8_t mask) const;
    void blockArea(std::vector<std::uint8_t>& blocked, const std::vector<std::vector<TilePoint>>& polygon, std::uint8_t mask) const;
    void removeBlockedTrees(std::vector<TilePoint>& trees, const std::vector<std::uint8_t>& blocked) const;
    void append(MeshBuffers& target, const MeshBuffers& source) const;
    void addPlace(std::vector<PlaceLabel>& places, const MapFeature& feature, const WorldRect& rect) const;

    GeoProjection projection;
    MapStyle style;
    BuildingFitter fitter;
    NaturePlanner nature;
    VectorTileReader reader;
};
