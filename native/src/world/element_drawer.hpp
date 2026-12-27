#pragma once

#include "../unit_lod.hpp"
#include "force_data.hpp"
#include "ground_view.hpp"
#include "instance_buffer.hpp"

#include <array>

struct ElementClip
{
    float start = 0.0f;
    float count = 1.0f;
};

// 화면에 보이는 조를 병사와 차량으로 풀어 MultiMesh 버퍼에 쓴다.
class ElementDrawer
{
public:
    ElementDrawer();

    void setTarget(int kind, int lod, const godot::RID& multimesh);
    int getCapacity(int kind, int lod) const;
    void setIdleClip(int kind, float start, float count);
    void draw(const ForceData& force, const std::vector<int>& teams, const GroundView& view, double seconds);
    int getCount() const;
    const std::vector<ElementSlot>& slotsOf(Branch branch, int team) const;

private:
    void addTeam(const ForceData& force, int team, const GroundView& view, double seconds);

    std::array<std::array<LodRule, LOD_COUNT>, ELEMENT_KIND_COUNT> rules{};
    std::array<std::array<InstanceBuffer, LOD_COUNT>, ELEMENT_KIND_COUNT> buffers;
    std::array<ElementClip, ELEMENT_KIND_COUNT> clips;
    std::array<std::vector<InstancePose>, ELEMENT_KIND_COUNT> poses;
    std::array<UnitLodData, ELEMENT_KIND_COUNT> lods;
    std::array<std::vector<ElementSlot>, BRANCH_COUNT> formations;
    std::vector<ElementSlot> brutes;
    LodSelector selector;
};
