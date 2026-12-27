#include "force_field.hpp"

#include <godot_cpp/core/class_db.hpp>

#include <algorithm>
#include <cmath>

void ForceField::setMap(const godot::Ref<WorldMap>& newMap)
{
    map = newMap;
}

bool ForceField::setUnits(const godot::PackedFloat64Array& positions, const godot::PackedByteArray& echelons, const godot::PackedByteArray& branches, const godot::PackedFloat32Array& headings)
{
    const std::int64_t count = echelons.size();
    ERR_FAIL_COND_V(positions.size() != count * 2 || branches.size() != count || headings.size() != count, false);
    for (std::int64_t i = 0; i < count; ++i)
    {
        ERR_FAIL_COND_V(echelons[i] >= ECHELON_COUNT || branches[i] >= BRANCH_COUNT, false);
    }

    force = ForceData{};
    engagedTeams.clear();
    for (std::vector<int>& list : ids)
    {
        list.clear();
    }
    force.losses.assign(static_cast<std::size_t>(count), 0);
    force.engaged.assign(static_cast<std::size_t>(count), 0);
    for (std::int64_t i = 0; i < count; ++i)
    {
        WorldPoint position;
        position.x = positions[i * 2];
        position.z = positions[i * 2 + 1];
        force.positions.push_back(position);
        force.echelons.push_back(static_cast<Echelon>(echelons[i]));
        force.branches.push_back(static_cast<Branch>(branches[i]));
        force.headings.push_back(headings[i]);
        ids[echelons[i]].push_back(static_cast<int>(i));
    }
    for (int echelon = 0; echelon < ECHELON_COUNT; ++echelon)
    {
        trees[echelon].build(force.positions, ids[echelon]);
    }
    return true;
}

void ForceField::moveUnits(const godot::PackedInt32Array& units, const godot::PackedFloat64Array& positions)
{
    ERR_FAIL_COND(positions.size() != units.size() * 2);
    std::array<bool, ECHELON_COUNT> isMoved{};
    for (std::int64_t i = 0; i < units.size(); ++i)
    {
        ERR_FAIL_INDEX(units[i], static_cast<int>(force.positions.size()));
        WorldPoint& position = force.positions[units[i]];
        position.x = positions[i * 2];
        position.z = positions[i * 2 + 1];
        isMoved[static_cast<int>(force.echelons[units[i]])] = true;
    }
    for (int echelon = 0; echelon < ECHELON_COUNT; ++echelon)
    {
        if (isMoved[echelon])
        {
            trees[echelon].build(force.positions, ids[echelon]);
        }
    }
}

void ForceField::setLosses(int team, int losses)
{
    ERR_FAIL_INDEX(team, static_cast<int>(force.losses.size()));
    force.losses[team] = static_cast<std::uint8_t>(losses);
}

int ForceField::getLosses(int team) const
{
    ERR_FAIL_INDEX_V(team, static_cast<int>(force.losses.size()), 0);
    return force.losses[team];
}

void ForceField::setEngaged(const godot::PackedInt32Array& teams)
{
    for (const int team : engagedTeams)
    {
        force.engaged[team] = 0;
    }
    engagedTeams.clear();
    for (const int team : teams)
    {
        ERR_FAIL_INDEX(team, static_cast<int>(force.engaged.size()));
        force.engaged[team] = 1;
        engagedTeams.push_back(team);
    }
}

godot::PackedFloat32Array ForceField::getElements(int team) const
{
    godot::PackedFloat32Array values;
    ERR_FAIL_INDEX_V(team, static_cast<int>(force.positions.size()), values);
    const float c = std::cos(force.headings[team]);
    const float s = std::sin(force.headings[team]);
    for (const ElementSlot& slot : drawer.slotsOf(force.branches[team], team))
    {
        values.push_back(static_cast<float>(slot.kind));
        values.push_back(s * slot.forward + c * slot.side);
        values.push_back(c * slot.forward - s * slot.side);
    }
    return values;
}

