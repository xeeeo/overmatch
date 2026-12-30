using Godot;

namespace Overmatch.Game;

public partial class GameRoot
{
    private CanvasLayer? _loadingScreen;
    private Node3D? _samples;
    private int _initialDraws;
    private ulong _loadStarted, _initialPipelines;

    // A shader load alone doesn't create the graphics pipeline for its vertex layout,
    // lights and render target. Draw representative batches in the real viewport
    // before either commander can advance the match. No simulation objects are created.
    private void PrepareLanGraphics()
    {
        if (DisplayServer.GetName()=="headless") { LanReady(); return; }
        _loadStarted=Time.GetTicksMsec();
        _initialDraws=Engine.GetFramesDrawn();
        _initialPipelines=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw);
        _loadingScreen=new CanvasLayer { Layer=100 };
        AddChild(_loadingScreen);
        var backdrop=new ColorRect { Color=new Color("10191c") };
        _loadingScreen.AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var label=new Label { Text="Preparing battlefield…", HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center };
        backdrop.AddChild(label);
        label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var at=Camera.Position+Vector3.Up;
        _samples=new Node3D { Position=at };
        AddChild(_samples);
        void Sample(string name,float x,bool wreck=false)
        {
            var model=EntityView.LoadModel(name,LocalColour);
            if (wreck) EntityView.ApplyWreckLook(model);
            model.Position=Vector3.Right*x;
            _samples.AddChild(model);
        }
        Sample("coalition/rifleman",-3);
        Sample("coalition/bulwark",0);
        Sample("directorate/vanguard",3,true);
        _trails.Preview(at+Vector3.Back*2);
        _vfx.PreviewCombat(at);
    }

    private bool FinishLanGraphics()
    {
        ulong elapsed=Time.GetTicksMsec()-_loadStarted;
        // A minimised or suspended window may never draw.
        if (Engine.GetFramesDrawn()-_initialDraws<3 && elapsed<3000) return false;
        var pipelines=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw);
        GD.Print("[LAN] Graphics preparation ",elapsed," ms, draws ",Engine.GetFramesDrawn()-_initialDraws,
            ", new draw pipelines ",pipelines-_initialPipelines);
        _vfx.PreviewCombat(null);
        _trails.Preview(null);
        _samples!.QueueFree();
        _samples=null;
        _loadingScreen!.QueueFree();
        _loadingScreen=null;
        LanReady();
        return true;
    }

    private void LanReady()
    {
        _metrics=LanMetrics.Open(LocalPlayer,Settings.Soak!=null);
        Hud.Say("Waiting for the other commander");
        if (Settings.Link is { Host:false } link) link.Send(new("loaded"));
    }
}

public partial class Vfx
{
    // Keep the actual pools, noise volume and shaders alive for the first exchange.
    internal void PreviewCombat(Vector3? origin)
    {
        SetProcess(!origin.HasValue);
        _count=0;
        if (origin is {} at)
        {
            DrawRound(at+Vector3.Up,Vector3.Right,.4f,new Color(1,0,0,1));
            PuffAt(at+Vector3.Left,Colors.Gray,1,1,1);
            if (Ignite(-1,2,3) is {} column)
            {
                PositionColumn(column,at);
                column.Heat=1;
                AdvanceColumns(0);
            }
        }
        else
        {
            foreach (var p in _puffs) p.Node.Visible=false;
            foreach (var c in _columns) { c.Source=0; c.Node.Visible=false; }
            AdvanceColumns(0);
        }
        _rounds.VisibleInstanceCount=_count;
    }
}
