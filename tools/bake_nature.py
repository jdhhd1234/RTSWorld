"""tools/fetch_nature.py가 받은 원본을 게임용 GLB로 굽는다.

blender -b --factory-startup -P tools/bake_nature.py -- <받은 폴더> <출력 폴더> [이름 ...] [--keep-boards]

원본마다 GLB 하나를 만들어 텍스처를 한 번만 담는다. 안에는 변형마다 노드가 있다.
    <변형>_lod0, _lod1, _lod2   삼각형을 줄인 메시
    <변형>_impostor            여러 방향에서 찍은 그림판(shaders/impostor.gdshader)
"""
import math
import re
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

# impostor.gdshader의 COLUMNS, PITCHES와 같아야 한다.
COLUMNS = 8
PITCHES = (42.0, 62.0, 86.0)
KEEPS_BOARDS = "--keep-boards" in sys.argv  # 앞서 찍은 그림판을 다시 쓰고 메시만 줄인다
FOLIAGE = re.compile("twig|leaves|grass|shrub|fern|moss_01$")
LEAF_TRIANGLES = 5  # 솎기 전에 잎 한 장을 이만큼까지 줄인다
MAX_CARD_SCALES = (3.0, 4.0, 5.0)  # 단계마다 남은 잎을 키우는 한도. 멀리서 볼수록 커도 티가 나지 않는다


def tree(objects, triangles, texture=2048, **options):
    return {"objects": objects, "budgets": [triangles, 7000, 2500], "frame": 256, "texture": texture} | options


def sapling(objects, **options):
    return {"objects": objects, "budgets": [6000, 2000, 900], "frame": 128, "texture": 1024, **options}


def plants(sources, count, radius, scale, frame=192):
    """작은 풀은 빽빽하게 심어 한 덩어리로 만든다."""
    return {"patch": (sources, count, radius, scale), "budgets": [5000, 1200, 500], "frame": frame, "texture": 1024}


def solid(objects, budgets, texture=1024, **options):
    return {"objects": objects, "budgets": budgets, "frame": 0, "texture": texture, **options}


def patch(sources, count, radius, scale, budgets, texture=1024):
    """작은 것들을 원 안에 흩어 한 덩어리로 만든다."""
    return {"patch": (sources, count, radius, scale), "budgets": budgets, "frame": 0, "texture": texture}


