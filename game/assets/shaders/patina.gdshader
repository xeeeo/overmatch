shader_type spatial;
uniform vec4 base : source_color;
uniform int finish; // 0 steel, 1 masonry, 2 slate, 3 charred, 4 supply crate
varying vec3 pos;
varying vec3 face;
void vertex(){
    pos=VERTEX;
    face=abs(NORMAL);
}
float hash(vec2 p) {
    vec3 h=fract(p.xyx*vec3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return fract((h.x+h.y)*h.z);
}
float noise(vec2 p) {
    vec2 q=floor(p), f=smoothstep(vec2(0.),vec2(1.),fract(p));
    return mix(mix(hash(q), hash(q+vec2(1,0)), f.x),
               mix(hash(q+vec2(0,1)), hash(q+1.), f.x), f.y);
}
void fragment(){
    vec2 uv = face.y>.71 ? pos.xz : (face.x>face.z ? pos.zy : pos.xy);
    float macro=noise(uv*4.7);
    float grit=noise(uv*42.);
    float streaks=noise(uv*vec2(23.,3.));
    vec3 paint=base.rgb;
    float relief=0.;
    float gloss=.46;
    if(finish==4){
        float bands=1.-smoothstep(.014,.032,abs(abs(uv.x)-.248));
        float rim=smoothstep(.394,.421,max(abs(uv.x),abs(uv.y)));
        float board=step(.91,fract(uv.y*6.7));
        paint*=.68+.39*grit-.45*board;
        paint=mix(paint,vec3(.062,.069,.068),max(rim,bands));
        float label=step(abs(uv.x),.104)*step(abs(uv.y-.075),.056);
        paint=mix(paint,vec3(.66,.6,.38),label);
        gloss=.65;
    } else if(finish==1 || finish==2) {
        vec2 tile=uv*(finish==1?vec2(4.2,8.5):vec2(6.2,9.4));
        tile.x+=.5*mod(floor(tile.y),2.);
        float shade=hash(floor(tile));
        vec2 seam=abs(fract(tile)-.5);
        relief=smoothstep(.39,.5,max(seam.x,seam.y));
        paint*=.59+.38*shade+.27*grit+.19*streaks-.36*relief;
        paint*=mix(.46,1.,smoothstep(.07,.74,pos.y+.09*macro));
        gloss=finish==2?.42:.79;
    } else if(finish==3) {
        float soot=macro*.65+.35*grit;
        paint=mix(vec3(.009,.011,.014),vec3(.115,.097,.079),soot*soot);
        paint+=vec3(.04,.049,.058)*smoothstep(.65,.92,streaks);
        gloss=.64;
    } else {
        float chip=smoothstep(.72,.86,.65*grit+.35*macro);
        float scratch=smoothstep(.83,.93,noise(uv*vec2(5.,88.)));
        paint=mix(paint*(.78+.21*macro+.22*grit),vec3(.39,.37,.32),.27*chip+.14*scratch);
        paint*=.82+.25*streaks;
    }
    ALBEDO=paint;
    METALLIC=finish==0?.39:(finish==3?.31:.07);
    ROUGHNESS=gloss+.21*(grit-.5)+.09*(macro-.5);
    NORMAL_MAP=normalize(vec3(vec2(grit-.5,macro-.5)*.16+vec2(0.,relief*.21),1.))*.5+.5;
    RIM=.14;
    RIM_TINT=.65;
}
