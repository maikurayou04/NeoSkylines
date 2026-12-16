shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;

uniform vec3 grass_color : source_color = vec3(0.22, 0.46, 0.25);
uniform vec3 dirt_color : source_color = vec3(0.56, 0.46, 0.32);
uniform vec3 rock_color : source_color = vec3(0.36, 0.35, 0.34);
uniform vec3 sand_color : source_color = vec3(0.76, 0.68, 0.48);
uniform float water_level = 0.0;
uniform float contour_interval = 4.0;
uniform float contour_strength = 0.14;

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying vec4 v_paint;

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    v_paint = COLOR;
}

void fragment() {
    float slope = 1.0 - clamp(v_world_normal.y, 0.0, 1.0);
    float rock_mask = smoothstep(0.28, 0.62, slope);

    vec3 base_col = grass_color;
    float shore_dist = v_world_pos.y - water_level;
    if (shore_dist < 1.6) {
        float sand_t = 1.0 - clamp(shore_dist / 1.6, 0.0, 1.0);
        base_col = mix(grass_color, sand_color, sand_t);
    }

    if (v_paint.r > 0.05) base_col = mix(base_col, dirt_color, clamp(v_paint.r, 0.0, 1.0));
    if (v_paint.b > 0.05) base_col = mix(base_col, sand_color, clamp(v_paint.b, 0.0, 1.0));

    vec3 final_col = mix(base_col, rock_color, rock_mask);

    float n1 = fract(sin(dot(floor(v_world_pos.xz * 2.0), vec2(12.9898, 78.233))) * 43758.5453);
    float n2 = fract(sin(dot(floor(v_world_pos.xz * 0.5), vec2(39.346, 11.135))) * 24634.6345);
    final_col *= (0.93 + 0.07 * n1) * (0.95 + 0.05 * n2);

    float line_phase = abs(fract(v_world_pos.y / contour_interval) - 0.5);
    float contour = smoothstep(0.47, 0.5, line_phase) * contour_strength;
    final_col = mix(final_col, vec3(0.95, 0.96, 0.98), contour);

    ALBEDO = final_col;
    ROUGHNESS = mix(0.85, 0.65, rock_mask);
    METALLIC = 0.0;
}