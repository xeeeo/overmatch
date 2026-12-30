using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

// One bounded batch. Each stamp draws two tread lanes and a short wake of disturbed soil.
internal sealed class VehicleTrails
{
    private readonly MultiMesh _batch;
    private readonly ShaderMaterial _material;
    private int _next, _live;
    private float _time;

    internal VehicleTrails(Node3D parent, bool low)
    {
        _batch=new MultiMesh {
            TransformFormat=MultiMesh.TransformFormatEnum.Transform3D, UseCustomData=true,
            Mesh=new PlaneMesh { Size=Vector2.One }, InstanceCount=low?256:768, VisibleInstanceCount=0
        };
        _material=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/trails.gdshader"), RenderPriority=-1 };
        parent.AddChild(new MultiMeshInstance3D {
            Name="VehicleTrails", Multimesh=_batch, MaterialOverride=_material, ExtraCullMargin=1,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    internal void Preview(Vector3? at)
    {
        if (at is {} centre)
        {
            _batch.SetInstanceTransform(0,new Transform3D(Basis.Identity,centre));
            _batch.SetInstanceCustomData(0,new Color(0,1,1,1));
        }
        _batch.VisibleInstanceCount=at.HasValue?1:0;
    }

    internal void Begin(float seconds)
    {
        _time=seconds;
        _material.SetShaderParameter("clock_s",seconds);
    }

    internal void Add(EntityView view,MapGrid grid,bool crossing)
    {
        if (view.Entity.Unit?.LocomotorClass is not (Locomotor.Tracked or Locomotor.Wheeled)) return;
        var pos=view.Position;
        ref var previous=ref view.LastStamp;
        if (!view.Visible || !previous.HasValue || previous.Value.DistanceSquaredTo(pos)>4)
        {
            previous=view.Visible?pos:null;
            return;
        }
        Vector3 travel=pos-previous.Value;
        if (travel.LengthSquared()<.36f*.36f) return;
        Vector3 centre=previous.Value+travel*.5f;
        previous=pos;
        CellType ground=grid.Get(Mathf.FloorToInt(centre.X),Mathf.FloorToInt(-centre.Z));
        if (ground is CellType.Water or CellType.Cliff or CellType.Structure) return;
        bool road=ground==CellType.Road;
        bool tracks=view.Entity.Unit.LocomotorClass==Locomotor.Tracked;
        float width=Mathf.Clamp(view.Entity.Radius*1.95f,1.1f,2.4f);
        var axis=travel.Normalized();
        centre.Y=.023f;
        var basis=new Basis(axis*(travel.Length()+.04f),Vector3.Up,axis.Cross(Vector3.Up)*width);
        _batch.SetInstanceTransform(_next,new Transform3D(basis,centre));
        _batch.SetInstanceCustomData(_next,new Color(_time,tracks?1:0,road?.50f:1,road?0:crossing?.35f:1));
        _next=(_next+1)%_batch.InstanceCount;
        if (_live<_batch.InstanceCount) _batch.VisibleInstanceCount=++_live;
    }
}
