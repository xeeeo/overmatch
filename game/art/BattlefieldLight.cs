using Godot;

namespace Overmatch.Game;

internal static class BattlefieldLight
{
    // The gallery uses fixed studio light. Map reviews and matches use the same sun and sky.
    internal static void Build(Node3D parent, string id, bool low)
    {
        var (pitch,yaw,sun,sky,mist,power,fill,exposure) = id switch
        {
            "broken_crossing" => (-31,78,"ffedcc","a7bfe4","4b6884",.95f,.43f,.88f),
            "twilight_frost" => (-23,61,"ffdfbc","a7c8fc","6886a8",.98f,.48f,.84f),
            "twin_rivers" => (-25,59,"ffdbab","9cbbdd","5d7892",1.04f,.47f,.94f),
            "crossroads" => (-34,72,"ffe0b5","adc8ec","57768a",1.03f,.44f,.91f),
            "highlands" => (-37,-52,"fff1da","adc4df","7b909e",.94f,.44f,.98f),
            "oil_rush" => (-27,104,"ffd19b","acbcda","9f7f67",1.17f,.42f,.93f),
            "open_steppe" => (-32,43,"ffe2b3","bdc9df","ad9571",1.19f,.41f,.95f),
            _ => (-40,48,"ffebc5","acbedb","798d9a",1.08f,.40f,.95f)
        };
        parent.AddChild(new DirectionalLight3D {
            RotationDegrees = new Vector3(pitch,yaw,0), LightColor=new Color(sun),
            LightEnergy=power, ShadowEnabled=true, DirectionalShadowMaxDistance=100, ShadowBlur=1.25f
        });
        parent.AddChild(new WorldEnvironment { Environment=new Godot.Environment {
            BackgroundMode=Godot.Environment.BGMode.Color, BackgroundColor=new Color("263846"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color, AmbientLightColor=new Color(sky),
            AmbientLightEnergy=fill, FogEnabled=true, FogLightColor=new Color(mist), FogDensity=.00083f,
            GlowEnabled=!low, GlowIntensity=1.05f, GlowBloom=.006f,
            SsaoEnabled=!low && RenderingServer.GetCurrentRenderingMethod()!="mobile", SsaoRadius=1.14f, SsaoIntensity=3.5f,
            TonemapMode=Godot.Environment.ToneMapper.Filmic, TonemapExposure=exposure
        }});
    }
}
