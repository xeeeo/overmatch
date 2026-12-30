using Godot;

namespace Overmatch.Game;

/// <summary>Distance-driven gait. Bones share a fixed ground root, leaving the sim pivot alone.</summary>
internal sealed class Footwork
{
    private readonly record struct Joint(int Id, Vector3 At, Basis Rest);
    private readonly record struct Leg(Joint Hip, Joint Knee, Joint Ankle);
    private readonly record struct Person(Joint Body, Leg Left, Leg Right);
    private readonly Skeleton3D _rig;
    private readonly List<Person> _people = new();
    private readonly Transform3D _parent;
    private readonly float _stride;
    private float _phase, _blend;

    internal Footwork(Skeleton3D rig, int id)
    {
        _rig=rig;
        _phase=Mathf.PosMod(id*.618034f,1);
        _stride=1.28f+.04f*(id%4);
        _parent=rig.GetBoneGlobalRest(rig.FindBone("Ground")).AffineInverse();
        Joint Get(string name)
        {
            int i=rig.FindBone(name);
            var rest=rig.GetBoneGlobalRest(i);
            return new(i,rest.Origin,rest.Basis);
        }
        Leg Side(string name) => new(Get(name+"Thigh"),Get(name+"Shin"),Get(name+"Foot"));
        for (int i=0;rig.FindBone($"Step{i}Body")>=0;i++)
            _people.Add(new(Get($"Step{i}Body"),Side($"Step{i}L"),Side($"Step{i}R")));
    }

    private void Pose(Joint joint, Vector3 point, Basis rotation)
    {
        _rig.SetBonePosePosition(joint.Id,_parent*joint.At.Lerp(point,_blend));
        var rest=_parent.Basis*joint.Rest;
        var turned=_parent.Basis*rotation*joint.Rest;
        _rig.SetBonePoseRotation(joint.Id,rest.GetRotationQuaternion().Slerp(turned.GetRotationQuaternion(),_blend));
    }

    internal void Advance(float metres, float dt)
    {
        if (metres>1 || dt<=0) return;
        if (metres<.0001f && _blend==0) return;
        _phase=Mathf.PosMod(_phase+metres/_stride,1);
        _blend=Mathf.MoveToward(_blend,metres>.0001f?1:0,dt*(metres>.0001f?10:5));
        float phase=_phase;
        foreach (var person in _people)
        {
            float turn=Mathf.Sin(phase*Mathf.Tau);
            float bounce=Mathf.Cos((phase-.18f)*2*Mathf.Tau);
            var shift=new Vector3(.018f*turn,-.054f-.031f*bounce,.033f*turn);
            Pose(person.Body,person.Body.At+shift,new Basis(Vector3.Up,.14f*turn)*new Basis(Vector3.Back,-.12f+.035f*bounce));
            Step(person.Left,phase,shift);
            Step(person.Right,Mathf.PosMod(phase+.5f,1),shift);
            phase=Mathf.PosMod(phase+.381966f,1);
        }
    }

    private void Step(Leg leg, float phase, Vector3 shift)
    {
        // During stance the boot moves backwards exactly as far as the soldier advances.
        const float contact=.38f;
        float u=Mathf.Clamp((phase-contact)/(1-contact),0,1);
        float swing=Mathf.Sin(Mathf.Pi*u);
        float forward=phase<contact ? _stride*(contact*.5f-phase) : -_stride*contact*.5f*Mathf.Cos(Mathf.Pi*u);
        float toe=-.66f*Mathf.Sin(u*Mathf.Tau)*swing;
        var hip=leg.Hip.At+shift;
        var ankle=leg.Ankle.At+new Vector3(forward,.155f*swing*swing,0);
        var ray=ankle-hip;
        float length=Mathf.Max(.01f,Mathf.Sqrt(ray.X*ray.X+ray.Y*ray.Y));
        var a=leg.Knee.At-leg.Hip.At;
        var b=leg.Ankle.At-leg.Knee.At;
        float upper=a.X*a.X+a.Y*a.Y;
        float lower=b.X*b.X+b.Y*b.Y;
        float along=(upper-lower+length*length)/(2*length);
        float bend=Mathf.Sqrt(Mathf.Max(0,upper-along*along));
        var knee=hip+new Vector3((ray.X*along-ray.Y*bend)/length,(ray.Y*along+ray.X*bend)/length,0);
        knee.Z=Mathf.Lerp(hip.Z,ankle.Z,.5f);
        static Basis Rotate(Vector3 from,Vector3 to) => new(Vector3.Back,
            Mathf.Atan2(from.X*to.Y-from.Y*to.X,from.X*to.X+from.Y*to.Y));
        Pose(leg.Hip,hip,Rotate(a,knee-hip));
        Pose(leg.Knee,knee,Rotate(b,ankle-knee));
        Pose(leg.Ankle,ankle,new Basis(Vector3.Back,toe));
    }
}
