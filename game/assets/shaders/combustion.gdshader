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
    segment=max(0.,min(segment,clip));
    float stride=segment/float(steps);
    float jitter=fract(52.982*fract(dot(FRAGCOORD.xy,vec2(.06711,.00584))));
    vec3 sample_pos=local_pos+dir*stride*jitter;
    float t=TIME+seed;
    vec4 sum=vec4(0.);
    for(int i=0;i<steps;i++) {
        vec3 p=sample_pos+vec3(.14,.5,0.);
        sample_pos+=dir*stride;
        float y=p.y;
        p.x-=.34*y*y;
        vec3 q=p*vec3(5.,7.,5.)+vec3(seed,-t*2.7,-.17*t);
        vec4 n=textureLod(turbulence,q/32.,0.);
        p.xz+=(n.yz-.5)*(.12+.20*y);
        float fine=textureLod(turbulence,(q*2.82+n.yzx*1.3+vec3(0.,-t*2.,0.))/32.,0.).x;
        float curl=textureLod(turbulence,(q*7.9+vec3(0.,t*3.,seed))/32.,0.).x;
        float noise=.53*n.x+.32*fine+.15*curl;
        float r=length(p.xz);
        float radius=.135+.14*y+burst*.135;
        float d=.64-r/radius+(noise-.5)*1.58;
        float rim=smoothstep(0.,.04,y)*(1.-smoothstep(.65,1.,y));
        float density=smoothstep(-.32,.54,d)*rim;
        float hot=(.275+burst*.135-y+(noise-.5)*.93-r*.72)*heat;
        float fire=smoothstep(.005,.15,hot);
        vec3 smoke=mix(vec3(.009,.011,.014),vec3(.117,.122,.132),clamp(.28+(fine-.5)*.7+p.x-y*.1,0.,1.));
        smoke+=vec3(.4,.075,.006)*heat*exp(-y*6.);
        vec3 flame=vec3(2.6,.23,.008)+vec3(4.,1.44,.18)*smoothstep(.10,.32,hot);
        float alpha=1.-exp(-density*stride*(12.+fire*12.)*fade);
        sum+=vec4(mix(smoke,flame,fire),1.)*alpha*(1.-sum.a);
        if(sum.a>.985) break;
    }
    ALBEDO=sum.rgb/max(.001,sum.a);
    ALPHA=sum.a;
}
