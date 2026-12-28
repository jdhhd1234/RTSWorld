#pragma once

#include <vector>

// 연막 하나. 땅 위의 원이다.
struct SmokeCloud
{
    float x = 0.0f;
    float z = 0.0f;
    float radius = 0.0f;
    float timeLeft = 0.0f;
};

// 전장에 깔린 연막이 누구의 눈을 가리는지 계산한다.
class SmokeField
{
public:
    void add(const SmokeCloud& cloud);
    void age(float delta);
    // 두 점을 잇는 시선이 연막을 지나면 true. 코앞에 있으면 연막 속에서도 보인다.
    bool hides(float fromX, float fromZ, float toX, float toZ) const;

private:
    std::vector<SmokeCloud> clouds;
};
