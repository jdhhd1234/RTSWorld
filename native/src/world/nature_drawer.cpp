#include "nature_drawer.hpp"

#include <algorithm>
#include <cmath>

constexpr float TREE_FADE_START = 0.75f; // 이 비율부터 나무를 줄여 갑자기 사라지지 않게 한다
constexpr double TREE_MARGIN = 26.0;     // 화면 밖에 밑동이 있어도 우듬지나 그림자는 보인다
constexpr double ROCK_MARGIN = 50.0;
// 1미터가 이만큼의 픽셀보다 크게 보이면 솎지 않고 모두 메시로 그린다.
// 축척 막대가 20 m로 표시되는 가장 먼 화면(초점에서 4.4픽셀)의 위쪽 모서리가 2.1픽셀이다.
constexpr float FULL_DETAIL = 2.0f;
constexpr float LOD_STEP = 0.3f;         // 다음 메시로 넘어가는 크기의 비율
constexpr float MIN_PIXELS = 2.5f;       // FULL_DETAIL보다 먼 곳에서 이보다 작으면 그리지 않는다
constexpr int COVER_CELLS = 1024;        // 타일 한 변을 나눈 수. 한 칸이 2미터쯤 된다
constexpr int OBJECT_CELLS = 340;        // 한 칸이 6미터쯤 된다
constexpr float COVER_MIN_PIXELS = 1.5f; // 1미터가 이보다 작게 보이면 그리지 않는다
constexpr float OBJECT_MIN_PIXELS = 1.2f;
constexpr double CONIFER_REGION = 14.0;  // 침엽수림과 활엽수림이 바뀌는 크기. 타일 하나를 이만큼 나눈다
constexpr double COVER_PATCH = 7.0;      // 풀밭의 짙고 옅은 얼룩 크기(칸)
constexpr double OBJECT_PATCH = 8.0;
constexpr float TURN = 6.2831853f;

void NatureDrawer::addModel(int group, const NatureModel& model)
{
    groups[group].push_back(model);
}

void NatureDrawer::begin()
{
    for (std::vector<NatureModel>& models : groups)
    {
        for (NatureModel& model : models)
        {
            for (InstanceBuffer& buffer : model.lods)
            {
                buffer.clear();
            }
        }
    }
}

void NatureDrawer::addTile(const TileRecord& record, const GroundView& view, double treeDistance)
{
    const WorldRect rect = projection.tileRect(record.id);
    if (!record.trees.empty() && view.distanceTo(rect) < treeDistance)
    {
        addTrees(record, rect, view, treeDistance);
    }
    addRocks(record, rect, view);
    if (!record.blocked.empty())
    {
        addScatter(record, rect, view, COVER_CELLS, COVER_MIN_PIXELS, true);
        addScatter(record, rect, view, OBJECT_CELLS, OBJECT_MIN_PIXELS, false);
    }
}

void NatureDrawer::finish()
{
    for (std::vector<NatureModel>& models : groups)
    {
        for (NatureModel& model : models)
        {
            for (InstanceBuffer& buffer : model.lods)
            {
                buffer.upload();
            }
        }
    }
}

int NatureDrawer::countIn(int group) const
{
    int count = 0;
    for (const NatureModel& model : groups[group])
    {
        for (const InstanceBuffer& buffer : model.lods)
        {
            count += buffer.getCount();
        }
    }
    return count;
}

int NatureDrawer::getTreeCount() const
{
    return countIn(static_cast<int>(NatureGroup::Conifer)) + countIn(static_cast<int>(NatureGroup::Broadleaf));
}

int NatureDrawer::getCount() const
{
    int count = 0;
    for (int group = 0; group < NATURE_GROUP_COUNT; ++group)
    {
        count += countIn(group);
    }
    return count;
}

void NatureDrawer::add(NatureGroup group, float choice, double pixelsPerMeter, InstancePose pose)
{
    std::vector<NatureModel>& models = groups[static_cast<int>(group)];
    if (!models.empty())
    {
        addTo(models[static_cast<std::size_t>(choice * static_cast<float>(models.size()))], pixelsPerMeter, pose);
    }
}

void NatureDrawer::addTo(NatureModel& model, double pixelsPerMeter, InstancePose& pose)
{
    pose.scale *= model.scale;
    const float pixels = static_cast<float>(pixelsPerMeter) * model.size * pose.scale;
    const bool isFar = pixelsPerMeter < FULL_DETAIL;
    if (isFar && pixels < MIN_PIXELS)
    {
        return;
    }
    std::size_t lastMesh = model.lods.size() - 1;
    if (model.hasBoard)
    {
        --lastMesh;
    }
    std::size_t lod = 0;
    float limit = model.nearPixels;
    while (lod < lastMesh && pixels < limit)
    {
        ++lod;
        limit *= LOD_STEP;
    }
    if (model.hasBoard && isFar)
    {
        lod = model.lods.size() - 1;
    }
    model.lods[lod].add(pose);
}

