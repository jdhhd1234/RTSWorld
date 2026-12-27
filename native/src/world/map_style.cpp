#include "map_style.hpp"

#include <array>
#include <cmath>

constexpr int ORDER_EARTH = 0;
constexpr int ORDER_LANDCOVER = 1;
constexpr int ORDER_LANDUSE = 2;
constexpr int ORDER_WATER = 3;
constexpr int ORDER_STREAM = 4;
constexpr int ORDER_BOUNDARY = 5;
constexpr int ORDER_MINOR_ROAD = 6;
constexpr int ORDER_MAJOR_ROAD = 7;
constexpr int ORDER_HIGHWAY = 8;
constexpr int ORDER_CLEARING = 9;
constexpr double SMALL_CLEARING = 20.0; // 미터

godot::Color MapStyle::oceanColor() const
{
    return godot::Color(0.30f, 0.45f, 0.55f);
}

AreaStyle MapStyle::areaStyle(const MapFeature& feature) const
{
    AreaStyle style;
    const std::string& kind = feature.kind;
    if (feature.layer == MapLayer::Earth)
    {
        style.visible = true;
        style.order = ORDER_EARTH;
        style.color = godot::Color(0.70f, 0.69f, 0.55f);
        return style;
    }
    if (feature.layer == MapLayer::Water)
    {
        style.visible = true;
        style.order = ORDER_WATER;
        style.color = oceanColor();
        return style;
    }

    style.visible = true;
    style.order = ORDER_LANDUSE;
    if (feature.layer == MapLayer::Landcover)
    {
        style.order = ORDER_LANDCOVER;
    }
    if (kind == "forest" || kind == "wood")
    {
        style.color = godot::Color(0.44f, 0.53f, 0.36f);
        style.wooded = true;
    }
    else if (kind == "scrub" || kind == "grassland" || kind == "grass" || kind == "meadow")
    {
        style.color = godot::Color(0.62f, 0.66f, 0.47f);
    }
    else if (kind == "park" || kind == "golf_course" || kind == "cemetery" || kind == "nature_reserve" || kind == "national_park" || kind == "protected_area")
    {
        style.color = godot::Color(0.57f, 0.63f, 0.44f);
    }
    else if (kind == "farmland" || kind == "orchard" || kind == "farmyard" || kind == "allotments")
    {
        style.color = godot::Color(0.74f, 0.71f, 0.50f);
    }
    else if (kind == "urban_area" || kind == "residential" || kind == "commercial" || kind == "industrial" || kind == "railway")
    {
        style.color = godot::Color(0.66f, 0.64f, 0.58f);
    }
    else if (kind == "military" || kind == "naval_base" || kind == "airfield")
    {
        style.color = godot::Color(0.70f, 0.61f, 0.50f);
    }
    else if (kind == "aerodrome" || kind == "runway" || kind == "taxiway" || kind == "pier")
    {
        style.color = godot::Color(0.60f, 0.60f, 0.59f);
    }
    else if (kind == "barren" || kind == "sand" || kind == "beach" || kind == "bare_rock" || kind == "quarry")
    {
        style.color = godot::Color(0.76f, 0.70f, 0.57f);
    }
    else if (kind == "glacier")
    {
        style.color = godot::Color(0.88f, 0.90f, 0.91f);
    }
    else if (kind == "wetland")
    {
        style.color = godot::Color(0.51f, 0.60f, 0.50f);
    }
    else
    {
        style.visible = false;
    }
    return style;
}

bool MapStyle::isOpenLand(const MapFeature& feature) const
{
    if (feature.layer == MapLayer::Earth || feature.layer == MapLayer::Landcover)
    {
        return false;
    }
    const std::string& kind = feature.kind;
    return kind != "park" && kind != "nature_reserve" && kind != "national_park" && kind != "protected_area" && kind != "military";
}

