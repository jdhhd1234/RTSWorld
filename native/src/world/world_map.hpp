#pragma once

#include "building_drawer.hpp"
#include "ground_survey.hpp"
#include "ground_view.hpp"
#include "map_quadtree.hpp"
#include "nature_drawer.hpp"
#include "tile_loader.hpp"
#include "tile_renderer.hpp"

#include <godot_cpp/classes/ref_counted.hpp>
#include <godot_cpp/variant/dictionary.hpp>
#include <godot_cpp/variant/packed_float32_array.hpp>
#include <godot_cpp/variant/packed_float64_array.hpp>
#include <godot_cpp/variant/packed_int32_array.hpp>
#include <godot_cpp/variant/packed_string_array.hpp>
#include <godot_cpp/variant/typed_array.hpp>

#include <unordered_map>

// 지도 스트리밍과 좌표 변환을 C#에서 쓸 수 있게 연결하는 클래스.
// Godot에 등록하려면 RefCounted 상속이 필요하다.
class WorldMap : public godot::RefCounted
{
    GDCLASS(WorldMap, godot::RefCounted)

public:
    ~WorldMap() override;

    bool open(const godot::String& path);
    // 그린 타일을 모두 지운다. setup에 넘긴 셰이더와 재질을 없애기 전에 부른다.
    void close();
    void setup(const godot::RID& scenario, const godot::RID& groundShader, const godot::RID& buildingMaterial);
    // setup 뒤에 부른다.
    void setGroundParameter(const godot::StringName& name, const godot::Variant& value);
    // 캠프가 들어설 원. 원마다 x, z(세계 좌표), 반지름(미터) 세 값이다. 첫 update 전에 부른다.
    void setClearZones(const godot::PackedFloat64Array& values);
    // group은 NatureGroup. multimeshes는 자세한 것부터이고 sizing은 모델의 크기(미터), 배율, 첫 메시를 쓰는 최소 픽셀이다.
    void addNatureModel(int group, const godot::TypedArray<godot::RID>& multimeshes, const godot::PackedInt32Array& capacities, const godot::Vector4& sizing);
    void setBuildingTarget(int model, const godot::RID& multimesh, int capacity);
    // 무너진 건물. 번호는 surveyGround의 buildings에 있다.
    void hideBuilding(int tileX, int tileY, int index);
    // 세계 좌표를 가운데로 한 전장(map_area.hpp)의 장애물. 지도 파일을 읽으므로 다른 스레드에서 불러도 된다.
    // water: x, z, 폭, 깊이 / walls: x, z, 길이, 방향, 높이
    // buildings: x, z, 방향, 배율 x, y, z, 모델, 타일 x, y, 번호
    // rocks: x, z, 방향, 배율, 종류
    godot::Dictionary surveyGround(double centerX, double centerZ);

    double toWorldX(double longitude) const;
    double toWorldZ(double latitude) const;
    double toLongitude(double x) const;
    double toLatitude(double z) const;
    double metersPerUnit(double z) const;

    // 초점은 세계 좌표(double), viewHeight는 화면 세로가 덮는 미터, 각도는 라디안이다.
    void setView(double focusX, double focusZ, double viewHeight, double pitch, double fov, double aspect, double screenHeight, double renderScale);
    const GroundView& getView() const;
    void update();
    // 가까운 나무, 풀, 바위, 건물 모델을 다시 놓는다. 거리는 카메라에서 잰 미터다.
    void updateScenery(double treeDistance, double buildingDistance);

    int getDrawnCount() const;
    int getWaitingCount() const;
    int getTreeCount() const;
    int getNatureCount() const;
    int getBuildingCount() const;
    // 화면의 타일이 바뀔 때마다 늘어난다. 지명을 다시 읽을 때를 알려 준다.
    int getPlaceVersion() const;
    godot::PackedStringArray getPlaceNames() const;
    godot::PackedFloat64Array getPlacePositions() const;
    godot::PackedInt32Array getPlaceRanks() const;

protected:
    static void _bind_methods();

private:
    void receiveTiles();
    void showTiles();
    void dropOldTiles();
    godot::PackedFloat32Array toPacked(const std::vector<float>& values) const;

    GeoProjection projection;
    GroundView view;
    MapQuadtree quadtree;
    TileRenderer renderer;
    std::unordered_map<std::uint64_t, TileRecord> tiles;
    std::vector<std::uint64_t> shownKeys;
    NatureDrawer nature;
    BuildingDrawer buildings;
    std::unordered_map<std::uint64_t, std::vector<int>> hiddenBuildings; // 타일마다 무너진 건물 번호
    std::uint64_t frame = 0;
    int placeVersion = 0;
    TileLoader loader; // 스레드가 먼저 멈추도록 마지막에 둔다
};
