shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, blend_mix;

// One oriented ray per pixel through a world-aligned, unit-sized proxy.
// Integrate density up to the opaque scene so roofs and armour cut into the plume.
uniform sampler3D turbulence : filter_linear, repeat_enable;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float seed;
uniform float heat;
uniform float burst;
uniform float fade = 1.;
uniform int steps = 20;
varying vec3 local_pos;
varying vec3 to_camera;

void vertex() {
    local_pos=VERTEX;
    to_camera=(inverse(MODELVIEW_MATRIX)*vec4(0.,0.,0.,1.)).xyz-VERTEX;
}

void fragment() {
    vec3 dir=normalize(-to_camera);
    vec3 exit_t=(.5-sign(dir)*local_pos)/max(abs(dir),vec3(.00001));
    float segment=min(exit_t.x,min(exit_t.y,exit_t.z));
    float depth=textureLod(depth_tex,SCREEN_UV,0.).x;
    vec4 scene=INV_PROJECTION_MATRIX*vec4(SCREEN_UV*2.-1.,depth,1.);
    float clip=(length(scene.xyz/scene.w)-length(VERTEX))*length(to_camera)/length(VERTEX);
    // Hulls and roofs can hide a complete ray. Don't march it at zero stride.
    segment=min(segment,clip);
    if (segment<=0.) discard;
    float stride=segment/float(steps);
    float jitter=fract(52.982*fract(dot(FRAGCOORD.xy,vec2(.06711,.00584))));
    vec3 sample_pos=local_pos+dir*stride*jitter;
    float t=TIME+seed;
    vec4 sum=vec4(0.);
    float gust=.33+.063*sin(t*1.8)+.04*sin(t*.83);
    float pulse=.018*sin(12.7*t)+.023*sin(8.2*t+seed);
    for(int i=0;i<steps;i++) {
        vec3 p=sample_pos+vec3(.14,.5,0.);
        float wall=1.-smoothstep(.4,.498,max(abs(sample_pos.x),abs(sample_pos.z)));
        sample_pos+=dir*stride;
        float y=p.y;
        if (y<=0. || y>=1. || wall<=0.) continue;
        // A fast, narrow buoyant core entrains slower billows. Displace
        // successive octaves with the larger eddies, then erode the edge.
        p.x-=gust*y*sqrt(y);
        p.z+=.067*y*sin(y*9.-t*2.4);
        // Both noise offsets below are bounded by half their amplitude.
        // Outside this conservative radius no displaced sample can contribute.
        float radius=.112+.236*y+burst*.135;
        if (length(p.xz)>radius*1.43+.708*(.146+.406*y)) continue;
        vec3 q=p*vec3(7.,9.,7.)+vec3(seed,-t*2.64,-.28*t);
        vec4 roll=textureLod(turbulence,q/32.,0.)-.5;
        vec3 twist=vec3(roll.z,-roll.w,roll.y);
        vec4 eddy=textureLod(turbulence,(q*2.46+twist*1.93+vec3(-t*.45,-t*1.07,seed))/32.,0.)-.5;
        p.xz+=twist.xz*(.112+.34*y)+eddy.xy*(.034+.066*y);
        float r=length(p.xz);
        if(r>radius*1.43) continue;
        float coarse=.69-r/radius+roll.x*1.13+eddy.z*.64;
        if (coarse+.185<=-.235) continue;
        vec3 fine=p*vec3(44.,31.,44.)+vec3(seed,-t*12.7,0.)+eddy.yzw*1.72;
        vec3 fray=textureLod(turbulence,fine/32.,0.).xyz-.5;
        float billow=coarse+.37*fray.z;
        float rim=smoothstep(.0,.035,y)*(1.-smoothstep(.64,1.,y));
        float density=smoothstep(-.235,.43,billow)*rim*wall;
        if (density<=0.) continue;
        // Warm backscatter at the base and a cool, sunlit edge on the smoke.
        float light=clamp(.27+.78*roll.y+.67*eddy.w+.3*fray.y+.36*p.x+.24*y-.42*billow,0.,1.);
        vec3 smoke=mix(vec3(.006,.008,.012),vec3(.127,.139,.154),light);
        smoke+=vec3(.36,.06,.008)*heat*exp(-y*7.4);
        // Independent vertical velocity and lateral fuel pockets carve tongues
        // into the flame. Keep a bright core only in the lower part of the plume.
        float fire=0.;
        float fuel=0.;
        if(heat>0. && y<.55){
            vec3 flow=p*vec3(21.,9.,21.)+twist*1.23+vec3(seed,-7.2*t,.45*t);
            vec3 jets=textureLod(turbulence,flow/32.,0.).xyz-.5;
            fuel=.195+burst*.105+pulse-y-r*.86+.37*jets.x+.21*eddy.x+.16*fray.x+.12*roll.z;
            fire=smoothstep(-.052,.054,fuel)*heat;
        }
        vec3 flame=mix(vec3(1.46,.072,.002),vec3(4.3,.51,.021),smoothstep(-.038,.124,fuel));
        flame+=vec3(3.9,2.63,.39)*smoothstep(.085,.24,fuel);
        float alpha=1.-exp(-density*stride*(14.+fire*22.)*fade);
        sum+=vec4(mix(smoke,flame,fire),1.)*alpha*(1.-sum.a);
        if(sum.a>.985) break;
    }
    ALBEDO=sum.rgb/max(.001,sum.a);
    ALPHA=sum.a;
}
