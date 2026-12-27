# 코드작성규칙

# Modern C++ 작성규칙(필수로 읽기)

- 스마트 포인터는 진짜 필요할때만 쓰고 가급적 사용하지 않는다.
- std::vector을 가능한 활용한다.
- C언어에 쓰이는 malloc, free, gets_s, scanf같은 문법을 절떄 쓰지 않는다.
- class를 쓸떄는 상속 기반 다형성, 과도한 객체지향 계층 구조, 불필요한 추상화 같은 과도한 OOP요소를 금지하며 오직 class는
의미를 명확히 하기위한 용도로만 사용이 가능하다. .cpp 파일에서는 새로운 class 및 struct의 정의를 원칙적으로 금지한다. 자료형의 정의는 .hpp에 작성하고 .cpp에서는 해당 자료형을 사용하거나 멤버 함수를 구현한다.

- 하나의 class가 비대하게 커지는 God class를 절떄금지한다. 
- RAII와 Move Semantics의 사용을 허락한다.
- operator는 가능한 사용하지 않는다.
- 삼항연산자(`조건 ? a : b`)는 절대 사용하지 않는다. 값을 조건에 따라 고를 때는 기본값을 먼저 정하고 if문으로 바꾼다.
- 프로젝트에서 직접 정의하는 struct는 데이터 보관 용도로만 사용하며, 멤버 함수는 정의하지 않는다. 기능 구현은 class의 멤버 함수에서 담당한다.
- 함수는 반드시 class의 멤버 함수로 작성한다. 전역 함수, namespace에만 속한 함수, .cpp 파일의 static 함수를 금지한다. 내부에서만 쓰는 보조 함수는 private 멤버 함수로 만든다. 단, `main()`이나 GDExtension 진입점 및 등록 함수처럼 외부에서 일반 함수 형태를 요구하는 경우는 예외로 한다.

```cpp
// 금지: class 밖의 함수
void selectLods(const std::array<LodRule, LOD_COUNT>& rules, UnitLodData& units, std::vector<int>& order);

// 허용: class의 멤버 함수
class LodSelector
{
public:
    void selectLods(const std::array<LodRule, LOD_COUNT>& rules, UnitLodData& units);

private:
    std::vector<int> order;
};
```

예제코드(이걸 배껴쓰는게 아니라 이런 스타일로 작성하라는뜻. 여기서 있는 기술적문제까지 배끼라는건 절떄아님.)
```cpp basic_loop.cpp
#include "basic/basic_loop.hpp"
#include "system_3d/system3D.hpp"
#include "PCG_System/assetLoader/asset_loader.hpp"
#include "PCG_System/assetLoader/fbx_loader.hpp"

#include <raylib.h>
#include <iostream>

void MainLoop::mainDraw()
{
    DisableCursor();
    
    SetTargetFPS(60);

    // setting is here
    ModelLoaderAuto loaderAuto;

    /*
    loaderAuto.InitalizeAsset(
        "C:/Users/kym10/Documents/VSCodeProj/PCGEngine/src/asset_test/castle.obj",
        "C:/Users/kym10/Documents/VSCodeProj/PCGEngine/src/asset_test/castle_diffuse.png"
    );
    */

    FBXLoader fbx_loader(
        "C:/Users/kym10/Documents/VSCodeProj/PCGEngine/src/asset_test/fbx_test/Fanal_Laurisilva_Tree_dtre_Raw/Fanal_Laurisilva_Tree_dtre_Raw.fbx"
    );

    // Camera3D
    Camera3D camsetting = basic3d.Basic3DCamSetting();

    // Main game loop
    while (!WindowShouldClose())    // Detect window close button or ESC key
    {
        // Update
        //----------------------------------------------------------------------------------
        UpdateCamera(&camsetting, CAMERA_FREE);
        // TODO: Update your variables here
        //----------------------------------------------------------------------------------

        // Draw
        //----------------------------------------------------------------------------------
        BeginDrawing();

            ClearBackground(RAYWHITE);

            basic3d.Draw3DStartEnd(camsetting, loaderAuto, fbx_loader);

            // [FOR DEBUG] std::cout << camsetting.position.x << camsetting.position.y << camsetting.position.z;

        EndDrawing();
        //----------------------------------------------------------------------------------
    }

    // loaderAuto.DisalbeAsset();
}
```

