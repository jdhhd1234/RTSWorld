"""Unity Labs의 연기, 불, 폭발 플립북(CC0) 28종을 내려받아 푼다.

python tools/fetch_vfx.py <받을 폴더>
출처: https://unity.com/kr/blog/engine-platform/free-vfx-image-sequences-flipbooks
"""
import io
import sys
import urllib.request
import zipfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = "https://unity3d.com/files/labs/downloads/vfx/assets01"
NAMES = """
CandleSmoke01 Cloud01 Cloud02 Cloud03 Cloud04 DiscSmoke01 Explosion00 Explosion01 Explosion01-light
Explosion01-light-nofire Explosion01-nofire Explosion02 Explosion02HD FireBall01 FireBall02 FireBall03
FireBall04 Flame02 Flame02-temperature Flame03 Flame03-hollow SmallFlame01 SmallFlame01-mini
SmallFlame01-smaller WispySmoke01 WispySmoke02 WispySmoke03 WispySmoke03b
""".split()
# 폴더 이름만 압축 파일 이름과 다른 것
FOLDERS = {name: f"{name}-temperature" for name in ("SmallFlame01", "SmallFlame01-mini", "SmallFlame01-smaller")}
IMAGES = {".tga", ".exr", ".png"}


def fetch(name, folder):
    request = urllib.request.Request(f"{ROOT}/{FOLDERS.get(name, name)}/{name}-flipbooks.zip", headers={"User-Agent": "asset-fetch/1.0"})
    with urllib.request.urlopen(request, timeout=60) as response:
        archive = zipfile.ZipFile(io.BytesIO(response.read()))
    target = folder / name
    target.mkdir(parents=True, exist_ok=True)
    files = []
    for entry in archive.infolist():
        # 압축 파일 안의 폴더 이름은 믿지 않고 파일 이름만 쓴다.
        path = Path(entry.filename)
        if entry.is_dir() or path.suffix.lower() not in IMAGES or path.name.startswith("."):
            continue
        (target / path.name).write_bytes(archive.read(entry))
        files.append(path.name)
    return name, files


def main():
    folder = Path(sys.argv[1])
    with ThreadPoolExecutor(6) as pool:
        for name, files in pool.map(lambda name: fetch(name, folder), NAMES):
            if not files:
                raise RuntimeError(f"그림이 없다: {name}")
            print(name, *files)


if __name__ == "__main__":
    main()
