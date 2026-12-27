#pragma once

#include "building_fitter.hpp"
#include "geo_projection.hpp"
#include "ground_view.hpp"
#include "instance_buffer.hpp"

// 가까운 건물을 모델로 그린다. 같은 거리 안의 상자는 map_building.gdshader가 접어서 숨긴다.
class BuildingDrawer
{
public:
    void setTarget(int model, const godot::RID& multimesh, int capacity);
    void begin();
    // hidden은 그리지 않을 건물의 번호(record.buildings의 색인)다.
    void addTile(const TileRecord& record, const GroundView& view, double maxDistance, const std::vector<int>& hidden);
    void finish();
    int getCount() const;

private:
    GeoProjection projection;
    std::array<InstanceBuffer, BUILDING_MODEL_COUNT> buffers;
};
