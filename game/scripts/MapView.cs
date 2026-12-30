using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

/// <summary>Renders the cell grid: ground texture, rock props for blocked cells, and the fog-of-war overlay.</summary>
public partial class MapView : Node3D
{
    private World _world = null!;
    private int _localPlayer;
    private ImageTexture _fogTex = null!;
    private Image _fogImg = null!;
    private byte[] _fogBytes = Array.Empty<byte>();
    private int _fogVersion = -1;
    private int[]? _rowSums;
    private int _channels = 1;
    private Image.Format _format = Image.Format.R8;

    public static Vector3 ToWorld(Vec2 p, float y = 0f) => new(p.X, y, -p.Y);
    public static Vec2 ToSim(Vector3 v) => new(v.X, -v.Z);

    public void Build(World world, int localPlayer, bool low=false)
    {
        _world = world;
        _localPlayer = localPlayer;
        var w = world.Grid.Width;
        var h = world.Grid.Height;

        AddChild(new MeshInstance3D
        {
            Name = "Ground",
            Mesh = world.MapDef.Id=="broken_crossing" ? Scenery.Surface(world.MapDef) : new PlaneMesh { Size = new Vector2(w, h) },
            Position = new Vector3(w / 2f, 0f, -h / 2f),
            MaterialOverride = TerrainArt.Ground(world.MapDef),
        });

        TerrainArt.AddDetails(this, world.MapDef,low);
        BuildFog(w, h, !low || world.MapDef.Id=="broken_crossing");
    }

    private void BuildFog(int w, int h, bool feather)
    {
        if (feather)
        {
            _rowSums=new int[w*h];
            _format=Image.Format.Rg8;
            _channels=2;
        }
        _fogBytes = new byte[w * h * _channels];
        Array.Fill(_fogBytes, (byte)255);
        _fogImg = Image.CreateFromData(w, h, false, _format, _fogBytes);
        _fogTex = ImageTexture.CreateFromImage(_fogImg);

        var mat = new ShaderMaterial { Shader = GD.Load<Shader>(feather
            ? "res://assets/shaders/river_fog.gdshader" : "res://assets/shaders/fog.gdshader"), RenderPriority = 100 };
        mat.SetShaderParameter("fog_tex", _fogTex);
        AddChild(new MeshInstance3D
        {
            Name = "Fog",
            Mesh = new PlaneMesh { Size = new Vector2(w, h) },
            Position = new Vector3(w / 2f, 0.4f, -h / 2f),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    public override void _Process(double delta)
    {
        if (_world is null || _world.Vision.Version == _fogVersion) return;
        _fogVersion = _world.Vision.Version;
        var w = _world.Grid.Width;
        var h = _world.Grid.Height;
        var raw = _world.Vision.Raw(_localPlayer);
        for (var y = 0; y < h; y++)
        {
            var row = (h - 1 - y) * w;
            var src = y * w;
            for (var x = 0; x < w; x++)
            {
                _fogBytes[(row+x)*_channels] = (Visibility)raw[src + x] switch
                {
                    Visibility.Visible => 0,
                    Visibility.Explored => 150,
                    _ => 255,
                };
            }
        }
        if (_rowSums!=null) Feather(w,h,_rowSums);
        _fogImg.SetData(w, h, false, _format, _fogBytes);
        _fogTex.Update(_fogImg);
    }

    // The red channel remains exact. Filter green once per sight update instead
    // of repeating a dozen texture fetches per pixel on every rendered frame.
    private void Feather(int w, int h, int[] rows)
    {
        const int radius=4, area=81;
        for(int y=0;y<h;y++)
        {
            int row=y*w;
            int sum=radius*_fogBytes[2*row];
            for(int x=0;x<=radius;x++) sum+=_fogBytes[2*(row+Math.Min(x,w-1))];
            for(int x=0;x<w;x++)
            {
                rows[row+x]=sum;
                sum+=_fogBytes[2*(row+Math.Min(x+radius+1,w-1))]-_fogBytes[2*(row+Math.Max(x-radius,0))];
            }
        }
        for(int x=0;x<w;x++)
        {
            int sum=radius*rows[x];
            for(int y=0;y<=radius;y++) sum+=rows[Math.Min(y,h-1)*w+x];
            for(int y=0;y<h;y++)
            {
                _fogBytes[2*(y*w+x)+1]=(byte)((sum+area/2)/area);
                sum+=rows[Math.Min(y+radius+1,h-1)*w+x]-rows[Math.Max(y-radius,0)*w+x];
            }
        }
    }
}
