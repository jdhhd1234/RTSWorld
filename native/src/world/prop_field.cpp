#include "prop_field.hpp"

#include <godot_cpp/core/class_db.hpp>

#include <algorithm>
#include <cmath>

constexpr double MIN_PIXELS = 1.0; // 축척 막대가 20 m인 화면에서 모래주머니도 끝까지 보인다
constexpr double SHADOW_MARGIN = 20.0;

void PropField::setMap(const godot::Ref<WorldMap>& newMap)
{
    map = newMap;
}

void PropField::addKind(const godot::RID& multimesh, int capacity, double height)
{
    ERR_FAIL_COND(capacity <= 0);
    buffers.emplace_back().setTarget(multimesh, capacity);
    heights.push_back(static_cast<float>(height));
}

int PropField::addLayout(const godot::PackedInt32Array& kinds, const godot::PackedFloat32Array& values)
{
    ERR_FAIL_COND_V(values.size() != kinds.size() * 3, -1);
    std::vector<PropSlot> slots;
    for (std::int64_t i = 0; i < kinds.size(); ++i)
    {
        ERR_FAIL_INDEX_V(kinds[i], static_cast<int>(buffers.size()), -1);
        PropSlot slot;
        slot.kind = kinds[i];
        slot.side = values[i * 3];
        slot.forward = values[i * 3 + 1];
        slot.yaw = values[i * 3 + 2];
        reach = std::max(reach, std::hypot(static_cast<double>(slot.side), static_cast<double>(slot.forward)));
        slots.push_back(slot);
    }
    layouts.push_back(slots);
    return static_cast<int>(layouts.size()) - 1;
}

bool PropField::setSites(const godot::PackedFloat64Array& newPositions, const godot::PackedInt32Array& siteLayouts, const godot::PackedFloat32Array& siteHeadings)
{
    const std::int64_t count = siteLayouts.size();
    ERR_FAIL_COND_V(newPositions.size() != count * 2 || siteHeadings.size() != count, false);
    for (std::int64_t i = 0; i < count; ++i)
    {
        ERR_FAIL_INDEX_V(siteLayouts[i], static_cast<int>(layouts.size()), false);
    }
    positions.clear();
    layoutOf.clear();
    headings.clear();
    std::vector<int> ids;
    for (std::int64_t i = 0; i < count; ++i)
    {
        WorldPoint position;
        position.x = newPositions[i * 2];
        position.z = newPositions[i * 2 + 1];
        positions.push_back(position);
        layoutOf.push_back(siteLayouts[i]);
        headings.push_back(siteHeadings[i]);
        ids.push_back(static_cast<int>(i));
    }
    tree.build(positions, ids);
    return true;
}

void PropField::draw()
{
    ERR_FAIL_COND(map.is_null());
    for (InstanceBuffer& buffer : buffers)
    {
        buffer.clear();
    }
    const GroundView& view = map->getView();
    const double margin = (reach + SHADOW_MARGIN) / view.getState().metersPerUnit;
    WorldRect area = view.visibleBounds();
    area.minX -= margin;
    area.minZ -= margin;
    area.maxX += margin;
    area.maxZ += margin;
    std::vector<int> sites;
    tree.query(area, positions, sites);
    for (const int site : sites)
    {
        drawSite(site, view);
    }
    for (InstanceBuffer& buffer : buffers)
    {
        buffer.upload();
    }
}

void PropField::drawSite(int site, const GroundView& view)
{
    const ViewState& state = view.getState();
    const double c = std::cos(headings[site]);
    const double s = std::sin(headings[site]);
    for (const PropSlot& slot : layouts[layoutOf[site]])
    {
        WorldPoint point;
        point.x = positions[site].x + (s * slot.forward + c * slot.side) / state.metersPerUnit;
        point.z = positions[site].z + (c * slot.forward - s * slot.side) / state.metersPerUnit;
        const WorldRect place = view.rectAt(point);
        if (view.pixelsPerMeter(view.distanceTo(place)) * heights[slot.kind] < MIN_PIXELS || !view.isVisible(place, SHADOW_MARGIN))
        {
            continue;
        }
        InstancePose pose;
        pose.x = static_cast<float>((point.x - state.focus.x) * state.metersPerUnit);
        pose.z = static_cast<float>((point.z - state.focus.z) * state.metersPerUnit);
        pose.heading = headings[site] + slot.yaw;
        buffers[slot.kind].add(pose);
    }
}

int PropField::getCount() const
{
    int count = 0;
    for (const InstanceBuffer& buffer : buffers)
    {
        count += buffer.getCount();
    }
    return count;
}

void PropField::_bind_methods()
{
    using godot::ClassDB;
    using godot::D_METHOD;
    ClassDB::bind_method(D_METHOD("set_map", "map"), &PropField::setMap);
    ClassDB::bind_method(D_METHOD("add_kind", "multimesh", "capacity", "height"), &PropField::addKind);
    ClassDB::bind_method(D_METHOD("add_layout", "kinds", "values"), &PropField::addLayout);
    ClassDB::bind_method(D_METHOD("set_sites", "positions", "layouts", "headings"), &PropField::setSites);
    ClassDB::bind_method(D_METHOD("draw"), &PropField::draw);
    ClassDB::bind_method(D_METHOD("get_count"), &PropField::getCount);
}
