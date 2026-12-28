"""Poly Haven의 pine_forest, verdant_trail 묶음(CC0)을 내려받는다.

python -I tools/fetch_nature.py <받을 폴더>
이미 받은 파일은 md5가 맞으면 건너뛴다. 다음 단계는 tools/bake_nature.py다.
"""
import hashlib
import json
import sys
import time
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

API = "https://api.polyhaven.com"
COLLECTIONS = {"pine_forest", "verdant_trail"}
RESOLUTION = "2k"
TEXTURE_MAPS = {"Diffuse", "nor_gl", "Rough"}
MODEL, TEXTURE = 2, 1


def read_url(url):
    request = urllib.request.Request(url, headers={"User-Agent": "asset-fetch/1.0"})
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.read()


def list_files(name, kind):
    """(저장할 상대 경로, 파일 정보) 목록"""
    info = json.loads(read_url(f"{API}/files/{name}"))
    if kind == MODEL:
        blend = info["blend"][RESOLUTION]["blend"]
        files = [(f"models/{name}/{name}.blend", blend)]
        files += [(f"models/{name}/{path}", item) for path, item in blend["include"].items()]
        return files
    if kind == TEXTURE:
        return [(f"textures/{name}_{key}.png", info[key][RESOLUTION]["png"]) for key in TEXTURE_MAPS if key in info]
    return [(f"hdris/{name}.hdr", info["hdri"][RESOLUTION]["hdr"])]


def fetch(root, path, item):
    target = (root / path).resolve()
    if not target.is_relative_to(root):
        raise ValueError(f"폴더 밖의 경로: {path}")
    if target.exists() and hashlib.md5(target.read_bytes()).hexdigest() == item["md5"]:
        return 0
    for attempt in range(3):
        try:
            data = read_url(item["url"])
            if hashlib.md5(data).hexdigest() == item["md5"]:
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes(data)
                return len(data)
        except OSError as error:
            print("재시도", path, error, flush=True)
        time.sleep(2 * (attempt + 1))
    raise RuntimeError(f"받지 못했다: {path}")


def main():
    root = Path(sys.argv[1]).resolve()
    assets = json.loads(read_url(f"{API}/assets"))
    wanted = {name: item["type"] for name, item in assets.items() if COLLECTIONS & set(item.get("collections") or [])}
    files = [entry for name, kind in sorted(wanted.items()) for entry in list_files(name, kind)]
    print(f"에셋 {len(wanted)}개, 파일 {len(files)}개, {sum(item['size'] for _, item in files) / 1e9:.2f} GB", flush=True)
    with ThreadPoolExecutor(6) as pool:
        received = sum(pool.map(lambda entry: fetch(root, *entry), files))
    print(f"받음 {received / 1e9:.2f} GB")


if __name__ == "__main__":
    main()
