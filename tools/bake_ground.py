"""Poly Haven 땅 텍스처의 Blender용 4K 압축 파일을 게임용 이미지로 바꾼다.

blender -b --factory-startup -P tools/bake_ground.py -- <압축 파일이 있는 폴더> <출력 폴더>

색은 4K JPG 그대로 꺼내고, 법선은 4K EXR을 2K PNG(<이름>_normal.png)로 줄인다.
"""
import sys
import tempfile
import zipfile
from pathlib import Path

import bpy

NAMES = ("grass_ground", "gravelly_sand", "rocky_terrain_02")
NORMAL_SIZE = 2048


def convert_normal(source, target):
    image = bpy.data.images.load(str(source))
    image.colorspace_settings.name = "Non-Color"
    image.scale(NORMAL_SIZE, NORMAL_SIZE)
    result = bpy.data.images.new(target.stem, NORMAL_SIZE, NORMAL_SIZE, is_data=True)
    result.pixels = image.pixels[:]
    result.filepath_raw = str(target)
    result.file_format = "PNG"
    result.save()


def main():
    source, output = (Path(path).resolve() for path in sys.argv[sys.argv.index("--") + 1:])
    output.mkdir(parents=True, exist_ok=True)
    for name in NAMES:
        with zipfile.ZipFile(source / f"{name}_4k.blend.zip") as archive, tempfile.TemporaryDirectory() as folder:
            (output / f"{name}.jpg").write_bytes(archive.read(f"textures/{name}_diff_4k.jpg"))
            normal = Path(folder) / "normal.exr"
            normal.write_bytes(archive.read(f"textures/{name}_nor_gl_4k.exr"))
            convert_normal(normal, output / f"{name}_normal.png")
        print("@@", name, flush=True)


main()
