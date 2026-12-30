using Godot;
using Overmatch.Sim.Data;

namespace Overmatch.Game;

internal sealed partial class Crossing
{
    // Recess the channel, keeping the road, units and ray picking on y=0.
    // UVs span the whole map on every patch so both banks share the terrain mask.
    const float WaterLevel = -1.83f;
    internal static ArrayMesh Surface(MapDef map)
    {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        void Point(float x, float north, float height)
        {
            mesh.SetUV(new Vector2(x/map.Width,1-north/map.Height));
            mesh.SetNormal(Vector3.Up);
            mesh.SetTangent(new Plane(Vector3.Right,1));
            mesh.AddVertex(new Vector3(x-map.Width*.5f,height,map.Height*.5f-north));
        }
        void Patch(float left,float south,float right,float north,float h)
        {
            Point(left,north,h); Point(right,north,h); Point(right,south,h);
            Point(left,north,h); Point(right,south,h); Point(left,south,h);
        }
        Patch(0,0,60,map.Height,0);
        Patch(68,0,map.Width,map.Height,0);
        Patch(60,0,68,map.Height,WaterLevel);
        foreach (var (y,width) in Spans) Patch(60,y-width*.5f,68,y+width*.5f,0);
        return mesh.Commit();
    }

    static readonly (int Y,int Width)[] Spans = { (48,8),(17,6),(79,6) };

    void Bridges(Node3D parent)
    {
        // Retaining walls run below the lip of each bank. Darker wet courses
        // and individual stone noses break the waterline on both sides.
        foreach (int s in new[]{-1,1})
        {
            float bank=64+s*4;
            Box(bank+s*.09f,48,-.96f,.2f,96,1.91f,"464645");
            for(int i=0;i<144;i++)
            {
                float y=(i+.5f)*2/3;
                if (Spans.Any(span=>Math.Abs(y-span.Y)<span.Width*.5f+.24f)) continue;
                float n=MathF.Sin(i*45.73f+s);
                Round(bank-s*.12f,y,-.64f,.88f+.29f*n,1.18f,1.53f,"69706a",6);
                Round(bank-s*(.38f+.17f*n),y,-1.39f,1.22f,1.38f,1.44f+.54f*n,"53585a",6);
            }
        }
        foreach (var (y,width) in Spans)
        {
            Box(64,y,-.16f,8.08f,width,.30f,"363538");
            for(int j=0;j<width;j++)
                Box(64,y-width*.5f+j+.5f,-.43f,8.1f,.19f,.34f,"343738");
            foreach (int s in new[]{-1,1})
            {
                float edge=y+s*width*.5f;
                // Plate girder, flange lips, vertical ribs and end bearings.
                Box(64,edge,-.34f,8.32f,.16f,.52f,"4c504e");
                foreach(float h in new[]{-.09f,-.58f})
                    Box(64,edge,h,8.34f,.35f,.071f,"6d6d64");
                for(int i=-7;i<=7;i++)
                    Box(64+i*.53f,edge+s*.106f,-.34f,.052f,.114f,.49f,"66675e");
                foreach(float x in new[]{60f,62.58f,65.42f,68f})
                {
                    Box(x,edge,-.58f,.68f,.71f,.29f,"313739");
                    Box(x,edge,-.76f,.93f,.98f,.17f,"a39986");
                    for(int k=0;k<5;k++)
                    {
                        float h=-.95f-k*.21f;
                        float w=.69f+k*.04f;
                        Box(x,edge,h,w,w+.14f,.198f,k>2?"414544":k%2==0?"766f61":"635f57");
                        Box(x,edge+s*(w*.5f+.067f),h,.023f,.04f,.21f,"363938");
                    }
                    Box(x,edge,-1.74f,1.01f,1.24f,.24f,"3b4143");
                }
                // Coping stones and iron parapet. Keep the centreline unobstructed.
                for(int i=0;i<20;i++)
                {
                    Box(59.25f+i*.5f,edge,.061f,.491f,.34f,.18f,i%3==0?"85847c":"969284");
                    if (i%2==1) Box(59.25f+i*.5f,edge,.399f,.071f,.095f,.56f,"464c4b");
                }
                foreach(float h in new[]{.34f,.64f})
                    Box(64,edge,h,10,.076f,.055f,"939588");
                foreach(int x in new[]{60,68})
                {
                    for(int i=0;i<4;i++)
                        Box(x,edge,.093f+i*.18f,.49f,.52f,.168f,i%2==1?"807c70":"736e65");
                    Box(x,edge,.774f,.62f,.63f,.112f,"b7ac93");
                    Lamp(x,edge,s);
                    if(!low && y==48) parent.AddChild(new OmniLight3D {
                        Position=new Vector3(x,2.42f,-y-s*3.37f), OmniRange=5.4f,
                        LightColor=new Color("ffb059"), LightEnergy=2.85f, ShadowEnabled=false
                    });
                }
            }
        }
    }
}
