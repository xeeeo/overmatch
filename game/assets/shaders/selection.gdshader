shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled;

// Bound the stroke in screen pixels. The projected ellipse stays smooth when
// the camera tilts and when an infantry squad is only a few pixels wide.
void fragment() {
    float r = length(UV - .5);
    float px = max(.00001, length(vec2(dFdx(r), dFdy(r))));
    float distance_px = abs(r - .41) / px;
    float width = clamp(.008 / px, .87, 1.66);
    float ink = 1. - smoothstep(width - .48, width + .48, distance_px);
    ALBEDO = mix(vec3(.008,.026,.012),vec3(.28,1.,.25),ink);
    ALPHA = (.68+.32*ink)*(1.-smoothstep(width+.16,width+1.26,distance_px));
}
