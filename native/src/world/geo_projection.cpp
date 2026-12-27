#include "geo_projection.hpp"

#include <cmath>


constexpr double PI = 3.14159265358979323846;
constexpr double EARTH_RADIUS = 6378137.0;
constexpr double WORLD_HALF = PI * EARTH_RADIUS;
constexpr double DEGREES = PI / 180.0;

WorldPoint GeoProjection::toWorld(double longitude, double latitude) const
{
    WorldPoint point;
    point.x = longitude * DEGREES * EARTH_RADIUS;
    point.z = -std::asinh(std::tan(latitude * DEGREES)) * EARTH_RADIUS;
    return point;
}

double GeoProjection::toLongitude(double x) const
{
    return x / EARTH_RADIUS / DEGREES;
}

double GeoProjection::toLatitude(double z) const
{
    return std::atan(std::sinh(-z / EARTH_RADIUS)) / DEGREES;
}

double GeoProjection::metersPerUnit(double z) const
{
    return 1.0 / std::cosh(z / EARTH_RADIUS);
}

double GeoProjection::tileSize(int zoom) const
{
    return std::ldexp(2.0 * WORLD_HALF, -zoom);
}

WorldRect GeoProjection::tileRect(const TileId& tile) const
{
    const double size = tileSize(tile.zoom);
    WorldRect rect;
    rect.minX = -WORLD_HALF + tile.x * size;
    rect.minZ = -WORLD_HALF + tile.y * size;
    rect.maxX = rect.minX + size;
    rect.maxZ = rect.minZ + size;
    return rect;
}

std::uint64_t GeoProjection::tileKey(const TileId& tile) const
{
    return (static_cast<std::uint64_t>(tile.zoom) << 58) | (static_cast<std::uint64_t>(tile.x) << 29) | static_cast<std::uint64_t>(tile.y);
}
