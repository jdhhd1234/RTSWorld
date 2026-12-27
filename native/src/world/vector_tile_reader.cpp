#include "vector_tile_reader.hpp"

#include <algorithm>
#include <cstring>

std::uint64_t VectorTileReader::readVarint(ByteCursor& cursor) const
{
    std::uint64_t value = 0;
    for (int shift = 0; shift < 64; shift += 7)
    {
        if (cursor.position >= cursor.size)
        {
            cursor.ok = false;
            return 0;
        }
        const std::uint8_t byte = cursor.data[cursor.position++];
        value |= static_cast<std::uint64_t>(byte & 0x7f) << shift;
        if (byte < 0x80)
        {
            return value;
        }
    }
    cursor.ok = false;
    return 0;
}

ByteCursor VectorTileReader::readBlock(ByteCursor& cursor) const
{
    ByteCursor block;
    const std::uint64_t length = readVarint(cursor);
    if (!cursor.ok || length > cursor.size - cursor.position)
    {
        cursor.ok = false;
        return block;
    }
    block.data = cursor.data + cursor.position;
    block.size = static_cast<std::size_t>(length);
    cursor.position += block.size;
    return block;
}

void VectorTileReader::skipField(ByteCursor& cursor, std::uint64_t wireType) const
{
    std::size_t length = 0;
    if (wireType == 0)
    {
        readVarint(cursor);
    }
    else if (wireType == 1)
    {
        length = 8;
    }
    else if (wireType == 2)
    {
        readBlock(cursor);
    }
    else if (wireType == 5)
    {
        length = 4;
    }
    else
    {
        cursor.ok = false;
    }
    if (length > cursor.size - cursor.position)
    {
        cursor.ok = false;
        return;
    }
    cursor.position += length;
}

std::string VectorTileReader::readText(ByteCursor& cursor) const
{
    const ByteCursor block = readBlock(cursor);
    if (block.size == 0)
    {
        return {};
    }
    return std::string(reinterpret_cast<const char*>(block.data), block.size);
}

MapLayer VectorTileReader::findLayer(const std::string& name) const
{
    if (name == "earth")
    {
        return MapLayer::Earth;
    }
    if (name == "landcover")
    {
        return MapLayer::Landcover;
    }
    if (name == "landuse")
    {
        return MapLayer::Landuse;
    }
    if (name == "water")
    {
        return MapLayer::Water;
    }
    if (name == "roads")
    {
        return MapLayer::Roads;
    }
    if (name == "boundaries")
    {
        return MapLayer::Boundaries;
    }
    if (name == "buildings")
    {
        return MapLayer::Buildings;
    }
    if (name == "places")
    {
        return MapLayer::Places;
    }
    return MapLayer::Other;
}

std::vector<MapFeature> VectorTileReader::read(const std::uint8_t* data, std::size_t size) const
{
    std::vector<MapFeature> features;
    ByteCursor cursor;
    cursor.data = data;
    cursor.size = size;
    while (cursor.ok && cursor.position < cursor.size)
    {
        const std::uint64_t tag = readVarint(cursor);
        if (tag == ((3 << 3) | 2))
        {
            readLayer(readBlock(cursor), features);
        }
        else
        {
            skipField(cursor, tag & 7);
        }
    }
    return features;
}

void VectorTileReader::readLayer(ByteCursor cursor, std::vector<MapFeature>& features) const
{
    MapLayer layer = MapLayer::Other;
    float extent = 4096.0f;
    std::vector<std::string> keys;
    std::vector<TagValue> values;
    std::vector<ByteCursor> blocks;
    while (cursor.ok && cursor.position < cursor.size)
    {
        const std::uint64_t tag = readVarint(cursor);
        if (tag == ((1 << 3) | 2))
        {
            layer = findLayer(readText(cursor));
        }
        else if (tag == ((2 << 3) | 2))
        {
            blocks.push_back(readBlock(cursor));
        }
        else if (tag == ((3 << 3) | 2))
        {
            keys.push_back(readText(cursor));
        }
        else if (tag == ((4 << 3) | 2))
        {
            values.push_back(readValue(readBlock(cursor)));
        }
        else if (tag == (5 << 3))
        {
            extent = static_cast<float>(std::max<std::uint64_t>(readVarint(cursor), 1));
        }
        else
        {
            skipField(cursor, tag & 7);
        }
    }
    if (layer == MapLayer::Other)
    {
        return;
    }
    // 키와 값은 요소보다 뒤에 올 수 있어 마지막에 푼다.
    for (const ByteCursor& block : blocks)
    {
        MapFeature feature;
        feature.layer = layer;
        readFeature(block, feature, keys, values, extent);
        if (!feature.parts.empty())
        {
            features.push_back(std::move(feature));
        }
    }
}

