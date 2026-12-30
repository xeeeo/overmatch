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
void fragment() {
    vec2 p = vec2(UV.x,1.-UV.y)*map_size;
    vec4 m = texture(terrain_mask,UV);
    float broad = fbm(p*.24);
    float n = fbm(p*1.3);
    float grit = noise(p*17.);
    float wet = smoothstep(.29,.65,.48*n+.52*broad);
    float road = smoothstep(.35,.59,m.r+n*.18-.09);
    float water = smoothstep(.22,.63,m.b + n*.28-.14);
    vec3 grass = mix(vec3(.024,.046,.017),vec3(.21,.213,.071),broad);
    grass = mix(grass,vec3(.16,.117,.066),max(m.g,smoothstep(.62,.82,n)));
    grass *= .38+.7*n+.54*grit;
    grass = mix(grass,vec3(.14,.126,.104)*(grit+.45),smoothstep(.04,.38,max(m.r,m.b)));
    float lane = abs(p.y-48.);
    float wheel = 1.-smoothstep(.08,.29,abs(abs(lane-1.8)-.72+n*.045));
    float channel = smoothstep(3.55,3.62,lane)*(1.-smoothstep(3.79,3.85,lane));
    vec3 asphalt = vec3(.066,.071,.078)*(.43+grit*.36+n*.27+.15*wet-.19*wheel-channel*.3);
    float paint = max(1.-smoothstep(.038,.076,lane),1.-smoothstep(.035,.08,abs(lane-3.27)));
    paint *= max(step(1.,lane),step(.45,fract(p.x/3.3)))*step(38.,p.x)*step(p.x,90.);
    asphalt += vec3(.47,.43,.34)*paint*smoothstep(.23,.54,grit+n*.28);
    float current = noise(vec2(p.x*5.+TIME*.52,p.y*17.-TIME*1.8)+n*2.);
    float wave = noise(vec2(p.x*2.6,p.y*7.-TIME*.7)+current*.67);
    vec3 river = mix(vec3(.009,.043,.059),vec3(.042,.116,.133),wave);
    river += vec3(.18,.23,.25)*pow(current,9.)*(.28+wave);
    river += vec3(.07,.083,.065)*(1.-smoothstep(.5,.98,m.b));
    float seam = smoothstep(.0,.055,abs(fract(p.x*.25)-.5))*0.21+0.79;
    asphalt *= mix(1.,seam,smoothstep(3.4,3.65,lane));
    float track = abs(lane-4.52+n*.27);
    grass = mix(grass, vec3(.115,.088,.054)*(.45+grit), (1.-smoothstep(.02,.83,track))*.76);
    grass *= .83 + .31*smoothstep(.42,.54,grit);
    ALBEDO=mix(mix(grass,asphalt,road),river,water);
    ROUGHNESS=mix(mix(.86,.58,wet),.59-wet*.24,road)*(1.-water)+water*.2;
    SPECULAR=.45;
    NORMAL_MAP=normalize(vec3(vec2(grit-.5,n-.5)*.09+water*vec2(wave-.5,current-.5)*.38,1.))*.5+.5;
    float localY = min(lane,min(abs(p.y-17.),abs(p.y-79.))+1.);
    float dx = abs(mod(p.x,8.)-4.);
    float mask = max(step(abs(p.x-64.),5.),step(lane,7.)*step(25.,p.x)*step(p.x,103.)*step(2.,abs(p.x-36.))*step(2.,abs(p.x-92.)));
    vec2 lamp = vec2(dx,localY-3.46);
    float pool = exp(-dot(lamp,lamp)*.4);
    float glint = exp(-dx*dx*3.-abs(lamp.y)*.69)*(.15+wet+water*current);
    EMISSION = mask*vec3(1.,.45,.116)*(.12*pool+.63*glint*(.08+grit*grit));
    EMISSION += vec3(.014,.021,.036)*wet*road;
}
