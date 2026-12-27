#pragma once

#include "force_data.hpp"
#include "unit_quadtree.hpp"
#include "world_map.hpp"

#include <godot_cpp/classes/ref.hpp>
#include <godot_cpp/variant/packed_float32_array.hpp>

// 배치 하나 안의 소품. forward와 side는 배치 중심에서 잰 미터, yaw는 라디안.
struct PropSlot
{
    int kind = 0;
    float side = 0.0f;
    float forward = 0.0f;
    float yaw = 0.0f;
};

// 캠프와 진지의 소품을 그린다. 무엇을 어디에 둘지는 C#(CampBuilder)이 정한다.
// Godot에 등록하려면 RefCounted 상속이 필요하다.
class PropField : public godot::RefCounted
{
    GDCLASS(PropField, godot::RefCounted)

public:
    void setMap(const godot::Ref<WorldMap>& newMap);
    // height는 소품의 높이(미터). 화면에서 너무 작아지면 그리지 않는다.
    void addKind(const godot::RID& multimesh, int capacity, double height);
    // values는 소품마다 side, forward, yaw 세 값. 배치 번호를 돌려주고, 잘못된 값이면 -1이다.
    int addLayout(const godot::PackedInt32Array& kinds, const godot::PackedFloat32Array& values);
    // positions는 자리마다 x, z 두 값(세계 좌표). 이전 자리는 모두 바뀐다.
    bool setSites(const godot::PackedFloat64Array& positions, const godot::PackedInt32Array& siteLayouts, const godot::PackedFloat32Array& siteHeadings);
    void draw();
    int getCount() const;

protected:
    static void _bind_methods();

private:
    void drawSite(int site, const GroundView& view);

    godot::Ref<WorldMap> map;
    std::vector<InstanceBuffer> buffers;
    std::vector<float> heights;
    std::vector<std::vector<PropSlot>> layouts;
    double reach = 0.0; // 배치 중심에서 가장 먼 소품까지
    std::vector<WorldPoint> positions;
    std::vector<int> layoutOf;
    std::vector<float> headings;
    UnitQuadtree tree;
};
