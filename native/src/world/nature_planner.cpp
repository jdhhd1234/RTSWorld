#include "nature_planner.hpp"

#include <algorithm>
#include <array>
#include <cmath>

constexpr std::array<float, OUTCROP_KIND_COUNT> OUTCROP_RADII = { 21.0f, 44.0f, 6.5f, 5.5f, 3.6f };
constexpr std::array<float, OUTCROP_KIND_COUNT> OUTCROP_SHARES = { 0.22f, 0.12f, 0.22f, 0.22f, 0.22f };
constexpr int WOODS_REACH = 1;          // 나무에서 이만큼의 칸까지 숲 바닥이다
constexpr int FIELD_TREE_CELLS = 160;   // 한 칸이 13미터쯤 된다
constexpr double GROVE_SIZE = 9.0;      // 나무 무리의 크기(칸)
constexpr float GROVE_LEVEL = 0.60f;    // 이보다 짙은 곳에 무리를 짓는다
constexpr float GROVE_DENSITY = 2.6f;
constexpr float LONE_TREE_CHANCE = 0.012f;
constexpr float CLEARED_LAND_DENSITY = 0.22f; // 농지와 주거지에는 드문드문 남긴다
constexpr int OUTCROP_CELLS = 12;       // 한 칸이 175미터쯤 된다
constexpr float OUTCROP_CHANCE = 0.16f;
constexpr float TURN = 6.2831853f;

void NaturePlanner::plan(TileContent& content, const TileId& tile, double tileMeters) const
{
    markWoods(content);
    addFieldTrees(content, tile);
    addOutcrops(content, tile, tileMeters);
}

float NaturePlanner::hash(int x, int z, int salt) const
{
    std::uint32_t value = static_cast<std::uint32_t>(x) * 374761393u + static_cast<std::uint32_t>(z) * 668265263u + static_cast<std::uint32_t>(salt) * 2246822519u;
    value = (value ^ (value >> 13)) * 1274126177u;
    value ^= value >> 16;
    return static_cast<float>(value & 0xffffu) / 65536.0f;
}

float NaturePlanner::noise(double x, double z, int salt) const
{
    const int column = static_cast<int>(std::floor(x));
    const int row = static_cast<int>(std::floor(z));
    float u = static_cast<float>(x - column);
    float v = static_cast<float>(z - row);
    u = u * u * (3.0f - 2.0f * u);
    v = v * v * (3.0f - 2.0f * v);
    const float top = hash(column, row, salt) * (1.0f - u) + hash(column + 1, row, salt) * u;
    const float bottom = hash(column, row + 1, salt) * (1.0f - u) + hash(column + 1, row + 1, salt) * u;
    return top * (1.0f - v) + bottom * v;
}

void NaturePlanner::markWoods(TileContent& content) const
{
    for (const TilePoint& tree : content.trees)
    {
        const int column = static_cast<int>(tree.x * BLOCK_CELLS);
        const int row = static_cast<int>(tree.z * BLOCK_CELLS);
        for (int z = std::max(0, row - WOODS_REACH); z <= std::min(BLOCK_CELLS - 1, row + WOODS_REACH); ++z)
        {
            for (int x = std::max(0, column - WOODS_REACH); x <= std::min(BLOCK_CELLS - 1, column + WOODS_REACH); ++x)
            {
                content.blocked[z * BLOCK_CELLS + x] |= BLOCK_WOODS;
            }
        }
    }
}

