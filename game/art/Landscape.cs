using Godot;
using Overmatch.Sim;
using Overmatch.Sim.Data;

namespace Overmatch.Game;

internal sealed partial class Scenery
{
    // Read a fresh grid so overlapping road, rough, water and cliff rectangles
    // resolve in exactly the same order as they do in the simulation.
    public Scenery(Node3D parent,MapDef map,bool low,Random random)
    {
        this.low=low;
        rng=random;
        var cells=MapGrid.FromDef(map);
        var snow=map.Id=="twilight_frost";
        var upland=map.Id=="highlands";
        var dry=map.Id is "oil_rush" or "open_steppe";
        var palette=TerrainArt.Colours(map.Id);

        void StreetLight(float x,float y,int side)
        {
            Lamp(x,y,side);
            if (!low) Box(x,y-.61f*side,.023f,5.7f,5.7f,1,"ffffff",7);
        }

        foreach (var b in map.Blocked)
        {
            int area=b.W*b.H;
            for(int j=0;j<area/2+1;j++)
            {
                float x=b.X+.22f+R()*(b.W-.44f), y=b.Y+.22f+R()*(b.H-.44f);
                if(cells.Get((int)x,(int)y)!=CellType.Cliff) continue;
                float w=.61f+R()*1.08f;
                Round(x,y,.22f,w,w*.84f,w*1.16f,palette.Stone,6);
                if (j%4==0 && (upland || snow))
                    Fir(x,y,.8f+R()*.73f,snow);
                else if (!dry && j%7==1 && !upland && !snow)
                    Tree(x,y,.86f+R()*.68f);
                else if (j%3==0)
                    Round(x,y,.78f,w*1.44f,w,w,dry?"817044":snow?"536868":"49512a",3);
            }
        }
        // Use the water side of each shoreline for boulders and survey lights.
        // No bridge or guardrail should suggest an extra crossing.
        for(int i=0;i<map.Width;i++)
        for(int j=0;j<map.Height;j++)
        {
            if(cells.Get(i,j)!=CellType.Water) continue;
            for(int edge=0;edge<4;edge++)
            {
                int dx=edge==0?1:edge==1?-1:0, dy=edge==2?1:edge==3?-1:0;
                if(cells.Get(i+dx,j+dy) is CellType.Cliff or CellType.Water) continue;
                float x=i+.5f+dx*(.04f+R()*.42f),y=j+.5f+dy*(.04f+R()*.42f);
                for(int k=0;k<3;k++)
                {
                    float offset=(k-1)*.34f;
                    float r=.15f+R()*.55f;
                    Round(x+offset*dy,y+offset*dx,.055f,r,r*.86f,r,palette.Stone,6);
                }
                if(dy!=0 && map.Id=="twin_rivers" && (i%4==1))
                    StreetLight(x,y,-dy);
                if(dx!=0 && (j+i*3)%8==3 && !dry)
                {
                    if(snow) Fir(x,y,.65f+R()*.44f,true);
                    else Tree(x,y,.73f+R()*.44f);
                }
                if(!snow && !low)
                    for(int k=0;k<6;k++)
                        Box(x+(R()-.5f)*.61f,y+(R()-.5f)*.61f,.18f,.26f,.26f,.44f+R()*.49f,
                            dry?"997e47":k%2==0?"8a8043":"485622",4,R()*.49f);
            }
        }
        foreach(var n in map.Neutrals)
        {
            if(n.Id.StartsWith("civilian"))
            {
                float w=n.Id=="civilian_block"?4:3;
                if(snow || upland) Fir(n.X+.27f,n.Y+w-.28f,.93f,snow);
                else Tree(n.X+.25f,n.Y+w-.27f,dry?.74f:1.02f);
                for(int side=0;side<2;side++)
                {
                    float x=n.X+.13f+side*(w-.26f);
                    for(int j=0;j<6;j++)
                    {
                        float y=n.Y+.21f+j*(w-.42f)/5;
                        Box(x,y,.16f,.18f,(w-.52f)/5,.31f,"756c63");
                        if(j%2==0) Round(x,y,.35f,.54f,.61f,.64f,snow?"718785":dry?"9c8648":"515e32",3);
                    }
                }
                for(int k=0;k<8;k++)
                {
                    float x=n.X+.21f+(w-.42f)*k/7;
                    if(k is 3 or 4) continue;
                    Box(x,n.Y+.11f,.137f,w/8,.18f,.274f,"8e8275");
                    if(!low) Round(x,n.Y+.21f,.34f,.51f,.57f,.55f,snow?"829398":dry?"837343":"424e2a",3);
                }
                StreetLight(n.X+w-.24f,n.Y+.27f,1);
            }
            if(n.Id=="oil_derrick")
            {
                // The capture point remains identifiable by its pump and mast.
                for(int k=0;k<2;k++)
                {
                    float y=n.Y+.11f+k*.168f;
                    Box(n.X+1.42f,y,.132f,2.53f,.124f,.124f,k==0?"763f26":"606365");
                    for(int j=0;j<4;j++)
                        Box(n.X+.39f+j*.68f,y,.131f,.065f,.148f,.151f,"302d2b");
                }
                if(map.Id=="oil_rush") StreetLight(n.X+.184f,n.Y+.28f,1);
            }
        }

        // Thin grass on trafficable land, denser clumps near terrain transitions.
        // A single multi-mesh per ten-cell patch limits the cost of large maps.
        string grass=dry?"a1884a":snow?"a8b6b4":upland?"68724d":"697537";
        for(int k=0;k<map.Width*map.Height/(low?4:1);k++)
        {
            float x=R()*map.Width,y=R()*map.Height;
            var type=cells.Get((int)x,(int)y);
            if(type is not (CellType.Ground or CellType.Rough)) continue;
            if(map.Spawns.Any(s=>Math.Abs(s.X-x)<7 && Math.Abs(s.Y-y)<7)
                || map.Supplies.Any(s=>Math.Abs(s.X-x)<2 && Math.Abs(s.Y-y)<2)
                || map.Neutrals.Any(s=>x>s.X-.32f && x<s.X+4 && y>s.Y-.32f && y<s.Y+4)) continue;
            bool verge=cells.Get((int)x+1,(int)y)!=type || cells.Get((int)x,(int)y-1)!=type;
            float patch=MathF.Sin(.86f*x+.3f*y)*MathF.Cos(.77f*y-.59f*x);
            if(!verge && patch<(snow?.56f:.02f)) continue;
            int count=verge?6:3;
            for(int j=0;j<count;j++)
            {
                float a=x+(R()-.5f)*.81f,b=y+(R()-.5f)*.81f;
                if(cells.Get((int)a,(int)b)!=type) continue;
                float h=(verge?.18f:.079f)+R()*.196f;
                if(j==0 && R()<.11f) Round(a,b,.017f,.19f,.22f,.144f,palette.Stone,6);
                else Box(a,b,h*.45f,.34f,.34f,h*1.26f,j==0?palette.Light:grass,4,R()*.8f-.4f);
            }
        }
        Box(map.Width*.5f,map.Height*.5f,-.31f,map.Width+480,map.Height+480,.12f,"202e33");
        Bake(parent);
    }

    void Fir(float x,float y,float size,bool snow)
    {
        Box(x,y,1.72f*size,.116f*size,.13f*size,3.44f*size,"42322a");
        // Irregular tiers, with a darker skirt under each spray of needles.
        for(int tier=0;tier<7;tier++)
        {
            float width=(2.23f-tier*.265f)*size, height=(1.08f+tier*.422f)*size;
            float a=2.39f*tier;
            float cx=x+MathF.Sin(a)*width*.108f,cy=y+MathF.Cos(a)*width*.102f;
            Box(cx,cy,height,width,width*.86f,size*.89f,tier%2==0?"273f36":"3d5241",3,.095f*MathF.Sin(a));
            if(snow) Box(cx,cy,height+.228f*size,width*.914f,width*.794f,size*.702f,"bfd0d4",3,.08f*MathF.Cos(a));
        }
    }
}
