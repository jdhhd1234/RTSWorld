#pragma once

#include "world_data.hpp"

#include <vector>

// 부대 규모. C#의 Echelon과 순서가 같아야 한다.
enum class Echelon : std::uint8_t
{
    ArmyGroup,
    Corps,
    Division,
    Brigade,
    Battalion,
    Company,
    Platoon,
    Squad,
    Team
};
constexpr int ECHELON_COUNT = 9;

// 병과. C#의 Branch와 순서가 같아야 한다.
enum class Branch : std::uint8_t
{
    Infantry,
    Armor,
    Mechanized,
    Artillery,
    Creature
};
constexpr int BRANCH_COUNT = 5;

// 3D로 그리는 개체. C#의 모델 목록과 순서가 같아야 한다.
enum class ElementKind : std::uint8_t
{
    Infantry,
    Engineer,
    Zombie,
    Boomer,
    Fester,
    Tank,
    FightingVehicle,
    Howitzer,
    Truck
};
constexpr int ELEMENT_KIND_COUNT = 9;
constexpr int FIRST_VEHICLE_KIND = 5;

// 부대 번호가 각 배열의 색인이다.
struct ForceData
{
    std::vector<WorldPoint> positions;
    std::vector<Echelon> echelons;
    std::vector<Branch> branches;
    std::vector<float> headings; // 라디안. 0이면 남쪽(+z)을 본다
    std::vector<std::uint8_t> losses;  // 잃은 자리(ElementSlot 번호)마다 비트 하나
    std::vector<std::uint8_t> engaged; // 1이면 전장(CrowdSystem)이 대신 그린다
};

// 조 안에서 한 개체의 자리. forward와 side는 미터.
struct ElementSlot
{
    ElementKind kind = ElementKind::Infantry;
    float forward = 0.0f;
    float side = 0.0f;
};
