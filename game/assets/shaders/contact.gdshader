shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled;

// Soft rectangular falloff underneath the chassis, with a wider ambient penumbra.
void fragment() {
    vec2 p=abs(UV*2.-1.);
    float d=length(max(p-.30,vec2(0.)));
    float core=1.-smoothstep(.10,.41,d);
    float edge=1.-smoothstep(.15,.70,d);
    ALBEDO=vec3(.005,.007,.009);
    ALPHA=.29*core+.24*edge;
}
