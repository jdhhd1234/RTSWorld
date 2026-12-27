#include "ground_view.hpp"

#include <algorithm>
#include <cmath>

void GroundView::setView(const ViewState& newState)
{
    state = newState;
    const double distance = state.viewHeight / (2.0 * std::tan(state.fov * 0.5));
    eyeY = distance * std::sin(state.pitch);
    eyeZ = distance * std::cos(state.pitch);

    // 화면 위쪽 시선이 지평선에 닿으면 끝이 없으므로 최소 3도로 막는다.
    const double topAngle = std::max(state.pitch - state.fov * 0.5, 0.05);
    const double bottomAngle = state.pitch + state.fov * 0.5;
    farZ = eyeZ - eyeY / std::tan(topAngle);
    nearZ = eyeZ - eyeY * std::cos(bottomAngle) / std::sin(bottomAngle);
}

const ViewState& GroundView::getState() const
{
    return state;
}

WorldRect GroundView::rectAt(const WorldPoint& point) const
{
    WorldRect rect;
    rect.minX = point.x;
    rect.minZ = point.z;
    rect.maxX = point.x;
    rect.maxZ = point.z;
    return rect;
}

double GroundView::halfWidthAt(double localZ) const
{
    const double depth = eyeY * std::sin(state.pitch) + (eyeZ - localZ) * std::cos(state.pitch);
    return depth * std::tan(state.fov * 0.5) * state.aspect;
}

bool GroundView::isVisible(const WorldRect& rect, double margin) const
{
    const double k = state.metersPerUnit;
    const double minX = (rect.minX - state.focus.x) * k - margin;
    const double maxX = (rect.maxX - state.focus.x) * k + margin;
    const double minZ = (rect.minZ - state.focus.z) * k - margin;
    const double maxZ = (rect.maxZ - state.focus.z) * k + margin;
    if (maxZ < farZ || minZ > nearZ)
    {
        return false;
    }
    const double halfWidth = halfWidthAt(std::max(minZ, farZ));
    return maxX >= -halfWidth && minX <= halfWidth;
}

double GroundView::distanceTo(const WorldRect& rect) const
{
    const double k = state.metersPerUnit;
    const double x = std::clamp(0.0, (rect.minX - state.focus.x) * k, (rect.maxX - state.focus.x) * k);
    const double z = std::clamp(eyeZ, (rect.minZ - state.focus.z) * k, (rect.maxZ - state.focus.z) * k);
    return std::sqrt(x * x + eyeY * eyeY + (z - eyeZ) * (z - eyeZ));
}

double GroundView::pixelsPerMeter(double distance) const
{
    return state.screenHeight / (2.0 * std::tan(state.fov * 0.5) * std::max(distance, 0.01));
}

WorldRect GroundView::visibleBounds() const
{
    const double k = state.metersPerUnit;
    const double halfWidth = halfWidthAt(farZ);
    WorldRect rect;
    rect.minX = state.focus.x - halfWidth / k;
    rect.maxX = state.focus.x + halfWidth / k;
    rect.minZ = state.focus.z + farZ / k;
    rect.maxZ = state.focus.z + nearZ / k;
    return rect;
}
