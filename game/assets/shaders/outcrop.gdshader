shader_type spatial;

uniform bool frost;
varying vec3 rock;
varying vec3 facing;

float speck(vec3 p){
    vec3 q=fract(floor(p)*vec3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}

void vertex(){
    rock=VERTEX;
    facing=abs(NORMAL);
}

void fragment(){
    vec3 p=rock+vec3(.28*rock.z,.12*rock.x-.23*rock.z,0.);
    float grit=speck(p*32.);
    float quartz=speck(p*vec3(7.,13.,9.));
    float shelf=p.y*5.24+.084*quartz+.14*grit;
    float fault=smoothstep(.77,.97,fract(shelf));
    float band=speck(vec3(floor(shelf),1.,2.));
    float wet=1.-smoothstep(.09,.79,rock.y+.12*quartz);
    vec3 slab=COLOR.rgb*(.29+.32*grit+.23*quartz+.25*band-.27*fault);
    if(frost) slab=mix(slab,vec3(.51,.59,.68),smoothstep(.68,1.,facing.y+.11*grit));
    ALBEDO=slab*(1.-.49*wet);
    ROUGHNESS=.79-wet*.35;
    NORMAL_MAP=normalize(vec3(.28*(quartz-.5),.32*fault+.12*(grit-.5),1.))*.5+.5;
}
