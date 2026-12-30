shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never;
void vertex() {
    MODELVIEW_MATRIX=VIEW_MATRIX*mat4(INV_VIEW_MATRIX[0],INV_VIEW_MATRIX[1],
                                     INV_VIEW_MATRIX[2],MODEL_MATRIX[3]);
    VERTEX.z+=.12;
}
void fragment(){
    vec2 d=UV-.5;
    float r=length(d);
    ALBEDO=vec3(1.,.43,.105)*(exp(-r*13.)*.65+exp(-r*31.)*3.5);
    ALPHA=1.-smoothstep(.32,.5,r);
}
