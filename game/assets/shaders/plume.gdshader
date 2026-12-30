shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never;
uniform vec4 tint : source_color;
uniform float age;
uniform bool ground;
uniform float seed;
void vertex(){
    if(!ground) {
        mat4 billboard=mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
        MODELVIEW_MATRIX=VIEW_MATRIX*billboard;
        VERTEX *= length(MODEL_MATRIX[0].xyz);
    }
}
float rand2(vec2 p){
    vec3 v = fract(p.xyx*vec3(.1031,.1030,.0973));
    v += dot(v,v.yzx+33.33);
    return fract((v.x+v.y)*v.z);
}
float cloud(vec2 p){
    vec2 i=floor(p);
    vec2 f=smoothstep(vec2(0.),vec2(1.),fract(p));
    return mix(mix(rand2(i),rand2(i+vec2(1,0)),f.x),mix(rand2(i+vec2(0,1)),rand2(i+1.),f.x),f.y);
}
void fragment(){
    vec2 p=UV*2.-1.;
    vec2 q=p+seed+vec2(0.,age*.6);
    float n=cloud(3.*q)*.46+cloud(q*7.)*.31+cloud(q*19.)*.16+cloud(q*42.)*.07;
    float density = 1.-smoothstep(.04,.94,length(p)+.76*(n-.5));
    float fire = step(.9,tint.r)*(1.-age);
    ALBEDO=tint.rgb*(.44+n)*mix(1.,.45,age);
    EMISSION=fire*fire*vec3(6.,1.68,.18)*density*(.5+n);
    ALPHA=tint.a*(1.-age)*density;
}
