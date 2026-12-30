using Godot;
using Overmatch.Sim;
using Overmatch.Sim.Data;

namespace Overmatch.Game;

/// <summary>Visual terrain only. Reads map definitions; never modifies the collision grid.</summary>
public static class TerrainArt
{
    public readonly record struct Palette(string Meadow, string Light, string Earth, string Stone, string Water, float Aridity, float RockHeight);

    public static Palette Colours(string id) => id switch
    {
        // Snow: pale ground, grey-blue ice on the river, dark wet rock.
        "twilight_frost" => new("c9d2d6", "e6ecee", "9aa3a6", "5e676c", "6f8fa6", .05f, 1.7f),
        "highlands" => new("505a43", "777953", "69634b", "777c77", "355b5e", .18f, 2.0f),
        "oil_rush" => new("817454", "a09068", "907651", "80765f", "455c50", .9f, 1.25f),
        "open_steppe" => new("74724b", "9a8d5c", "84704d", "807965", "3b645c", .65f, 1.15f),
        "twin_rivers" => new("4c633c", "73794e", "726245", "76776b", "275a60", .1f, 1.35f),
        "crossroads" => new("566447", "7c805b", "75644b", "777b72", "315b5d", .23f, 1.5f),
        _ => new("666b46", "86845a", "806c4b", "79796b", "315b5a", .38f, 1.35f),
    };

