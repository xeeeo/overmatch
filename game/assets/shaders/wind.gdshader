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
    float fleck=fract((p.x+p.y)*p.z);
    ALBEDO=COLOR.rgb*shade*(.5+1.1*fleck);
    EMISSION=ALBEDO*.099;
    BACKLIGHT=ALBEDO*vec3(.85,.84,.46);
    ROUGHNESS=.65;
    SPECULAR=.29;
}
