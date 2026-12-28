shader_type spatial;
// 연기, 불, 폭발의 연속 그림(플립북) 한 장면. 항상 화면을 향한다.
// 인스턴스 색은 그림에 곱하고, INSTANCE_CUSTOM은 (장면 번호, 회전 또는 좌우 뒤집기, 밝기, 불투명도)이다.
render_mode blend_premul_alpha, depth_draw_never, cull_disabled, unshaded, shadows_disabled, fog_disabled;

uniform sampler2D sheet : source_color, filter_linear, repeat_disable;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec2 grid = vec2(1.0);
uniform float frame_count = 1.0;
uniform bool has_alpha = true;   // false면 검은 바탕에 그린 불이다
uniform bool is_rooted = false;  // true면 그림의 아래쪽이 제자리에 붙는다(불길, 연기 기둥)
uniform float softness = 1.2;    // 벽과 만나는 곳을 이 거리(미터)만큼 흐린다

varying flat vec4 look;
varying float view_depth;

void vertex() {
	look = INSTANCE_CUSTOM;
	vec2 corner = VERTEX.xy;
	if (is_rooted) {
		corner.y += 0.45;
		corner.x *= sign(look.y - 0.5);
	} else {
		float angle = look.y * TAU;
		corner = mat2(vec2(cos(angle), sin(angle)), vec2(-sin(angle), cos(angle))) * corner;
	}
	vec2 size = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz));
	vec4 center = VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0);
	center.xy += corner * size;
	POSITION = PROJECTION_MATRIX * center;
	// 연기는 납작한 판이 아니라 덩어리다. 화면의 자리는 그대로 두고 깊이만 앞면으로 당겨 벽에 덜 잘리게 한다.
	center.z += size.y * 0.35;
	view_depth = -center.z;
	vec4 front = PROJECTION_MATRIX * center;
	POSITION.z = front.z / front.w * POSITION.w;
}

vec4 read_frame(float index, vec2 uv) {
	index = mod(index, frame_count);
	vec2 cell = vec2(mod(index, grid.x), floor(index / grid.x));
	vec2 margin = 0.5 * grid / vec2(textureSize(sheet, 0));
	return texture(sheet, (cell + clamp(uv, margin, 1.0 - margin)) / grid);
}

void fragment() {
	// 이웃한 두 장면을 섞어 느리게 틀어도 끊기지 않게 한다.
	vec4 color = mix(read_frame(floor(look.x), UV), read_frame(floor(look.x) + 1.0, UV), fract(look.x));
	float cover = color.a;
	vec3 light = color.rgb * color.a;
	if (!has_alpha) {
		light = color.rgb;
		cover = max(color.r, max(color.g, color.b)) * 0.6;
	}
	// 붉게 타는 부분만 더 밝힌다.
	light *= COLOR.rgb * (1.0 + look.z * smoothstep(0.05, 0.4, color.r - color.b));
	// 뒤집힌 깊이: 0이 가장 멀다.
	vec4 behind = INV_PROJECTION_MATRIX * vec4(0.0, 0.0, textureLod(depth_texture, SCREEN_UV, 0.0).r, 1.0);
	float fade = look.w * smoothstep(0.0, softness, -behind.z / behind.w - view_depth);
	ALBEDO = light * fade;
	ALPHA = cover * fade;
}
