shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform float clock_s;
varying vec4 mark;
varying vec2 local;
void vertex() {
    mark = INSTANCE_CUSTOM;
    mark.x = clock_s - mark.x;
    local = VERTEX.xz;
    if (mark.x > 5.0 || mark.z == 0.0) VERTEX = vec3(0.);
}
void fragment() {
    float age = mark.x;
    float grit = fract(sin(dot(floor(local*vec2(29.,81.)),vec2(43.3,88.7)))*243.2);
    float lane = abs(abs(local.y) - .33) + (grit-.5)*.028;
    float bar = abs(fract(local.x*2.0 + abs(local.y)*1.25)-.5);
    float w = mix(.054,.094,mark.y);
    float edge = clamp(fwidth(local.y),.006,.1);
    float tread = 1.-smoothstep(w-edge,w+edge,lane);
    float grooves = mix(.45,1.,smoothstep(.06,.21,bar));
    float print_alpha = tread * grooves * (.46+.45*grit) * mark.z * (1.-smoothstep(.45,5.,age));
    // Fine churn near each contact patch disperses quickly. Wet asphalt stays clean.
    float soil = mark.w * (1.-smoothstep(.0,.85,age)) * (.08+.25*grit)
                 * (1.-smoothstep(.03,.16,lane));
    ALBEDO = mix(vec3(.014,.011,.009),vec3(.31,.22,.14),soil/max(.001,soil+print_alpha));
    ALPHA = soil+print_alpha;
}
