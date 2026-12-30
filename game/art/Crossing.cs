using Godot;
using Overmatch.Sim.Data;

namespace Overmatch.Game;

// Map-local scenery, with no colliders. Coordinates follow the sim, including north-positive Y.
internal sealed partial class Scenery
{
    readonly Random rng = new(2030);
    readonly Dictionary<(int,int,int), List<(Transform3D pose,Color color)>> batches = new();
    readonly bool low;
    readonly bool tightBatches=OS.HasFeature("macos") && !GameSettings.Tablet;
    float R() => rng.NextSingle();
    public Scenery(Node3D parent, MapDef map, bool low)
    {
        this.low = low;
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
            Round(x,y,.04f,h*1.45f,h,h*.73f,R()>.5f?"676766":"404849",6);
            if (!low && R()<.62f)
                for (int k=0;k<6;k++) Box(x+R()*.64f-.32f,y+R()*.25f,.24f,.19f,.18f,.3f+R()*.62f,k%2==0?"838044":"575f29",4);
            if (j%13==0)
            {
                float size=.64f+R()*.64f;
                if(Math.Abs(y-48)<6) size*=.52f;
                Tree(x,y,size);
            }
            else if (j%3==0) Round(x,y,.29f,1.1f,1.12f,.89f,"525934",3);
        }
        foreach (var n in map.Neutrals.Where(n=>n.Id.StartsWith("civilian")))
        {
            float w=n.Id=="civilian_block"?4:3;
            // Leave the east yard approach open to view behind the garrisonable house.
            if (n.X!=79) Tree(n.X+.3f,n.Y+w-.29f,.86f+R()*.46f);
            Gardens(n.X,n.Y,w);
            if (!low)
                for(int j=0;j<34;j++)
                {
                    var x=n.X+.14f+(w-.28f)*R();
                    var y=n.Y+.06f+R()*.26f;
                    Round(x,y,.36f+R()*.21f,.087f,.084f,.08f,j%2==0?"b86b67":"c49784");
                }
            for (int i=0;i<9;i++)
                if (n.Y>48) Box(n.X+.25f+i*(w-.5f)/8,n.Y+w-.13f,.51f,w/9-.02f,.24f,.11f,"928977");
            for (var j=0;j<10;j++)
                if (Math.Abs(j-5)>1) Round(n.X+w*j*.1f,n.Y+.15f,.27f,.5f,.38f,.58f+R()*.35f,"495337",3);
            if (n.Y>48) Box(n.X+w*.5f,n.Y+w-.1f,.22f,w,.19f,.5f,"877d68");
        }
        foreach(var b in map.Blocked)
            for(int i=0;i<10;i++) Tree(b.X+R()*b.W,b.Y+R()*b.H,1+R());
        // Scatter low ground cover along the verge. Skip intersections and decks.
        for (int i=0;i<(low?800:GameSettings.Balanced?3200:4900);i++)
        {
            float x=26+R()*76;
            if (x is >31 and <39 or >59 and <69 or >89 and <97) continue;
            float y=48+(i%2==0?1:-1)*(4.35f+R()*2.7f);
            if(map.Neutrals.Any(n=>Math.Abs(n.X+(n.Id=="civilian_block"?2:1.5f)-x)<.69f && (n.Y-48)*(y-48)>0)) continue;
            if (R()<.22f) Round(x,y,.025f,.18f,.14f,.08f,"8e866e");
            else Box(x,y,.11f,.24f,.25f,.12f+R()*.29f,R()<.23f?"918a4d":"596432",4,R()-.5f);
        }
        // Telephone line across the southern village.
        int[] poles = { 40, 49, 56, 73, 80 };
        for(int i=0;i<poles.Length;i++)
        {
            int x=poles[i];
            Box(x,42,1.45f,.108f,.108f,2.9f,"433731");
            Box(x,42,2.71f,.09f,.94f,.09f,"423731");
            for (int s=-1;s<=1;s+=2)
            {
                Box(x,42+s*.32f,2.79f,.074f,.074f,.14f,"75716a");
                if(i==0) continue;
                int span=x-poles[i-1];
                float Height(int k) => 2.84f-.35f*MathF.Sin(k*MathF.PI/span);
                for(int k=0;k<span;k++)
                {
                    float a=Height(k), b=Height(k+1);
                    Box(poles[i-1]+k+.5f,42+s*.32f,(a+b)*.5f,
                        MathF.Sqrt(1+(b-a)*(b-a))+.008f,.016f,.016f,"292728",0,MathF.Atan(b-a));
                }
            }
        }
        // Skirt under the playable rectangle, beyond maximum camera reach.
        Box(64,48,-2.14f,640,640,.25f,"182833");
        foreach (var s in new[]{0,1})
        {
            Box(64,96*s,.015f,128,.1f,.03f,"c09d60");
            Box(128*s,48,.015f,.1f,96,.03f,"c09d60");
        }
        Bridges(parent);
        Bake(parent);
    }

    void Gardens(float x,float y,float width)
    {
        int sign=y>48 ? -1 : 1;
        float edge=sign<0 ? y : y+width;
        float distance=Math.Abs(edge-(48-sign*4.03f));
        float mid=x+width*.5f;
        // Flagstones stay flush in traversable terrain. Curbs and low walls
        // sit inside the garrison footprint with a gap at the entrance.
        int count=(int)Math.Ceiling(distance/.44f);
        for(int i=0;i<count;i++)
        {
            float z=edge+sign*(i+.5f)*distance/count;
            Box(mid,z,.012f,.83f,distance/count-.012f,.029f,i%3==0?"505453":"60615b");
            foreach(int side in new[]{-1,1})
                Box(mid+side*.45f,z,.022f,.068f,distance/count-.014f,.052f,"706d60");
        }
        foreach(int side in new[]{-1,1})
        {
            float gate=mid+side*.65f;
            Box(gate,edge-sign*.16f,.276f,.19f,.21f,.562f,"746959");
            Box(gate,edge-sign*.16f,.565f,.231f,.24f,.082f,"958c75");
            float run=width*.5f-.69f;
            for(int j=0;j<5;j++)
            {
                float px=gate+side*(j+.5f)*run/5;
                Box(px,edge-sign*.16f,.16f,run/5-.009f,.18f,.316f,j%2==0?"625e53":"736e5d");
                Box(px,edge-sign*.16f,.338f,run/5-.009f,.22f,.055f,"9b9381");
            }
            if (low) continue;
            for (int j=0;j<7;j++)
            {
                float z=y+.23f+j*(width-.46f)/6;
                Box(mid+side*(width*.5f-.09f),z,.14f,.14f,width/7-.01f,.28f,j%2==0?"746d61":"827668");
            }
        }
    }

    void Lamp(float x,float y,int side)
    {
        Box(x,y,.107f,.265f,.265f,.214f,"454444");
        Box(x,y,.227f,.222f,.222f,.05f,"706454");
        Box(x,y,2.57f,.135f,.126f,.085f,"9b8665");
        Box(x,y,1.34f,.064f,.064f,2.62f,"373c3d");
        Box(x,y,.43f,.132f,.132f,.86f,"3b3a35");
        Box(x,y,.81f,.141f,.141f,.042f,"ad9773");
        Box(x,y-side*.26f,2.64f,.085f,.64f,.08f,"535756");
        Box(x,y-side*.54f,2.71f,.209f,.31f,.072f,"292f36");
        Box(x,y-side*.54f,2.507f,.164f,.265f,.044f,"574634");
        Box(x,y-side*.54f,2.60f,1,1,1,"ffffff",5);
        Box(x,y-side*.54f,2.60f,.155f,.246f,.14f,"ffbc65",2);
    }

    void Tree(float x,float y,float size)
    {
        Box(x,y,.88f*size,.148f*size,.14f*size,1.76f*size,"493a2e",0,.08f);
        int count=low?7:13;
        for (int i=0;i<count;i++)
        {
            float a=i*2.4f, r=.22f+R()*.88f;
            var offset=new Vector3(MathF.Sin(a)*r,2.87f-r+R()*.42f,MathF.Cos(a)*r)*size;
            var start=new Vector3(x-.06f*size,.88f*size,-y);
            var delta=offset-Vector3.Up*.88f*size;
            if (i<8)
            {
                var limb=new Basis(new Quaternion(Vector3.Up,delta.Normalized()));
                Add(0,new Transform3D(limb*Basis.FromScale(new Vector3(.069f*size,delta.Length(),.061f*size)),start+delta*.5f),"483b32");
            }
            float w=size*(.98f+R()*.57f);
            if (!low)
            {
                // Smaller secondary forks tie the outer sprays back to the trunk.
                var fork=new Vector3(delta.Z,.36f*size,-delta.X)*.33f+delta*.25f;
                var twig=new Basis(new Quaternion(Vector3.Up,fork.Normalized()));
                Add(0,new Transform3D(twig*Basis.FromScale(new Vector3(.038f*size,fork.Length(),.032f*size)),start+delta*.68f+fork*.5f),"45372e");
            }
            var crown=new Basis(Vector3.Up,a)*Basis.FromScale(new Vector3(w,w*(i%3==1?.76f:.98f),w*1.21f));
            Add(3,new Transform3D(crown,new Vector3(x,0,-y)+offset),
                (i%4) switch { 0=>"475627",1=>"606e38",2=>"34462a",_=>"75743b" });
        }
    }

    // Cluster geometry is shared across all trees and hedgerows. Short lancets break up
    // the silhouette without alpha-card sorting, even when viewed from above.
    ArrayMesh Foliage(bool grass)
    {
        using var mesh=new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        // Preserve tree locations and silhouettes. Trim the sub-pixel leaves per tuft.
        int count=grass ? (low?4:GameSettings.Balanced?6:8) : (low?24:GameSettings.Balanced?37:49);
        for(int i=0;i<count;i++)
        {
            float a=i*2.39996f+R()*.56f, y=1-2*(i+.5f)/count;
            float r=MathF.Sqrt(1-y*y);
            var dir=new Vector3(r*MathF.Cos(a),y,r*MathF.Sin(a));
            var tangent=new Vector3(-MathF.Sin(a),0,MathF.Cos(a));
            var basePoint=grass?new Vector3(dir.X,-1,dir.Z)*.5f:dir*(.17f+.22f*R());
            var stem=grass ? new Vector3(dir.X*.41f,.6f+.57f*R(),dir.Z*.41f)
                : dir*(.145f+.061f*R())+Vector3.Up*.038f;
            var side=grass?tangent:tangent.Rotated(dir,R()*3.14f);
            var normal=(dir+Vector3.Up*(grass?1.55f:.68f)).Normalized();
            void V(Vector3 v,float along,Vector3 n,float lateral=0)
            {
                mesh.SetUV(new Vector2(along,lateral));
                mesh.SetNormal(n);
                mesh.AddVertex(v);
            }
            // A terminal leaf and two smaller opposing leaves, each with
            // a crease, a drooping tip and changing normal along the blade.
            for (int j=0;j<(grass?1:3);j++)
            {
                float sign=j==1?1:-1;
                var root=basePoint+stem*(j==0?.23f:.087f);
                var blade=j==0?stem:stem*.44f+side*sign*(.105f+.046f*R());
                var edge=(j==0?side:dir.Rotated(side,.6f))*(grass?.074f:.037f+R()*.038f);
                var mid=root+blade*.41f+Vector3.Up*(grass?.044f:.019f);
                var tip=root+blade;
                V(root,0,normal); V(mid+edge,.46f,normal,grass?0:1); V(tip,1,normal);
                V(tip,1,normal); V(mid-edge,.46f,(normal-edge*3).Normalized(),grass?0:-1); V(root,0,normal);
            }
        }
        mesh.Index();
        return mesh.Commit();
    }

    void Round(float x,float y,float z,float w,float d,float h,string color,int kind=1)
        => Box(x,y,z,w,d,h,color,kind,R()*.45f);
    void Box(float x,float y,float z,float w,float d,float h,string color,int kind=0,float tilt=0)
    {
        var basis = new Basis(Vector3.Back,tilt)*Basis.FromScale(new Vector3(w,h,d));
        Add(kind,new Transform3D(basis,new Vector3(x,z,-y)),color);
    }

    void Add(int kind,Transform3D pose,string color)
    {
        // Limit off-screen triangles for dense leaf clusters and roadside grass.
        // Tighter culling trades draw calls for fewer transforms on desktop Metal.
        // Preserve the tablet batch budget pending hardware measurements.
        int span=kind is 3 or 4 ? (tightBatches?6:10) : (tightBatches?16:24);
        var key=((int)pose.Origin.X/span,(int)-pose.Origin.Z/span,kind);
        if (!batches.TryGetValue(key,out var list)) batches[key]=list=new();
        list.Add((pose,new Color(color).SrgbToLinear()));
    }

    void Bake(Node3D parent)
    {
        var solid = new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/dressed_stone.gdshader") };
        var glow = new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled=true,Emission=new Color("ff9136"),EmissionEnergyMultiplier=7 };
        var leaves = new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/wind.gdshader") };
        var box = new BoxMesh();
        var ball = new SphereMesh { RadialSegments=7,Rings=3 };
        var plain = new StandardMaterial3D { VertexColorUseAsAlbedo=true,Roughness=.68f };
        var stone = new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/riprap.gdshader") };
        var halo=new QuadMesh { Size=new Vector2(3.22f,3.22f) };
        var flare=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/lantern.gdshader") };
        var pool=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/light_pool.gdshader") };
        var poolMesh=new PlaneMesh { Size=Vector2.One };
        var canopy=Foliage(false);
        var grass=Foliage(true);
        var shade=new SphereMesh { RadialSegments=6, Rings=2, Radius=.405f, Height=.81f };
        foreach (var ((_,_,kind), items) in batches)
        {
            var mesh = new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,
                Mesh=kind switch { 7=>poolMesh, 6=>ball, 3=>canopy, 4=>grass, 5=>halo, 1=>ball, _=>box }, InstanceCount=items.Count };
            for (int i=0;i<items.Count;i++)
            {
                mesh.SetInstanceTransform(i,items[i].pose);
                mesh.SetInstanceColor(i,items[i].color);
            }
            if (kind==3)
            {
                // A compact solid crown casts a stable penumbra through all shadow cascades.
                var proxy=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                    Mesh=shade, InstanceCount=items.Count };
                for(int i=0;i<items.Count;i++) proxy.SetInstanceTransform(i,items[i].pose);
                parent.AddChild(new MultiMeshInstance3D { Multimesh=proxy,
                    CastShadow=GeometryInstance3D.ShadowCastingSetting.ShadowsOnly });
            }
            parent.AddChild(new MultiMeshInstance3D { Multimesh=mesh,
                MaterialOverride=kind switch { 7=>pool, 1=>plain, 6=>stone, 2=>glow, 5=>flare, 3 or 4=>leaves, _=>solid }, VisibilityRangeEnd=kind==4?(low?40:64):0,
                CastShadow=kind is 2 or 3 or 4 or 5 or 7 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On });
        }
    }
}
