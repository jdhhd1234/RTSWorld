#pragma once

#include "world_data.hpp"

#include <array>
#include <vector>

struct QuadNode
{
    WorldRect bounds;
    int first = 0; // items에서의 시작 위치
    int count = 0;
    int children = -1; // 첫 자식 번호. 나머지 셋은 바로 뒤에 있다. -1이면 잎
};

// 부대 위치를 담는 점 쿼드트리. 사각형 안의 부대 번호를 빠르게 찾는다.
class UnitQuadtree
{
public:
    void build(const std::vector<WorldPoint>& points, const std::vector<int>& ids);
    void query(const WorldRect& area, const std::vector<WorldPoint>& points, std::vector<int>& result) const;

private:
    void split(int nodeIndex, int depth, const std::vector<WorldPoint>& points);
    void collect(int nodeIndex, const WorldRect& area, const std::vector<WorldPoint>& points, std::vector<int>& result) const;

    std::vector<QuadNode> nodes;
    std::vector<int> items;
};