```hpp basic_loop.hpp
#pragma once
#include "system_3d/system3D.hpp"

class MainLoop
{
public:
    void mainDraw();

private:
    Basic3D basic3d;
};
```

```hpp basic_window.hpp
#pragma once
#include <raylib.h>

class BasicWindow
{
public:

    BasicWindow(const int screenWidth, const int screenHeight)
    {
        InitWindow(screenWidth, screenHeight, "Basic PCG");
    }

    ~BasicWindow()
    {
        CloseWindow();
    }

    // 복사 금지
    BasicWindow(const BasicWindow&) = delete;
    BasicWindow& operator=(const BasicWindow&) = delete;

    // 이동 금지
    BasicWindow(BasicWindow&&) = delete;
    BasicWindow& operator=(BasicWindow&&) = delete;
};
```

```cpp system3D.cpp
#include "system_3d/system3D.hpp"
#include "./PCG_System/assetLoader/asset_loader.hpp"
#include "./PCG_System/assetLoader/fbx_loader.hpp"

#include <raylib.h>
#include <raymath.h>

void Basic3D::Draw3DStartEnd(Camera3D camera, ModelLoaderAuto& loaderAuto, FBXLoader& fbx_loader)
{
    Material defaultMaterial = LoadMaterialDefault();
    defaultMaterial.maps[MATERIAL_MAP_DIFFUSE].color = RED; // 붉은색 큐브

    Matrix rotation = MatrixRotateY((float)GetTime());
    Matrix translation = MatrixTranslate(0.0f, 0.0f, 0.0f);
    Matrix transform = MatrixMultiply(rotation, translation);

    BeginMode3D(camera);
    
        // loaderAuto.DrawAsset({0.0f, 0.0f, 0.0f}, 1.0f, WHITE);
        DrawMesh(fbx_loader.CreateFBX(), defaultMaterial, transform);
        DrawGrid(1000, 10.0f);

    EndMode3D();
}

Camera3D Basic3D::Basic3DCamSetting()
{
    // Define the camera to look into our 3d world
    Camera3D camera = { 0 };
    camera.position = Vector3{ 10.0f, 10.0f, 10.0f }; // Camera position
    camera.target = Vector3{ 0.0f, 0.0f, 0.0f };      // Camera looking at point
    camera.up = Vector3{ 0.0f, 1.0f, 0.0f };          // Camera up vector (rotation towards target)
    camera.fovy = 45.0f;                                // Camera field-of-view Y
    camera.projection = CAMERA_PERSPECTIVE;             // Camera projection type

    return camera;
}
```

```hpp system3D.hpp
#pragma once

struct Camera3D;

class ModelLoaderAuto;
class FBXLoader;

// 기초적 3D 동작을 하는 클래스.
class Basic3D
{
public:
    // 이 함수는 기초3D화면에 관한 세팅을 하는 함수입니다. 
    Camera3D Basic3DCamSetting();

    // 이 함수는 mainLoop에서 3D를 그려주는걸 선언해주는 함수 입니다.
    void Draw3DStartEnd(Camera3D camera, ModelLoaderAuto& loaderAuto, FBXLoader& fbx_loader);
};
```

