shader_type spatial;
render_mode cull_back;

uniform sampler2D terrain_mask : filter_linear, repeat_disable;
uniform vec2 map_size;
uniform sampler2D lanes : filter_nearest, repeat_disable;
uniform bool frost;
uniform vec4 meadow : source_color = vec4(0.34, 0.39, 0.24, 1.0);
uniform vec4 meadow_light : source_color = vec4(0.46, 0.46, 0.29, 1.0);
uniform vec4 earth : source_color = vec4(0.40, 0.33, 0.23, 1.0);
uniform vec4 stone : source_color = vec4(0.37, 0.38, 0.35, 1.0);
uniform vec4 water_deep : source_color = vec4(0.10, 0.28, 0.30, 1.0);
uniform float aridity = 0.25;
uniform float terrain_seed = 0.0;

float hash(vec2 p) {
    vec3 q=fract(p.xyx*vec3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}

float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
               mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

float fbm(vec2 p) {
    mat2 turn = mat2(vec2(0.8, -0.6), vec2(0.6, 0.8));
    float value = noise(p) * 0.55;
    p = turn * p * 2.13 + 7.3;
    value += noise(p) * 0.28;
    p = turn * p * 2.07 + 3.7;
    return value + noise(p) * 0.17;
}

void fragment() {
    vec2 p = UV * map_size;
    vec2 n = p + mod(vec2(terrain_seed, terrain_seed * 0.37),43.);
    n += vec2(noise(n*.45),noise(n*.37))*.56;
    vec4 mask = texture(terrain_mask, UV);
    float road = smoothstep(0.24, 0.76, mask.r);
    float rough = smoothstep(0.12, 0.88, mask.g);
    float water = smoothstep(0.22, 0.78, mask.b);
    float cliff = smoothstep(0.1, 0.75, mask.a);
    float broad = fbm(n * 0.145);
    float mid = fbm(n * 0.83);
    float grain = noise(n * 9.4);
    float dust=noise(n*29.1);
    float grit=smoothstep(.61,.82,grain*.67+dust*.33);
    float furrow=noise(n*vec2(.83,6.4)+mid*.7);
    float wash=smoothstep(.43,.73,broad*.61+mid*.29+grain*.1);
    float bare=smoothstep(.42,.58,mid*.46+.29*broad+.17*grain+.08*dust);
    vec3 ground=mix(meadow.rgb,meadow_light.rgb,bare*.68);
    ground=mix(ground,earth.rgb,wash*(.58+aridity*.42));
    ground*=.32+.29*broad+.26*grain+.31*dust+.21*furrow;
    ground+=grit*vec3(.038,.031,.02);
    vec3 broken=mix(earth.rgb,stone.rgb,.42*grit)*(.37+.39*mid+.41*grain+.22*dust);
    ground=mix(ground,broken,rough);
    if(frost){
        float drift=smoothstep(.15,.74,mid+.41*(furrow-.5));
        ground=mix(ground,vec3(.69,.77,.86),.64*drift*(1.-rough));
    }
    float gravel=smoothstep(.004,.31,mask.r+.092*(grain-.5));
    ground=mix(ground,stone.rgb*(.41+.67*dust),gravel*.89);
    vec3 asphalt=vec3(.056,.061,.068)*(.36+.35*mid+.32*grain+.32*dust);
    vec3 strip=round(texture(lanes,UV).rgb*255.);
    float wet=(1.-aridity)*smoothstep(.31,.74,mid*.61+.28*broad+grain*.11);
    if(strip.g>0.){
        vec2 axis=strip.b>0.?p:p.yx;
        float offset=abs((strip.r-16.)*.5+fract(axis.y)-.5);
        float width=strip.g*.5;
        float tread=1.-smoothstep(.058,.218,abs(abs(offset-width*.46)-width*.239+mid*.091));
        float bit=step(.5,fract(axis.x*7.+offset*3.8));
        asphalt*=1.-(.13+.19*bit)*tread;
        float paint=max((1.-smoothstep(.035,.074,offset))*step(.48,fract(axis.x*.34)),
            1.-smoothstep(.017,.055,abs(offset-width+.349)));
        asphalt+=paint*vec3(.40,.37,.29)*smoothstep(.33,.64,grain*.41+dust*.42+mid*.17);
        if(frost) asphalt=mix(asphalt,ground,smoothstep(width-.76,width+.06,offset+.41*grain)*.85);
    }
    float wet_soil=smoothstep(.62,.79,mid*.72+broad*.35+grain*.066)*(1.-aridity)*(1.-rough);
    ground*=1.-.32*wet_soil;
    ground=mix(ground,asphalt,road);
    ground=mix(ground,stone.rgb*(.41+.36*grain),cliff);
    float shore=1.-smoothstep(.48,.98,mask.b+.1*(grain-.5));
    float t=TIME*(frost?.09:1.);
    float current=noise(p*vec2(4.3,18.)+vec2(.47*t,1.72*t)+mid*1.8);
    float wave=noise(p*vec2(2.9,7.)+vec2(0.,t*.71)+current*.71);
    float fleck=noise(p*vec2(13.,31.)+vec2(current*1.22,wave+t*.93));
    vec3 river=water_deep.rgb*(.14+.39*wave-.12*shore)+vec3(.004,.012,.017);
    river+=vec3(.23,.33,.38)*pow(fleck,8.)*(.55+current);
    river+=shore*vec3(.1,.11,.084)*smoothstep(.41,.77,grain+.24*wave);
    if(frost){
        float shelf=smoothstep(.42,.62,.72*mid+shore*.38+.12*grain);
        river=mix(river,vec3(.41,.57,.71),.28*wash+shelf*.63);
        river+=vec3(.19,.24,.29)*(1.-smoothstep(.01,.034,abs(.52-mid)))*shelf;
    }
    ALBEDO=mix(ground,river,water);
    ROUGHNESS=mix(mix(.89-.55*wet_soil,.58-.26*wet,road),.29,water);
    SPECULAR=mix(.26,.52,water);
    EMISSION=vec3(.016,.023,.036)*wet*road+vec3(.043,.074,.11)*water*wave;
    vec2 bump=mix(vec2(grain-.5,dust-.5)*(.18-road*.091),vec2(current-.5,wave-.5)*.17,water);
    NORMAL_MAP=normalize(vec3(bump,1.))*.5+.5;
}