TagValue VectorTileReader::readValue(ByteCursor cursor) const
{
    TagValue value;
    while (cursor.ok && cursor.position < cursor.size)
    {
        const std::uint64_t tag = readVarint(cursor);
        const std::uint64_t field = tag >> 3;
        const std::size_t left = cursor.size - cursor.position;
        if (field == 1 && (tag & 7) == 2)
        {
            value.text = readText(cursor);
        }
        else if (field == 2 && (tag & 7) == 5 && left >= sizeof(float))
        {
            float number = 0.0f;
            std::memcpy(&number, cursor.data + cursor.position, sizeof(number));
            cursor.position += sizeof(number);
            value.number = number;
        }
        else if (field == 3 && (tag & 7) == 1 && left >= sizeof(double))
        {
            std::memcpy(&value.number, cursor.data + cursor.position, sizeof(double));
            cursor.position += sizeof(double);
        }
        else if ((field == 4 || field == 5 || field == 7) && (tag & 7) == 0)
        {
            value.number = static_cast<double>(static_cast<std::int64_t>(readVarint(cursor)));
        }
        else if (field == 6 && (tag & 7) == 0)
        {
            const std::uint64_t raw = readVarint(cursor);
            value.number = static_cast<double>(static_cast<std::int64_t>(raw >> 1) ^ -static_cast<std::int64_t>(raw & 1));
        }
        else
        {
            skipField(cursor, tag & 7);
        }
    }
    return value;
}

void VectorTileReader::readFeature(ByteCursor cursor, MapFeature& feature, const std::vector<std::string>& keys, const std::vector<TagValue>& values, float extent) const
{
    ByteCursor geometry;
    while (cursor.ok && cursor.position < cursor.size)
    {
        const std::uint64_t tag = readVarint(cursor);
        if (tag == ((2 << 3) | 2))
        {
            ByteCursor tags = readBlock(cursor);
            while (tags.ok && tags.position < tags.size)
            {
                const std::uint64_t key = readVarint(tags);
                const std::uint64_t value = readVarint(tags);
                if (tags.ok && key < keys.size() && value < values.size())
                {
                    applyTag(feature, keys[key], values[value]);
                }
            }
        }
        else if (tag == (3 << 3))
        {
            const std::uint64_t kind = readVarint(cursor);
            if (kind >= 1 && kind <= 3)
            {
                feature.geometry = static_cast<GeometryKind>(kind);
            }
        }
        else if (tag == ((4 << 3) | 2))
        {
            geometry = readBlock(cursor);
        }
        else
        {
            skipField(cursor, tag & 7);
        }
    }
    readGeometry(geometry, feature, extent);
}

void VectorTileReader::readGeometry(ByteCursor cursor, MapFeature& feature, float extent) const
{
    std::int64_t x = 0;
    std::int64_t y = 0;
    while (cursor.ok && cursor.position < cursor.size)
    {
        const std::uint64_t command = readVarint(cursor);
        const std::uint64_t operation = command & 7;
        if (operation == 7)
        {
            continue; // 닫기: 고리는 항상 닫힌 것으로 다룬다
        }
        if (operation != 1 && operation != 2)
        {
            return;
        }
        for (std::uint64_t i = 0; i < (command >> 3) && cursor.ok; ++i)
        {
            const std::uint64_t dx = readVarint(cursor);
            const std::uint64_t dy = readVarint(cursor);
            if (!cursor.ok)
            {
                return;
            }
            x += static_cast<std::int64_t>(dx >> 1) ^ -static_cast<std::int64_t>(dx & 1);
            y += static_cast<std::int64_t>(dy >> 1) ^ -static_cast<std::int64_t>(dy & 1);
            if (operation == 1 || feature.parts.empty())
            {
                feature.parts.emplace_back();
            }
            TilePoint point;
            point.x = static_cast<float>(x) / extent;
            point.z = static_cast<float>(y) / extent;
            feature.parts.back().push_back(point);
        }
    }
}

void VectorTileReader::applyTag(MapFeature& feature, const std::string& key, const TagValue& value) const
{
    if (key == "kind")
    {
        feature.kind = value.text;
    }
    else if (key == "height")
    {
        feature.height = static_cast<float>(value.number);
    }
    else if (key == "population_rank")
    {
        feature.populationRank = static_cast<int>(std::clamp(value.number, 0.0, 100.0));
    }
    else if (key == "name:en" || (key == "name" && feature.name.empty()))
    {
        feature.name = value.text;
    }
}