    public static ShaderMaterial Ground(MapDef map)
    {
        var grid = MapGrid.FromDef(map);
        var pixels = new byte[grid.Width * grid.Height * 4];
        for (var row = 0; row < grid.Height; row++)
            for (var x = 0; x < grid.Width; x++)
            {
                var channel = grid.Get(x, grid.Height - 1 - row) switch
                {
                    CellType.Road => 0, CellType.Rough => 1, CellType.Water => 2,
                    CellType.Cliff or CellType.Structure => 3, _ => -1,
                };
                if (channel >= 0) pixels[(row * grid.Width + x) * 4 + channel] = 255;
            }
        var image = Image.CreateFromData(grid.Width, grid.Height, false, Image.Format.Rgba8, pixels);
        var palette = Colours(map.Id);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(map.Id=="broken_crossing" ? "res://assets/shaders/crossing.gdshader" : "res://assets/shaders/terrain.gdshader") };
        material.SetShaderParameter("terrain_mask", ImageTexture.CreateFromImage(image));
        material.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
        material.SetShaderParameter("meadow", new Color(palette.Meadow));
        material.SetShaderParameter("meadow_light", new Color(palette.Light));
        material.SetShaderParameter("earth", new Color(palette.Earth));
        material.SetShaderParameter("stone", new Color(palette.Stone));
        material.SetShaderParameter("water_deep", new Color(palette.Water));
        material.SetShaderParameter("aridity", palette.Aridity);
        material.SetShaderParameter("terrain_seed", (float)(Seed(map.Id) % 1000));
        if (map.Id!="broken_crossing")
        {
            material.SetShaderParameter("frost",map.Id=="twilight_frost");
            material.SetShaderParameter("lanes",Lanes(grid));
        }
        return material;
    }

    public static void AddDetails(Node3D parent, MapDef map, bool low)
    {
        var palette = Colours(map.Id);
        var random = new Random(Seed(map.Id));
        var stone = new Color(palette.Stone);
        using var rocks = new SurfaceTool();
        rocks.Begin(Mesh.PrimitiveType.Triangles);
        var rockVertices = 0;
        foreach (var rect in map.Blocked)
        {
            var nx = Math.Max(1, (int)Math.Ceiling(rect.W / 2.7f));
            var ny = Math.Max(1, (int)Math.Ceiling(rect.H / 2.7f));
            for (var iy = 0; iy < ny; iy++)
                for (var ix = 0; ix < nx; ix++)
                {
                    var width = rect.W / (float)nx;
                    var depth = rect.H / (float)ny;
                    var x = rect.X + width * (ix + .5f);
                    var z = -(rect.Y + depth * (iy + .5f));
                    var height = palette.RockHeight * (.60f + (float)random.NextDouble() * .65f);
                    rockVertices += Rock(rocks, new Vector3(x, 0, z), width - .045f, depth - .045f, height, stone, random);
                }
        }
        if (rockVertices > 0)
        {
            rocks.GenerateNormals();
            var shale=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/outcrop.gdshader") };
            shale.SetShaderParameter("frost",map.Id=="twilight_frost");
            parent.AddChild(new MeshInstance3D { Name="RockFormations", Mesh=rocks.Commit(), MaterialOverride=shale });
        }
        if (map.Id=="broken_crossing")
        {
            _ = new Scenery(parent,map,low);
            return;
        }
        _ = new Scenery(parent,map,low,random);
    }

    private static int Rock(SurfaceTool tool, Vector3 center, float w, float d, float h, Color stone, Random rng)
    {
        // Chamfered rings keep the whole formation inside the impassable rectangle.
        var outline = new[] { new Vector2(-.35f,-.5f), new Vector2(.35f,-.5f), new Vector2(.5f,-.34f), new Vector2(.5f,.34f),
            new Vector2(.35f,.5f), new Vector2(-.35f,.5f), new Vector2(-.5f,.34f), new Vector2(-.5f,-.34f) };
        var rings = new Vector3[4, 8];
        var scale = new[] { 1f, .93f, .69f, .39f };
        float dx=rng.NextSingle()*.44f-.22f, dz=rng.NextSingle()*.44f-.22f;
        var height = new[] { -.035f, h*.31f, h*.83f, h };
        for (var k = 0; k < 8; k++)
        {
            var jitter = .71f + rng.NextSingle() * .29f;
            for (var r = 0; r < 4; r++)
            {
                float offset=1-scale[r];
                var bend=rng.NextSingle()*.21f-.105f;
                rings[r,k]=center+new Vector3(
                    (outline[k].X*scale[r]*jitter+offset*(dx+bend))*w,
                    height[r]*(.77f+.26f*rng.NextSingle()),
                    (outline[k].Y*scale[r]*jitter+offset*(dz-bend))*d);
            }
        }
        for (var r = 0; r < 3; r++)
            for (var i = 0; i < 8; i++)
            {
                var j = (i+1)%8;
                var tint = r switch { 0 => .67f, 1 => .88f, _ => 1.04f };
                var colour = Shade(stone, tint + (float)rng.NextDouble()*.08f);
                Triangle(tool, rings[r,i], rings[r+1,i], rings[r+1,j], colour);
                Triangle(tool, rings[r,i], rings[r+1,j], rings[r,j], colour);
            }
        for (var i = 0; i < 8; i++) Triangle(tool, center + new Vector3(dx*w*.61f,h*.974f,dz*d*.61f), rings[3,(i+1)%8], rings[3,i], Shade(stone,1.10f));
        return 56*3;
    }

    // Encode the cross-section at the cell centre, after resolving overlapping
    // road rectangles. Wide junctions are unmarked. The shader adds subcell distance.
    private static ImageTexture Lanes(MapGrid grid)
    {
        var data=new byte[grid.Width*grid.Height*3];
        for(int x=0;x<grid.Width;x++)
        for(int y=0;y<grid.Height;y++)
        {
            if(grid.Get(x,y)!=CellType.Road) continue;
            int Run(int dx,int dy)
            {
                int i=0;
                while(i<8 && grid.Get(x+(i+1)*dx,y+(i+1)*dy)==CellType.Road) i++;
                return i;
            }
            int left=Run(-1,0),right=Run(1,0),up=Run(0,1),down=Run(0,-1);
            bool horizontal=left+right>up+down;
            int width=1+Math.Min(left+right,up+down);
            if(width>7 || width<2 || left+right==up+down) continue;
            int index=((grid.Height-1-y)*grid.Width+x)*3;
            data[index]=(byte)(16+(horizontal?up-down:left-right));
            data[index+1]=(byte)width;
            data[index+2]=(byte)(horizontal?255:0);
        }
        using var image=Image.CreateFromData(grid.Width,grid.Height,false,Image.Format.Rgb8,data);
        return ImageTexture.CreateFromImage(image);
    }

    private static void Triangle(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Color colour)
    {
        // Godot front faces use clockwise winding. Keep every triangle flat shaded.
        mesh.SetSmoothGroup(uint.MaxValue); mesh.SetColor(colour);
        mesh.AddVertex(a); mesh.AddVertex(c); mesh.AddVertex(b);
    }
    private static Color Shade(Color colour, float value) => new Color(colour.R*value,colour.G*value,colour.B*value,1).SrgbToLinear();
    private static int Seed(string id) { uint hash = 2166136261; foreach (var c in id) hash = (hash^c)*16777619; return (int)(hash & 0x7fffffff); }
}