# Modern C# 작성규칙
- class는 기능 구현, 상태 관리, 기능의 명확한 분리를 위한 용도로 사용한다.
- 상속 기반 다형성, 과도한 객체지향 계층 구조, 불필요한 추상화를 금지한다.
- 클래스는 특별한 이유가 없는 한 sealed class로 선언한다.
- struct는 데이터 보관 용도로만 사용하며 직접 정의한 멤버 함수를 포함하지 않는다.
- 하나의 클래스가 비대하게 커지는 God Class를 절대 금지한다.
- List<T>와 배열(T[])을 적극적으로 활용한다.
- 함수는 반드시 클래스의 멤버 메서드로 작성한다. 최상위 문장(Top-level Statements)과 지역 함수(Local Functions)는 사용하지 않는다.
- 내부에서만 사용하는 보조 메서드는 private으로 선언한다.
- 삼항연산자(조건 ? a : b)는 절대 사용하지 않는다. 기본값을 먼저 정하고 if문으로 변경한다.
- 사용자 정의 연산자 오버로딩은 가급적 사용하지 않는다.
- 인터페이스, 추상 클래스, 디자인 패턴은 실질적인 필요성이 있을 때만 사용한다.
- static 클래스와 메서드는 인스턴스 상태가 필요 없는 경우에만 사용한다.
- LINQ, 람다 표현식, 델리게이트의 불필요한 사용을 지양한다. 특히 성능에 민감한 반복 연산에서는 명시적인 반복문을 우선 사용한다.
- var보다 명시적인 자료형 선언을 우선한다.
- unsafe 코드 및 포인터는 C++ 네이티브 코어 연동 등 필요한 경우에만 사용한다.
- IDisposable과 using을 통한 명시적 자원 수명 관리를 허용한다.
- 게임 루프 및 성능에 민감한 구간에서는 불필요한 객체 생성, Boxing, 메모리 할당을 최소화한다.
- 하나의 .cs 파일에는 원칙적으로 하나의 주요 클래스 또는 구조체만 정의한다.
- 중괄호는 Allman Style로 작성한다.

```cs UnitData.cs
namespace RTSWorld.Simulation
{
    public struct UnitData
    {
        public int Id;

        public double PositionX;
        public double PositionY;
        public double PositionZ;

        public float MoveSpeed;
        public float Health;

        public bool IsActive;
    }
}
```

```cs UnitMovement.cs
namespace RTSWorld.Simulation
{
    public sealed class UnitMovement
    {
        public void UpdateMovement(UnitData[] units, float deltaTime)
        {
            for (int i = 0; i < units.Length; i++)
            {
                if (!units[i].IsActive)
                {
                    continue;
                }

                MoveUnit(ref units[i], deltaTime);
            }
        }

        private void MoveUnit(ref UnitData unit, float deltaTime)
        {
            unit.PositionX += unit.MoveSpeed * deltaTime;
        }
    }
}
```

```cs UnitManager
using System.Collections.Generic;

namespace RTSWorld.Simulation
{
    public sealed class UnitManager
    {
        private readonly List<UnitData> units =
            new List<UnitData>();

        public void CreateUnit(int id, double x, double z)
        {
            UnitData unit = new UnitData();

            unit.Id = id;
            unit.PositionX = x;
            unit.PositionY = 0.0;
            unit.PositionZ = z;

            unit.MoveSpeed = 5.0f;
            unit.Health = 100.0f;
            unit.IsActive = true;

            units.Add(unit);
        }

        public int GetUnitCount()
        {
            return units.Count;
        }

        public void ClearUnits()
        {
            units.Clear();
        }
    }
}
```

# C++ / C# 역할 분담

## C++ (핵심 고성능 연산 언어)
- Vulkan / Forward+
- 대규모 엔티티 처리
- 월드 스트리밍
- 지형 및 공간 분할
- 대규모 경로 탐색
- 물리 및 충돌 처리
- LOD / Culling
- 병렬 연산 시스템

## C# (주 개발 언어)
- UI / UX
- 게임 규칙
- 시나리오 편집기
- 진영 및 외교
- 스크립트 시스템
- 게임 세션 관리
- 유닛 명령 처리
- 모딩 시스템