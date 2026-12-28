#include "smoke_field.hpp"

#include <algorithm>

constexpr float TOUCH_RANGE = 3.0f; // 미터

void SmokeField::add(const SmokeCloud& cloud)
{
    clouds.push_back(cloud);
}

void SmokeField::age(float delta)
{
    for (SmokeCloud& cloud : clouds)
    {
        cloud.timeLeft -= delta;
    }
    const auto isGone = [](const SmokeCloud& cloud)
    {
        return cloud.timeLeft <= 0.0f;
    };
    clouds.erase(std::remove_if(clouds.begin(), clouds.end(), isGone), clouds.end());
}

bool SmokeField::hides(float fromX, float fromZ, float toX, float toZ) const
{
    const float dx = toX - fromX;
    const float dz = toZ - fromZ;
    const float lengthSq = dx * dx + dz * dz;
    if (lengthSq < TOUCH_RANGE * TOUCH_RANGE)
    {
        return false;
    }
    for (const SmokeCloud& cloud : clouds)
    {
        const float along = std::clamp(((cloud.x - fromX) * dx + (cloud.z - fromZ) * dz) / lengthSq, 0.0f, 1.0f);
        const float gapX = fromX + dx * along - cloud.x;
        const float gapZ = fromZ + dz * along - cloud.z;
        if (gapX * gapX + gapZ * gapZ < cloud.radius * cloud.radius)
        {
            return true;
        }
    }
    return false;
}
