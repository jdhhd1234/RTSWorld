#pragma once

#include "element_drawer.hpp"
#include "unit_quadtree.hpp"
#include "world_map.hpp"

#include <godot_cpp/classes/ref.hpp>
#include <godot_cpp/variant/packed_byte_array.hpp>
#include <godot_cpp/variant/packed_float32_array.hpp>

// 부대 위치 검색과 3D 개체 그리기를 C#에서 쓸 수 있게 연결하는 클래스.
// Godot에 등록하려면 RefCounted 상속이 필요하다.
class ForceField : public godot::RefCounted
{
    GDCLASS(ForceField, godot::RefCounted)

public:
    void setMap(const godot::Ref<WorldMap>& newMap);
    // positions는 부대마다 x, z 두 값(세계 좌표). 이전 부대는 모두 바뀐다.
    bool setUnits(const godot::PackedFloat64Array& positions, const godot::PackedByteArray& echelons, const godot::PackedByteArray& branches, const godot::PackedFloat32Array& headings);

    // 화면에 보이는 부대 번호.
    godot::PackedInt32Array findVisible(int echelon) const;
    godot::PackedInt32Array findInRect(int echelon, double minX, double minZ, double maxX, double maxZ) const;

    // 부대를 옮긴다. positions는 부대마다 x, z 두 값(세계 좌표).
    void moveUnits(const godot::PackedInt32Array& units, const godot::PackedFloat64Array& positions);
    // 조가 잃은 자리의 비트. getElements의 순서와 같다.
    void setLosses(int team, int losses);
    int getLosses(int team) const;
    // 전장이 대신 그리는 조. 이전 목록은 모두 바뀐다.
    void setEngaged(const godot::PackedInt32Array& teams);
    // 조의 자리마다 종류(ElementKind), 조 중심에서 잰 x, z(미터). 잃은 자리도 들어 있다.
    godot::PackedFloat32Array getElements(int team) const;

    int getElementCapacity(int kind, int lod) const;
    void setElementTarget(int kind, int lod, const godot::RID& multimesh);
    void setIdleClip(int kind, double start, double count);
    void drawElements(double seconds);
    int getElementCount() const;

protected:
    static void _bind_methods();

private:
    godot::Ref<WorldMap> map;
    ForceData force;
    std::array<UnitQuadtree, ECHELON_COUNT> trees;
    std::array<std::vector<int>, ECHELON_COUNT> ids; // 규모마다 부대 번호
    std::vector<int> engagedTeams;
    ElementDrawer drawer;
};
