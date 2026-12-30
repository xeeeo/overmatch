using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

public partial class Vfx
{
    internal bool Balanced { get; init; }

    private sealed class Column(MeshInstance3D node, ShaderMaterial material)
    {
        public readonly MeshInstance3D Node = node;
        public readonly ShaderMaterial Material = material;
        public int Source;
        public float Life, Age, Heat;
        public Vec2 Site;
    }

    private readonly List<OmniLight3D> _firelight = new();
    private ImageTexture3D? _noise;
    private readonly BoxMesh _boundary = new();
    private readonly List<Column> _columns = new();

    private static ImageTexture3D Turbulence()
    {
        // Hardware trilinear filtering gives continuous, repeatable 3D noise at each octave.
        var random = new Random(814);
        var slices = new Godot.Collections.Array<Image>();
        var pixels = new byte[32*32*4];
        for (int i=0;i<32;i++)
        {
            random.NextBytes(pixels);
            slices.Add(Image.CreateFromData(32,32,false,Image.Format.Rgba8,pixels));
        }
        var volume = new ImageTexture3D();
        volume.Create(Image.Format.Rgba8,32,32,32,false,slices);
        return volume;
    }

    // Positive ids follow damaged entities, negative ids belong to dead wrecks.
    private Column? Ignite(int id, float size, float life)
    {
        var c = _columns.Find(v=>v.Source==0);
        if (c==null)
        {
            if (_columns.Count >= (Low?8:Balanced?12:20)) return null;
            var mat=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/combustion.gdshader") };
            mat.SetShaderParameter("turbulence",_noise??=Turbulence());
            mat.SetShaderParameter("steps",Low?12:Balanced?18:26);
            var node=new MeshInstance3D { Mesh=_boundary, MaterialOverride=mat,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(node);
            _columns.Add(c=new Column(node,mat));
        }
        c.Source=id;
        c.Life=life;
        c.Age=0;
        c.Node.Visible=true;
        c.Node.Scale=new Vector3(size,size*1.56f,size);
        c.Material.SetShaderParameter("seed",Math.Abs(id)%117*.719f);
        return c;
    }

    private static void PositionColumn(Column c, Vector3 at)
    {
        var s=c.Node.Scale;
        c.Node.Position=at+new Vector3(.14f*s.X,.5f*s.Y,0);
    }

    private void BurnWreck(DiedEvent death)
    {
        if (Camera==null || Camera.Position.DistanceSquaredTo(MapView.ToWorld(death.Pos))>70*70 || (!death.WasBuilding && !_wrecks.ContainsKey(death.EntityId))) return;
        var c=Ignite(-death.EntityId,death.WasBuilding?5.3f:3.2f,death.WasBuilding?22:11);
        if (c==null) return;
        c.Site=death.Pos;
        PositionColumn(c,MapView.ToWorld(death.Pos,death.WasBuilding ? .19f : .42f));
    }

    private void SyncColumns(World world)
    {
        if (Camera==null) return;
        foreach (var c in _columns)
        {
            if (c.Source==0) continue;
            if (c.Source<0 && c.Age<c.Life && _wrecks.GetValueOrDefault(-c.Source)>0)
            {
                c.Node.Visible=world.Vision.IsVisible(Viewer,c.Site);
                c.Heat=1-Mathf.SmoothStep(.37f,.86f,c.Age/c.Life);
                continue;
            }
            if (c.Source<0 || world.Get(c.Source) is not {} e || !Damaged(e) ||
                Camera.Position.DistanceSquaredTo(c.Node.Position)>72*72)
            {
                c.Node.Visible=false;
                c.Source=0;
            }
        }
        foreach (var e in world.Entities)
        {
            if (!Damaged(e)) continue;
            var at=MapView.ToWorld(e.Pos,(e.Unit?.FlightHeight??0)+(e.IsBuilding?1.1f:.72f));
            if (Camera.Position.DistanceSquaredTo(at)>70*70) continue;
            Column? c=null;
            foreach (var existing in _columns)
                if (existing.Source==e.Id) { c=existing; break; }
            c??=Ignite(e.Id,e.IsBuilding?4.2f:2.45f,0);
            if (c==null) continue;
            c.Node.Visible=true;
            c.Heat=e.HpFraction<.25f?1:0;
            PositionColumn(c,at);
        }

        bool Damaged(Entity e) => e.Alive && e.HpFraction<.5f && !e.IsInside && !e.UnderConstruction &&
            !e.IsInfantryLike() && world.CanSee(Viewer,e);
    }

    private void AdvanceColumns(float dt)
    {
        int lights = 0;
        foreach (var c in _columns)
        {
            c.Age+=dt;
            if (!c.Node.Visible) continue;
            // The volume provides the visible flame. A few pooled lights put
            // flickering reflections on wet ground and nearby hulls.
            if (!Low && lights<(Balanced?1:3) && c.Heat>.05f)
            {
                if (lights==_firelight.Count)
                {
                    var lamp=new OmniLight3D { LightColor=new Color("ff712b"), ShadowEnabled=false };
                    AddChild(lamp);
                    _firelight.Add(lamp);
                }
                var light=_firelight[lights++];
                light.Visible=true;
                var extent=c.Node.Scale;
                light.Position=c.Node.Position+new Vector3(-.14f*extent.X,-.31f*extent.Y,0);
                light.OmniRange=extent.X*1.09f;
                float t=c.Age+c.Source;
                light.LightEnergy=c.Heat*(2.1f+.48f*Mathf.Sin(16*t)+.37f*Mathf.Sin(9.3f*t));
            }
            c.Material.SetShaderParameter("heat",c.Heat);
            c.Material.SetShaderParameter("burst",c.Source<0?Mathf.Exp(-c.Age*3.75f):0f);
            c.Material.SetShaderParameter("fade",c.Source<0?Mathf.Clamp((c.Life-c.Age)*.45f,0,1):1f);
        }
        for(int i=lights;i<_firelight.Count;i++) _firelight[i].Visible=false;
    }
}
