shader_type spatial;
varying vec3 location;
void vertex() {
    location=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    VERTEX.x += (VERTEX.y + 0.5)*0.045*sin(TIME*1.4 + MODEL_MATRIX[3].z);
}
void fragment() {
    vec3 q = floor(location*14.);
    float fleck = fract(sin(dot(q,vec3(7.73,26.11,8.62)))*1743.);
    ALBEDO = COLOR.rgb * (.54 + fleck*.7);
    ROUGHNESS = 0.86;
}