ABC = ("a", "b", "c")
PINE_TINT = (0.9, 1.25, 0.8)  # 원본은 잎을 투과한 빛으로 초록을 낸다
MODELS = {
    "fir_tree_01": tree({v: f"fir_tree_01_{v}_LOD2" for v in ABC}, 45000, sink=0.9),
    "pine_tree_01": tree({v: f"pine_tree_01_{v}_LOD2" for v in ABC}, 90000, sink=0.9, tint=PINE_TINT),
    "fir_sapling_medium": tree({v: f"fir_sapling_medium_{v}_LOD2" for v in ABC}, 15000, 1024),
    "pine_sapling_medium": tree({v: f"pine_sapling_medium_{v}_LOD2" for v in ABC}, 30000, 1024, tint=PINE_TINT),
    "jacaranda_tree": tree({"a": "jacaranda_tree_LOD1"}, 150000, budgets=[150000, 40000, 12000], scales=(2.0, 2.0, 2.5)),
    "island_tree_01": tree({"a": "island_tree_01_LOD1"}, 60000),
    "tree_small_02": tree({"a": "tree_small_02_LOD1"}, 45000),
    "fir_sapling": sapling({v: f"fir_sapling_{v}" for v in ABC}),
    "pine_sapling_small": sapling({v: f"pine_sapling_small_{v}" for v in ABC}, tint=PINE_TINT),
    "shrub_02": sapling({v: f"shrub_02_{v}_LOD0" for v in "abcd"}),
    "shrub_01": plants([f"shrub_01_{v}_LOD0" for v in "abcdef"], 26, 0.8, 1.7),
    "shrub_03": plants([f"shrub_03_{v}_LOD0" for v in "abcd"], 26, 0.8, 1.7),
    "shrub_04": plants([f"shrub_04_{v}_LOD0" for v in "abcd"], 26, 0.8, 1.7),
    "fern_02": plants([f"fern_02_{v}" for v in "abcd"], 11, 1.0, 1.1),
    "grass_medium_01": plants([f"grass_medium_01_geonodes_{v}_LOD0" for v in ("large_a", "mid_a", "mid_b", "mid_c", "tall_a", "tall_b", "tall_c")], 170, 1.2, 1.6),
    "grass_medium_02": plants([f"grass_medium_02_{v}" for v in "abcde"], 110, 1.2, 1.2),
    "moss_01": plants([f"moss_01_{v}_LOD0" for v in ("a", "c", "f", "tall_a", "tall_b")], 1500, 0.7, 3.0),
    "boulder_01": solid({"a": "boulder_01_LOD3"}, [4000, 500], 2048),
    "coast_rocks_05": solid({"a": "coast_rocks_05_LOD3"}, [9000, 1200], 2048),
    "sand_rocks_small_01": solid({"a": "sand_rocks_small_01_LOD3"}, [9000, 1500], 2048),
    "rock_moss_set_01": solid({f"{i}": f"rock_moss_set_01_rock{i:02}" for i in range(1, 7)}, [3500, 400], 2048),
    "rock_moss_set_02": solid({f"{i}": f"rock_moss_set_02_rock{i:02}" for i in range(7, 14)}, [2500, 300], 2048),
    "rock_07": patch(["rock_07_LOD3"], 9, 1.1, 1.8, [4000, 700]),
    "rock_09": patch(["rock_09_LOD3"], 14, 1.0, 2.6, [4000, 700]),
    "stone_01": patch(["stone_01_LOD3"], 14, 1.0, 2.6, [4000, 700]),
    "coastal_cliff_02": solid({"a": "coastal_cliff_02_LOD3"}, [30000, 5000], 2048, ridge=True),
    "coastal_cliff_04": solid({"a": "coastal_cliff_04_LOD3"}, [40000, 7000], 2048, ridge=True),
    "mountainside": solid({"a": "mountainside_LOD3"}, [16000, 2500], 2048, ridge=True),
    "rock_face_01": solid({"a": "rock_face_01"}, [12000, 2000], 2048, ridge=True),
    "rock_face_02": solid({"a": "rock_face_02"}, [12000, 2000], 2048, ridge=True),
    "dead_tree_trunk": solid({"a": "dead_tree_trunk"}, [4000, 500]),
    "dead_tree_trunk_02": solid({"a": "dead_tree_trunk_02_LOD3"}, [5000, 700]),
    "dry_branches_medium_01": patch([f"dry_branches_medium_01_{v}" for v in ABC], 6, 0.9, 1.3, [5000, 1200]),
    "tree_stump_01": solid({"a": "tree_stump_01"}, [5000, 600]),
    "tree_stump_02": solid({"a": "tree_stump_02"}, [5000, 600]),
    "pine_roots": solid({v: f"pine_roots_{v}" for v in "ab"}, [5000, 700]),
    "root_cluster_01": solid({"a": "root_cluster_01"}, [8000, 1200]),
    "root_cluster_02": solid({"a": "root_cluster_02_a"}, [8000, 1200]),
    "single_root": solid({"a": "single_root_LOD3"}, [3000, 500]),
}


# ---------- 메시를 numpy로 ----------

def read_mesh(source):
    """(꼭짓점, 삼각형의 꼭짓점, 삼각형 모서리의 UV, 삼각형의 재질 번호, 재질 이름들)"""
    mesh = source.data.copy()
    mesh.transform(source.matrix_world)
    mesh.calc_loop_triangles()
    count = len(mesh.loop_triangles)
    points = np.empty(len(mesh.vertices) * 3, np.float32)
    mesh.vertices.foreach_get("co", points)
    corners = np.empty(count * 3, np.int32)
    mesh.loop_triangles.foreach_get("vertices", corners)
    loops = np.empty(count * 3, np.int32)
    mesh.loop_triangles.foreach_get("loops", loops)
    slots = np.empty(count, np.int32)
    mesh.loop_triangles.foreach_get("material_index", slots)
    names = [slot.material.name if slot.material else "" for slot in source.material_slots]
    uv = np.zeros((count * 3, 2), np.float32)
    fallback = mesh.uv_layers[active_uv(mesh)].name if mesh.uv_layers else ""
    for index, name in enumerate(names or [""]):
        used = np.repeat(slots == index, 3)
        wanted = [MATERIAL_UV.get(name, ""), fallback, "UVMap", "uv_map"]
        attribute = next((mesh.attributes[key] for key in wanted if key and key in mesh.attributes), None)
        if attribute is None:
            if used.any() and name:
                raise RuntimeError(f"UV가 없다: {source.name} {name} {[a.name for a in mesh.attributes]}")
            continue
        uv[used] = read_uv(attribute)[(loops if attribute.domain == "CORNER" else corners)[used]]
    bpy.data.meshes.remove(mesh)
    return points.reshape(-1, 3), corners.reshape(-1, 3), uv.reshape(-1, 3, 2), slots, names


