shader_type spatial;
// 유닛과 건물이 그려진 뒤에 깊이를 비교하며 칠한다. 깊이를 쓰지 않아 층끼리 깜빡이지 않는다.
render_mode blend_mix, depth_draw_never, cull_disabled;

// 가까이서만 지도 색 위에 덧입힌다. 텍스처가 없으면 흰색이라 색이 그대로다.
uniform sampler2D grass_ground_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D gravelly_sand_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D rocky_terrain_02_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D grass_ground_normal_texture : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D gravelly_sand_normal_texture : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D rocky_terrain_02_normal_texture : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D concrete_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D asphalt_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;

uniform float detail_strength = 0.0; // 3D 전술화면에서만 1

const float TEXTURE_METERS = 5.0;
// native/src/world/map_style.cpp의 색. 이 색으로 땅의 종류를 알아낸다.
const vec3 WOODS_COLOR = vec3(0.44, 0.53, 0.36);
const vec3 SAND_COLOR = vec3(0.76, 0.70, 0.57);
const vec3 CLEARING_COLOR = vec3(0.66, 0.57, 0.44);
const vec3 FARMLAND_COLOR = vec3(0.74, 0.71, 0.50);
const vec3 MILITARY_COLOR = vec3(0.70, 0.61, 0.50);
const float AVERAGE_LOD = 12.0; // 가장 작은 밉맵이 텍스처의 평균색이다

varying vec2 tile_position;
varying float pixel_size;
varying float meter_size;
varying float is_line;

void vertex() {
	float tile_scale = length(MODEL_MATRIX[0].xyz);
	float depth = (PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).w;
	pixel_size = depth * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y) / tile_scale;
	// UV = 반폭(화면 픽셀, 타일 단위). 멀리서는 픽셀 굵기, 가까이서는 실제 굵기가 된다.
	VERTEX.xz += UV2 * max(UV.x * pixel_size, UV.y);
	tile_position = VERTEX.xz;
	meter_size = tile_scale;
	is_line = step(1e-7, UV.y);
}

vec3 detail(sampler2D image, vec2 uv) {
	vec3 average = textureLod(image, uv, AVERAGE_LOD).rgb;
	// 돌려서 더 크게 깐 것을 섞어 바둑판 무늬를 지운다.
	vec2 turned = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * uv * 0.31;
	vec3 mixed = mix(texture(image, uv).rgb, texture(image, turned).rgb, 0.45);
	return mix(vec3(1.0), mixed / max(average, vec3(0.01)), 0.6);
}

float is_color(vec3 map_color, vec3 wanted) {
	return 1.0 - smoothstep(0.02, 0.05, distance(map_color, wanted));
}

// 돌려서 더 크게 깐 것을 섞어 바둑판 무늬를 지운, 사진 그대로의 색
vec3 photo(sampler2D image, vec2 uv, vec2 across, vec2 down) {
	mat2 turn = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * 0.31;
	return mix(textureGrad(image, uv, across, down).rgb, textureGrad(image, turn * uv, turn * across, turn * down).rgb, 0.4);
}

// 서로 다른 방향으로 흐르는 물결을 겹친 수면의 기울기
vec2 waves(vec2 meters) {
	vec2 slope = vec2(0.0);
	slope += vec2(0.8, 0.6) * cos(dot(meters, vec2(0.8, 0.6)) * 0.9 + TIME * 1.1);
	slope += vec2(-0.5, 0.87) * cos(dot(meters, vec2(-0.5, 0.87)) * 1.7 + TIME * 1.6);
	slope += vec2(0.97, -0.26) * cos(dot(meters, vec2(0.97, -0.26)) * 3.1 + TIME * 2.3);
	slope += vec2(0.2, -0.98) * cos(dot(meters, vec2(0.2, -0.98)) * 4.7 + TIME * 2.9);
	return slope;
}

