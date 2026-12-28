# 에셋 내려받기

`assets/`(약 2GB)와 지도 데이터(약 9.7GB)는 저장소에 없다. 저장소를 받은 뒤 이 문서대로 채운다.
명령은 모두 프로젝트 폴더의 PowerShell에서 실행한다.

## 준비물

- Python 3
- Blender 5.2 (자연물과 땅 텍스처를 변환할 때만 쓴다. 자연물 변환은 OptiX를 쓰므로 NVIDIA GPU가 필요하다)
- Godot 4.7.2 .NET 버전

아래 명령은 다음 변수를 쓴다. 경로는 자기 컴퓨터에 맞게 바꾼다. 받은 원본은 프로젝트 폴더 밖에 둔다.

```powershell
$blender = "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
$godot = "C:\Godot\Godot_v4.7.2-stable_mono_win64_console.exe"
$download = "D:\rts-download"
```

## 한눈에 보기

| 위치 | 내용 | 크기 | 받는 방법 |
|---|---|---|---|
| `mapdata/us.pmtiles` | 미국 지도 | 9.7GB | 1번 |
| `assets/models/v2/nature_ph/` | 나무, 풀, 바위 | 1.3GB | 2번 |
| `assets/textures/ground/` | 땅 텍스처 | 145MB | 3번 (일부는 5번) |
| `assets/vfx/flipbooks/` | 폭발, 불, 연기 | 141MB | 4번 |
| 그 밖의 `assets/` | 건물, 유닛, 차량, 소품, 소리, 글꼴 | 약 200MB | 5번 |

## 1. 지도

```powershell
.\tools\fetch_map.ps1
```

이 파일이 없으면 게임이 지도를 열지 못한다.

## 2. 자연물

Poly Haven의 [Pine Forest](https://polyhaven.com/collections/pine_forest)와
[Verdant Trail](https://polyhaven.com/collections/verdant_trail)을 받아 게임용 GLB로 줄인다.

```powershell
python -I tools\fetch_nature.py "$download\nature"
& $blender -b --factory-startup -P tools\bake_nature.py -- "$download\nature" assets\models\v2\nature_ph
```

- 내려받기가 끊기면 같은 명령을 다시 실행한다. 이미 받은 파일은 건너뛴다.
- 일부만 다시 만들려면 명령 끝에 이름을 적는다. 예: `fern_02 moss_01`
- 하나라도 빠지면 자연물을 모두 그리지 않고 Godot 출력에 빠진 이름을 알린다.

## 3. 땅 텍스처

아래 세 페이지에서 해상도 **4K**, 형식 **Blend**를 골라 ZIP으로 받는다.

| 페이지 | 파일 이름 |
|---|---|
| [Grass Ground](https://polyhaven.com/a/grass_ground) | `grass_ground_4k.blend.zip` |
| [Gravelly Sand](https://polyhaven.com/a/gravelly_sand) | `gravelly_sand_4k.blend.zip` |
| [Rocky Terrain 02](https://polyhaven.com/a/rocky_terrain_02) | `rocky_terrain_02_4k.blend.zip` |

세 파일을 압축을 풀지 않고 `$download\ground`에 넣은 뒤 변환한다.

```powershell
& $blender -b --factory-startup -P tools\bake_ground.py -- "$download\ground" assets\textures\ground
```

## 4. 폭발, 불, 연기

[Unity Labs의 무료 VFX 플립북](https://unity.com/kr/blog/engine-platform/free-vfx-image-sequences-flipbooks) 28종을 받아 푼다.

```powershell
python tools\fetch_vfx.py assets\vfx\flipbooks
```

## 5. 자동으로 받을 수 없는 것

아래 파일은 내려받는 스크립트가 없다. 프로젝트 관리자에게 받아 같은 위치에 복사한다.

- `assets/models/v2/`의 `buildings`, `units`, `vehicles`, `props`
- `assets/textures/ground/`의 `concrete.png`, `asphalt.png`
- `assets/vfx/muzzle_flash_sheet.png`
- `assets/shaders/`, `assets/sounds/`, `assets/fonts/`

건물, 차량, 소품 모델이 없으면 상자로 대신 그린다.

## 6. 마무리

C++와 C#을 빌드하고 에셋을 임포트한 뒤 자체 테스트로 확인한다. Godot 에디터는 닫고 실행한다.

```powershell
.\build.ps1
& $godot --headless --path . --import
& $godot --headless --path . res://tests/self_test.tscn
```

마지막 줄에 `self test: 0 failure(s)`가 나오면 된다.

## 출처와 라이선스

- 지도: © OpenStreetMap contributors (ODbL), Protomaps, Natural Earth
- 자연물, 땅 텍스처: [Poly Haven](https://polyhaven.com/license) (CC0)
- 플립북: Unity Labs (CC0)
