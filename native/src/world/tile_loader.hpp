#pragma once

#include "tile_archive.hpp"
#include "tile_mesher.hpp"

#include <condition_variable>
#include <mutex>
#include <thread>
#include <utility>
#include <vector>

// 백그라운드 스레드에서 타일을 읽고 메시로 바꾼다.
class TileLoader
{
public:
    TileLoader() = default;
    ~TileLoader();
    TileLoader(const TileLoader&) = delete;
    TileLoader& operator=(const TileLoader&) = delete;

    bool start(const std::string& utf8Path);
    // 타일을 읽기 시작하기 전에만 부른다. 이미 만든 타일은 바뀌지 않는다.
    void setClearZones(const std::vector<ClearZone>& zones);
    // 기다리는 목록을 통째로 바꾼다. 앞에 있는 것부터 읽는다.
    void setQueue(const std::vector<TileId>& tiles);
    // 끝난 타일을 최대 limit개 꺼낸다.
    std::vector<std::pair<TileId, TileContent>> takeFinished(std::size_t limit);
    // 기다리는 목록과 상관없이 부른 스레드에서 바로 읽는다. 넓은 지역의 식생은 빠진다.
    TileContent readTile(const TileId& tile);

private:
    void work();
    bool isBusy(const TileId& tile) const;

    TileArchive archive;
    GeoProjection projection;
    std::mutex mutex;
    std::condition_variable wake;
    std::vector<TileId> queue;
    std::vector<ClearZone> clearZones;
    std::vector<std::uint64_t> working; // 읽는 중이거나 아직 꺼내 가지 않은 타일
    std::vector<std::pair<TileId, TileContent>> finished;
    std::vector<std::thread> threads;
    bool stopping = false;
};
