#pragma once

#include <godot_cpp/variant/packed_float32_array.hpp>
#include <godot_cpp/variant/rid.hpp>

struct InstancePose
{
    float x = 0.0f;
    float y = 0.0f;
    float z = 0.0f;
    float heading = 0.0f;
    float scale = 1.0f;
    float scaleX = 1.0f; // scale에 더해 축마다 늘이는 비율
    float scaleY = 1.0f;
    float scaleZ = 1.0f;
    float frameA = 0.0f; // unit_skin.gdshaderinc가 읽는 애니메이션 프레임
    float frameB = 0.0f;
    float blend = 0.0f;
};

// MultiMesh 하나에 올릴 인스턴스를 모은다. 자리는 필요한 만큼만 늘리고 capacity를 넘으면 버린다.
class InstanceBuffer
{
public:
    void setTarget(const godot::RID& newMultimesh, int newCapacity);
    void clear();
    void add(const InstancePose& pose);
    void upload();
    int getCount() const;

private:
    godot::RID multimesh;
    godot::PackedFloat32Array data;
    int capacity = 0;
    int reserved = 0;  // data에 잡아 둔 자리
    int allocated = 0; // 엔진의 MultiMesh에 잡아 둔 자리
    int count = 0;
    int uploadedCount = 0;
};