void fragment() {
	// 타일은 이웃과 조금 겹치게 만들어져 있으므로 경계 밖은 버린다.
	vec2 outside = max(-tile_position, tile_position - vec2(1.0));
	if (max(outside.x, outside.y) > pixel_size * 0.5) {
		discard;
	}
	vec3 map_color = COLOR.rgb;
	vec3 slope = vec3(0.0, 0.0, 1.0); // 사진의 법선. xy가 동쪽과 북쪽이다
	float gloss = 0.0;
	vec3 color = pow(map_color, vec3(2.2));
	float near = detail_strength * (1.0 - smoothstep(0.5, 2.0, pixel_size * meter_size));
	float is_water = step(map_color.r + 0.05, map_color.b);
	float road_near = detail_strength * (1.0 - smoothstep(0.8, 3.0, pixel_size * meter_size));
	if (road_near > 0.0 && is_water < 0.5) {
		// 반복 수가 2의 거듭제곱이라 타일 경계에서 무늬가 이어진다.
		vec2 uv = tile_position * exp2(round(log2(meter_size / TEXTURE_METERS)));
		float brightest = max(map_color.r, max(map_color.g, map_color.b));
		float saturation = brightest - min(map_color.r, min(map_color.g, map_color.b));
		// 지도의 도로 색을 가까이서는 아스팔트로 바꾼다.
		float road = is_line * step(0.3, brightest);
		color = mix(color, vec3(0.085, 0.085, 0.09), road * road_near);
		vec3 tint = mix(detail(concrete_texture, uv), detail(asphalt_texture, uv), road);
		color *= mix(vec3(1.0), tint, near);
		// 자연 땅은 지도 색 대신 사진의 색을 쓴다. 활주로처럼 색이 없는 곳만 콘크리트로 남긴다.
		float natural = near * (1.0 - is_line) * smoothstep(0.03, 0.06, saturation);
		if (natural > 0.0) {
			// 풀밭 사진의 넓은 얼룩을 크게 늘려 땅이 섞이는 자리를 정한다.
			vec3 average = textureLod(grass_ground_texture, uv, AVERAGE_LOD).rgb;
			float blotch = dot(texture(grass_ground_texture, uv * 0.0625).rgb, vec3(1.0)) / max(dot(average, vec3(1.0)), 0.01) - 1.0;
			float woods = is_color(map_color, WOODS_COLOR);
			float bare = max(is_color(map_color, SAND_COLOR), max(is_color(map_color, CLEARING_COLOR), is_color(map_color, MILITARY_COLOR)));
			float field = is_color(map_color, FARMLAND_COLOR);
			float rocky = smoothstep(-0.12 - 0.3 * woods, 0.12, blotch) * 0.9 * (1.0 - bare);
			float gravel = max(bare, smoothstep(0.05, 0.25, -blotch) * (0.3 + 0.5 * field) * (1.0 - woods));
			// 땅은 여러 층이 겹쳐 그려지므로 보이지 않을 사진은 읽지 않는다. 갈래 안에서도 밉맵이 맞게 기울기를 먼저 구한다.
			vec2 across = dFdx(uv);
			vec2 down = dFdy(uv);
			vec3 ground = vec3(0.0);
			vec3 bump = vec3(0.5, 0.5, 1.0);
			if (rocky < 0.99 && gravel < 0.99) {
				ground = photo(grass_ground_texture, uv, across, down);
				bump = textureGrad(grass_ground_normal_texture, uv, across, down).xyz;
			}
			if (rocky > 0.01 && gravel < 0.99) {
				ground = mix(ground, photo(rocky_terrain_02_texture, uv * 0.5, across * 0.5, down * 0.5), rocky);
				bump = mix(bump, textureGrad(rocky_terrain_02_normal_texture, uv * 0.5, across * 0.5, down * 0.5).xyz, rocky);
			}
			if (gravel > 0.01) {
				ground = mix(ground, photo(gravelly_sand_texture, uv, across, down), gravel);
				bump = mix(bump, textureGrad(gravelly_sand_normal_texture, uv, across, down).xyz, gravel);
			}
			color = mix(color, ground * mix(1.0, 0.75, woods), natural);
			slope.xy = (bump.xy * 2.0 - 1.0) * natural;
		}
	}
	if (is_water > 0.5 && road_near > 0.0) {
		// 가까이서 본 물은 색을 낮추고 하늘과 해를 비춘다.
		color = mix(color, color * vec3(0.30, 0.42, 0.42), road_near);
		slope.xy = waves(tile_position * meter_size) * 0.035 * near;
		gloss = road_near;
	}
	ALBEDO = color;
	ALPHA = 1.0;
	ROUGHNESS = mix(1.0, 0.12, gloss);
	SPECULAR = 0.5 * gloss;
	slope.z = sqrt(max(0.05, 1.0 - dot(slope.xy, slope.xy)));
	NORMAL = normalize((VIEW_MATRIX * vec4(slope.x, slope.z, -slope.y, 0.0)).xyz);
}
