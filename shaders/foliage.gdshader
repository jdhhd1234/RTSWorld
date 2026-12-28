shader_type spatial;
render_mode cull_disabled, specular_disabled, diffuse_lambert_wrap;

// 나뭇잎과 풀. 뒷면도 앞면과 같은 법선으로 비춰 카드마다 밝기가 얼룩지지 않게 한다.
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform float brightness = 1.4; // 멀리서 쓰는 그림판과 밝기를 맞춘다

varying vec3 view_normal;

void vertex() {
	view_normal = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec4 color = texture(albedo_texture, UV);
	// 밉맵에서 잎이 얇아지는 만큼 알파를 되살린다.
	float mip = max(0.0, textureQueryLod(albedo_texture, UV).x);
	if (color.a * (1.0 + mip * 0.18) < 0.5) {
		discard;
	}
	ALBEDO = min(color.rgb * brightness, vec3(1.0));
	ROUGHNESS = 1.0;
	BACKLIGHT = ALBEDO * 0.2; // 해를 등진 잎도 빛이 비쳐 밝다
	NORMAL = normalize(view_normal);
}
