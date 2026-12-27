#pragma once

#include "world_data.hpp"

// 지도 요소의 색, 굵기, 그리는 순서를 정한다. 순서가 큰 것이 위에 그려진다.
class MapStyle
{
public:
    godot::Color oceanColor() const;
    AreaStyle areaStyle(const MapFeature& feature) const;
    // 숲 위에 겹쳐 그려지는 구역(국유림, 공원, 훈련장)은 나무를 막지 않는다.
    bool isOpenLand(const MapFeature& feature) const;
    LineStyle lineStyle(const MapFeature& feature, int zoom) const;
    // 작은 진지는 도로와 물 아래에, 기지는 위에 깐다.
    int clearingOrder(double radius) const;
    godot::Color clearingColor() const;
    // 높이 자료가 없는 건물은 바닥 넓이로 어림한다.
    float buildingHeight(float knownHeight, double area) const;
    godot::Color buildingColor(float x, float z) const;
};
