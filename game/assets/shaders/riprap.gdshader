shader_type spatial;

varying vec3 rock;
float speckle(vec3 p){
    vec3 q=fract(p*vec3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
void vertex(){
    float n=speckle(floor(VERTEX*5.+MODEL_MATRIX[3].xyz));
    VERTEX*=.96+n*.29;
    VERTEX.y=clamp(VERTEX.y,-.42,.44);
    rock=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}
void fragment(){
    float granule=speckle(floor(rock*38.));
    float lichen=smoothstep(.61,.88,speckle(floor(rock*6.))*.69+granule*.31);
    float wet=1.-smoothstep(-1.77,-1.39,rock.y+granule*.055);
    ALBEDO=mix(COLOR.rgb*vec3(.86,.89,.98),vec3(.079,.096,.042),lichen*.72)*(.73+granule*.49)*(1.-wet*.38);
    ROUGHNESS=.79-wet*.55;
    NORMAL=normalize(cross(dFdy(VERTEX),dFdx(VERTEX)));
    if(dot(NORMAL,VIEW)<0.) NORMAL=-NORMAL;
}
