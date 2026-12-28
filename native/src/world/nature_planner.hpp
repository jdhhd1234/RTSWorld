#pragma once

#include "geo_projection.hpp"

// 큰 바위 모델의 반지름(미터). scripts/View/NatureCatalog.cs의 Outcrop 모델과 순서가 같아야 한다.
constexpr int OUTCROP_KIND_COUNT = 5;

// 지도에는 숲의 윤곽만 있으므로 숲 바닥 표시, 들판의 나무 무리, 바위 능선의 자리를 정한다.
// 자리는 타일 번호로만 정해져 화면(NatureDrawer)과 전장(GroundSurvey)이 같은 결과를 얻는다.
class NaturePlanner
{
public:
    // 도로, 건물, 물이 모두 content.blocked에 표시된 뒤에 부른다.
    void plan(TileContent& content, const TileId& tile, double tileMeters) const;
    // 0~1의 고정된 난수
    float hash(int x, int z, int salt) const;
    // 0~1로 완만하게 바뀌는 값. 타일 경계에서도 이어지도록 세계 전체의 칸 번호를 넣는다.
    float noise(double x, double z, int salt) const;

private:
    void markWoods(TileContent& content) const;
    void addFieldTrees(TileContent& content, const TileId& tile) const;
    void addOutcrops(TileContent& content, const TileId& tile, double tileMeters) const;
    bool isOpen(const TileContent& content, const TilePoint& center, float radius) const;
    void clearAround(TileContent& content, const TilePoint& center, float radius) const;
};