void NatureDrawer::addTrees(const TileRecord& record, const WorldRect& rect, const GroundView& view, double maxDistance)
{
    const ViewState& state = view.getState();
    const double size = rect.maxX - rect.minX;
    for (std::size_t i = 0; i < record.trees.size(); ++i)
    {
        const TilePoint& tree = record.trees[i];
        WorldPoint point;
        point.x = rect.minX + tree.x * size;
        point.z = rect.minZ + tree.z * size;
        const WorldRect place = view.rectAt(point);
        const double distance = view.distanceTo(place);
        if (distance > maxDistance || !view.isVisible(place, TREE_MARGIN))
        {
            continue;
        }
        const int seed = static_cast<int>(i);
        const float random = planner.hash(seed, record.id.x, record.id.y);
        const float fade = static_cast<float>(1.0 - distance / maxDistance) / (1.0f - TREE_FADE_START);
        InstancePose pose;
        pose.x = static_cast<float>((point.x - state.focus.x) * state.metersPerUnit);
        pose.z = static_cast<float>((point.z - state.focus.z) * state.metersPerUnit);
        pose.heading = random * TURN;
        pose.scale = (0.75f + 0.5f * planner.hash(seed, record.id.y, 6)) * std::min(fade, 1.0f);
        // 같은 종류끼리 모여 자라고 경계에서는 섞인다.
        const float region = planner.noise((record.id.x + tree.x) * CONIFER_REGION, (record.id.y + tree.z) * CONIFER_REGION, 7);
        NatureGroup group = NatureGroup::Broadleaf;
        if (region + 0.3f * (random - 0.5f) > 0.42f)
        {
            group = NatureGroup::Conifer;
        }
        add(group, planner.hash(seed, record.id.y, 5), view.pixelsPerMeter(distance), pose);
    }
}

void NatureDrawer::addRocks(const TileRecord& record, const WorldRect& rect, const GroundView& view)
{
    std::vector<NatureModel>& models = groups[static_cast<int>(NatureGroup::Outcrop)];
    const ViewState& state = view.getState();
    for (const RockSpot& rock : record.rocks)
    {
        WorldPoint point;
        point.x = rect.minX + rock.center.x * (rect.maxX - rect.minX);
        point.z = rect.minZ + rock.center.z * (rect.maxZ - rect.minZ);
        const WorldRect place = view.rectAt(point);
        if (rock.kind >= static_cast<int>(models.size()) || !view.isVisible(place, ROCK_MARGIN))
        {
            continue;
        }
        InstancePose pose;
        pose.x = static_cast<float>((point.x - state.focus.x) * state.metersPerUnit);
        pose.z = static_cast<float>((point.z - state.focus.z) * state.metersPerUnit);
        pose.heading = rock.heading;
        pose.scale = rock.scale;
        addTo(models[rock.kind], view.pixelsPerMeter(view.distanceTo(place)), pose);
    }
}

