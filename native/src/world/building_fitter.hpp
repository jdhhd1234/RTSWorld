#pragma once

#include "world_data.hpp"

#include <array>

// 건물 모델의 크기(미터). x는 폭, z는 깊이다.
struct BuildingModel
{
    float width;
    float height;
    float depth;
};

constexpr int BUILDING_MODEL_COUNT = 17;

// 지도의 건물 바닥에 맞는 건물 모델을 고른다.
class BuildingFitter
{
public:
    // ring은 타일 좌표, area는 제곱미터. 맞는 모델이 없으면 false이고 상자로 그려야 한다.
    bool fit(const std::vector<TilePoint>& ring, double area, double tileMeters, float height, bool isHeightKnown, BuildingSpot& spot) const;

private:
    // 바닥을 감싸는 가장 작은 직사각형. spot의 중심과 heading, 크기(미터)를 채운다.
    bool findBox(const std::vector<TilePoint>& ring, double tileMeters, BuildingSpot& spot) const;
    // 모델을 상자에 맞출 때 얼마나 일그러지는가. 못 쓸 정도면 음수다.
    float scoreModel(const BuildingModel& model, const BuildingSpot& box, bool isHeightKnown) const;
};