def read_uv(attribute):
    """Geometry Nodes가 만든 메시는 UV를 3차원 벡터 속성으로 갖고 있다."""
    size = 3 if attribute.data_type == "FLOAT_VECTOR" else 2
    values = np.empty(len(attribute.data) * size, np.float32)
    attribute.data.foreach_get("vector", values)
    return values.reshape(-1, size)[:, :2]


def active_uv(mesh):
    for index, layer in enumerate(mesh.uv_layers):
        if layer.active_render:
            return index
    return 0


def join(parts):
    points, corners, uv, slots, names = [], [], [], [], []
    base = 0
    for part in parts:
        for name in part[4]:
            if name not in names:
                names.append(name)
        remap = np.array([names.index(name) for name in part[4]] or [0], np.int32)
        points.append(part[0])
        corners.append(part[1] + base)
        uv.append(part[2])
        slots.append(remap[np.minimum(part[3], len(remap) - 1)])
        base += len(part[0])
    return np.concatenate(points), np.concatenate(corners), np.concatenate(uv), np.concatenate(slots), names


def move(part, matrix):
    rotation = np.array(matrix.to_3x3(), np.float32)
    return (part[0] @ rotation.T + np.array(matrix.translation, np.float32), *part[1:])


def select(part, mask):
    used, corners = np.unique(part[1][mask], return_inverse=True)
    return part[0][used], corners.reshape(-1, 3).astype(np.int32), part[2][mask], part[3][mask], part[4]


def components(corners, count):
    """삼각형마다 붙어 있는 덩어리의 번호"""
    parent = np.arange(count)
    while True:
        lowest = parent[corners].min(axis=1)
        updated = parent.copy()
        for side in range(3):
            np.minimum.at(updated, corners[:, side], lowest)
        updated = updated[updated]
        if np.array_equal(updated, parent):
            break
        parent = updated
    return np.unique(parent[corners[:, 0]], return_inverse=True)[1]


def thin(part, budget, max_scale, random):
    """잎을 솎고, 덮는 넓이가 비슷하게 남도록 남은 잎을 키운다."""
    if len(part[1]) <= budget:
        return part
    # 잎 한 장을 이루는 삼각형부터 줄여야 같은 예산으로 잎을 많이 남긴다.
    per_leaf = len(part[1]) / (components(part[1], len(part[0])).max() + 1)
    if per_leaf > LEAF_TRIANGLES * 1.5:
        part = decimate(part, max(budget / len(part[1]), LEAF_TRIANGLES / per_leaf))
        if len(part[1]) <= budget:
            return part
    points, corners = part[0], part[1]
    group = components(corners, len(points))
    sizes = np.bincount(group)
    edges = points[corners]
    areas = np.bincount(group, np.linalg.norm(np.cross(edges[:, 1] - edges[:, 0], edges[:, 2] - edges[:, 0]), axis=1)) + 1e-9
    extent = np.zeros(len(sizes))
    np.maximum.at(extent, group, np.ptp(edges, axis=1).max(axis=1))
    # 넓고 삼각형이 적은 잎이 뽑힐 확률이 높다. 줄기처럼 큰 덩어리를 먼저 뽑는다.
    order = np.argsort(np.log(random.random(len(sizes)) + 1e-12) / (areas * areas / sizes) * areas.mean() ** 2)[::-1]
    is_stem = extent > np.median(extent) * 6.0
    stems = np.flatnonzero(is_stem)[np.argsort(-extent[is_stem])]
    stems = stems[np.cumsum(sizes[stems]) <= budget * 0.4]
    leaves = order[~is_stem[order]]
    leaves = leaves[np.cumsum(sizes[leaves]) <= max(budget - sizes[stems].sum(), sizes[leaves[0]])]
    kept = np.zeros(len(sizes), bool)
    kept[stems] = True
    kept[leaves] = True
    grows = np.zeros(len(sizes), bool)
    grows[leaves] = True
    scale = min(max_scale, math.sqrt(areas[~is_stem].sum() / areas[leaves].sum()))
    owner = np.zeros(len(points), np.int64)
    owner[corners.ravel()] = np.repeat(group, 3)
    total = np.maximum(np.bincount(owner, minlength=len(sizes)), 1)
    center = np.stack([np.bincount(owner, points[:, axis], len(sizes)) / total for axis in range(3)], 1)[owner]
    grown = np.where(grows[owner][:, None], center + (points - center) * scale, points).astype(np.float32)
    grown[:, 2] = np.maximum(grown[:, 2], points[:, 2].min())
    return select((grown, *part[1:]), kept[group])


