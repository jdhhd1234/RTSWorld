#include "unit_quadtree.hpp"

#include <algorithm>
#include <limits>

constexpr int LEAF_SIZE = 16;
constexpr int MAX_DEPTH = 32; // 같은 자리에 겹친 부대가 끝없이 나뉘지 않게 한다

void UnitQuadtree::build(const std::vector<WorldPoint>& points, const std::vector<int>& ids)
{
    nodes.clear();
    items = ids;
    if (items.empty())
    {
        return;
    }
    QuadNode root;
    root.bounds.minX = std::numeric_limits<double>::max();
    root.bounds.minZ = std::numeric_limits<double>::max();
    root.bounds.maxX = std::numeric_limits<double>::lowest();
    root.bounds.maxZ = std::numeric_limits<double>::lowest();
    for (const int id : items)
    {
        root.bounds.minX = std::min(root.bounds.minX, points[id].x);
        root.bounds.minZ = std::min(root.bounds.minZ, points[id].z);
        root.bounds.maxX = std::max(root.bounds.maxX, points[id].x);
        root.bounds.maxZ = std::max(root.bounds.maxZ, points[id].z);
    }
    root.count = static_cast<int>(items.size());
    nodes.push_back(root);
    split(0, 0, points);
}

void UnitQuadtree::split(int nodeIndex, int depth, const std::vector<WorldPoint>& points)
{
    const QuadNode node = nodes[nodeIndex];
    if (node.count <= LEAF_SIZE || depth >= MAX_DEPTH)
    {
        return;
    }
    const double middleX = (node.bounds.minX + node.bounds.maxX) * 0.5;
    const double middleZ = (node.bounds.minZ + node.bounds.maxZ) * 0.5;
    const auto begin = items.begin() + node.first;
    const auto end = begin + node.count;
    const auto isNorth = [&points, middleZ](int id) { return points[id].z < middleZ; };
    const auto isWest = [&points, middleX](int id) { return points[id].x < middleX; };
    const auto south = std::partition(begin, end, isNorth);
    const std::array<std::vector<int>::iterator, 5> edges = {
        begin, std::partition(begin, south, isWest), south, std::partition(south, end, isWest), end};

    const int firstChild = static_cast<int>(nodes.size());
    nodes[nodeIndex].children = firstChild;
    for (int i = 0; i < 4; ++i)
    {
        QuadNode child;
        child.bounds = node.bounds;
        if (i % 2 == 0)
        {
            child.bounds.maxX = middleX;
        }
        else
        {
            child.bounds.minX = middleX;
        }
        if (i < 2)
        {
            child.bounds.maxZ = middleZ;
        }
        else
        {
            child.bounds.minZ = middleZ;
        }
        child.first = static_cast<int>(edges[i] - items.begin());
        child.count = static_cast<int>(edges[i + 1] - edges[i]);
        nodes.push_back(child);
    }
    for (int i = 0; i < 4; ++i)
    {
        split(firstChild + i, depth + 1, points);
    }
}

void UnitQuadtree::query(const WorldRect& area, const std::vector<WorldPoint>& points, std::vector<int>& result) const
{
    if (!nodes.empty())
    {
        collect(0, area, points, result);
    }
}

void UnitQuadtree::collect(int nodeIndex, const WorldRect& area, const std::vector<WorldPoint>& points, std::vector<int>& result) const
{
    const QuadNode& node = nodes[nodeIndex];
    const WorldRect& bounds = node.bounds;
    if (node.count == 0 || bounds.maxX < area.minX || bounds.minX > area.maxX || bounds.maxZ < area.minZ || bounds.minZ > area.maxZ)
    {
        return;
    }
    if (node.children >= 0)
    {
        for (int i = 0; i < 4; ++i)
        {
            collect(node.children + i, area, points, result);
        }
        return;
    }
    for (int i = node.first; i < node.first + node.count; ++i)
    {
        const WorldPoint& point = points[items[i]];
        if (point.x >= area.minX && point.x <= area.maxX && point.z >= area.minZ && point.z <= area.maxZ)
        {
            result.push_back(items[i]);
        }
    }
}