void NatureDrawer::addScatter(const TileRecord& record, const WorldRect& rect, const GroundView& view, int cells, float minPixels, bool isCover)
{
    const double maxDistance = view.pixelsPerMeter(1.0) / minPixels;
    if (view.distanceTo(rect) > maxDistance)
    {
        return;
    }
    const double fullDistance = view.pixelsPerMeter(1.0) / FULL_DETAIL;
    const double fadeRange = (maxDistance - fullDistance) * 0.3;
    // 화면에 보이면서 충분히 가까운 칸만 돈다.
    const ViewState& state = view.getState();
    const WorldRect seen = view.visibleBounds();
    const double reach = maxDistance / state.metersPerUnit;
    const double cellSize = (rect.maxX - rect.minX) / cells;
    const int firstColumn = std::max(0, static_cast<int>((std::max(seen.minX, state.focus.x - reach) - rect.minX) / cellSize));
    const int lastColumn = std::min(cells - 1, static_cast<int>((std::min(seen.maxX, state.focus.x + reach) - rect.minX) / cellSize));
    const int firstRow = std::max(0, static_cast<int>((std::max(seen.minZ, state.focus.z - reach) - rect.minZ) / cellSize));
    const int lastRow = std::min(cells - 1, static_cast<int>((std::min(seen.maxZ, state.focus.z + reach) - rect.minZ) / cellSize));
    for (int row = firstRow; row <= lastRow; ++row)
    {
        for (int column = firstColumn; column <= lastColumn; ++column)
        {
            const std::uint8_t mask = record.blocked[(row * BLOCK_CELLS / cells) * BLOCK_CELLS + column * BLOCK_CELLS / cells];
            if ((mask & BLOCK_ALL) != 0)
            {
                continue;
            }
            // 난수와 얼룩이 타일 경계에서 끊기지 않게 세계 전체의 칸 번호를 쓴다.
            GridCell cell;
            cell.column = record.id.x * cells + column;
            cell.row = record.id.y * cells + row;
            NatureGroup group = NatureGroup::Grass;
            bool isUsed = false;
            if (isCover)
            {
                isUsed = chooseCover(cell, (mask & BLOCK_WOODS) != 0, group);
            }
            else
            {
                isUsed = chooseObject(cell, mask, group);
            }
            if (!isUsed)
            {
                continue;
            }
            WorldPoint point;
            point.x = rect.minX + (column + planner.hash(cell.column, cell.row, 1)) * cellSize;
            point.z = rect.minZ + (row + planner.hash(cell.column, cell.row, 2)) * cellSize;
            const WorldRect place = view.rectAt(point);
            const double distance = view.distanceTo(place);
            // 사라지는 거리를 하나씩 다르게 해 끝이 원호로 끊기지 않고 점점 드물어지게 한다.
            const double limit = maxDistance - (maxDistance - fullDistance) * 0.7 * planner.hash(cell.column, cell.row, 12);
            if (distance > limit || !view.isVisible(place, 3.0))
            {
                continue;
            }
            const float fade = std::min(1.0f, static_cast<float>((limit - distance) / fadeRange));
            InstancePose pose;
            pose.x = static_cast<float>((point.x - state.focus.x) * state.metersPerUnit);
            pose.z = static_cast<float>((point.z - state.focus.z) * state.metersPerUnit);
            pose.heading = planner.hash(cell.column, cell.row, 3) * TURN;
            pose.scale = (0.7f + 0.6f * planner.hash(cell.column, cell.row, 4)) * fade;
            add(group, planner.hash(cell.column, cell.row, 5), view.pixelsPerMeter(distance), pose);
        }
    }
}

bool NatureDrawer::chooseCover(const GridCell& cell, bool isWoods, NatureGroup& group) const
{
    const float density = planner.noise(cell.column / COVER_PATCH, cell.row / COVER_PATCH, 8);
    const float choice = planner.hash(cell.column, cell.row, 9);
    if (!isWoods)
    {
        group = NatureGroup::Grass;
        return choice < density * density * 1.3f;
    }
    if (choice < 0.28f * density)
    {
        group = NatureGroup::Fern;
        return true;
    }
    if (choice < 0.34f * density)
    {
        group = NatureGroup::Moss;
        return true;
    }
    group = NatureGroup::Grass;
    return choice > 0.78f;
}

bool NatureDrawer::chooseObject(const GridCell& cell, std::uint8_t mask, NatureGroup& group) const
{
    // 얼룩이 짙은 곳에 몰아 놓아 고르게 뿌린 티가 나지 않게 한다.
    const float density = 0.35f + 1.3f * planner.noise(cell.column / OBJECT_PATCH, cell.row / OBJECT_PATCH, 10);
    float choice = planner.hash(cell.column, cell.row, 11) / density;
    // 묶음마다 칸을 차지할 확률: 덤불, 묘목, 자갈, 바위, 통나무, 뿌리와 그루터기, 잔가지
    std::array<float, 7> chances = { 0.110f, 0.020f, 0.035f, 0.016f, 0.003f, 0.003f, 0.004f };
    if ((mask & BLOCK_WOODS) != 0)
    {
        chances = { 0.110f, 0.120f, 0.015f, 0.025f, 0.030f, 0.045f, 0.050f };
    }
    else if ((mask & BLOCK_TREES) != 0)
    {
        chances = { 0.040f, 0.004f, 0.006f, 0.002f, 0.0f, 0.001f, 0.0f };
    }
    constexpr std::array<NatureGroup, 7> ORDER = { NatureGroup::Shrub, NatureGroup::Sapling, NatureGroup::Stone, NatureGroup::Boulder,
        NatureGroup::Log, NatureGroup::Root, NatureGroup::Litter };
    for (std::size_t i = 0; i < chances.size(); ++i)
    {
        if (choice < chances[i])
        {
            group = ORDER[i];
            return true;
        }
        choice -= chances[i];
    }
    return false;
}
