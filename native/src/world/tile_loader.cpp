#include "tile_loader.hpp"

#include <algorithm>

constexpr int THREAD_COUNT = 3;

TileLoader::~TileLoader()
{
    {
        const std::lock_guard<std::mutex> lock(mutex);
        stopping = true;
    }
    wake.notify_all();
    for (std::thread& thread : threads)
    {
        thread.join();
    }
}

bool TileLoader::start(const std::string& utf8Path)
{
    if (!threads.empty() || !archive.open(utf8Path))
    {
        return false;
    }
    for (int i = 0; i < THREAD_COUNT; ++i)
    {
        threads.emplace_back(&TileLoader::work, this);
    }
    return true;
}

void TileLoader::setClearZones(const std::vector<ClearZone>& zones)
{
    const std::lock_guard<std::mutex> lock(mutex);
    clearZones = zones;
}

void TileLoader::setQueue(const std::vector<TileId>& tiles)
{
    {
        const std::lock_guard<std::mutex> lock(mutex);
        queue.clear();
        for (const TileId& tile : tiles)
        {
            if (!isBusy(tile))
            {
                queue.push_back(tile);
            }
        }
        std::reverse(queue.begin(), queue.end()); // 뒤에서 꺼내므로 뒤집는다
    }
    wake.notify_all();
}

std::vector<std::pair<TileId, TileContent>> TileLoader::takeFinished(std::size_t limit)
{
    const std::lock_guard<std::mutex> lock(mutex);
    std::vector<std::pair<TileId, TileContent>> taken;
    while (!finished.empty() && taken.size() < limit)
    {
        taken.push_back(std::move(finished.back()));
        finished.pop_back();
        working.erase(std::find(working.begin(), working.end(), projection.tileKey(taken.back().first)));
    }
    return taken;
}

TileContent TileLoader::readTile(const TileId& tile)
{
    std::vector<ClearZone> zones;
    {
        const std::lock_guard<std::mutex> lock(mutex);
        zones = clearZones;
    }
    TileMesher mesher;
    return mesher.build(tile, archive.readTile(tile), {}, zones);
}

bool TileLoader::isBusy(const TileId& tile) const
{
    return std::find(working.begin(), working.end(), projection.tileKey(tile)) != working.end();
}

void TileLoader::work()
{
    TileMesher mesher;
    TileId coverTile;
    std::vector<MapFeature> cover; // 이웃 타일은 대개 조상이 같으므로 마지막 것만 둔다
    while (true)
    {
        TileId tile;
        {
            std::unique_lock<std::mutex> lock(mutex);
            while (!stopping && queue.empty())
            {
                wake.wait(lock);
            }
            if (stopping)
            {
                return;
            }
            tile = queue.back();
            queue.pop_back();
            working.push_back(projection.tileKey(tile));
        }
        if (tile.zoom > LANDCOVER_ZOOM)
        {
            TileId ancestor;
            ancestor.zoom = LANDCOVER_ZOOM;
            ancestor.x = tile.x >> (tile.zoom - LANDCOVER_ZOOM);
            ancestor.y = tile.y >> (tile.zoom - LANDCOVER_ZOOM);
            if (projection.tileKey(ancestor) != projection.tileKey(coverTile))
            {
                cover = mesher.readLandcover(archive.readTile(ancestor));
                coverTile = ancestor;
            }
        }
        TileContent content = mesher.build(tile, archive.readTile(tile), cover, clearZones);
        const std::lock_guard<std::mutex> lock(mutex);
        finished.emplace_back(tile, std::move(content));
    }
}
