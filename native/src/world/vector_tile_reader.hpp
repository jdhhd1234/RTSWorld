#pragma once

#include "world_data.hpp"

#include <cstddef>
#include <string>
#include <vector>

// protobuf 한 구간을 읽는 위치. ok가 false면 데이터가 손상됐다.
struct ByteCursor
{
    const std::uint8_t* data = nullptr;
    std::size_t size = 0;
    std::size_t position = 0;
    bool ok = true;
};

struct TagValue
{
    std::string text;
    double number = 0.0;
};

// Mapbox Vector Tile을 지도 요소 목록으로 바꾼다.
class VectorTileReader
{
public:
    std::vector<MapFeature> read(const std::uint8_t* data, std::size_t size) const;

private:
    std::uint64_t readVarint(ByteCursor& cursor) const;
    ByteCursor readBlock(ByteCursor& cursor) const;
    void skipField(ByteCursor& cursor, std::uint64_t wireType) const;
    std::string readText(ByteCursor& cursor) const;
    MapLayer findLayer(const std::string& name) const;
    void readLayer(ByteCursor cursor, std::vector<MapFeature>& features) const;
    TagValue readValue(ByteCursor cursor) const;
    void readFeature(ByteCursor cursor, MapFeature& feature, const std::vector<std::string>& keys, const std::vector<TagValue>& values, float extent) const;
    void readGeometry(ByteCursor cursor, MapFeature& feature, float extent) const;
    void applyTag(MapFeature& feature, const std::string& key, const TagValue& value) const;
};
