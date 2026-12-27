#pragma once

#include "world_data.hpp"

// 카메라가 보는 지면 범위와 거리를 계산한다. 카메라는 항상 북쪽을 향한다.
class GroundView
{
public:
    void setView(const ViewState& newState);
    const ViewState& getState() const;

    // 점 하나를 아래 함수들에 넘길 수 있는 크기 없는 사각형으로 만든다.
    WorldRect rectAt(const WorldPoint& point) const;
    // 세계 좌표 사각형이 화면에 걸치는가. margin은 미터.
    bool isVisible(const WorldRect& rect, double margin) const;
    // 세계 좌표 사각형의 가장 가까운 점까지 카메라에서의 거리(미터).
    double distanceTo(const WorldRect& rect) const;
    // 거리 distance에서 1미터가 화면에서 차지하는 픽셀.
    double pixelsPerMeter(double distance) const;
    // 화면에 보이는 지면을 감싸는 세계 좌표 사각형.
    WorldRect visibleBounds() const;

private:
    double halfWidthAt(double localZ) const;

    ViewState state;
    double eyeY = 0.0;
    double eyeZ = 0.0;
    double nearZ = 0.0; // 화면 아래쪽 끝
    double farZ = 0.0;  // 화면 위쪽 끝
};
