using Godot;

namespace Overmatch.Game;

/// <summary>One mobile draw for ground contact on visible objects. No extra light or depth pass.</summary>
internal sealed class ContactShadows
{
    private readonly MultiMesh _batch;
    private int _count;

    internal ContactShadows(Node3D parent)
    {
        _batch = new MultiMesh {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new PlaneMesh { Size = Vector2.One },
            InstanceCount = 64, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D {
            Name = "ContactShadows", Multimesh = _batch,
            MaterialOverride = new ShaderMaterial {
                Shader = GD.Load<Shader>("res://assets/shaders/contact.gdshader"),
                RenderPriority = -2
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    internal void Begin(int upperBound)
    {
        _count = 0;
        if (upperBound > _batch.InstanceCount) _batch.InstanceCount = Mathf.NearestPo2(upperBound);
    }

    internal void Add(EntityView view)
    {
        var e = view.Entity;
        if (!view.Visible || e.Def.IsAir || e.IsInside || e.UnderConstruction) return;
        var scale = e.Building is { } b
            ? new Vector3(b.Width * 1.27f, 1, b.Height * 1.27f)
            : new Vector3(e.Radius * 2.85f, 1, e.Radius * 2.17f);
        var transform = view.Transform;
        transform.Basis *= Basis.FromScale(scale);
        transform.Origin.Y = .018f;
        _batch.SetInstanceTransform(_count++, transform);
    }

    internal void End() => _batch.VisibleInstanceCount = _count;
}
