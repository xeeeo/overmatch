using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

/// <summary>Optional local development measurements. No performance data is sent to the peer.</summary>
internal sealed class LanMetrics : IDisposable
{
    private readonly Godot.FileAccess _file;
    private ulong _start, _previous;
    private int _lastTick, _count;
    private readonly List<double> _intervals = new(800);

    internal static LanMetrics? Open()
    {
        if (OS.GetEnvironment("OVERMATCH_LAN_METRICS")!="1") return null;
        string path="user://overmatch-lan.csv";
#if TOOLS
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--lan-test=")) is {} test)
            path=Path.Combine(test["--lan-test=".Length..],OS.GetCmdlineUserArgs().Contains("--guest")?"guest.csv":"host.csv");
#endif
        var file=Godot.FileAccess.Open(path,Godot.FileAccess.ModeFlags.Write);
        if (file==null) { GD.PushWarning("Cannot open LAN metrics file."); return null; }
        return new LanMetrics(file);
    }

    private LanMetrics(Godot.FileAccess file)
    {
        _file=file;
        file.StoreLine("tick,elapsed_ms,frames,fps,p95_ms,worst_ms,ticks_per_second,own_units,visible_enemy_units,structures,shots");
        _start=_previous=Time.GetTicksUsec();
    }

    internal void Sample(World world, int seat, bool final)
    {
        var now=Time.GetTicksUsec();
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
        _file.StoreLine(FormattableString.Invariant($"{world.Tick},{ms:F1},{_count},{1000*_count/ms:F1},{p95:F2},{_intervals[^1]:F2},{1000*(world.Tick-_lastTick)/ms:F2},{own},{enemies},{structures},{world.Projectiles.Count}"));
        _file.Flush();
        _lastTick=world.Tick;
        _start=now;
        _count=0;
        _intervals.Clear();
    }

    public void Dispose() => _file.Dispose();
}
