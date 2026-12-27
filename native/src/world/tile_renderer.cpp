#include "tile_renderer.hpp"

#include <godot_cpp/classes/mesh.hpp>
#include <godot_cpp/classes/rendering_server.hpp>
#include <godot_cpp/variant/packed_color_array.hpp>
#include <godot_cpp/variant/packed_int32_array.hpp>
#include <godot_cpp/variant/packed_vector2_array.hpp>
#include <godot_cpp/variant/packed_vector3_array.hpp>

#include <algorithm>

constexpr int LOWEST_PRIORITY = -100;

TileRenderer::~TileRenderer()
{
    for (const godot::RID& material : groundMaterials)
    {
        if (material.is_valid())
        {
            godot::RenderingServer::get_singleton()->free_rid(material);
        }
    }
}

void TileRenderer::setup(const godot::RID& newScenario, const godot::RID& groundShader, const godot::RID& newBuildingMaterial)
{
    scenario = newScenario;
    buildingMaterial = newBuildingMaterial;
    godot::RenderingServer* server = godot::RenderingServer::get_singleton();
    for (int zoom = 0; zoom <= MAX_TILE_ZOOM; ++zoom)
    {
        if (!groundMaterials[zoom].is_valid())
        {
            groundMaterials[zoom] = server->material_create();
        }
        server->material_set_shader(groundMaterials[zoom], groundShader);
        server->material_set_render_priority(groundMaterials[zoom], LOWEST_PRIORITY + zoom);
    }
}

void TileRenderer::setGroundParameter(const godot::StringName& name, const godot::Variant& value)
{
    for (const godot::RID& material : groundMaterials)
    {
        godot::RenderingServer::get_singleton()->material_set_param(material, name, value);
    }
}

void TileRenderer::create(TileRecord& record, const TileContent& content)
{
    record.groundMesh = createMesh(content.ground, groundMaterials[record.id.zoom]);
    record.groundInstance = createInstance(record.groundMesh);
    if (!content.buildings.indices.empty())
    {
        record.buildingMesh = createMesh(content.buildings, buildingMaterial);
        record.buildingInstance = createInstance(record.buildingMesh);
    }
}

void TileRenderer::place(TileRecord& record, const ViewState& view)
{
    // 뺄셈은 double로 하고, 초점 가까이의 작은 값이 된 뒤에만 float로 바꾼다.
    const WorldRect rect = projection.tileRect(record.id);
    const double scale = view.metersPerUnit * view.renderScale;
    const float size = static_cast<float>((rect.maxX - rect.minX) * scale);
    const float x = static_cast<float>((rect.minX - view.focus.x) * scale);
    const float z = static_cast<float>((rect.minZ - view.focus.z) * scale);
    const godot::Transform3D transform(godot::Basis::from_scale(godot::Vector3(size, size, size)), godot::Vector3(x, 0.0f, z));

    godot::RenderingServer* server = godot::RenderingServer::get_singleton();
    server->instance_set_transform(record.groundInstance, transform);
    if (record.buildingInstance.is_valid())
    {
        server->instance_set_transform(record.buildingInstance, transform);
    }
    if (!record.shown)
    {
        server->instance_set_visible(record.groundInstance, true);
        if (record.buildingInstance.is_valid())
        {
            server->instance_set_visible(record.buildingInstance, true);
        }
        record.shown = true;
    }
}

void TileRenderer::hide(TileRecord& record)
{
    if (!record.shown)
    {
        return;
    }
    godot::RenderingServer* server = godot::RenderingServer::get_singleton();
    server->instance_set_visible(record.groundInstance, false);
    if (record.buildingInstance.is_valid())
    {
        server->instance_set_visible(record.buildingInstance, false);
    }
    record.shown = false;
}

void TileRenderer::destroy(TileRecord& record)
{
    godot::RenderingServer* server = godot::RenderingServer::get_singleton();
    for (godot::RID* rid : {&record.groundInstance, &record.buildingInstance, &record.groundMesh, &record.buildingMesh})
    {
        if (rid->is_valid())
        {
            server->free_rid(*rid);
            *rid = godot::RID();
        }
    }
}

godot::RID TileRenderer::createMesh(const MeshBuffers& buffers, const godot::RID& material) const
{
    godot::PackedVector3Array vertices;
    godot::PackedVector3Array normals;
    godot::PackedVector2Array widths;
    godot::PackedVector2Array directions;
    godot::PackedColorArray colors;
    godot::PackedInt32Array indices;
    const std::int64_t count = static_cast<std::int64_t>(buffers.vertices.size());
    vertices.resize(count);
    normals.resize(count);
    widths.resize(count);
    directions.resize(count);
    colors.resize(count);
    indices.resize(static_cast<std::int64_t>(buffers.indices.size()));
    std::copy(buffers.vertices.begin(), buffers.vertices.end(), vertices.ptrw());
    std::copy(buffers.normals.begin(), buffers.normals.end(), normals.ptrw());
    std::copy(buffers.widths.begin(), buffers.widths.end(), widths.ptrw());
    std::copy(buffers.directions.begin(), buffers.directions.end(), directions.ptrw());
    std::copy(buffers.colors.begin(), buffers.colors.end(), colors.ptrw());
    std::copy(buffers.indices.begin(), buffers.indices.end(), indices.ptrw());

    godot::Array arrays;
    arrays.resize(godot::Mesh::ARRAY_MAX);
    arrays[godot::Mesh::ARRAY_VERTEX] = vertices;
    arrays[godot::Mesh::ARRAY_NORMAL] = normals;
    arrays[godot::Mesh::ARRAY_TEX_UV] = widths;
    arrays[godot::Mesh::ARRAY_TEX_UV2] = directions;
    arrays[godot::Mesh::ARRAY_COLOR] = colors;
    arrays[godot::Mesh::ARRAY_INDEX] = indices;

    godot::RenderingServer* server = godot::RenderingServer::get_singleton();
    const godot::RID mesh = server->mesh_create();
    server->mesh_add_surface_from_arrays(mesh, godot::RenderingServer::PRIMITIVE_TRIANGLES, arrays);
    server->mesh_surface_set_material(mesh, 0, material);
    return mesh;
}

godot::RID TileRenderer::createInstance(const godot::RID& mesh) const
{
    godot::RenderingServer* server = godot::RenderingServer::get_singleton();
    const godot::RID instance = server->instance_create2(mesh, scenario);
    server->instance_set_visible(instance, false);
    return instance;
}
