shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec3 shallow_color : source_color = vec3(0.14, 0.52, 0.58);
uniform vec3 deep_color : source_color = vec3(0.05, 0.18, 0.30);
uniform vec3 foam_color : source_color = vec3(0.88, 0.94, 0.98);
uniform float wave_speed = 1.1;
uniform float wave_amp = 0.14;

varying vec3 v_world_pos;

float wave_height(vec2 p, float t) {
    float w1 = sin(p.x * 0.35 + t * wave_speed) * cos(p.y * 0.28 + t * wave_speed * 0.8);
    float w2 = sin((p.x + p.y) * 0.7 - t * wave_speed * 1.3) * 0.45;
    return (w1 + w2) * wave_amp;
}

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float h = wave_height(v_world_pos.xz, TIME);
    VERTEX.y += h;

    float hx = wave_height(v_world_pos.xz + vec2(0.5, 0.0), TIME);
    float hz = wave_height(v_world_pos.xz + vec2(0.0, 0.5), TIME);
    NORMAL = normalize(vec3(h - hx, 0.5, h - hz));
}

void fragment() {
    float depth_est = clamp((0.5 - v_world_pos.y * 0.25), 0.0, 1.0);
    vec3 col = mix(shallow_color, deep_color, depth_est);

    float ripple = sin(v_world_pos.x * 2.4 + TIME * 2.2) * cos(v_world_pos.z * 2.1 - TIME * 1.8);
    float foam_band = smoothstep(0.68, 0.95, ripple) * 0.35;
    col = mix(col, foam_color, foam_band);

    ALBEDO = col;
    ROUGHNESS = 0.12;
    METALLIC = 0.1;
    ALPHA = 0.84;
}