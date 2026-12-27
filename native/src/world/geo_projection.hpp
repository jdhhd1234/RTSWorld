#pragma once

#include "world_data.hpp"

// 경위도, 세계 좌표(double), 지도 타일 사이를 변환한다.
class GeoProjection
{
public:
    WorldPoint toWorld(double longitude, double latitude) const;
    double toLongitude(double x) const;
    double toLatitude(double z) const;

    // Web Mercator는 극으로 갈수록 늘어난다. 그 위치에서 세계 좌표 1에 해당하는 실제 미터.
    double metersPerUnit(double z) const;
    double tileSize(int zoom) const;
    WorldRect tileRect(const TileId& tile) const;
    std::uint64_t tileKey(const TileId& tile) const;
};
