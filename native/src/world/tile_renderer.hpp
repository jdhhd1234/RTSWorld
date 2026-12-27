#pragma once

#include "geo_projection.hpp"

#include <array>

// 타일 메시를 RenderingServer에 올리고, 초점 기준 상대 위치에 놓는다.
class TileRenderer
{
public:
    TileRenderer() = default;
    ~TileRenderer();
    TileRenderer(const TileRenderer&) = delete;
    TileRenderer& operator=(const TileRenderer&) = delete;

    void setup(const godot::RID& newScenario, const godot::RID& groundShader, const godot::RID& newBuildingMaterial);
    void setGroundParameter(const godot::StringName& name, const godot::Variant& value);
    void create(TileRecord& record, const TileContent& content);
    void place(TileRecord& record, const ViewState& view);
    void hide(TileRecord& record);
    void destroy(TileRecord& record);

private:
    godot::RID createMesh(const MeshBuffers& buffers, const godot::RID& material) const;
    godot::RID createInstance(const godot::RID& mesh) const;

    GeoProjection projection;
    godot::RID scenario;
    godot::RID buildingMaterial;
    // 부모 타일 위에 자식 타일이 그려지도록 확대 단계마다 우선순위가 다른 재질을 쓴다.
    std::array<godot::RID, MAX_TILE_ZOOM + 1> groundMaterials;
};
