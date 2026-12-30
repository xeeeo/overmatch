shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never;
varying vec4 style;
void vertex(){
    style=INSTANCE_CUSTOM;
    // Project the firing axis, then keep the narrow edge facing the camera.
    mat4 view=VIEW_MATRIX*MODEL_MATRIX;
    vec3 axis=view[0].xyz;
    vec2 screen_axis=length(axis.xy)>.001?normalize(axis.xy):vec2(1.,0.);
    vec3 across=vec3(-screen_axis.y,screen_axis.x,0.)*length(view[1].xyz);
    MODELVIEW_MATRIX=mat4(vec4(axis,0.),vec4(across,0.),vec4(0.,0.,1.,0.),view[3]);
}
void fragment(){
    vec2 p=UV*2.-1.;
    float t=style.y;
    float hot;
    float glow;
    if(style.x<.5){
        // Incandescent head, short taper, softer afterimage.
        float v=(1.+p.x)*.5;
        float lane=p.y/(.32+.68*v);
        float taper=smoothstep(0.,.78,v)*(1.-smoothstep(.78,1.,v));
        hot=taper*exp(-lane*lane*96.);
        glow=taper*exp(-lane*lane*6.);
    }else{
        // Asymmetric, lobed muzzle gas with a bright centre and ragged tips.
        p.x+=.21;
        float a=atan(p.y,p.x+.00001);
        float fringe=sin(a*7.+style.z)+.45*sin(a*13.-t*6.+style.z);
        float r=length(p*vec2(1.,1.24))*(1.-.24*p.x+.15*fringe);
        hot=(1.-smoothstep(.06,.52,r))*exp(-2.2*t);
        glow=(1.-smoothstep(.0,.94,r))*(.76+.2*fringe);
    }
    vec3 tail=mix(vec3(1.,.22,.034),vec3(1.,.48,.12),style.w);
    ALBEDO=vec3(3.8,2.9,1.48)*hot+tail*glow*1.8;
    ALPHA=(1.-t)*(1.-smoothstep(.85,1.,max(abs(UV.x*2.-1.),abs(p.y))));
}