def decimate(part, ratio):
    source = build_object("simplify", part, {})
    modifier = source.modifiers.new("decimate", "DECIMATE")
    modifier.ratio = ratio
    bpy.context.view_layer.update()
    evaluated = source.evaluated_get(bpy.context.evaluated_depsgraph_get())
    copy = bpy.data.objects.new("copy", bpy.data.meshes.new_from_object(evaluated))
    result = read_mesh(copy)
    bpy.data.objects.remove(copy)
    bpy.data.objects.remove(source)
    return (*result[:4], part[4])


def simplify(part, budget, detail=80):
    """잔가지를 버리고 나머지를 합쳐 줄인다."""
    if len(part[1]) <= budget:
        return part
    group = components(part[1], len(part[0]))
    sizes = np.bincount(group)
    order = np.argsort(-sizes)
    kept = np.zeros(len(sizes), bool)
    kept[order[:max(1, int(np.searchsorted(np.cumsum(sizes[order]), budget * detail)))]] = True
    part = select(part, kept[group])
    if len(part[1]) <= budget:
        return part
    result = decimate(part, budget / len(part[1]))
    if len(result[1]) > budget * 1.5 and detail > 2:
        # 따로 떨어진 조각이 많으면 합쳐도 줄지 않으므로 조각을 더 버리고 다시 한다.
        return simplify(part, budget, detail // 4)
    return result


def reduce(part, budget, max_scale, random):
    """잎은 솎고 나머지는 합쳐서 budget 가까이 줄인다."""
    if len(part[1]) <= budget:
        return part
    leafy = np.isin(part[3], [i for i, name in enumerate(part[4]) if FOLIAGE.search(name)])
    if leafy.all():
        return thin(part, budget, max_scale, random)
    if not leafy.any():
        return simplify(part, budget)
    wood = simplify(select(part, ~leafy), budget // 4)
    return join([wood, thin(select(part, leafy), budget - len(wood[1]), max_scale, random)])


def build_object(name, part, materials):
    points, corners, uv, slots, names = part
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(points))
    mesh.vertices.foreach_set("co", points.ravel())
    mesh.loops.add(len(corners) * 3)
    mesh.loops.foreach_set("vertex_index", corners.ravel())
    mesh.polygons.add(len(corners))
    mesh.polygons.foreach_set("loop_start", np.arange(0, len(corners) * 3, 3, np.int32))
    for material in names:
        mesh.materials.append(materials.get(material))
    mesh.polygons.foreach_set("material_index", slots)
    mesh.polygons.foreach_set("use_smooth", np.ones(len(corners), bool))
    layer = mesh.uv_layers.new(name="UVMap")
    layer.uv.foreach_set("vector", uv.ravel())
    mesh.update(calc_edges=True)
    result = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(result)
    return result


# ---------- 재질 ----------

MATERIAL_UV = {}  # 재질이 색 텍스처를 읽는 UV 속성 이름


def find_images(material):
    """재질의 색, 투명도, 법선 이미지"""
    found = {}
    words = {"diff": re.compile("_diff[_.]"), "alpha": re.compile("_alpha[_.]"), "normal": re.compile("_nor_gl[_.]")}
    nodes = [node for node in material.node_tree.nodes if node.type == "TEX_IMAGE" and node.image]
    for key, word in words.items():
        best = None
        for node in nodes:
            file = node.image.name
            if not word.search(file) or "_dry_" in file or "dead" in file and "dead" not in material.name:
                continue
            # 줄기 재질에는 껍질 텍스처가 함께 섞여 있으므로 이름이 더 길게 맞는 쪽을 쓴다.
            score = sum(token in file for token in material.name.split("_"))
            if best is None or score > best[0]:
                best = (score, node)
        if best:
            found[key] = best[1].image
            if key == "diff":
                MATERIAL_UV[material.name] = find_uv(best[1])
    return found


def find_uv(node):
    """텍스처 노드가 읽는 UV 이름. 기본 UV면 빈 문자열이다."""
    while node.type in ("TEX_IMAGE", "REROUTE", "MAPPING") and node.inputs[0].is_linked:
        node = node.inputs[0].links[0].from_node
    return getattr(node, "attribute_name", "") or getattr(node, "uv_map", "")


def read_image(image, size):
    copy = image.copy()
    copy.scale(size, max(1, size * image.size[1] // image.size[0]))
    pixels = np.empty(len(copy.pixels), np.float32)
    copy.pixels.foreach_get(pixels)
    pixels = pixels.reshape(copy.size[1], copy.size[0], 4)
    if copy.is_float and copy.colorspace_settings.name == "sRGB":
        # 16비트 색 이미지는 Blender가 선형으로 풀어서 준다.
        color = np.clip(pixels[..., :3], 0.0, 1.0)
        pixels[..., :3] = np.where(color <= 0.0031308, color * 12.92, 1.055 * color ** (1 / 2.4) - 0.055)
    bpy.data.images.remove(copy)
    return pixels


def save_image(name, pixels, folder, is_data):
    height, width = pixels.shape[:2]
    image = bpy.data.images.new(name, width, height, alpha=True, is_data=is_data)
    image.alpha_mode = "CHANNEL_PACKED"
    image.pixels.foreach_set(pixels.astype(np.float32).ravel())
    image.filepath_raw = str(folder / f"{name}.png")
    image.file_format = "PNG"
    image.save()
    image.pack()
    return image


def spread_color(pixels):
    """투명한 곳에 가까운 색을 번지게 해 밉맵의 검은 테두리를 막는다."""
    color, solid = pixels[..., :3].copy(), pixels[..., 3] > 0.3
    if not solid.any():
        return pixels
    average = color[solid].mean(axis=0)
    for step in (1, 2, 4, 8, 16):
        for axis, shift in ((0, step), (0, -step), (1, step), (1, -step)):
            near = np.roll(solid, shift, axis) & ~solid
            color[near] = np.roll(color, shift, axis)[near]
            solid = solid | near
    color[~solid] = average
    return np.concatenate([color, pixels[..., 3:]], axis=2)


def link_image(nodes, links, image, target):
    node = nodes.new("ShaderNodeTexImage")
    node.image = image
    links.new(node.outputs["Color"], target)
    return node


def create_material(source, size, tint, folder):
    """색, 투명도, 법선만 남긴 재질. glTF로 내보내고 그림판을 찍을 때도 쓴다."""
    images = find_images(source)
    if "diff" not in images:
        raise RuntimeError(f"색 텍스처가 없다: {source.name}")
    is_leaf = bool(FOLIAGE.search(source.name))
    color = read_image(images["diff"], size)
    if is_leaf:
        if "alpha" in images:
            color[..., 3] = read_image(images["alpha"], size)[..., 0]
        color[..., :3] = np.minimum(color[..., :3] * tint, 1.0)
        color = spread_color(color)
    else:
        color[..., 3] = 1.0
    material = bpy.data.materials.new(f"{source.name}_game")
    material.use_nodes = True
    material.use_backface_culling = not is_leaf
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.95
    shader.inputs["Specular IOR Level"].default_value = 0.2
    node = link_image(nodes, links, save_image(f"{source.name}_color", color, folder, False), shader.inputs["Base Color"])
    if is_leaf:
        clip = nodes.new("ShaderNodeMath")
        clip.operation = "GREATER_THAN"
        clip.inputs[1].default_value = 0.5
        links.new(node.outputs["Alpha"], clip.inputs[0])
        links.new(clip.outputs[0], shader.inputs["Alpha"])
    elif "normal" in images:
        bump = nodes.new("ShaderNodeNormalMap")
        links.new(bump.outputs[0], shader.inputs["Normal"])
        pixels = read_image(images["normal"], size)
        link_image(nodes, links, save_image(f"{source.name}_normal", pixels, folder, True), bump.inputs["Color"])
    return material


# ---------- 그림판 ----------

def show_normals(material):
    """카메라 기준 법선을 색으로 내보내게 바꾸고, 되돌릴 연결을 돌려준다."""
    nodes, links = material.node_tree.nodes, material.node_tree.links
    output = next(node for node in nodes if node.type == "OUTPUT_MATERIAL")
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    geometry = nodes.new("ShaderNodeNewGeometry")
    turn = nodes.new("ShaderNodeVectorTransform")
    turn.vector_type, turn.convert_from, turn.convert_to = "NORMAL", "WORLD", "CAMERA"
    links.new(geometry.outputs["Normal"], turn.inputs[0])
    pack = nodes.new("ShaderNodeVectorMath")
    pack.operation = "MULTIPLY_ADD"
    pack.inputs[1].default_value = (0.5, 0.5, -0.5)  # Blender의 카메라 공간은 앞쪽이 +z다
    pack.inputs[2].default_value = (0.5, 0.5, 0.5)
    links.new(turn.outputs[0], pack.inputs[0])
    glow = nodes.new("ShaderNodeEmission")
    links.new(pack.outputs[0], glow.inputs["Color"])
    clear = nodes.new("ShaderNodeBsdfTransparent")
    mix = nodes.new("ShaderNodeMixShader")
    links.new(clear.outputs[0], mix.inputs[1])
    links.new(glow.outputs[0], mix.inputs[2])
    mix.inputs[0].default_value = 1.0
    if shader.inputs["Alpha"].is_linked:
        links.new(shader.inputs["Alpha"].links[0].from_socket, mix.inputs[0])
    links.new(mix.outputs[0], output.inputs["Surface"])


def show_colors(material):
    nodes, links = material.node_tree.nodes, material.node_tree.links
    output = next(node for node in nodes if node.type == "OUTPUT_MATERIAL")
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    links.new(shader.outputs[0], output.inputs["Surface"])


def setup_render():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    preferences = bpy.context.preferences.addons["cycles"].preferences
    preferences.compute_device_type = "OPTIX"
    preferences.get_devices()
    for device in preferences.devices:
        device.use = device.type == "OPTIX"
    scene.cycles.device = "GPU"
    scene.cycles.samples = 48
    scene.cycles.use_denoising = False
    scene.cycles.transparent_max_bounces = 64
    scene.cycles.max_bounces = 3
    scene.render.resolution_percentage = 100
    scene.render.use_persistent_data = True
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    world = bpy.data.worlds.new("white")
    world.use_nodes = True
    next(node for node in world.node_tree.nodes if node.type == "BACKGROUND").inputs[0].default_value = (1.0, 1.0, 1.0, 1.0)
    scene.world = world
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.type = "ORTHO"
    camera.data.clip_end = 1000.0
    scene.collection.objects.link(camera)
    scene.camera = camera
    return camera


def shoot(camera, half_width, half_height, middle, frame, view, folder):
    """8방향 x 3각도를 한 장에 모은다."""
    scene = bpy.context.scene
    scene.view_settings.view_transform = view
    frame_width, frame_height = frame
    scene.render.resolution_x, scene.render.resolution_y = frame
    camera.data.ortho_scale = 2.0 * max(half_width, half_height)
    atlas = np.zeros((frame_height * len(PITCHES), frame_width * COLUMNS, 4), np.float32)
    path = str(folder / "frame.png")
    for row, pitch in enumerate(PITCHES):
        for column in range(COLUMNS):
            # Godot에서 azimuth 0은 모델의 +Z(=Blender -Y) 쪽에서 보는 것이다.
            azimuth, tilt = column * math.tau / COLUMNS, math.radians(pitch)
            back = Vector((math.sin(azimuth) * math.cos(tilt), -math.cos(azimuth) * math.cos(tilt), math.sin(tilt)))
            camera.matrix_world = Matrix.Translation(Vector((0.0, 0.0, middle)) + back * 200.0) @ (
                Matrix.Rotation(azimuth, 4, "Z") @ Matrix.Rotation(math.pi / 2 - tilt, 4, "X"))
            scene.render.filepath = path
            bpy.ops.render.render(write_still=True)
            image = bpy.data.images.load(path)
            pixels = np.empty(len(image.pixels), np.float32)
            image.pixels.foreach_get(pixels)
            bpy.data.images.remove(image)
            # Blender 이미지는 아래 줄부터다. 첫 각도를 그림의 맨 위 줄에 둔다.
            top = (len(PITCHES) - 1 - row) * frame_height
            atlas[top:top + frame_height, column * frame_width:(column + 1) * frame_width] = pixels.reshape(frame_height, frame_width, 4)
    return spread_color(atlas)


def load_board(name, folder):
    image = bpy.data.images.load(str(folder / f"{name}.png"))
    image.colorspace_settings.name = "Non-Color"
    pixels = np.empty(len(image.pixels), np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(image.size[1], image.size[0], 4)
    bpy.data.images.remove(image)
    return pixels


def create_impostor(name, part, materials, camera, frame_width, folder):
    points = part[0]
    middle = float(points[:, 2].max()) * 0.5
    radius = float(np.hypot(points[:, 0], points[:, 1]).max()) * 1.02
    tall = max(middle * math.cos(math.radians(p)) + radius * math.sin(math.radians(p)) for p in PITCHES) * 1.02
    frame_height = min(frame_width * 2, max(frame_width, int(math.ceil(frame_width * tall / radius / 64.0)) * 64))
    half_width = max(radius, tall * frame_width / frame_height)
    half_height = half_width * frame_height / frame_width
    if KEEPS_BOARDS:
        return create_board(name, load_board(f"{name}_impostor_color", folder), load_board(f"{name}_impostor_normal", folder),
            half_width, half_height, middle, folder)
    target = build_object("target", part, materials)
    colors = shoot(camera, half_width, half_height, middle, (frame_width, frame_height), "Standard", folder)
    for material in materials.values():
        show_normals(material)
    normals = shoot(camera, half_width, half_height, middle, (frame_width, frame_height), "Raw", folder)
    for material in materials.values():
        show_colors(material)
    bpy.data.objects.remove(target)
    normals[..., 3] = 1.0

    return create_board(name, colors, normals, half_width, half_height, middle, folder)


def create_board(name, colors, normals, half_width, half_height, middle, folder):
    board = bpy.data.materials.new(f"{name}_impostor")
    board.use_nodes = True
    nodes, links = board.node_tree.nodes, board.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    color = link_image(nodes, links, save_image(f"{name}_impostor_color", colors, folder, False), shader.inputs["Base Color"])
    clip = nodes.new("ShaderNodeMath")
    clip.operation = "GREATER_THAN"
    clip.inputs[1].default_value = 0.5
    links.new(color.outputs["Alpha"], clip.inputs[0])
    links.new(clip.outputs[0], shader.inputs["Alpha"])
    bump = nodes.new("ShaderNodeNormalMap")
    links.new(bump.outputs[0], shader.inputs["Normal"])
    link_image(nodes, links, save_image(f"{name}_impostor_normal", normals, folder, True), bump.inputs["Color"])
    low, high = middle - half_height, middle + half_height
    corners = np.array([[-half_width, 0, low], [half_width, 0, low], [half_width, 0, high], [-half_width, 0, high]], np.float32)
    uv = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], np.float32)
    triangles = np.array([[0, 1, 2], [0, 2, 3]], np.int32)
    return corners, triangles, uv[triangles], np.zeros(2, np.int32), [board.name], board


# ---------- 모델 하나 ----------

def center_on_ground(part):
    low, high = part[0].min(axis=0), part[0].max(axis=0)
    return move(part, Matrix.Translation((-(low[0] + high[0]) * 0.5, -(low[1] + high[1]) * 0.5, -low[2])))


def stand_tree(part, sink):
    """나무는 밑동을 원점에 둔다. 함께 스캔된 흙덩이(sink 미터)는 땅에 묻는다."""
    points = part[0]
    base = points[points[:, 2] < points[:, 2].min() + 0.3].mean(axis=0)
    part = move(part, Matrix.Translation((-base[0], -base[1], -points[:, 2].min() - sink)))
    return select(part, part[0][:, 2][part[1]].max(axis=1) > 0.0)


def make_ridge(part):
    """앞면만 있는 절벽을 등을 맞대 붙여 어느 쪽에서 봐도 막힌 바위 능선으로 만든다."""
    part = center_on_ground(part)
    depth = float(np.ptp(part[0][:, 1]))
    front = move(part, Matrix.Translation((0.0, -depth * 0.22, 0.0)))
    back = move(part, Matrix.Translation((0.0, depth * 0.22, 0.0)) @ Matrix.Rotation(math.pi, 4, "Z"))
    return center_on_ground(join([front, back]))


def scatter(sources, count, radius, scale, random):
    parts = [center_on_ground(read_mesh(bpy.data.objects[name])) for name in sources]
    placed = []
    for index in range(count):
        distance = radius * math.sqrt((index + 0.3) / count)
        angle = index * 2.39996 + random.random() * 0.5
        size = scale * (0.75 + 0.5 * random.random())
        placed.append(move(parts[index % len(parts)],
            Matrix.Translation((distance * math.cos(angle), distance * math.sin(angle), 0.0))
            @ Matrix.Rotation(random.random() * math.tau, 4, "Z") @ Matrix.Scale(size, 4)))
    return join(placed)


def bake(name, options, source_root, output_root, work):
    bpy.ops.wm.open_mainfile(filepath=str(source_root / "models" / name / f"{name}.blend"), use_scripts=False)
    random = np.random.default_rng(7)
    MATERIAL_UV.clear()
    originals = {material.name: material for material in bpy.data.materials if material.node_tree}
    for material in originals.values():
        find_images(material)
    if "patch" in options:
        parts = {"a": scatter(*options["patch"], random)}
    else:
        parts = {variant: read_mesh(bpy.data.objects[object_name]) for variant, object_name in options["objects"].items()}
    for variant, part in parts.items():
        if options.get("ridge"):
            parts[variant] = make_ridge(part)
        elif options["frame"] and "patch" not in options:
            parts[variant] = stand_tree(part, options.get("sink", 0.0))
        else:
            parts[variant] = center_on_ground(part)
    used = {part[4][slot] for part in parts.values() for slot in np.unique(part[3])}
    materials = {material: create_material(originals[material], options["texture"], options.get("tint", (1.0, 1.0, 1.0)), work) for material in sorted(used)}
    for scene_object in list(bpy.data.objects):
        bpy.data.objects.remove(scene_object)

    camera = setup_render() if options["frame"] else None
    results = []
    for variant, part in parts.items():
        boards = []
        if options["frame"]:
            board = create_impostor(f"{name}_{variant}", part, materials, camera, options["frame"], work)
            boards.append((f"{variant}_impostor", board[:5], {board[4][0]: board[5]}))
        for lod, budget in enumerate(options["budgets"]):
            boards.append((f"{variant}_lod{lod}", reduce(part, budget, options.get("scales", MAX_CARD_SCALES)[lod], random), materials))
        for node, reduced, node_materials in boards:
            results.append(build_object(node, reduced, node_materials))
            size = np.ptp(reduced[0], axis=0)
            print(f"@@ {name} {node}: {len(part[1])} -> {len(reduced[1])}, {size[0]:.1f} x {size[1]:.1f} x {size[2]:.1f} m", flush=True)
            results[-1].hide_render = True
    bpy.ops.object.select_all(action="DESELECT")
    for result in results:
        result.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(output_root / f"{name}.glb"), use_selection=True, export_yup=True, export_animations=False)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:]
    source_root, output_root = Path(arguments[0]).resolve(), Path(arguments[1]).resolve()
    names = [name for name in arguments[2:] if not name.startswith("--")] or list(MODELS)
    output_root.mkdir(parents=True, exist_ok=True)
    for name in names:
        work = source_root / "work" / name
        work.mkdir(parents=True, exist_ok=True)
        bake(name, MODELS[name], source_root, output_root, work)
    print("@@ 끝")


main()
