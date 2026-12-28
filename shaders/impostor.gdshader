shader_type spatial;
// 식물을 여러 방향에서 찍어 둔 그림판(tools/bake_nature.py). 항상 화면을 향한다.
// 그림자를 그릴 때는 해가 카메라이므로 같은 방법으로 해 쪽에서 본 모습이 된다.
render_mode cull_disabled, specular_disabled, diffuse_lambert_wrap;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D normal_texture : hint_default_white, filter_linear_mipmap, repeat_disable;
uniform float middle = 1.0;     // 그림 한가운데의 높이(미터)
uniform float brightness = 1.0; // 구울 때 하늘 그늘이 들어가 지도 색보다 어둡다
uniform float is_flat = 0.0;    // 1이면 풀밭처럼 낮고 넓은 것

const float COLUMNS = 8.0;
const vec3 PITCHES = vec3(42.0, 62.0, 86.0);
const float ROWS = 3.0;

varying flat float frame_column;
varying flat float frame_row;

void vertex() {
	vec3 toward_eye = normalize(INV_VIEW_MATRIX[2].xyz);
	float size = length(MODEL_MATRIX[0].xyz);
	vec3 center = (MODEL_MATRIX * vec4(0.0, middle, 0.0, 1.0)).xyz;

	// 모델에서 본 카메라의 방위각과 고도로 그림을 고른다.
	vec3 side = MODEL_MATRIX[0].xyz / size;
	vec3 front = MODEL_MATRIX[2].xyz / size;
	float azimuth = atan(dot(toward_eye, side), dot(toward_eye, front));
	if (toward_eye.y > 0.999) {
		azimuth = atan(dot(-INV_VIEW_MATRIX[1].xyz, side), dot(-INV_VIEW_MATRIX[1].xyz, front));
	}
	frame_column = mod(round(azimuth / TAU * COLUMNS), COLUMNS);
	float pitch = degrees(asin(clamp(toward_eye.y, -1.0, 1.0)));
	frame_row = step((PITCHES.x + PITCHES.y) * 0.5, pitch) + step((PITCHES.y + PITCHES.z) * 0.5, pitch);

	vec3 position = center + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * (VERTEX.y - middle)) * size;
	// 낮은 풀은 그림의 아래쪽이 땅에 묻힌다. 화면에서 보이는 자리는 그대로 두고 풀 높이의 평면으로 옮긴다.
	position += toward_eye * ((center.y - position.y) / max(toward_eye.y, 0.2)) * is_flat;
	if (IN_SHADOW_PASS) {
		// 해를 향한 판이 화면을 향한 판과 엇갈려 제 몸에 그늘을 가르지 않게, 땅에 닿기 전까지 뒤로 민다.
		float room = max(0.0, position.y) / max(toward_eye.y, 0.2);
		position -= toward_eye * min(room, abs(VERTEX.x) * size * 0.7);
	}
	VERTEX = (inverse(MODEL_MATRIX) * vec4(position, 1.0)).xyz;
	NORMAL = normalize((inverse(MODEL_MATRIX) * vec4(toward_eye, 0.0)).xyz);
}

void fragment() {
	vec2 uv = (vec2(frame_column, frame_row) + UV) / vec2(COLUMNS, ROWS);
	vec4 color = texture(albedo_texture, uv);
	float mip = max(0.0, textureQueryLod(albedo_texture, uv).x);
	if (color.a * (1.0 + mip * 0.25) < 0.45) {
		discard;
	}
	vec2 slope = texture(normal_texture, uv).xy * 2.0 - 1.0;
	ALBEDO = min(color.rgb * brightness, vec3(1.0));
	ROUGHNESS = 1.0;
	NORMAL = normalize(vec3(slope, sqrt(max(0.05, 1.0 - dot(slope, slope)))));
}
