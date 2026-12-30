using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

/// <summary>Optional local development measurements. No performance data is sent to the peer.</summary>
internal sealed class LanMetrics : IDisposable
{
    private readonly Godot.FileAccess? _file;
#if TOOLS
    internal LanMetrics() { }
#endif
    private ulong _start, _previous;
    private int _lastTick, _count;
    private readonly List<double> _intervals = new(800);

    private ulong _heldSince, _waitUs;
    private int _holds;
    internal void Hold()
    {
        if (_heldSince!=0) return;
        _heldSince=Time.GetTicksUsec();
        _holds++;
    }
    internal void Resume()
    {
        if (_heldSince==0) return;
        _waitUs+=Time.GetTicksUsec()-_heldSince;
        _heldSince=0;
    }

    internal static LanMetrics? Open(int seat,bool soak)
    {
        if (!soak && OS.GetEnvironment("OVERMATCH_LAN_METRICS")!="1") return null;
        string path=soak ? (seat==0?"user://soak-host.csv":"user://soak-guest.csv") : "user://overmatch-lan.csv";
#if TOOLS
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--lan-test=")) is {} test)
            path=Path.Combine(test["--lan-test=".Length..],OS.GetCmdlineUserArgs().Contains("--guest")?"guest.csv":"host.csv");
#endif
        var file=Godot.FileAccess.Open(path,Godot.FileAccess.ModeFlags.Write);
        if (file==null) { GD.PushWarning("Cannot open LAN metrics file."); return null; }
        return new LanMetrics(file,soak);
    }

    private LanMetrics(Godot.FileAccess file,bool soak)
    {
        _file=file;
        file.StoreLine("tick,elapsed_ms,frames,fps,p95_ms,worst_ms,ticks_per_second,own_units,visible_enemy_units,structures,shots"+
            (soak?",target_per_side,total_units,confirmed,orders,holds,hold_ms,over33,over50,thermal,width,height,scale,msaa,finished":""));
        _start=_previous=Time.GetTicksUsec();
    }

    // Local timing breakdown for the previous rendered frame, including time outside game code.
    private ulong _begin, _network, _views, _end, _draw, _present;
    private TimeSpan _gc;
#if TOOLS
    private readonly bool _trace=OS.GetEnvironment("OVERMATCH_TRACE_HOST")=="1";
#endif
    private int _tick;
    private ulong _pipelines, _specializations, _meshes;
    internal void Begin(int tick)
    {
        if (_begin==0)
        {
            RenderingServer.FramePreDraw+=PreDraw;
            RenderingServer.FramePostDraw+=PostDraw;
        }
        var now=Time.GetTicksUsec();
        var pause=GC.GetTotalPauseDuration();
        var pipelines=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw);
        var specializations=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization);
        var meshes=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh);
        if (_begin!=0 && now-_begin>=50_000)
        {
            // Headless and throttled frames may skip drawing altogether.
            if (_draw==0) _draw=_present=_end;
            static double Ms(ulong start,ulong end) => end>=start ? (end-start)*.001 : -1;
            GD.Print(FormattableString.Invariant($"[Slow] tick={_tick} frame={Ms(_begin,now):F2} net={Ms(_begin,_network):F2} entities={Ms(_network,_views):F2} fx={Ms(_views,_end):F2} other={Ms(_end,_draw):F2} draw={Ms(_draw,_present):F2} until_next={Ms(_present==0?_end:_present,now):F2} gc={(pause-_gc).TotalMilliseconds:F2} new_draw_pipelines={pipelines-_pipelines} specializations={specializations-_specializations} mesh={meshes-_meshes}"));
        }
        _specializations=specializations;
        _meshes=meshes;
        _pipelines=pipelines;
#if TOOLS
        if (_trace) GD.Print("[Pulse] ",tick);
#endif
        _gc=pause;
        _tick=tick;
        _begin=now;
        _draw=_present=0;
    }

    private void PreDraw() => _draw=Time.GetTicksUsec();
    private void PostDraw() => _present=Time.GetTicksUsec();
    internal void NetworkDone() => _network=Time.GetTicksUsec();
    internal void EntitiesDone() => _views=Time.GetTicksUsec();
    internal void End() => _end=Time.GetTicksUsec();

    internal void Sample(World world, int seat, bool final, GameRoot game)
    {
        var now=Time.GetTicksUsec();
        if (_file==null) return;
        _intervals.Add((now-_previous)/1000d);
        _previous=now;
        _count++;
        if (!final && now-_start<5000000) return;
        double ms=Math.Max(.001,(now-_start)/1000d);
        _intervals.Sort();
        double p95=_intervals[(int)Math.Ceiling(_count*.95)-1];
        int own=0, enemies=0, structures=0;
        foreach (var e in world.Entities)
        {
            if (e.IsInside) continue;
            if (e.IsBuilding) structures++;
            else if (e.Owner==seat) own++;
            else if (e.Owner>=0) enemies++;
        }
        string extra="";
        if (game.Settings.Soak is {} trial)
        {
            var window=game.GetWindow();
            var thermal=LanSoak.Thermal();
            if (thermal=="critical" && !final) game.Surrender();
            int units=game.SoakHost?.Entities.Count(e=>e.Alive && !e.IsBuilding && e.Owner>=0) ?? -1;
            double wait=(_waitUs+(_heldSince==0?0:now-_heldSince))/1000d;
            extra=FormattableString.Invariant($",{trial.Target(world.Tick)},{units},{game.GuestTick},{game.GuestOrders},{_holds},{wait:F2},{_intervals.Count(t=>t>1000d/30)},{_intervals.Count(t=>t>50)},{thermal},{window.Size.X},{window.Size.Y},{window.Scaling3DScale:F2},{(int)window.Msaa3D},{world.Finished}");
        }
        _file.StoreLine(FormattableString.Invariant($"{world.Tick},{ms:F1},{_count},{1000*_count/ms:F1},{p95:F2},{_intervals[^1]:F2},{1000*(world.Tick-_lastTick)/ms:F2},{own},{enemies},{structures},{world.Projectiles.Count}")+extra);
        _file.Flush();
        _lastTick=world.Tick;
        _start=now;
        _count=0;
        _intervals.Clear();
    }

    public void Dispose()
    {
        RenderingServer.FramePreDraw-=PreDraw;
        RenderingServer.FramePostDraw-=PostDraw;
        _file?.Dispose();
    }
}
