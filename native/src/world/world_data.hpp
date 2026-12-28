#pragma once

#include <godot_cpp/variant/color.hpp>
#include <godot_cpp/variant/rid.hpp>
#include <godot_cpp/variant/string.hpp>
#include <godot_cpp/variant/vector2.hpp>
#include <godot_cpp/variant/vector3.hpp>

#include <cstdint>
#include <string>
#include <vector>

constexpr int MAX_TILE_ZOOM = 14;

// 타일을 나눈 격자에서 무엇을 놓을 수 없는 칸인지 표시한다. 한 칸이 8미터쯤 된다.
constexpr int BLOCK_CELLS = 256;
constexpr std::uint8_t BLOCK_TREES = 1; // 개간지: 나무만 없다
constexpr std::uint8_t BLOCK_ALL = 2;   // 도로, 건물, 물, 기지: 아무것도 없다
constexpr std::uint8_t BLOCK_WOODS = 4; // 막힌 칸이 아니라 숲 바닥이라는 표시

// 세계 좌표(미터, Web Mercator). x는 동쪽, z는 남쪽이 +이다.
struct WorldPoint
{
    double x = 0.0;
    double z = 0.0;
};

struct WorldRect
{
    double minX = 0.0;
    double minZ = 0.0;
    double maxX = 0.0;
    double maxZ = 0.0;
};

struct TileId
{
    int zoom = 0;
    int x = 0;
    int y = 0;
};

// 화면 상태. local은 초점을 원점으로 한 실제 미터이고 x는 동쪽, z는 남쪽이 +이다.
struct ViewState
{
    WorldPoint focus;
    double metersPerUnit = 1.0; // 초점 위도에서 세계 좌표 1이 몇 미터인가
    double viewHeight = 1.0;    // 초점에서 화면 세로가 덮는 미터
    double pitch = 0.0;         // 라디안. 수직으로 내려다보면 pi/2
    double fov = 0.0;           // 세로 시야각, 라디안
    double aspect = 1.0;
    double screenHeight = 1.0;
    double renderScale = 1.0;   // 1미터를 Godot 단위 몇으로 그리는가
};

enum class MapLayer : std::uint8_t
{
    Other,
    Earth,
    Landcover,
    Landuse,
    Water,
    Roads,
    Boundaries,
    Buildings,
    Places
};

enum class GeometryKind : std::uint8_t
{
    Unknown,
    Point,
    Line,
    Polygon
};

// 타일 안 좌표. 0~1이 타일 한 변이다.
struct TilePoint
{
    float x = 0.0f;
    float z = 0.0f;
};

// 타일을 고르게 나눈 격자의 한 칸.
struct GridCell
{
    int column = 0;
    int row = 0;
};

struct MapFeature
{
    MapLayer layer = MapLayer::Other;
    GeometryKind geometry = GeometryKind::Unknown;
    std::string kind;
    std::string name;
    float height = 0.0f;
    int populationRank = 0;
    std::vector<std::vector<TilePoint>> parts;
};

struct AreaStyle
{
    bool visible = false;
    int order = 0;
    bool wooded = false;
    godot::Color color;
};

struct LineStyle
{
    bool visible = false;
    int order = 0;
    float pixels = 0.0f; // 최소 화면 굵기
    float meters = 0.0f; // 실제 굵기
    bool cased = false;
    godot::Color color;
};

struct MeshBuffers
{
    std::vector<godot::Vector3> vertices;
    std::vector<godot::Vector3> normals;
    std::vector<godot::Vector2> widths;     // UV: 반폭(화면 픽셀, 타일 단위)
    std::vector<godot::Vector2> directions; // UV2: 선을 넓힐 방향
    std::vector<godot::Color> colors;
    std::vector<std::int32_t> indices;
};

struct PlaceLabel
{
    godot::String name;
    WorldPoint position;
    int rank = 0;
};

// 건물을 비우고 흙바닥을 까는 원. 캠프와 기지가 들어선다.
struct ClearZone
{
    WorldPoint center;
    double radius = 0.0; // 미터
};

// 모델로 그릴 수 있는 건물 한 채.
struct BuildingSpot
{
    TilePoint center;
    float heading = 0.0f;
    float scaleX = 1.0f;
    float scaleY = 1.0f;
    float scaleZ = 1.0f;
    std::uint8_t model = 0;
};

// 바위 능선 하나.
struct RockSpot
{
    TilePoint center;
    float heading = 0.0f;
    float scale = 1.0f;
    int kind = 0;
};

// 모델로 그리지 않는 건물의 벽 한 면.
struct TileWall
{
    TilePoint from;
    TilePoint to;
    float height = 0.0f; // 미터
};

struct TileRoad
{
    std::vector<TilePoint> points;
    float width = 0.0f; // 미터
};

struct TileContent
{
    bool found = false;
    MeshBuffers ground;
    MeshBuffers buildings;
    std::vector<TilePoint> trees;
    std::vector<std::uint8_t> blocked; // 가장 자세한 타일에만 있다
    std::vector<BuildingSpot> buildingSpots;
    std::vector<RockSpot> rocks;
    // 아래 셋은 가장 자세한 타일에만 있고, 전장을 만들 때(GroundSurvey)만 쓴다.
    std::vector<TileWall> walls;
    std::vector<TileRoad> roads;
    std::vector<std::vector<std::vector<TilePoint>>> water; // 바깥 고리와 구멍들
    std::vector<PlaceLabel> places;
};

enum class TileState : std::uint8_t
{
    Waiting,
    Ready,
    Missing
};

struct TileRecord
{
    TileId id;
    TileState state = TileState::Waiting;
    std::uint64_t lastUsed = 0;
    bool shown = false;
    godot::RID groundMesh;
    godot::RID groundInstance;
    godot::RID buildingMesh;
    godot::RID buildingInstance;
    std::vector<TilePoint> trees;
    std::vector<std::uint8_t> blocked; // 가장 자세한 타일에만 있다
    std::vector<BuildingSpot> buildings;
    std::vector<RockSpot> rocks;
    std::vector<PlaceLabel> places;
};
