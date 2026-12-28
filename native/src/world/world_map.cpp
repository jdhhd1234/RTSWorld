#include "world_map.hpp"

#include <godot_cpp/core/class_db.hpp>

#include <algorithm>
#include <cmath>

constexpr std::size_t UPLOADS_PER_FRAME = 4;
constexpr std::size_t MAX_TILES = 500;

WorldMap::~WorldMap()
{
    close();
}

void WorldMap::close()
{
    for (auto& entry : tiles)
    {
        renderer.destroy(entry.second);
    }
    tiles.clear();
    shownKeys.clear();
}

bool WorldMap::open(const godot::String& path)
{
    return loader.start(path.utf8().get_data());
}

void WorldMap::setup(const godot::RID& scenario, const godot::RID& groundShader, const godot::RID& buildingMaterial)
{
    renderer.setup(scenario, groundShader, buildingMaterial);
}

void WorldMap::setGroundParameter(const godot::StringName& name, const godot::Variant& value)
{
    renderer.setGroundParameter(name, value);
}

void WorldMap::setClearZones(const godot::PackedFloat64Array& values)
{
    ERR_FAIL_COND_MSG(frame > 0, "set_clear_zones must be called before the first update.");
    ERR_FAIL_COND(values.size() % 3 != 0);
    std::vector<ClearZone> zones;
    for (std::int64_t i = 0; i < values.size(); i += 3)
    {
        ClearZone zone;
        zone.center.x = values[i];
        zone.center.z = values[i + 1];
        zone.radius = values[i + 2];
        zones.push_back(zone);
    }
    loader.setClearZones(zones);
}

void WorldMap::addNatureModel(int group, const godot::TypedArray<godot::RID>& multimeshes, const godot::PackedInt32Array& capacities, const godot::Vector4& sizing)
{
    ERR_FAIL_INDEX(group, NATURE_GROUP_COUNT);
    ERR_FAIL_COND(multimeshes.is_empty() || multimeshes.size() != capacities.size());
    NatureModel model;
    for (std::int64_t i = 0; i < multimeshes.size(); ++i)
    {
        ERR_FAIL_COND(capacities[i] <= 0);
        model.lods.emplace_back().setTarget(multimeshes[i], capacities[i]);
    }
    model.size = sizing.x;
    model.scale = sizing.y;
    model.nearPixels = sizing.z;
    model.hasBoard = sizing.w > 0.0f;
    ERR_FAIL_COND(model.hasBoard && model.lods.size() < 2);
    nature.addModel(group, model);
}

void WorldMap::setBuildingTarget(int model, const godot::RID& multimesh, int capacity)
{
    ERR_FAIL_INDEX(model, BUILDING_MODEL_COUNT);
    buildings.setTarget(model, multimesh, capacity);
}

void WorldMap::hideBuilding(int tileX, int tileY, int index)
{
    TileId tile;
    tile.zoom = MAX_TILE_ZOOM;
    tile.x = tileX;
    tile.y = tileY;
    hiddenBuildings[projection.tileKey(tile)].push_back(index);
}

godot::Dictionary WorldMap::surveyGround(double centerX, double centerZ)
{
    WorldPoint center;
    center.x = centerX;
    center.z = centerZ;
    const GroundPlan plan = GroundSurvey().survey(loader, center);
    godot::Dictionary result;
    result["water"] = toPacked(plan.water);
    result["walls"] = toPacked(plan.walls);
    result["buildings"] = toPacked(plan.buildings);
    result["rocks"] = toPacked(plan.rocks);
    return result;
}

godot::PackedFloat32Array WorldMap::toPacked(const std::vector<float>& values) const
{
    godot::PackedFloat32Array result;
    result.resize(static_cast<std::int64_t>(values.size()));
    std::copy(values.begin(), values.end(), result.ptrw());
    return result;
}

double WorldMap::toWorldX(double longitude) const
{
    return projection.toWorld(longitude, 0.0).x;
}

double WorldMap::toWorldZ(double latitude) const
{
    return projection.toWorld(0.0, latitude).z;
}

double WorldMap::toLongitude(double x) const
{
    return projection.toLongitude(x);
}

