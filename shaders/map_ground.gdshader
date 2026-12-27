shader_type spatial;
// 유닛과 건물이 그려진 뒤에 깊이를 비교하며 칠한다. 깊이를 쓰지 않아 층끼리 깜빡이지 않는다.
render_mode blend_mix, depth_draw_never, cull_disabled, specular_disabled;

// 가까이서만 지도 색 위에 덧입힌다. 텍스처가 없으면 흰색이라 색이 그대로다.
uniform sampler2D grass_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D dirt_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D concrete_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D asphalt_texture : source_color, repeat_enable, filter_linear_mipmap_anisotropic, hint_default_white;

uniform float detail_strength = 0.0; // 3D 전술화면에서만 1

const float TEXTURE_METERS = 5.0;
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

void fragment() {
	// 타일은 이웃과 조금 겹치게 만들어져 있으므로 경계 밖은 버린다.
	vec2 outside = max(-tile_position, tile_position - vec2(1.0));
	if (max(outside.x, outside.y) > pixel_size * 0.5) {
		discard;
	}
	vec3 map_color = COLOR.rgb;
	vec3 color = pow(map_color, vec3(2.2));
	float near = detail_strength * (1.0 - smoothstep(0.15, 0.9, pixel_size * meter_size));
	float is_water = step(map_color.r + 0.05, map_color.b);
	float road_near = detail_strength * (1.0 - smoothstep(0.8, 3.0, pixel_size * meter_size));
	if (road_near > 0.0 && is_water < 0.5) {
		// 반복 수가 2의 거듭제곱이라 타일 경계에서 무늬가 이어진다.
		vec2 uv = tile_position * exp2(round(log2(meter_size / TEXTURE_METERS)));
		float brightest = max(map_color.r, max(map_color.g, map_color.b));
		float saturation = brightest - min(map_color.r, min(map_color.g, map_color.b));
		float grass = smoothstep(-0.02, 0.03, map_color.g - max(map_color.r, map_color.b));
		float dirt = (1.0 - grass) * smoothstep(0.09, 0.14, saturation);
		vec3 tint = mix(detail(concrete_texture, uv), detail(dirt_texture, uv), dirt);
		tint = mix(tint, detail(grass_texture, uv), grass);
		tint *= mix(vec3(1.0), vec3(0.72, 0.80, 0.62), grass);
		// 지도의 도로 색을 가까이서는 아스팔트로 바꾼다.
		float road = is_line * step(0.3, brightest);
		color = mix(color, vec3(0.085, 0.085, 0.09), road * road_near);
		tint = mix(tint, detail(asphalt_texture, uv), road);
		color *= mix(vec3(1.0), tint, near);
	}
	ALBEDO = color;
	ALPHA = 1.0;
	ROUGHNESS = 1.0;
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
}
