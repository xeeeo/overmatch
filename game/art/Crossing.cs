using Godot;
using Overmatch.Sim.Data;

namespace Overmatch.Game;

// Map-local scenery, with no colliders. Coordinates follow the sim, including north-positive Y.
internal sealed class Crossing
{
    readonly Random rng = new(2030);
    readonly Dictionary<(int,int,int), List<(Transform3D pose,Color color)>> batches = new();
    readonly bool low;
    float R() => rng.NextSingle();
    public Crossing(Node3D parent, MapDef map, bool low)
    {
        this.low = low;
        foreach (var (y,width) in new[]{(48,8),(17,6),(79,6)})
        foreach (int s in new[]{-1,1})
        {
            var edge = y+s*width*.5f;
            Box(64,edge,.1f,10,.28f,.27f,"939188");
            for (int i=-5;i<=5;i++)
            {
                Box(64+i,edge,.36f,.075f,.12f,.6f,"454949");
                if (i%4==0) Box(64+i,edge,.31f,.58f,.52f,.73f,"8f897b");
            }
            foreach (float h in new[]{.39f,.63f}) Box(64,edge,h,10,.08f,.07f,"929693");
            for (int i=-1;i<=1;i++)
            {
                var x = 64+i*4;
                Box(x,edge+s*.13f,.21f,.42f,.23f,.38f,"6e675c");
                if (i!=0) Lamp(x,edge,s);
            }
        }
        for (int x=28;x<=100;x+=8)
        {
            if (Math.Abs(x-64)<8 || x==36 || x==92) continue;
            foreach (int s in new[]{-1,1}) Lamp(x,48+s*4.11f,s);
        }
        // Riprap and reeds are inside the water mask. Crowns overhang the bank.
        foreach (int s in new[]{-1,1})
        for (int j=0;j<384;j++)
        {
            float y=j*.25f;
            if (Math.Abs(y-48)<4.35f || Math.Abs(y-17)<3.4f || Math.Abs(y-79)<3.4f) continue;
            var x=64+s*(3.97f-R()*.58f);
            var h=.17f+R()*.56f;
            Round(x,y,.04f,h*1.5f,h,h,R()>.5f?"777978":"4a5351");
            if (!low && R()<.62f)
                for (int k=0;k<6;k++) Box(x+R()*.64f-.32f,y+R()*.25f,.19f,.053f,.04f,.2f+R()*.59f,k%2==0?"838044":"575f29",4);
            if (j%16==0) Tree(x,y,.5f+R()*.57f);
        }
        foreach (var n in map.Neutrals.Where(n=>n.Id.StartsWith("civilian")))
        {
            float w=n.Id=="civilian_block"?4:3;
            Tree(n.X+.3f,n.Y+w-.29f,.7f);
            for (var j=0;j<10;j++) Round(n.X+w*j*.1f,n.Y+.15f,.27f,.5f,.38f,.58f+R()*.35f,"495337",3);
            Box(n.X+w*.5f,n.Y+w-.1f,.22f,w,.19f,.5f,"877d68");
        }
        foreach(var b in map.Blocked)
            for(int i=0;i<10;i++) Tree(b.X+R()*b.W,b.Y+R()*b.H,1+R());
        // Scatter low ground cover along the verge. Skip intersections and decks.
        for (int i=0;i<(low?400:2400);i++)
        {
            float x=26+R()*76;
            if (x is >31 and <39 or >59 and <69 or >89 and <97) continue;
            float y=48+(i%2==0?1:-1)*(4.35f+R()*2.7f);
            if (R()<.22f) Round(x,y,.025f,.18f,.14f,.08f,"8e866e");
            else Box(x,y,.072f,.055f,.073f,.11f+R()*.28f,R()<.3f?"a28b4d":"657038",4,R()-.5f);
        }
        // Telephone line across the southern village.
        for (int x=40;x<=80;x+=8)
        {
            if (x==64) continue;
            Box(x,42,1.45f,.13f,.13f,2.9f,"433731");
            Box(x,42,2.71f,.1f,.94f,.11f,"423731");
            if (x==80) break;
            int span = x==56 ? 16 : 8;
            for (int s=-1;s<=1;s+=2)
            for (int k=0;k<span;k++)
                Box(x+k+.5f,42+s*.32f,2.78f-.35f*MathF.Sin((k+.5f)*MathF.PI/span),1.03f,.024f,.025f,"242328",
                    0,-.14f*MathF.Cos((k+.5f)*MathF.PI/span));
        }
        // Skirt under the playable rectangle, beyond maximum camera reach.
        Box(64,48,-.26f,640,640,.25f,"182833");
        foreach (var s in new[]{0,1})
        {
            Box(64,96*s,.015f,128,.1f,.03f,"c09d60");
            Box(128*s,48,.015f,.1f,96,.03f,"c09d60");
        }
        Bake(parent);
    }

