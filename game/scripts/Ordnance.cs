using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

public partial class Vfx
{
    // One additive draw for flashes, incandescent rounds, exhaust and ricochets.
    private MultiMesh _rounds=null!;
    private int _count;
    private readonly List<Impulse> _impulses = new(320);
    private int _lastSmokeTick=-1;
    private enum Kind { Flash, Trace, Spark }
    private record struct Impulse(Kind Kind,Vector3 Origin,Vector3 Vector,float Size,float Life,float Seed,float Age=0);

    public override void _Ready()
    {
        _rounds=new MultiMesh {
            TransformFormat=MultiMesh.TransformFormatEnum.Transform3D, UseCustomData=true,
            Mesh=new QuadMesh { Size=Vector2.One }, InstanceCount=Low?160:384, VisibleInstanceCount=0
        };
        AddChild(new MultiMeshInstance3D {
            Name="Ordnance", Multimesh=_rounds, ExtraCullMargin=2,
            MaterialOverride=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/ordnance.gdshader"), RenderPriority=2 },
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private readonly List<(OmniLight3D Node,double Start)> _flashes=new(2);

    private void Illuminate(Vector3 at)
    {
        if (Low || Camera==null || at.DistanceSquaredTo(Camera.Position)>38*38) return;
        if (_flashes.Count<2)
        {
            var light=new OmniLight3D { LightColor=new Color("ffab62"), OmniRange=4, Visible=false };
            AddChild(light);
            _flashes.Add((light,-1));
        }
        for (int i=0;i<_flashes.Count;i++)
        {
            var (node,start)=_flashes[i];
            if (_clock-start<.14) continue;
            node.Position=at;
            _flashes[i]=(node,_clock);
            break;
        }
    }

    private void Emit(Kind kind,Vector3 at,Vector3 direction,float size,float life)
    {
        if (_impulses.Count>=(Low?112:300)) return;
        _impulses.Add(new(kind,at,direction,size,life,_cosmetic.NextSingle()*6.28f));
    }

    private void FireRound(World world,WeaponFiredEvent f)
    {
        if (world.Get(f.SourceId) is not {} src) return;
        var weapon=world.Rules.Weapon(f.WeaponId);
        if (weapon.Suicide) return;
        bool rifle=weapon.DamageType is "small_arms" or "sniper";
        bool rocket=weapon.Projectile.Kind=="missile" || weapon.Id.EndsWith("_rockets");
        float height=src.Def.IsAir ? src.Unit!.FlightHeight : src.IsBuilding ? 1.8f :
            src.Unit?.LocomotorClass==Locomotor.Infantry ? .98f : 1.24f;
        var start=MapView.ToWorld(f.From,height);
        var target=MapView.ToWorld(f.To,.95f);
        var aim=(target-start).Normalized();
        if (aim.LengthSquared()<.5f) return;
        var at=start+aim*Math.Min(start.DistanceTo(target)*.45f,Mathf.Clamp(src.Radius*1.65f,.68f,1.95f));
        if (weapon.DamageType=="toxin")
        {
            PuffAt(at,new Color("91bd56",.63f),.4f,1.3f,.55f);
            return;
        }
        float size=rifle?.73f:rocket?1.14f:1.92f;
        Emit(Kind.Flash,at+aim*(size*.15f),aim,size,rifle?.074f:.127f);
        if (!rifle)
        {
            PuffAt(at+aim*.24f,new Color("9a9587",.48f),.34f,rocket?1.6f:2.3f,.57f);
            if (!rocket)
            {
                Illuminate(at);
                Vector3 side=Vector3.Up.Cross(aim);
                for (int sign=-1;sign<=1;sign+=2)
                    Emit(Kind.Flash,at+side*(sign*.23f),side*sign,.9f,.09f);
            }
        }
        if (f.ProjectileId==0 && world.Vision.IsVisible(Viewer,f.To))
            Emit(Kind.Trace,at,target-at,weapon.DamageType=="sniper"?1.9f:.94f,.068f);
    }

    private void HitRound(World world,HitEvent hit)
    {
        var weapon=world.Rules.Weapon(hit.WeaponId);
        bool light=weapon.DamageType is "small_arms" or "sniper";
        var victim=world.Get(hit.TargetId);
        var at=MapView.ToWorld(hit.Pos,victim?.Unit?.FlightHeight is >0 ? victim.Unit.FlightHeight : .81f);
        if (weapon.Splash is { Radius:>1 }) Blast(hit.Pos,1.55f);
        if (weapon.DamageType=="toxin") return;
        Emit(Kind.Flash,at,Vector3.Right,light?.42f:1.58f,light?.079f:.15f);
        if (!light) PuffAt(at,new Color("655846",.61f),.3f,1.47f,.46f);
        for (int i=0;i<(light?2:Low?5:9);i++)
        {
            float angle=_cosmetic.NextSingle()*Mathf.Tau;
            var launch=new Vector3(Mathf.Cos(angle),.25f+_cosmetic.NextSingle(),Mathf.Sin(angle));
            Emit(Kind.Spark,at,launch*((light?2:4)+_cosmetic.NextSingle()*2),light?.16f:.31f,
                (light?.12f:.28f)+.09f*_cosmetic.NextSingle());
        }
    }

    private void DrawRound(Vector3 at,Vector3 axis,float width,Color data)
    {
        if (_count>=_rounds.InstanceCount || axis.LengthSquared()<.00001f) return;
        Vector3 across=axis.Cross(Math.Abs(axis.Normalized().Y)>.98f?Vector3.Right:Vector3.Up).Normalized();
        var pose=new Basis(axis,across*width,axis.Cross(across).Normalized());
        _rounds.SetInstanceTransform(_count,new Transform3D(pose,at));
        _rounds.SetInstanceCustomData(_count++,data);
    }

    public void SyncProjectiles(World world,float alpha)
    {
        foreach (var (node,start) in _flashes)
        {
            float fade=Mathf.Clamp(1-(float)(_clock-start)/.14f,0,1);
            node.Visible=fade>0;
            node.LightEnergy=4.6f*fade*fade;
        }
        _count=0;
        foreach (var shot in world.Projectiles)
        {
            if (!world.Vision.IsVisible(Viewer,shot.Pos)) continue;
            var pos=Vec2.Lerp(shot.PrevPos,shot.Pos,alpha);
            if (!world.Vision.IsVisible(Viewer,pos)) continue;
            bool arc=shot.Weapon.Projectile.Arc;
            bool motor=shot.Homing || shot.Weapon.Id.EndsWith("_rockets");
            float u=Mathf.Clamp(shot.Progress+(shot.Pos-shot.PrevPos).Length*alpha/Math.Max(.01f,shot.TotalDistance),0,1);
            var at=MapView.ToWorld(pos,1.2f+(arc?Mathf.Sin(u*Mathf.Pi)*shot.TotalDistance*.15f:0));
            var dir=(shot.Aim-shot.Pos).Normalized;
            var axis=new Vector3(dir.X,arc?.47f*Mathf.Cos(u*Mathf.Pi):0,-dir.Y).Normalized();
            DrawRound(at-axis*.37f,axis*(motor?1.21f:1.42f),motor?.45f:.32f,new Color(0,0,0,1));
            if (!motor) continue;
            DrawRound(at-axis*.32f,axis*.68f,.43f,new Color(1,.18f,shot.Id%7,0));
            if (_lastSmokeTick!=world.Tick)
                PuffAt(at-axis*.31f,new Color("bfbbb0",.49f),.26f,.96f,.67f);
        }
        _lastSmokeTick=world.Tick;
        float dt=(float)GetProcessDeltaTime();
        for (int i=_impulses.Count-1;i>=0;i--)
        {
            var fx=_impulses[i];
            float t=fx.Age/fx.Life;
            if (t>=1) { _impulses[i]=_impulses[^1]; _impulses.RemoveAt(_impulses.Count-1); continue; }
            var v=fx.Vector;
            switch (fx.Kind)
            {
                case Kind.Flash:
                    float size=fx.Size*(.86f+.43f*t);
                    DrawRound(fx.Origin,v*size,size*.83f,new Color(1,t,fx.Seed,0));
                    break;
                case Kind.Trace:
                    float len=Math.Min(v.Length()*.33f,fx.Size);
                    DrawRound(fx.Origin+v*(.16f+.69f*t),v.Normalized()*len,.174f,new Color(0,t*.52f,0,1));
                    break;
                case Kind.Spark:
                    var point=fx.Origin+v*fx.Age-Vector3.Up*(9*fx.Age*fx.Age);
                    var tangent=(v-Vector3.Up*(18*fx.Age)).Normalized();
                    if (point.Y>0) DrawRound(point,tangent*fx.Size,.11f,new Color(0,t,0,0));
                    break;
            }
            _impulses[i]=fx with { Age=fx.Age+dt };
        }
        if (_rounds.VisibleInstanceCount!=_count) _rounds.VisibleInstanceCount=_count;
    }
}
