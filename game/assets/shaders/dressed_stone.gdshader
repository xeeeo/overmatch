shader_type spatial;
varying vec3 location;
varying vec3 dimensions;

void vertex(){
    location=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    dimensions=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
}
float speck(vec3 p){
    vec3 q=fract(floor(p)*vec3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
void fragment(){
    float grit=speck(location*53.);
    float blot=speck(location*12.5);
    float stripe=speck(location*vec3(17.,2.3,17.));
    float wet=1.-smoothstep(-1.68,-1.12,location.y+grit*.12);
    float masonry=step(.135,min(dimensions.x,dimensions.z));
    float stain=grit*.31+blot*.19+stripe*.32;
    vec3 albedo=COLOR.rgb*(.54+stain)*(1.-.4*wet);
    if(masonry>.5){
        vec2 block=vec2(location.x+location.z,location.y);
        if(dimensions.y<.075) block=location.xz;
        block*=dimensions.y<.075?vec2(4.,5.):vec2(3.,6.);
        block.x+=.5*mod(floor(block.y),2.);
        float seam=smoothstep(.419,.493,max(abs(fract(block.x)-.5),abs(fract(block.y)-.5)));
        albedo*=.76+.29*speck(vec3(block,0.))-.32*seam;
    }
    ALBEDO=albedo;
    ROUGHNESS=.52+.21*masonry-.27*wet+.16*(grit-.5);
    SPECULAR=.3+.18*wet;
}