    void Lamp(float x,float y,int side)
    {
        Box(x,y,1.34f,.09f,.09f,2.62f,"41494d");
        Box(x,y-side*.26f,2.64f,.085f,.64f,.08f,"535756");
        Box(x,y-side*.54f,2.62f,.28f,.44f,.14f,"343636");
        Box(x,y-side*.54f,2.53f,.255f,.38f,.11f,"ffbc65",2);
    }

    void Tree(float x,float y,float size)
    {
        Box(x,y,size,.21f*size,.21f*size,2*size,"51432e");
        for (int i=0;i<(low?5:16);i++)
        {
            var angle=i*2.4f;
            var r=R()*.95f;
            Round(x+MathF.Sin(angle)*r*size,y+MathF.Cos(angle)*r*size,(2.55f-r+R()*.5f)*size,
                size*(.85f+R()),size*1.32f,size*(.9f+R()),new[]{"39472a","455734","586632","707738"}[i%4],3);
        }
    }

    void Round(float x,float y,float z,float w,float d,float h,string color,int kind=1)
        => Box(x,y,z,w,d,h,color,kind,R()*.45f);
    void Box(float x,float y,float z,float w,float d,float h,string color,int kind=0,float tilt=0)
    {
        var key = ((int)x/24,(int)y/24,kind);
        if (!batches.TryGetValue(key,out var list)) batches[key]=list=new();
        var basis = new Basis(Vector3.Back,tilt)*Basis.FromScale(new Vector3(w,h,d));
        list.Add((new Transform3D(basis,new Vector3(x,z,-y)),new Color(color).SrgbToLinear()));
    }

    void Bake(Node3D parent)
    {
        var solid = new StandardMaterial3D { VertexColorUseAsAlbedo=true,Roughness=.68f };
        var glow = new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled=true,Emission=new Color("ffb25b"),EmissionEnergyMultiplier=6 };
        var leaves = new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/wind.gdshader") };
        var box = new BoxMesh();
        var ball = new SphereMesh { RadialSegments=7,Rings=3 };
        using var crown = new SurfaceTool();
        crown.CreateFrom(ball,0);
        crown.Deindex();
        crown.SetSmoothGroup(uint.MaxValue);
        crown.GenerateNormals();
        var canopy = crown.Commit();
        foreach (var ((_,_,kind), items) in batches)
        {
            var mesh = new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,
                Mesh=kind==3?canopy:kind==1?ball:box, InstanceCount=items.Count };
            for (int i=0;i<items.Count;i++)
            {
                mesh.SetInstanceTransform(i,items[i].pose);
                mesh.SetInstanceColor(i,items[i].color);
            }
            parent.AddChild(new MultiMeshInstance3D { Multimesh=mesh,
                MaterialOverride=kind==2?glow:kind>=3?leaves:solid, VisibilityRangeEnd=kind==4?(low?40:64):0 });
        }
    }
}
