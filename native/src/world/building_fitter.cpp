#include "building_fitter.hpp"

#include <algorithm>
#include <cmath>

// scripts/View/SceneryView.cs의 BuildingModels와 순서가 같아야 한다.
constexpr std::array<BuildingModel, BUILDING_MODEL_COUNT> MODELS = {{
    {10.0f, 6.0f, 8.0f},     // house_a
    {12.1f, 7.5f, 12.4f},    // house_b
    {13.5f, 5.2f, 14.3f},    // ranch_house
    {17.0f, 11.1f, 8.3f},    // rowhouse
    {17.0f, 11.1f, 8.3f},    // rowhouse_b
    {28.0f, 8.1f, 8.0f},     // motel
    {9.8f, 19.0f, 8.5f},     // apartment
    {9.8f, 19.0f, 8.5f},     // apartment_b
    {20.0f, 13.7f, 9.9f},    // brick_block
    {13.0f, 8.1f, 14.9f},    // shop
    {14.3f, 8.0f, 24.0f},    // supermarket
    {26.0f, 10.8f, 13.9f},   // warehouse
    {26.0f, 10.8f, 13.9f},   // warehouse_b
    {40.0f, 12.0f, 13.9f},   // school
    {18.5f, 20.0f, 14.6f},   // office
    {11.8f, 36.0f, 11.9f},   // tower
    {27.2f, 80.0f, 27.7f},   // skyscraper
}};

constexpr std::size_t MAX_CORNERS = 40;
constexpr double MIN_FILL = 0.62;       // 상자를 이만큼은 채워야 네모난 건물로 본다
constexpr float MIN_SCALE = 0.6f;
constexpr float MAX_SCALE = 1.8f;
constexpr float MAX_DISTORTION = 1.5f;  // 가로세로 비율이 달라지는 한도
constexpr float VARIETY = 0.3f;         // 비슷하게 맞는 모델을 섞어 쓰는 정도

bool BuildingFitter::fit(const std::vector<TilePoint>& ring, double area, double tileMeters, float height, bool isHeightKnown, BuildingSpot& spot) const
{
    if (ring.size() < 4 || ring.size() > MAX_CORNERS || !findBox(ring, tileMeters, spot))
    {
        return false;
    }
    if (area < MIN_FILL * spot.scaleX * spot.scaleZ)
    {
        return false;
    }
    spot.scaleY = height;

    int best = -1;
    float bestScore = 1000.0f;
    bool isTurned = false;
    BuildingSpot turned = spot;
    std::swap(turned.scaleX, turned.scaleZ);
    for (int i = 0; i < BUILDING_MODEL_COUNT; ++i)
    {
        const float noise = VARIETY * std::abs(std::sin(spot.center.x * 9173.0f + spot.center.z * 5273.0f + static_cast<float>(i) * 2.3f));
        const float straightScore = scoreModel(MODELS[i], spot, isHeightKnown);
        const float turnedScore = scoreModel(MODELS[i], turned, isHeightKnown);
        if (straightScore >= 0.0f && straightScore + noise < bestScore)
        {
            best = i;
            bestScore = straightScore + noise;
            isTurned = false;
        }
        if (turnedScore >= 0.0f && turnedScore + noise < bestScore)
        {
            best = i;
            bestScore = turnedScore + noise;
            isTurned = true;
        }
    }
    if (best < 0)
    {
        return false;
    }
    if (isTurned)
    {
        turned.heading += 1.5707963f;
        spot = turned;
    }
    spot.model = static_cast<std::uint8_t>(best);
    spot.scaleX /= MODELS[best].width;
    spot.scaleZ /= MODELS[best].depth;
    spot.scaleY /= MODELS[best].height;
    if (!isHeightKnown)
    {
        spot.scaleY = std::sqrt(spot.scaleX * spot.scaleZ);
    }
    return true;
}

bool BuildingFitter::findBox(const std::vector<TilePoint>& ring, double tileMeters, BuildingSpot& spot) const
{
    double bestArea = 0.0;
    for (std::size_t i = 0; i < ring.size(); ++i)
    {
        const TilePoint& a = ring[i];
        const TilePoint& b = ring[(i + 1) % ring.size()];
        double ux = static_cast<double>(b.x) - a.x;
        double uz = static_cast<double>(b.z) - a.z;
        const double length = std::hypot(ux, uz);
        if (length * tileMeters < 1.0)
        {
            continue;
        }
        ux /= length;
        uz /= length;
        double minU = 0.0;
        double maxU = 0.0;
        double minV = 0.0;
        double maxV = 0.0;
        for (const TilePoint& point : ring)
        {
            const double x = static_cast<double>(point.x) - a.x;
            const double z = static_cast<double>(point.z) - a.z;
            const double u = x * ux + z * uz;
            const double v = x * uz - z * ux;
            minU = std::min(minU, u);
            maxU = std::max(maxU, u);
            minV = std::min(minV, v);
            maxV = std::max(maxV, v);
        }
        const double area = (maxU - minU) * (maxV - minV);
        if (bestArea == 0.0 || area < bestArea)
        {
            bestArea = area;
            const double u = (minU + maxU) * 0.5;
            const double v = (minV + maxV) * 0.5;
            spot.center.x = static_cast<float>(a.x + u * ux + v * uz);
            spot.center.z = static_cast<float>(a.z + u * uz - v * ux);
            spot.scaleX = static_cast<float>((maxU - minU) * tileMeters);
            spot.scaleZ = static_cast<float>((maxV - minV) * tileMeters);
            // 모델의 +X가 이 변과 나란해지는 방향
            spot.heading = static_cast<float>(std::atan2(-uz, ux));
        }
    }
    return bestArea > 0.0;
}

float BuildingFitter::scoreModel(const BuildingModel& model, const BuildingSpot& box, bool isHeightKnown) const
{
    const float scaleX = box.scaleX / model.width;
    const float scaleZ = box.scaleZ / model.depth;
    const float scale = std::sqrt(scaleX * scaleZ);
    const float distortion = std::max(scaleX, scaleZ) / std::min(scaleX, scaleZ);
    const float stretch = box.scaleY / (model.height * scale);
    if (scale < MIN_SCALE || scale > MAX_SCALE || distortion > MAX_DISTORTION)
    {
        return -1.0f;
    }
    // 어림한 높이는 믿을 수 없으므로 더 너그럽게 본다.
    float tolerance = 2.2f;
    if (isHeightKnown)
    {
        tolerance = 1.6f;
    }
    if (stretch > tolerance || stretch < 1.0f / tolerance)
    {
        return -1.0f;
    }
    return std::abs(std::log(scale)) + std::log(distortion) + 0.5f * std::abs(std::log(stretch));
}
