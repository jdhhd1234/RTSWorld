#include "element_drawer.hpp"

#include <cmath>

constexpr float SOLDIER_HEIGHT = 1.8f;
constexpr float VEHICLE_HEIGHT = 3.0f;
constexpr float MIN_PIXELS = 2.0f;
constexpr double ANIMATION_FPS = 30.0;
constexpr int BRUTE_INTERVAL = 7; // 괴생명체 조 일곱 중 하나는 큰 개체로 이루어진다

ElementDrawer::ElementDrawer()
{
    for (int kind = 0; kind < ELEMENT_KIND_COUNT; ++kind)
    {
        rules[kind] = {{{200.0f, 60}, {90.0f, 150}, {40.0f, 500}, {14.0f, 2000}, {MIN_PIXELS, 6000}}};
        if (kind >= FIRST_VEHICLE_KIND)
        {
            // 차량 모델은 LOD가 하나뿐이다.
            rules[kind] = {{{0.0f, 1500}, {0.0f, 0}, {0.0f, 0}, {0.0f, 0}, {0.0f, 0}}};
        }
    }
    const std::vector<ElementSlot> riflemen = {
        {ElementKind::Infantry, 4.0f, 0.0f},
        {ElementKind::Infantry, 0.0f, -5.0f},
        {ElementKind::Infantry, 0.5f, 5.0f},
        {ElementKind::Engineer, -4.0f, 1.5f},
    };
    formations[static_cast<int>(Branch::Infantry)] = riflemen;
    formations[static_cast<int>(Branch::Armor)] = {{ElementKind::Tank, 0.0f, 0.0f}};
    formations[static_cast<int>(Branch::Mechanized)] = riflemen;
    formations[static_cast<int>(Branch::Mechanized)].push_back({ElementKind::FightingVehicle, -12.0f, 0.0f});
    formations[static_cast<int>(Branch::Artillery)] = {
        {ElementKind::Howitzer, 0.0f, 0.0f},
        {ElementKind::Truck, -16.0f, 4.0f},
        {ElementKind::Infantry, -5.0f, -3.0f},
        {ElementKind::Infantry, -5.5f, 3.0f},
    };
    formations[static_cast<int>(Branch::Creature)] = {
        {ElementKind::Zombie, 3.0f, -1.0f},
        {ElementKind::Zombie, 1.0f, 4.0f},
        {ElementKind::Zombie, -1.0f, -5.5f},
        {ElementKind::Zombie, -3.5f, 1.0f},
        {ElementKind::Zombie, -5.0f, 6.5f},
        {ElementKind::Zombie, 6.0f, 7.5f},
        {ElementKind::Fester, 7.0f, -4.0f},
    };
    brutes = {
        {ElementKind::Boomer, 0.0f, 0.0f},
        {ElementKind::Fester, 5.0f, -6.0f},
        {ElementKind::Fester, 4.0f, 6.0f},
    };
}

void ElementDrawer::setTarget(int kind, int lod, const godot::RID& multimesh)
{
    buffers[kind][lod].setTarget(multimesh, rules[kind][lod].capacity);
}

int ElementDrawer::getCapacity(int kind, int lod) const
{
    return rules[kind][lod].capacity;
}

void ElementDrawer::setIdleClip(int kind, float start, float count)
{
    clips[kind].start = start;
    clips[kind].count = std::fmax(count, 1.0f);
}

void ElementDrawer::draw(const ForceData& force, const std::vector<int>& teams, const GroundView& view, double seconds)
{
    for (int kind = 0; kind < ELEMENT_KIND_COUNT; ++kind)
    {
        poses[kind].clear();
        lods[kind].screenPixels.clear();
        for (InstanceBuffer& buffer : buffers[kind])
        {
            buffer.clear();
        }
    }
    for (const int team : teams)
    {
        if (force.engaged[team] == 0)
        {
            addTeam(force, team, view, seconds);
        }
    }
    for (int kind = 0; kind < ELEMENT_KIND_COUNT; ++kind)
    {
        // 보이는 개체의 순서가 매번 달라 이전 LOD를 이어받을 수 없으므로 처음부터 고른다.
        lods[kind].lod.assign(poses[kind].size(), LOD_HIDDEN);
        selector.selectLods(rules[kind], lods[kind]);
        for (std::size_t i = 0; i < poses[kind].size(); ++i)
        {
            const std::uint8_t lod = lods[kind].lod[i];
            if (lod != LOD_HIDDEN)
            {
                buffers[kind][lod].add(poses[kind][i]);
            }
        }
        for (InstanceBuffer& buffer : buffers[kind])
        {
            buffer.upload();
        }
    }
}

int ElementDrawer::getCount() const
{
    int count = 0;
    for (const auto& row : buffers)
    {
        for (const InstanceBuffer& buffer : row)
        {
            count += buffer.getCount();
        }
    }
    return count;
}

const std::vector<ElementSlot>& ElementDrawer::slotsOf(Branch branch, int team) const
{
    if (branch == Branch::Creature && team % BRUTE_INTERVAL == 0)
    {
        return brutes;
    }
    return formations[static_cast<int>(branch)];
}

void ElementDrawer::addTeam(const ForceData& force, int team, const GroundView& view, double seconds)
{
    const ViewState& state = view.getState();
    const WorldPoint& center = force.positions[team];
    const float heading = force.headings[team];
    const double c = std::cos(heading);
    const double s = std::sin(heading);
    int index = 0;
    for (const ElementSlot& slot : slotsOf(force.branches[team], team))
    {
        const bool isLost = (force.losses[team] >> index & 1) != 0;
        ++index;
        if (isLost)
        {
            continue;
        }
        const int kind = static_cast<int>(slot.kind);
        const double localX = (center.x - state.focus.x) * state.metersPerUnit + s * slot.forward + c * slot.side;
        const double localZ = (center.z - state.focus.z) * state.metersPerUnit + c * slot.forward - s * slot.side;
        WorldRect point;
        point.minX = state.focus.x + localX / state.metersPerUnit;
        point.minZ = state.focus.z + localZ / state.metersPerUnit;
        point.maxX = point.minX;
        point.maxZ = point.minZ;
        float height = SOLDIER_HEIGHT;
        if (kind >= FIRST_VEHICLE_KIND)
        {
            height = VEHICLE_HEIGHT;
        }
        const float pixels = static_cast<float>(view.pixelsPerMeter(view.distanceTo(point))) * height;
        if (pixels < MIN_PIXELS || !view.isVisible(point, 8.0))
        {
            continue;
        }

        InstancePose pose;
        pose.x = static_cast<float>(localX);
        pose.z = static_cast<float>(localZ);
        // 모두 같은 자세로 서지 않도록 개체마다 방향과 애니메이션 시점을 어긋나게 한다.
        const int seed = team * 13 + index * 7;
        pose.heading = heading;
        if (kind < FIRST_VEHICLE_KIND)
        {
            pose.heading += 0.5f * std::sin(static_cast<float>(seed));
            const double time = std::fmod(seconds * ANIMATION_FPS + seed * 11.0, clips[kind].count);
            const double whole = std::floor(time);
            pose.frameA = clips[kind].start + static_cast<float>(whole);
            pose.frameB = clips[kind].start + static_cast<float>(std::fmod(whole + 1.0, clips[kind].count));
            pose.blend = static_cast<float>(time - whole);
        }
        poses[kind].push_back(pose);
        lods[kind].screenPixels.push_back(pixels);
    }
}