LineStyle MapStyle::lineStyle(const MapFeature& feature, int zoom) const
{
    LineStyle style;
    const std::string& kind = feature.kind;
    if (feature.layer == MapLayer::Water)
    {
        style.visible = true;
        style.order = ORDER_STREAM;
        style.pixels = 1.2f;
        style.meters = 4.0f;
        if (kind == "river")
        {
            style.pixels = 1.8f;
            style.meters = 14.0f;
        }
        style.color = oceanColor();
        return style;
    }
    if (feature.layer == MapLayer::Boundaries)
    {
        style.visible = kind == "country" || kind == "region" || (kind == "county" && zoom >= 7);
        style.order = ORDER_BOUNDARY;
        style.pixels = 1.0f;
        style.color = godot::Color(0.45f, 0.40f, 0.38f);
        if (kind == "country")
        {
            style.pixels = 3.0f;
        }
        if (kind == "region")
        {
            style.pixels = 1.8f;
        }
        return style;
    }
    if (feature.layer != MapLayer::Roads)
    {
        return style;
    }

    style.visible = true;
    if (kind == "highway")
    {
        style.order = ORDER_HIGHWAY;
        style.pixels = 2.2f;
        style.meters = 13.0f;
        style.cased = zoom >= 8;
        style.color = godot::Color(0.80f, 0.61f, 0.36f);
    }
    else if (kind == "major_road")
    {
        style.order = ORDER_MAJOR_ROAD;
        style.pixels = 1.5f;
        style.meters = 10.0f;
        style.cased = zoom >= 11;
        style.color = godot::Color(0.84f, 0.79f, 0.64f);
    }
    else if (kind == "minor_road")
    {
        style.order = ORDER_MINOR_ROAD;
        style.pixels = 0.9f;
        style.meters = 6.0f;
        style.color = godot::Color(0.80f, 0.78f, 0.71f);
    }
    else if (kind == "rail")
    {
        style.order = ORDER_MINOR_ROAD;
        style.pixels = 1.0f;
        style.meters = 3.0f;
        style.color = godot::Color(0.38f, 0.36f, 0.35f);
    }
    else if (kind == "aeroway")
    {
        style.order = ORDER_MINOR_ROAD;
        style.pixels = 1.5f;
        style.meters = 40.0f;
        style.color = godot::Color(0.52f, 0.52f, 0.51f);
    }
    else if (kind == "path" && zoom >= 14)
    {
        style.order = ORDER_MINOR_ROAD;
        style.meters = 2.0f;
        style.color = godot::Color(0.76f, 0.72f, 0.60f);
    }
    else
    {
        style.visible = false;
    }
    return style;
}

int MapStyle::clearingOrder(double radius) const
{
    if (radius < SMALL_CLEARING)
    {
        return ORDER_LANDUSE;
    }
    return ORDER_CLEARING;
}

godot::Color MapStyle::clearingColor() const
{
    return godot::Color(0.66f, 0.57f, 0.44f);
}

float MapStyle::buildingHeight(float knownHeight, double area) const
{
    if (knownHeight > 0.0f)
    {
        return knownHeight;
    }
    if (area < 60.0)
    {
        return 3.0f;
    }
    if (area < 400.0)
    {
        return 5.0f;
    }
    if (area < 2500.0)
    {
        return 7.0f;
    }
    return 10.0f;
}

godot::Color MapStyle::buildingColor(float x, float z) const
{
    const std::array<godot::Color, 5> palette = {
        godot::Color(0.78f, 0.74f, 0.66f),
        godot::Color(0.70f, 0.62f, 0.54f),
        godot::Color(0.66f, 0.67f, 0.66f),
        godot::Color(0.74f, 0.66f, 0.52f),
        godot::Color(0.60f, 0.52f, 0.47f),
    };
    const float hash = std::abs(std::sin(x * 1271.7f + z * 3117.3f) * 437.5f);
    return palette[static_cast<std::size_t>(hash * 100.0f) % palette.size()];
}
