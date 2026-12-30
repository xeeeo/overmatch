using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

public partial class Vfx
{
    public bool Low { get; set; }
    private Shader? _cloud;
    private readonly Random _cosmetic = new(913);
    private readonly QuadMesh _quad = new();
    private readonly List<Puff> _puffs = new();
    private readonly List<(OmniLight3D node,double until)> _lights = new();
    private readonly Dictionary<int, (int x,int y,int w,int h)> _sites = new();
    private double _clock;

    private sealed class Puff(MeshInstance3D node,ShaderMaterial shader)
    {
        public MeshInstance3D Node = node;
        public ShaderMaterial Mat = shader;
        public float Age, Lifetime, Start, End;
        public Vector3 Drift;
        public bool Ground;
    }

    private void PuffAt(Vector3 at, Color color,float start,float end,float life,bool ground=false,Vector3? drift=null)
    {
        var p = _puffs.Find(f=>!f.Node.Visible && f.Ground==ground);
        if (p==null)
        {
            var count = _puffs.Count(f=>f.Ground==ground);
            if (count >= (ground ? 56 : Low?40:84))
            {
                p = _puffs.Where(f=>f.Ground==ground).MaxBy(f=>f.Age/f.Lifetime)!;
            }
            else
            {
                _cloud ??= GD.Load<Shader>("res://assets/shaders/plume.gdshader");
                var mat = new ShaderMaterial { Shader=_cloud };
                var node = new MeshInstance3D { Mesh=_quad, MaterialOverride=mat, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(node);
                p = new Puff(node,mat) { Ground=ground };
                _puffs.Add(p);
                mat.SetShaderParameter("ground",ground);
            }
        }
        p.Node.Visible=true;
        p.Node.Position=at;
        p.Node.RotationDegrees=ground?new Vector3(-90,0,0):Vector3.Zero;
        p.Start=start;
        p.End=end;
        p.Age=0;
        p.Lifetime=life;
        p.Node.Scale=Vector3.One*start;
        p.Drift=drift??(ground?Vector3.Zero:new Vector3(.61f,1.22f+.8f*_cosmetic.NextSingle(),.06f));
        p.Mat.SetShaderParameter("seed",_cosmetic.NextSingle()*32f);
        p.Mat.SetShaderParameter("tint",color);
        p.Mat.SetShaderParameter("age",0f);
    }

    private void Blast(Vec2 pos,float size)
    {
        var at=MapView.ToWorld(pos,.7f);
        if (Camera==null || at.DistanceTo(Camera.Position)>72) return;
        PuffAt(MapView.ToWorld(pos,.029f),new Color("100e0d"),size*1.6f,size*1.6f,180,true);
        for (int i=0;i<(Low?3:5);i++)
        {
            var offset = new Vector3(_cosmetic.NextSingle()-.5f,_cosmetic.NextSingle()*.64f,_cosmetic.NextSingle()-.5f)*size;
            PuffAt(at+offset,new Color("66564a",.5f),size*.32f,size*.94f,.6f+_cosmetic.NextSingle()*.65f);
            PuffAt(at+offset*.78f,new Color("ff9527"),size*.16f,size*.36f,.08f+_cosmetic.NextSingle()*.135f);
        }
        if (_lights.Count >= (Low?1:3)) return;
        var light=new OmniLight3D { Position=at+Vector3.Up,LightColor=new Color("ff9438"),OmniRange=size*2.6f,LightEnergy=6 };
        AddChild(light);
        _lights.Add((light,_clock+.23));
    }

    private void AdvanceEffects(float dt)
    {
        _clock+=dt;
        AdvanceColumns(dt);
        foreach (var p in _puffs)
        {
            if (!p.Node.Visible) continue;
            p.Age+=dt;
            float t=p.Age/p.Lifetime;
            if (t>=1 || (p.Ground && Camera!=null && p.Node.Position.DistanceTo(Camera.Position)>95))
            {
                p.Node.Visible=false;
                continue;
            }
            p.Node.Position+=p.Drift*dt;
            p.Node.Scale=Vector3.One*Mathf.Lerp(p.Start,p.End,Mathf.Sqrt(t));
            p.Mat.SetShaderParameter("age",t);
        }
        for (int i=_lights.Count-1;i>=0;i--)
        {
            var (light,until)=_lights[i];
            if (_clock>=until) { light.QueueFree(); _lights.RemoveAt(i); }
            else light.LightEnergy=(float)(until-_clock)*26f;
        }
    }

    private void ClearRebuilt(World world)
    {
        // A visible vehicle driving over cosmetic wreckage leaves just the scorch
        // and any real salvage crate. A hidden unit must never clear it remotely.
        foreach (var (id,pos) in _vehicleSites)
        {
            if (!world.Vision.IsVisible(Viewer,pos)) continue;
            foreach (var e in world.Spatial.Query(pos,1.85f))
            {
                if (e.IsInside || e.Def.IsAir || e.Unit == null || !e.Unit.Tags.Contains("vehicle") ||
                    (e.Pos-pos).Length > e.Radius+.64f || !world.CanSee(Viewer,e)) continue;
                _wrecks[id]=0;
                break;
            }
        }
        foreach (var (id,site) in _sites)
        {
            if (!_wreckNodes.ContainsKey(id)) { _sites.Remove(id); continue; }
            for (int y=site.y;y<site.y+site.h;y++)
            for (int x=site.x;x<site.x+site.w;x++)
                if (world.BuildingAt(x,y)!=0) _wrecks[id]=0;
        }
    }
}
