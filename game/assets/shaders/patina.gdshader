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
    float pixel=max(length(dFdx(uv)),length(dFdy(uv)));
    float grit=mix(noise(uv*42.),.5,smoothstep(.64,1.8,42.*pixel));
    float streaks=noise(uv*vec2(23.,3.));
    vec3 paint=base.rgb;
    float relief=0.;
    float gloss=.46;
    if(finish==5){
        // Scribed plates. Filter the short edges out as the unit recedes.
        vec2 panel=uv*vec2(1.68,2.27)+.48;
        vec2 edge=abs(fract(panel)-.5);
        float width=max(.009,length(fwidth(panel))*.32);
        float seam=max(edge.x,edge.y);
        float line=1.-smoothstep(.0,width,abs(.488-seam));
        float pin=1.-smoothstep(.018,.035+width,length(edge-vec2(.438,.415)));
        float detail=1.-smoothstep(.042,.19,width);
        float wear=smoothstep(.64,.87,grit*.56+macro*.44);
        paint*=.37+.31*macro+.21*grit+.12*hash(floor(panel));
        paint*=.78+.23*face.y+.17*streaks-detail*.42*line;
        paint=mix(paint,vec3(.35,.34,.3),detail*(pin*.55+.18*line*grit)+wear*.33);
        relief=line*detail;
        gloss=.44-.13*wear;
    } else if(finish==6){
        // View-dependent glazing with a cool horizon and broken highlights.
        vec3 sky=(INV_VIEW_MATRIX*vec4(reflect(-VIEW,NORMAL),0.)).xyz;
        float glare=smoothstep(.82,.98,abs(dot(normalize(vec3(.4,.6,.7)),sky)));
        paint=base.rgb*.14+vec3(.09,.16,.22)*smoothstep(-.15,.62,sky.y);
        EMISSION=vec3(.33,.61,.73)*(.045+.58*glare+.12*pow(1.-max(dot(NORMAL,VIEW),0.),3.));
        gloss=.22;
    } else if(finish==7){
        paint*=.26+.43*grit+.24*macro;
        paint+=vec3(.052,.039,.024)*smoothstep(.48,.9,streaks)*clamp(1.-pos.y,0.,1.);
        gloss=.72;
    } else if(finish==8 || finish==9){
        paint*=.38+.32*macro+.32*grit+.23*streaks;
        if(finish==8) paint*=.61+.47*streaks;
        gloss=.76;
    } else if(finish==4){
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
        float visibleTile=1.-smoothstep(.038,.14,pixel);
        relief=mix(.21,smoothstep(.39,.5,max(seam.x,seam.y)),visibleTile);
        shade=mix(.5,shade,visibleTile);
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
        paint=mix(paint*(.78+.21*macro+.22*grit),vec3(.39,.37,.32),.19*chip+.11*scratch);
        paint*=.82+.25*streaks;
    }
    ALBEDO=paint;
    METALLIC=(finish==0 || finish==5)?.39:(finish==3?.31:.07);
    ROUGHNESS=gloss+.21*(grit-.5)+.09*(macro-.5);
    NORMAL_MAP=normalize(vec3(vec2(grit-.5,macro-.5)*.16+vec2(0.,relief*.21),1.))*.5+.5;
    RIM=.14;
    RIM_TINT=.65;
}
