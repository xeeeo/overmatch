shader_type spatial;
render_mode cull_back;

uniform sampler2D terrain_mask : filter_linear, repeat_disable;
uniform vec2 map_size;
uniform vec4 meadow : source_color = vec4(0.34, 0.39, 0.24, 1.0);
uniform vec4 meadow_light : source_color = vec4(0.46, 0.46, 0.29, 1.0);
uniform vec4 earth : source_color = vec4(0.40, 0.33, 0.23, 1.0);
uniform vec4 stone : source_color = vec4(0.37, 0.38, 0.35, 1.0);
uniform vec4 water_deep : source_color = vec4(0.10, 0.28, 0.30, 1.0);
uniform float aridity = 0.25;
uniform float terrain_seed = 0.0;

float hash(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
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

// Wet road, drainage channels and ripples share the same noise field.
// World-space pools under the lamps cost no extra lights or shadow maps.
varying float channel_bed;
void vertex() { channel_bed=step(VERTEX.y,-1.); }

void fragment() {
    vec2 p = vec2(UV.x,1.-UV.y)*map_size;
    vec4 m = texture(terrain_mask,UV);
    float broad = fbm(p*.24);
    float n = fbm(p*1.3);
    // Fade detail as its wavelength drops below a screen pixel. This keeps
    // the wet road readable during pans without blurring the lane markings.
    float pixel = max(length(dFdx(p)),length(dFdy(p)));
    float micro = mix(noise(p*41.),.5,smoothstep(.65,1.7,pixel*41.));
    float grit = .66*noise(p*17.)+.34*micro;
    float wet = smoothstep(.29,.65,.48*n+.52*broad);
    float road = smoothstep(.35,.59,m.r+n*.18-.09);
    float lane = abs(p.y-48.);
    float painted=max(.019,.53*fwidth(p.y));
    // Each terrain triangle is entirely riverbed or dry surface. Keep the derivatives
    // outside the branches and evaluate only layers with a nonzero contribution.
    float current=0., wave=.5, fleck=0., rippleDetail=0., meadow_wet=0.;
    vec2 bump=vec2(grit-.5,n-.5)*.09;
    if (channel_bed>.5) {
        current = noise(vec2(p.x*5.+TIME*.52,p.y*17.-TIME*1.8)+n*2.);
        wave = noise(vec2(p.x*2.6,p.y*7.-TIME*.7)+current*.67);
        vec3 river = mix(vec3(.009,.043,.059),vec3(.042,.116,.133),wave);
        river += vec3(.18,.23,.25)*pow(current,9.)*(.28+wave);
        river += vec3(.07,.083,.065)*(1.-smoothstep(.5,.98,m.b));
        // Soft bank reflections and small current streaks across the shadow of the deck.
        float shore=smoothstep(1.75,4.,abs(p.x-64.)+.64*current);
        fleck=noise(p*vec2(11.,32.)+vec2(current*1.4,wave-TIME*1.83)+vec2(1.3,-3.1)*n);
        rippleDetail=1.-smoothstep(.85,2.2,pixel*32.);
        float glitter=mix(.042,pow(fleck,8.),rippleDetail);
        river*=.84-.52*shore;
        river+=vec3(.23,.33,.39)*glitter*(.35+current);
        // A broken line of aerated water hugs the submerged stone, interrupted
        // by cool reflections from the overhanging crowns.
        float bank=abs(abs(p.x-64.)-3.29-.46*(n-.5)-.31*(wave-.5));
        river*=1.-.48*shore*smoothstep(.32,.68,broad);
        river+=vec3(.16,.21,.205)*exp(-bank*7.)*smoothstep(.35,.81,current+.32*fleck);
        river*=.54+.46*smoothstep(4.,5.5,lane+current*.23);
        // Foam trails curl behind the cutwaters and gather against the revetments.
        float pier=abs(abs(p.x-64.)-1.42);
        float outside=min(lane-4.,min(abs(p.y-17.),abs(p.y-79.))-3.);
        float wake=abs(pier-.39-.095*outside+.23*(current-.5));
        river+=vec3(.21,.27,.29)*exp(-wake*9.-max(0.,outside)*.82)*smoothstep(.27,.79,fleck);
        river*=.57+.43*smoothstep(.35,1.4,pier+outside*.58);
        ALBEDO=river;
        ROUGHNESS=.23;
        SPECULAR=.5;
        bump+=vec2(wave-.5,current-.5)*.38;
    } else {
        vec3 grass=vec3(0.), asphalt=vec3(0.);
        if (road<1.) {
            grass = mix(vec3(.024,.046,.017),vec3(.21,.213,.071),broad);
            grass = mix(grass,vec3(.16,.117,.066),max(m.g,smoothstep(.62,.82,n)));
            grass *= .26+.76*n+.51*grit;
            grass *= vec3(.74,.83,.89);
            float meadow_detail=fbm(p*3.4+vec2(9.,-6.));
            meadow_wet=smoothstep(.675,.743,broad*.6+.4*n+.035*meadow_detail);
            grass=mix(grass,vec3(.034,.047,.052),meadow_wet*.81);
            grass+=vec3(.068,.057,.029)*smoothstep(.58,.83,meadow_detail)*grit;
            grass = mix(grass,vec3(.14,.126,.104)*(grit+.45),smoothstep(.04,.38,max(m.r,m.b)));
            float track = abs(lane-4.52+n*.27);
            grass = mix(grass, vec3(.115,.088,.054)*(.45+grit), (1.-smoothstep(.02,.83,track))*.76);
            grass *= .83 + .31*smoothstep(.42,.54,grit);
            // A worn loading apron outside the yard. It uses the normal grass travel cost.
            vec2 depot=abs(p-vec2(82.,58.));
            float apron=1.-smoothstep(-.3,.52,max(depot.x-5.,depot.y-4.5)+.64*(n-.5));
            vec2 joints=abs(fract(p*.52)-.5);
            float slabs=1.-.32*smoothstep(.476,.5,max(joints.x,joints.y));
            grass=mix(grass,slabs*vec3(.12,.124,.13)*(.51+.37*grit+.26*n),apron);
        }
        if (road>0.) {
            float wheel = 1.-smoothstep(.08,.29,abs(abs(lane-1.8)-.72+n*.045));
            float channel = smoothstep(3.55,3.62,lane)*(1.-smoothstep(3.79,3.85,lane));
            asphalt = vec3(.066,.071,.078)*(.43+grit*.36+n*.27+.15*wet-.19*wheel-channel*.3);
            float tire=mix(step(.4,fract(p.x*9.+abs(lane-1.8)*3.)),.6,smoothstep(.28,.8,pixel*9.));
            asphalt*=1.-wheel*(.06+.16*tire);
            asphalt*=.96+.24*(micro-.5);
            float paint=1.-smoothstep(.057-painted,.057+painted,min(lane,abs(lane-3.27)));
            paint *= max(step(1.,lane),step(.45,fract(p.x/3.3)))*step(38.,p.x)*step(p.x,90.);
            asphalt += vec3(.47,.43,.34)*paint*smoothstep(.23,.54,grit+n*.28);
            float seam = smoothstep(.0,.055,abs(fract(p.x*.25)-.5))*0.21+0.79;
            asphalt *= mix(1.,seam,smoothstep(3.4,3.65,lane));
        }
        ALBEDO=mix(grass,asphalt,road);
        ROUGHNESS=mix(mix(.79,.34,meadow_wet),.54-wet*.23,road);
        SPECULAR=.31;
    }
    NORMAL_MAP=normalize(vec3(bump,1.))*.5+.5;
    float localY = min(lane,min(abs(p.y-17.),abs(p.y-79.))+1.);
    float dx = abs(mod(p.x,8.)-4.);
    float mask = max(step(abs(p.x-64.),5.),step(lane,7.)*step(25.,p.x)*step(p.x,103.)*step(2.,abs(p.x-36.))*step(2.,abs(p.x-92.)));
    EMISSION=vec3(.025,.034,.052)*wet*road+vec3(.035,.052,.077)*meadow_wet*(1.-road);
    if (mask>0.) {
        vec2 lamp = vec2(dx,localY-3.46);
        float pool = exp(-dot(lamp,lamp)*.4);
        float glint = exp(-dx*dx*3.-abs(lamp.y)*.69)*(.15+wet+current);
        // Mirror the nearest lamp into the view direction. Break the reflection with ripples.
        vec3 eye=(INV_VIEW_MATRIX*vec4(VIEW,0.)).xyz;
        vec2 axis=normalize(vec2(eye.x,-eye.z));
        vec2 from_lamp=vec2(mod(p.x,8.)-4.,sign(p.y-48.)*lamp.y);
        float along=dot(from_lamp,axis);
        float across=abs(dot(from_lamp,vec2(-axis.y,axis.x))+.29*(grit-.5)+(wave-.5));
        float streak=exp(-across*across*10.-abs(along-1.8)*.78)*smoothstep(-.25,.84,along);
        EMISSION+=vec3(1.,.46,.143)*(.12*pool+.4*glint*(.08+grit*grit)+streak*road*(.32+grit)*(.46+wet));
    }
    if (channel_bed>.5 && lane<=15.) {
        float ribbon=exp(-dx*dx*1.4-max(0.,lane-4.)*.42);
        float broken=mix(.095,pow(fleck,4.5),rippleDetail);
        EMISSION+=vec3(2.9,1.32,.38)*ribbon*broken;
    }
}
