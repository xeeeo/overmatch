shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;

void fragment(){
    vec2 v=(UV-.5)*2.;
    float r=dot(v,v);
    vec2 p=floor(UV*197.);
    vec3 q=fract(p.xyx*vec3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    float grit=fract((q.x+q.y)*q.z);
    float glow=exp(-r*4.9)*(1.-smoothstep(.57,1.,r));
    ALBEDO=vec3(.75,.355,.079);
    ALPHA=glow*(.12+.09*grit);
}
