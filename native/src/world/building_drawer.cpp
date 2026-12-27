#include "building_drawer.hpp"

#include <algorithm>

constexpr double SHADOW_MARGIN = 45.0; // 화면 밖 건물의 그림자가 끊기지 않을 거리

void BuildingDrawer::setTarget(int model, const godot::RID& multimesh, int capacity)
{
    buffers[model].setTarget(multimesh, capacity);
}

void BuildingDrawer::begin()
{
    for (InstanceBuffer& buffer : buffers)
    {
        buffer.clear();
    }
}

void BuildingDrawer::addTile(const TileRecord& record, const GroundView& view, double maxDistance, const std::vector<int>& hidden)
{
    const WorldRect rect = projection.tileRect(record.id);
    if (record.buildings.empty() || view.distanceTo(rect) > maxDistance)
    {
        return;
    }
    const ViewState& state = view.getState();
    const double size = rect.maxX - rect.minX;
    for (std::size_t i = 0; i < record.buildings.size(); ++i)
    {
        if (std::find(hidden.begin(), hidden.end(), static_cast<int>(i)) != hidden.end())
        {
            continue;
        }
        const BuildingSpot& spot = record.buildings[i];
        WorldPoint point;
        point.x = rect.minX + spot.center.x * size;
        point.z = rect.minZ + spot.center.z * size;
        const WorldRect place = view.rectAt(point);
        if (view.distanceTo(place) > maxDistance || !view.isVisible(place, SHADOW_MARGIN))
        {
            continue;
        }
        InstancePose pose;
        pose.x = static_cast<float>((point.x - state.focus.x) * state.metersPerUnit);
        pose.z = static_cast<float>((point.z - state.focus.z) * state.metersPerUnit);
        pose.heading = spot.heading;
        pose.scaleX = spot.scaleX;
        pose.scaleY = spot.scaleY;
        pose.scaleZ = spot.scaleZ;
        buffers[spot.model].add(pose);
    }
}

void BuildingDrawer::finish()
{
    for (InstanceBuffer& buffer : buffers)
    {
        buffer.upload();
    }
}

int BuildingDrawer::getCount() const
{
    int count = 0;
    for (const InstanceBuffer& buffer : buffers)
    {
        count += buffer.getCount();
    }
    return count;
}
