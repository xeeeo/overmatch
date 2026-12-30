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
    vec2 step_uv = 1./vec2(textureSize(fog_tex,0));
    vec2 p=(UV/step_uv)*.58 + vec2(-.033,.009)*TIME;
    float cloud = .6*mist(p*.34)+.27*mist(p*1.02)+.13*mist(p*3.5);
    float exact=texture(fog_tex,UV).r;
    // Spread the edge over the obscured terrain. Only the simulation decides who is visible.
    float soft=0.;
    for(int i=0;i<12;i++) {
        float a=float(i)*2.39996;
        vec2 v=vec2(cos(a),sin(a))*sqrt(float(i)+.5);
        soft+=texture(fog_tex,UV+v*step_uv*(1.28+.32*cloud)).r;
    }
    soft/=12.;
    float cover=mix(exact,soft,.78);
    float edge=smoothstep(.28,1.,cover);
    float vapor=smoothstep(.18,.87,cover);
    ALBEDO=mix(vec3(.009,.017,.025),vec3(.067,.096,.131),cloud*cloud);
    ALPHA=clamp(.10*exact+.55*edge+.17*vapor+(cloud-.5)*.22*vapor,0.,.88);
}