double WorldMap::toLatitude(double z) const
{
    return projection.toLatitude(z);
}

double WorldMap::metersPerUnit(double z) const
{
    return projection.metersPerUnit(z);
}

void WorldMap::setView(double focusX, double focusZ, double viewHeight, double pitch, double fov, double aspect, double screenHeight, double renderScale)
{
    ViewState state;
    state.focus.x = focusX;
    state.focus.z = focusZ;
    state.metersPerUnit = projection.metersPerUnit(focusZ);
    state.viewHeight = viewHeight;
    state.pitch = pitch;
    state.fov = fov;
    state.aspect = aspect;
    state.screenHeight = screenHeight;
    state.renderScale = renderScale;
    view.setView(state);
}

const GroundView& WorldMap::getView() const
{
    return view;
}

void WorldMap::update()
{
    ++frame;
    receiveTiles();
    quadtree.select(view, tiles);
    loader.setQueue(quadtree.getWanted());
    for (const std::uint64_t key : quadtree.getVisited())
    {
        tiles[key].lastUsed = frame;
    }
    showTiles();
    dropOldTiles();
}

void WorldMap::receiveTiles()
{
    for (const auto& loaded : loader.takeFinished(UPLOADS_PER_FRAME))
    {
        TileRecord& record = tiles[projection.tileKey(loaded.first)];
        record.id = loaded.first;
        record.lastUsed = frame;
        record.state = TileState::Missing;
        if (loaded.second.found)
        {
            record.state = TileState::Ready;
            record.trees = loaded.second.trees;
            record.blocked = loaded.second.blocked;
            record.buildings = loaded.second.buildingSpots;
            record.rocks = loaded.second.rocks;
            record.places = loaded.second.places;
            renderer.create(record, loaded.second);
        }
    }
}

void WorldMap::showTiles()
{
    std::vector<std::uint64_t> keys;
    for (const TileId& tile : quadtree.getDrawn())
    {
        keys.push_back(projection.tileKey(tile));
    }
    std::sort(keys.begin(), keys.end());
    if (keys != shownKeys)
    {
        ++placeVersion;
        for (const std::uint64_t key : shownKeys)
        {
            if (!std::binary_search(keys.begin(), keys.end(), key))
            {
                renderer.hide(tiles[key]);
            }
        }
        shownKeys = keys;
    }
    for (const std::uint64_t key : shownKeys)
    {
        renderer.place(tiles[key], view.getState());
    }
}

void WorldMap::dropOldTiles()
{
    while (tiles.size() > MAX_TILES)
    {
        auto oldest = tiles.begin();
        for (auto entry = tiles.begin(); entry != tiles.end(); ++entry)
        {
            if (entry->second.lastUsed < oldest->second.lastUsed)
            {
                oldest = entry;
            }
        }
        if (oldest->second.lastUsed == frame)
        {
            return; // 모두 지금 쓰는 타일이다
        }
        renderer.destroy(oldest->second);
        tiles.erase(oldest);
    }
}

void WorldMap::updateScenery(double treeDistance, double buildingDistance)
{
    nature.begin();
    buildings.begin();
    for (const std::uint64_t key : shownKeys)
    {
        const TileRecord& record = tiles[key];
        nature.addTile(record, view, treeDistance);
        std::vector<int> hidden;
        const auto found = hiddenBuildings.find(key);
        if (found != hiddenBuildings.end())
        {
            hidden = found->second;
        }
        buildings.addTile(record, view, buildingDistance, hidden);
    }
    nature.finish();
    buildings.finish();
}

int WorldMap::getDrawnCount() const
{
    return static_cast<int>(shownKeys.size());
}

int WorldMap::getWaitingCount() const
{
    return static_cast<int>(quadtree.getWanted().size());
}

int WorldMap::getTreeCount() const
{
    return nature.getTreeCount();
}

int WorldMap::getNatureCount() const
{
    return nature.getCount();
}

int WorldMap::getBuildingCount() const
{
    return buildings.getCount();
}

int WorldMap::getPlaceVersion() const
{
    return placeVersion;
}