void NaturePlanner::addFieldTrees(TileContent& content, const TileId& tile) const
{
    for (int row = 0; row < FIELD_TREE_CELLS; ++row)
    {
        for (int column = 0; column < FIELD_TREE_CELLS; ++column)
        {
            const int worldColumn = tile.x * FIELD_TREE_CELLS + column;
            const int worldRow = tile.y * FIELD_TREE_CELLS + row;
            TilePoint tree;
            tree.x = (static_cast<float>(column) + hash(worldColumn, worldRow, 21)) / FIELD_TREE_CELLS;
            tree.z = (static_cast<float>(row) + hash(worldColumn, worldRow, 22)) / FIELD_TREE_CELLS;
            const std::uint8_t mask = content.blocked[static_cast<int>(tree.z * BLOCK_CELLS) * BLOCK_CELLS + static_cast<int>(tree.x * BLOCK_CELLS)];
            if ((mask & (BLOCK_ALL | BLOCK_WOODS)) != 0)
            {
                continue;
            }
            const float grove = noise(worldColumn / GROVE_SIZE, worldRow / GROVE_SIZE, 23);
            float chance = LONE_TREE_CHANCE + std::max(0.0f, grove - GROVE_LEVEL) * GROVE_DENSITY;
            if ((mask & BLOCK_TREES) != 0)
            {
                chance *= CLEARED_LAND_DENSITY;
            }
            if (hash(worldColumn, worldRow, 24) < chance)
            {
                content.trees.push_back(tree);
            }
        }
    }
}

void NaturePlanner::addOutcrops(TileContent& content, const TileId& tile, double tileMeters) const
{
    for (int row = 0; row < OUTCROP_CELLS; ++row)
    {
        for (int column = 0; column < OUTCROP_CELLS; ++column)
        {
            const int worldColumn = tile.x * OUTCROP_CELLS + column;
            const int worldRow = tile.y * OUTCROP_CELLS + row;
            if (hash(worldColumn, worldRow, 31) >= OUTCROP_CHANCE)
            {
                continue;
            }
            float share = hash(worldColumn, worldRow, 32);
            RockSpot rock;
            while (rock.kind < OUTCROP_KIND_COUNT - 1 && share >= OUTCROP_SHARES[rock.kind])
            {
                share -= OUTCROP_SHARES[rock.kind];
                ++rock.kind;
            }
            rock.center.x = (static_cast<float>(column) + hash(worldColumn, worldRow, 33)) / OUTCROP_CELLS;
            rock.center.z = (static_cast<float>(row) + hash(worldColumn, worldRow, 34)) / OUTCROP_CELLS;
            rock.heading = hash(worldColumn, worldRow, 35) * TURN;
            rock.scale = 0.75f + 0.4f * hash(worldColumn, worldRow, 36);
            const float radius = OUTCROP_RADII[rock.kind] * rock.scale / static_cast<float>(tileMeters);
            if (isOpen(content, rock.center, radius))
            {
                clearAround(content, rock.center, radius);
                content.rocks.push_back(rock);
            }
        }
    }
}

bool NaturePlanner::isOpen(const TileContent& content, const TilePoint& center, float radius) const
{
    // 이웃 타일의 도로나 건물은 알 수 없으므로 타일 안에 온전히 들어가야 한다.
    const int minX = static_cast<int>(std::floor((center.x - radius) * BLOCK_CELLS));
    const int maxX = static_cast<int>(std::floor((center.x + radius) * BLOCK_CELLS));
    const int minZ = static_cast<int>(std::floor((center.z - radius) * BLOCK_CELLS));
    const int maxZ = static_cast<int>(std::floor((center.z + radius) * BLOCK_CELLS));
    if (minX < 0 || minZ < 0 || maxX >= BLOCK_CELLS || maxZ >= BLOCK_CELLS)
    {
        return false;
    }
    for (int z = minZ; z <= maxZ; ++z)
    {
        for (int x = minX; x <= maxX; ++x)
        {
            if ((content.blocked[z * BLOCK_CELLS + x] & (BLOCK_ALL | BLOCK_TREES)) != 0)
            {
                return false;
            }
        }
    }
    return true;
}

void NaturePlanner::clearAround(TileContent& content, const TilePoint& center, float radius) const
{
    const auto isCovered = [&center, radius](const TilePoint& tree)
    {
        return std::hypot(tree.x - center.x, tree.z - center.z) < radius;
    };
    content.trees.erase(std::remove_if(content.trees.begin(), content.trees.end(), isCovered), content.trees.end());
}
