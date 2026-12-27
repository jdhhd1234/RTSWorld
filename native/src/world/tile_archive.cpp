#include "tile_archive.hpp"

#include <godot_cpp/classes/file_access.hpp>

#include <algorithm>
#include <cstring>
#include <filesystem>

constexpr std::uint64_t HEADER_SIZE = 127;
constexpr std::uint8_t GZIP = 2;
constexpr std::uint8_t VECTOR_TILE = 1;
constexpr std::uint64_t MAX_BLOCK = 64ull << 20; // 손상된 파일이 메모리를 다 쓰지 않게 막는다
constexpr std::size_t MAX_CACHED_LEAVES = 128;
constexpr int MAX_DEPTH = 4;

bool TileArchive::open(const std::string& utf8Path)
{
    const std::filesystem::path path = std::filesystem::u8path(utf8Path);
    std::error_code error;
    fileSize = std::filesystem::file_size(path, error);
    if (error || fileSize < HEADER_SIZE)
    {
        return false;
    }
    file.open(path, std::ios::binary);
    const godot::PackedByteArray header = readBytes(0, HEADER_SIZE);
    if (header.size() != static_cast<std::int64_t>(HEADER_SIZE) || std::memcmp(header.ptr(), "PMTiles", 7) != 0 || header[7] != 3)
    {
        return false;
    }
    if (header[97] != GZIP || header[98] != GZIP || header[99] != VECTOR_TILE)
    {
        return false;
    }
    leafOffset = readNumber(header, 40);
    dataOffset = readNumber(header, 56);
    root = readDirectory(readNumber(header, 8), readNumber(header, 16));
    return !root.empty();
}

godot::PackedByteArray TileArchive::readTile(const TileId& tile)
{
    godot::PackedByteArray packed;
    {
        const std::lock_guard<std::mutex> lock(mutex);
        const std::uint64_t tileId = hilbertId(tile);
        const std::vector<ArchiveEntry>* directory = &root;
        for (int depth = 0; depth < MAX_DEPTH; ++depth)
        {
            const ArchiveEntry* entry = findEntry(*directory, tileId);
            if (entry == nullptr)
            {
                return packed;
            }
            if (entry->runLength > 0)
            {
                packed = readBytes(dataOffset + entry->offset, entry->length);
                break;
            }
            const std::uint64_t offset = entry->offset;
            const std::uint64_t length = entry->length;
            if (leaves.count(offset) == 0)
            {
                if (leaves.size() >= MAX_CACHED_LEAVES)
                {
                    leaves.clear();
                }
                leaves[offset] = readDirectory(leafOffset + offset, length);
            }
            directory = &leaves[offset];
        }
    }
    return unpack(packed);
}

std::uint64_t TileArchive::hilbertId(const TileId& tile) const
{
    std::uint64_t id = ((1ull << (2 * tile.zoom)) - 1) / 3;
    std::int64_t x = tile.x;
    std::int64_t y = tile.y;
    for (std::int64_t s = (1ll << tile.zoom) / 2; s > 0; s /= 2)
    {
        std::uint64_t quadrant = 0;
        const bool right = (x & s) != 0;
        const bool lower = (y & s) != 0;
        if (right)
        {
            quadrant = 3;
        }
        if (lower)
        {
            quadrant ^= 1;
        }
        id += static_cast<std::uint64_t>(s * s) * quadrant;
        if (!lower)
        {
            if (right)
            {
                x = s - 1 - x;
                y = s - 1 - y;
            }
            std::swap(x, y);
        }
    }
    return id;
}

std::uint64_t TileArchive::readNumber(const godot::PackedByteArray& data, std::int64_t offset) const
{
    std::uint64_t value = 0;
    std::memcpy(&value, data.ptr() + offset, sizeof(value));
    return value;
}

std::uint64_t TileArchive::readVarint(const godot::PackedByteArray& data, std::int64_t& cursor) const
{
    std::uint64_t value = 0;
    for (int shift = 0; shift < 64 && cursor < data.size(); shift += 7)
    {
        const std::uint8_t byte = data.ptr()[cursor++];
        value |= static_cast<std::uint64_t>(byte & 0x7f) << shift;
        if (byte < 0x80)
        {
            break;
        }
    }
    return value;
}

godot::PackedByteArray TileArchive::readBytes(std::uint64_t offset, std::uint64_t length)
{
    godot::PackedByteArray data;
    if (length == 0 || length > MAX_BLOCK || offset > fileSize || length > fileSize - offset)
    {
        return data;
    }
    data.resize(static_cast<std::int64_t>(length));
    file.clear();
    file.seekg(static_cast<std::streamoff>(offset));
    file.read(reinterpret_cast<char*>(data.ptrw()), static_cast<std::streamsize>(length));
    if (!file)
    {
        data.clear();
    }
    return data;
}

godot::PackedByteArray TileArchive::unpack(const godot::PackedByteArray& data) const
{
    if (data.is_empty())
    {
        return data;
    }
    return data.decompress_dynamic(static_cast<std::int64_t>(MAX_BLOCK), godot::FileAccess::COMPRESSION_GZIP);
}

std::vector<ArchiveEntry> TileArchive::readDirectory(std::uint64_t offset, std::uint64_t length)
{
    const godot::PackedByteArray data = unpack(readBytes(offset, length));
    std::int64_t cursor = 0;
    const std::uint64_t count = readVarint(data, cursor);
    // 항목 하나는 네 값이므로 적어도 4바이트다.
    if (count > static_cast<std::uint64_t>(data.size()) / 4)
    {
        return {};
    }
    std::vector<ArchiveEntry> entries(count);
    std::uint64_t tileId = 0;
    for (ArchiveEntry& entry : entries)
    {
        tileId += readVarint(data, cursor);
        entry.tileId = tileId;
    }
    for (ArchiveEntry& entry : entries)
    {
        entry.runLength = readVarint(data, cursor);
    }
    for (ArchiveEntry& entry : entries)
    {
        entry.length = readVarint(data, cursor);
    }
    std::uint64_t nextOffset = 0;
    for (ArchiveEntry& entry : entries)
    {
        const std::uint64_t value = readVarint(data, cursor);
        entry.offset = nextOffset;
        if (value > 0)
        {
            entry.offset = value - 1;
        }
        nextOffset = entry.offset + entry.length;
    }
    return entries;
}

const ArchiveEntry* TileArchive::findEntry(const std::vector<ArchiveEntry>& directory, std::uint64_t tileId) const
{
    const auto next = std::upper_bound(directory.begin(), directory.end(), tileId, [](std::uint64_t id, const ArchiveEntry& entry)
    {
        return id < entry.tileId;
    });
    if (next == directory.begin())
    {
        return nullptr;
    }
    const ArchiveEntry& entry = *(next - 1);
    if (entry.runLength > 0 && tileId - entry.tileId >= entry.runLength)
    {
        return nullptr;
    }
    return &entry;
}