godot::PackedStringArray WorldMap::getPlaceNames() const
{
    godot::PackedStringArray names;
    for (const std::uint64_t key : shownKeys)
    {
        for (const PlaceLabel& place : tiles.at(key).places)
        {
            names.push_back(place.name);
        }
    }
    return names;
}

godot::PackedFloat64Array WorldMap::getPlacePositions() const
{
    godot::PackedFloat64Array positions;
    for (const std::uint64_t key : shownKeys)
    {
        for (const PlaceLabel& place : tiles.at(key).places)
        {
            positions.push_back(place.position.x);
            positions.push_back(place.position.z);
        }
    }
    return positions;
}

godot::PackedInt32Array WorldMap::getPlaceRanks() const
{
    godot::PackedInt32Array ranks;
    for (const std::uint64_t key : shownKeys)
    {
        for (const PlaceLabel& place : tiles.at(key).places)
        {
            ranks.push_back(place.rank);
        }
    }
    return ranks;
}

void WorldMap::_bind_methods()
{
    using godot::ClassDB;
    using godot::D_METHOD;
    ClassDB::bind_method(D_METHOD("open", "path"), &WorldMap::open);
    ClassDB::bind_method(D_METHOD("close"), &WorldMap::close);
    ClassDB::bind_method(D_METHOD("setup", "scenario", "ground_shader", "building_material"), &WorldMap::setup);
    ClassDB::bind_method(D_METHOD("set_ground_parameter", "name", "value"), &WorldMap::setGroundParameter);
    ClassDB::bind_method(D_METHOD("set_clear_zones", "values"), &WorldMap::setClearZones);
    ClassDB::bind_method(D_METHOD("add_nature_model", "group", "multimeshes", "capacities", "sizing"), &WorldMap::addNatureModel);
    ClassDB::bind_method(D_METHOD("set_building_target", "model", "multimesh", "capacity"), &WorldMap::setBuildingTarget);
    ClassDB::bind_method(D_METHOD("hide_building", "tile_x", "tile_y", "index"), &WorldMap::hideBuilding);
    ClassDB::bind_method(D_METHOD("survey_ground", "center_x", "center_z"), &WorldMap::surveyGround);
    ClassDB::bind_method(D_METHOD("to_world_x", "longitude"), &WorldMap::toWorldX);
    ClassDB::bind_method(D_METHOD("to_world_z", "latitude"), &WorldMap::toWorldZ);
    ClassDB::bind_method(D_METHOD("to_longitude", "x"), &WorldMap::toLongitude);
    ClassDB::bind_method(D_METHOD("to_latitude", "z"), &WorldMap::toLatitude);
    ClassDB::bind_method(D_METHOD("meters_per_unit", "z"), &WorldMap::metersPerUnit);
    ClassDB::bind_method(D_METHOD("set_view", "focus_x", "focus_z", "view_height", "pitch", "fov", "aspect", "screen_height", "render_scale"), &WorldMap::setView);
    ClassDB::bind_method(D_METHOD("update"), &WorldMap::update);
    ClassDB::bind_method(D_METHOD("update_scenery", "tree_distance", "building_distance"), &WorldMap::updateScenery);
    ClassDB::bind_method(D_METHOD("get_drawn_count"), &WorldMap::getDrawnCount);
    ClassDB::bind_method(D_METHOD("get_waiting_count"), &WorldMap::getWaitingCount);
    ClassDB::bind_method(D_METHOD("get_tree_count"), &WorldMap::getTreeCount);
    ClassDB::bind_method(D_METHOD("get_nature_count"), &WorldMap::getNatureCount);
    ClassDB::bind_method(D_METHOD("get_building_count"), &WorldMap::getBuildingCount);
    ClassDB::bind_method(D_METHOD("get_place_version"), &WorldMap::getPlaceVersion);
    ClassDB::bind_method(D_METHOD("get_place_names"), &WorldMap::getPlaceNames);
    ClassDB::bind_method(D_METHOD("get_place_positions"), &WorldMap::getPlacePositions);
    ClassDB::bind_method(D_METHOD("get_place_ranks"), &WorldMap::getPlaceRanks);
}
