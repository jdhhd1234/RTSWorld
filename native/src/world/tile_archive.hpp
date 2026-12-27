#pragma once

#include "world_data.hpp"

#include <godot_cpp/variant/packed_byte_array.hpp>

#include <fstream>
#include <mutex>
#include <unordered_map>
#include <vector>

struct ArchiveEntry
{
    std::uint64_t tileId = 0;
    std::uint64_t offset = 0;
    std::uint64_t length = 0;
    std::uint64_t runLength = 0; // 0이면 하위 목록을 가리킨다
};

// PMTiles v3 파일에서 타일을 꺼낸다. 여러 스레드가 함께 써도 된다.
class TileArchive
{
public:
    bool open(const std::string& utf8Path);
    // 압축을 푼 타일. 없으면 빈 배열이다.
    godot::PackedByteArray readTile(const TileId& tile);

private:
    std::uint64_t hilbertId(const TileId& tile) const;
    std::uint64_t readNumber(const godot::PackedByteArray& data, std::int64_t offset) const;
    std::uint64_t readVarint(const godot::PackedByteArray& data, std::int64_t& cursor) const;
    godot::PackedByteArray readBytes(std::uint64_t offset, std::uint64_t length);
    godot::PackedByteArray unpack(const godot::PackedByteArray& data) const;
    std::vector<ArchiveEntry> readDirectory(std::uint64_t offset, std::uint64_t length);
    const ArchiveEntry* findEntry(const std::vector<ArchiveEntry>& directory, std::uint64_t tileId) const;

    std::mutex mutex;
    std::ifstream file;
    std::uint64_t fileSize = 0;
    std::uint64_t leafOffset = 0;
    std::uint64_t dataOffset = 0;
    std::vector<ArchiveEntry> root;
    std::unordered_map<std::uint64_t, std::vector<ArchiveEntry>> leaves;
};
