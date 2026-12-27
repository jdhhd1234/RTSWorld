shader_type spatial;
render_mode cull_disabled, specular_disabled;

// UV.x가 1이면 가까울 때 건물 모델로 바뀌는 상자이고, UV2가 그 중심이다.
uniform float model_distance = 0.0;
uniform vec3 eye_position;

const float FLOOR_HEIGHT = 3.2;
const float WINDOW_SPACING = 2.8;

varying vec3 view_normal;
varying vec3 meters; // 타일 안의 위치. 화면을 움직여도 창문이 밀리지 않는다
varying vec3 flat_normal;

void vertex() {
	float tile_scale = length(MODEL_MATRIX[0].xyz);
	vec3 center = (MODEL_MATRIX * vec4(UV2.x, 0.0, UV2.y, 1.0)).xyz;
	if (UV.x > 0.5 && distance(eye_position, center) <= model_distance) {
		VERTEX = vec3(UV2.x, 0.0, UV2.y);
	}
	meters = VERTEX * tile_scale;
	flat_normal = NORMAL;
	view_normal = (MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
}

void fragment() {
	vec3 color = pow(COLOR.rgb, vec3(2.2));
	if (model_distance > 0.0 && abs(flat_normal.y) < 0.5) {
		vec2 wall = vec2(dot(meters.xz, normalize(vec2(-flat_normal.z, flat_normal.x))) / WINDOW_SPACING, meters.y / FLOOR_HEIGHT);
		vec2 blur = fwidth(wall) + 0.001;
		vec2 edge = abs(fract(wall) - 0.5);
		vec2 inside = 1.0 - smoothstep(vec2(0.27, 0.24) - blur, vec2(0.27, 0.24) + blur, edge);
		float sharpness = 1.0 - smoothstep(0.35, 0.9, max(blur.x, blur.y));
		color = mix(color, vec3(0.045, 0.06, 0.075), inside.x * inside.y * sharpness * 0.85);
	}
	ALBEDO = color;
	ROUGHNESS = 1.0;
	// 뒷면이라고 엔진이 법선을 뒤집지 않도록 원래 값을 쓴다.
	NORMAL = normalize(view_normal);
}
