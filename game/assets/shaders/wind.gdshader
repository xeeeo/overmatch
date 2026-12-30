shader_type spatial;
render_mode cull_disabled, diffuse_burley;
varying vec3 location;
varying float shade;
void vertex() {
    vec3 stem=MODEL_MATRIX[3].xyz;
    location=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    float gust=sin(TIME*1.42-stem.x*1.2+stem.z*.62);
    float flutter=sin(TIME*4.7+location.x*11.+location.z*6.);
    shade=clamp(.68+VERTEX.y+.065*flutter,.31,1.23);
    VERTEX.x+=(VERTEX.y+.52)*(.041*gust+.011*flutter);
}
void fragment() {
    vec3 p=fract(floor(location*28.)*vec3(.1031,.103,.0973));
    p+=dot(p,p.yzx+33.33);
    float footprint=max(length(dFdx(location)),length(dFdy(location)));
    float fleck=mix(fract((p.x+p.y)*p.z),.5,smoothstep(.024,.085,footprint));
    float lobes=.64+.205*sin(UV.x*24.+abs(UV.y)*1.6)+.073*sin(UV.x*57.);
    if(abs(UV.y)>lobes) discard;
    float blade=mix(.59,1.18,UV.x);
    ALBEDO=COLOR.rgb*shade*blade*(.73+.58*fleck);
    ALBEDO+=vec3(.031,.026,.006)*smoothstep(.64,1.,UV.x)*shade;
    EMISSION=ALBEDO*.16;
    BACKLIGHT=ALBEDO*vec3(.85,.84,.46);
    ROUGHNESS=.65;
    SPECULAR=.29;
}
