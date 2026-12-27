#include "instance_buffer.hpp"

#include <godot_cpp/classes/rendering_server.hpp>

#include <cmath>

constexpr int FLOATS_PER_INSTANCE = 16;

void InstanceBuffer::setTarget(const godot::RID& newMultimesh, int newCapacity)
{
    multimesh = newMultimesh;
    capacity = newCapacity;
    data.resize(static_cast<std::int64_t>(capacity) * FLOATS_PER_INSTANCE);
    data.fill(0.0f);
    count = 0;
    uploadedCount = -1;
}

void InstanceBuffer::clear()
{
    count = 0;
}

void InstanceBuffer::add(const InstancePose& pose)
{
    if (count >= capacity)
    {
        return;
    }
    // 행 우선 3x4 행렬. 모델의 +Z가 heading 방향을 향한다.
    float* out = data.ptrw() + static_cast<std::int64_t>(count) * FLOATS_PER_INSTANCE;
    const float c = std::cos(pose.heading) * pose.scale;
    const float s = std::sin(pose.heading) * pose.scale;
    out[0] = c * pose.scaleX;
    out[1] = 0.0f;
    out[2] = s * pose.scaleZ;
    out[3] = pose.x;
    out[4] = 0.0f;
    out[5] = pose.scale * pose.scaleY;
    out[6] = 0.0f;
    out[7] = pose.y;
    out[8] = -s * pose.scaleX;
    out[9] = 0.0f;
    out[10] = c * pose.scaleZ;
    out[11] = pose.z;
    out[12] = pose.frameA;
    out[13] = pose.frameB;
    out[14] = pose.blend;
    out[15] = 0.0f;
    ++count;
}

void InstanceBuffer::upload()
{
    if (!multimesh.is_valid() || (count == 0 && uploadedCount == 0))
    {
        return;
    }
    godot::RenderingServer* server = godot::RenderingServer::get_singleton();
    if (count > 0)
    {
        server->multimesh_set_buffer(multimesh, data);
    }
    server->multimesh_set_visible_instances(multimesh, count);
    uploadedCount = count;
}

int InstanceBuffer::getCount() const
{
    return count;
}
