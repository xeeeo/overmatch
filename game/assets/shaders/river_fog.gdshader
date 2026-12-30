shader_type spatial;
render_mode unshaded, fog_disabled, blend_mix, cull_disabled, depth_draw_never, depth_test_disabled;

uniform sampler2D fog_tex : filter_linear, repeat_disable;

float hash(vec2 p) {
    vec3 h = fract(p.xyx * vec3(.1031,.1030,.0973));
    h += dot(h,h.yzx+33.33);
    return fract((h.x+h.y)*h.z);
}
float mist(vec2 p) {
    vec2 q=floor(p), f=smoothstep(vec2(0.),vec2(1.),fract(p));
    return mix(mix(hash(q), hash(q+vec2(1,0)), f.x),
               mix(hash(q+vec2(0,1)), hash(q+1.), f.x), f.y);
}

void fragment() {
    vec2 mask=texture(fog_tex,UV).rg;
    float exact=mask.r;
    float soft=mask.g;
    // Keep the eight-cell mist transition, but anchor the darker veil to actual sight.
    float cover=mix(exact,soft,.65);
    float edge=smoothstep(.28,1.,cover);
    float vapor=smoothstep(.18,.87,cover);
    // In full sight the veil is transparent. Avoid three octaves of animated
    // mist while keeping the exact same visibility and feather calculations.
    if (exact==0. && cover<=.18) discard;
    vec2 step_uv = 1./vec2(textureSize(fog_tex,0));
    vec2 p=(UV/step_uv)*.58 + vec2(-.033,.009)*TIME;
    float cloud = .6*mist(p*.34)+.27*mist(p*1.02)+.13*mist(p*3.5);
    ALBEDO=mix(vec3(.009,.017,.025),vec3(.067,.096,.131),cloud*cloud);
    ALPHA=clamp(.45*exact+.31*edge+.16*vapor+(cloud-.5)*.18*vapor,0.,.90);
}