godot::PackedInt32Array ForceField::findVisible(int echelon) const
{
    ERR_FAIL_COND_V(map.is_null(), godot::PackedInt32Array());
    const WorldRect bounds = map->getView().visibleBounds();
    return findInRect(echelon, bounds.minX, bounds.minZ, bounds.maxX, bounds.maxZ);
}

godot::PackedInt32Array ForceField::findInRect(int echelon, double minX, double minZ, double maxX, double maxZ) const
{
    godot::PackedInt32Array result;
    ERR_FAIL_INDEX_V(echelon, ECHELON_COUNT, result);
    WorldRect area;
    area.minX = minX;
    area.minZ = minZ;
    area.maxX = maxX;
    area.maxZ = maxZ;
    std::vector<int> found;
    trees[echelon].query(area, force.positions, found);
    result.resize(static_cast<std::int64_t>(found.size()));
    std::copy(found.begin(), found.end(), result.ptrw());
    return result;
}

int ForceField::getElementCapacity(int kind, int lod) const
{
    ERR_FAIL_INDEX_V(kind, ELEMENT_KIND_COUNT, 0);
    ERR_FAIL_INDEX_V(lod, LOD_COUNT, 0);
    return drawer.getCapacity(kind, lod);
}

void ForceField::setElementTarget(int kind, int lod, const godot::RID& multimesh)
{
    ERR_FAIL_INDEX(kind, ELEMENT_KIND_COUNT);
    ERR_FAIL_INDEX(lod, LOD_COUNT);
    drawer.setTarget(kind, lod, multimesh);
}

void ForceField::setIdleClip(int kind, double start, double count)
{
    ERR_FAIL_INDEX(kind, ELEMENT_KIND_COUNT);
    drawer.setIdleClip(kind, static_cast<float>(start), static_cast<float>(count));
}

void ForceField::drawElements(double seconds)
{
    ERR_FAIL_COND(map.is_null());
    std::vector<int> teams;
    trees[static_cast<int>(Echelon::Team)].query(map->getView().visibleBounds(), force.positions, teams);
    drawer.draw(force, teams, map->getView(), seconds);
}

int ForceField::getElementCount() const
{
    return drawer.getCount();
}

void ForceField::_bind_methods()
{
    using godot::ClassDB;
    using godot::D_METHOD;
    ClassDB::bind_method(D_METHOD("set_map", "map"), &ForceField::setMap);
    ClassDB::bind_method(D_METHOD("set_units", "positions", "echelons", "branches", "headings"), &ForceField::setUnits);
    ClassDB::bind_method(D_METHOD("find_visible", "echelon"), &ForceField::findVisible);
    ClassDB::bind_method(D_METHOD("find_in_rect", "echelon", "min_x", "min_z", "max_x", "max_z"), &ForceField::findInRect);
    ClassDB::bind_method(D_METHOD("move_units", "units", "positions"), &ForceField::moveUnits);
    ClassDB::bind_method(D_METHOD("set_losses", "team", "losses"), &ForceField::setLosses);
    ClassDB::bind_method(D_METHOD("get_losses", "team"), &ForceField::getLosses);
    ClassDB::bind_method(D_METHOD("set_engaged", "teams"), &ForceField::setEngaged);
    ClassDB::bind_method(D_METHOD("get_elements", "team"), &ForceField::getElements);
    ClassDB::bind_method(D_METHOD("get_element_capacity", "kind", "lod"), &ForceField::getElementCapacity);
    ClassDB::bind_method(D_METHOD("set_element_target", "kind", "lod", "multimesh"), &ForceField::setElementTarget);
    ClassDB::bind_method(D_METHOD("set_idle_clip", "kind", "start", "count"), &ForceField::setIdleClip);
    ClassDB::bind_method(D_METHOD("draw_elements", "seconds"), &ForceField::drawElements);
    ClassDB::bind_method(D_METHOD("get_element_count"), &ForceField::getElementCount);
}
