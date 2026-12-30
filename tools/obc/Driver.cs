using Godot;
using Overmatch.Sim;
using System.Text;
using System.Diagnostics;

namespace Overmatch.Game;

// Linked only into desktop editor builds. No listener, remote control or executable manifests.
internal sealed class Driver(Manifest config, string output)
{
    internal Review? Review { get; private init; }
    Scenario? scenario;
    Army? army;
    Label? hint;
    public int Seed => config.Seed!.Value;
    public bool Low => config.Quality == "low";
    readonly StringBuilder frames = new("frame,tick,frame_ms,active_units,visible_units,draw_calls,objects,memory,ai_alive,primitives\n");
    readonly StringBuilder commands = new(), events = new(), checks = new();
    readonly List<object> photos = new();
    readonly Stopwatch elapsed = new();
    long previous;
    int index, frame;
    bool closed;
    Shot? pending;
    Task screenshot=Task.CompletedTask;
    public bool WaitingForDraw => pending!=null || closed;
    GameRoot root = null!;
    World World => root.World;

    public static Driver Open(string[] args, int speed)
    {
        string Arg(string key) => args.Single(a=>a.StartsWith(key,StringComparison.Ordinal))[key.Length..];
        var dir = Arg("--obc-out=");
        if (!Path.IsPathFullyQualified(dir) || Directory.Exists(dir) || File.Exists(dir))
            throw new IOException("Require fresh absolute output directory");
        Directory.CreateDirectory(dir);
        try
        {
            if (args.Any(a=>!a.StartsWith("--obc-run=") && !a.StartsWith("--obc-out=") && !a.StartsWith("--obc-check=") && !a.StartsWith("--speed=")))
                throw new InvalidDataException("Conflicting options");
            var m = Manifest.Read(Arg("--obc-run="));
            if (speed is not (1 or 2 or 4 or 8) || m.Benchmark && speed != 1) throw new InvalidDataException("Invalid speed");
            if (m.Benchmark && OS.GetCmdlineArgs().Any(a=>a is "--fixed-fps" or "--write-movie"))
                throw new InvalidDataException("Benchmark requires a real clock and no movie capture");
            if (!m.Benchmark) Directory.CreateDirectory(Path.Combine(dir,"shots"));
            string? check=args.SingleOrDefault(a=>a.StartsWith("--obc-check="))?["--obc-check=".Length..];
            if (check!=null && (m.Benchmark || m.Scenario!="broken_crossing"
                || check is not ("cycles" or "early" or "mid" or "late" or "film" or "orders")
                || check is "film" or "orders" && speed!=1))
                throw new InvalidDataException("Checks require the showcase. Record at 1x.");
            return new Driver(m,dir) { Review=check==null?null:new Review(check,dir) };
        }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(dir,"run.json"),Ledger.Json(new {status="fail",error=e.Message}));
            throw;
        }
    }

    public MatchSettings Setup()
    {
        var s = MatchSettings.Default(config.Scenario == "twilight_frost" ? 7 : 1);
        s.MapId = config.Scenario;
        for (int i=1;i<s.Players.Count;i++) s.Players[i].Faction = new[]{"coalition","directorate","network"}[i%3];
        if (config.Scenario == "broken_crossing") s.Players[1].IsAi = false;
        GameSettings.VSync = !config.Benchmark;
        GameSettings.Msaa = Low ? 0 : 1;
        GameSettings.Music = 0;
        Engine.MaxFps = 0;
        return s;
    }

    public void Start(GameRoot game)
    {
        root = game;
        if (root.GetWindow().Size != new Vector2I(1920,1080))
            throw new InvalidOperationException("Use --resolution 1920x1080");
        if (config.Load=="army") army = new Army(World);
        else if (config.Scenario == "broken_crossing")
            scenario = new Scenario(World, config.Load=="column");
        hint = new Label { Text = " F8   TAKE COMMAND ", Position = new Vector2(36,155), MouseFilter = Control.MouseFilterEnum.Ignore };
        hint.AddThemeColorOverride("font_color", new Color("ffd985"));
        root.Hud.AddChild(hint);
        root.Camera.SetProcess(false);
        root.Camera.SetProcessUnhandledInput(false);
        Pose(config.Shots[0]);
        root.App.Review?.Start(root);
        elapsed.Start();
        RenderingServer.FramePostDraw += Drawn;
    }

    void Pose(Shot shot)
    {
        root.Camera.Pose(MapView.ToWorld(new Vec2(shot.Focus[0], shot.Focus[1])), !config.Benchmark && shot.Camera == "inspection");
        root.Hud.Visible = root.Overlay.Visible = config.Benchmark || shot.Hud == true;
    }

    public void TakeControl()
    {
        scenario?.Cancel();
        hint?.QueueFree();
        root.Camera.SetProcess(true);
        root.Camera.SetProcessUnhandledInput(true);
        root.Camera.Pose(root.Camera.Position,false);
        root.Camera.Pitch=-52;
        if (root.App.Review==null)
        {
            GameSettings.Music=.6f;
            GameSettings.Msaa=1;
            GameSettings.VSync=true;
            GameSettings.Load();
            GameSettings.ApplyAll(root.GetWindow(),window:false);
        }
        root.Hud.Visible = root.Overlay.Visible = true;
        root.Speed = 1;
        Finish("manual");
        if (scenario!=null || army!=null) World.AddAi(1,World.Rules.Ai("directorate","medium"));
    }

    public void Before()
    {
        foreach (var order in scenario?.Orders() ?? army?.Orders(World.Tick) ?? Array.Empty<Command>())
        {
            commands.AppendLine(Ledger.Json(new { tick=World.Tick+1,source="director",type=order.GetType().Name,data=(object)order }));
            World.Submit(order);
        }
    }

    public bool After()
    {
        if (closed) return true;
        var tick = World.Tick;
        foreach (var ev in World.Events)
            events.AppendLine(Ledger.Json(new {tick,type=ev.GetType().Name,data=(object)ev}));
        if (scenario!=null)
        {
            var count = scenario.Beats.Count;
            scenario.Observe();
            foreach (var beat in scenario.Beats.Skip(count))
                events.AppendLine(Ledger.Json(new {tick,type=beat.Key}));
        }
        if (index < config.Shots.Length && tick == config.Shots[index].Tick)
        {
            var shot = config.Shots[index++];
            checks.AppendLine(Ledger.Json(new {tick,digest=Ledger.Digest(World)}));
            if (!config.Benchmark) pending = shot;
        }
        if (index > 0 && index < config.Shots.Length && tick == (config.Shots[index-1].Tick + config.Shots[index].Tick)/2)
            Pose(config.Shots[index]);
        return pending != null || tick >= config.DurationSimSeconds*World.TicksPerSecond;
    }

    void Drawn()
    {
        try
        {
            var now = Stopwatch.GetTimestamp();
            if (root.GetWindow().Size != new Vector2I(1920,1080)) throw new InvalidOperationException("Viewport changed");
            var tick = World.Tick;
            if (previous != 0 && (config.Scenario == "twilight_frost" || World.Time >= 15 && World.Time <= (config.Load == "army" ? 76 : 85)))
            {
                int live=0, visible=0;
                foreach (var e in World.Entities)
                {
                    if (!e.Alive || e.IsBuilding) continue;
                    live++;
                    if (root.Views.TryGetValue(e.Id,out var v) && v.Visible && root.Camera.Camera.IsPositionInFrustum(v.GlobalPosition)) visible++;
                }
                if (config.Load=="army" && live<200) throw new InvalidOperationException("Under-strength stress window");
                var ms = Stopwatch.GetElapsedTime(previous,now).TotalMilliseconds;
                var draws = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                var objects = Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame);
                var triangles = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
                var memory = Performance.GetMonitor(Performance.Monitor.MemoryStatic);
                var ai = World.Players.Count(p=>p.IsAi && !p.Eliminated);
                frames.AppendLine(FormattableString.Invariant($"{frame},{tick},{ms:F5},{live},{visible},{draws},{objects},{memory},{ai},{triangles}"));
            }
            previous = now;
            frame++;
            if (pending is {} shot)
            {
                if (tick!=shot.Tick) throw new InvalidOperationException($"Missed {shot.Id} at tick {shot.Tick}");
                // Copy the exact post-draw image here. Compress only the detached image
                // off thread and keep at most one checkpoint in flight.
                screenshot.GetAwaiter().GetResult();
                var image = root.GetViewport().GetTexture().GetImage();
                photos.Add(new {shot.Id, planned=shot.Tick, actual=tick, transform=root.Camera.Camera.GlobalTransform.ToString(),
                    zoom=root.Camera.Camera.Position.Length(),width=image.GetWidth(),height=image.GetHeight()});
                var path=Path.Combine(output,"shots",shot.Id+".png");
                screenshot=Task.Run(() =>
                {
                    using (image)
                        if (image.SavePng(path)!=Error.Ok) throw new IOException($"PNG write failed: {path}");
                });
                pending = null;
            }
            if (tick >= config.DurationSimSeconds*World.TicksPerSecond)
            {
                if (scenario is {Complete:false}) throw new InvalidOperationException("Missing scenario events");
                Finish("pass");
            }
        }
        catch (Exception e) { Fail(e); }
    }

    // After stopping capture and timing, let the mixer retire live voices.
    internal static void LeaveMatch(GameRoot game)
    {
        var tree=game.GetTree();
        game.App.Review=null;
        game.App.Run=null;
        game.QueueFree();
        tree.CreateTimer(.18).Timeout+=()=>tree.Quit();
    }

    public void Fail(Exception e) { GD.PushError(e.ToString()); Finish("fail",e.Message); }

    public void Finish(string status, string? error=null)
    {
        if (closed) return;
        closed = true;
        if (elapsed.IsRunning) RenderingServer.FramePostDraw -= Drawn;
        elapsed.Stop();
        try { screenshot.GetAwaiter().GetResult(); }
        catch (Exception e) { GD.PushError(e.ToString()); error=e.Message; status="fail"; }
        void Save(string file,string data) => File.WriteAllText(Path.Combine(output,file),data);
        try
        {
            Save("frames.csv",frames.ToString());
            Save("commands.jsonl",commands.ToString());
            Save("events.jsonl",events.ToString());
            Save("checkpoints.jsonl",checks.ToString());
            Save("run.json",Ledger.Json(new {status,error,config,photos,beats=scenario?.Beats,revision=OS.GetEnvironment("OBC_REVISION"),
                World.Tick,root.Speed,seconds=elapsed.Elapsed.TotalSeconds,ais=World.Ais.Count,os=OS.GetName(),cpu=OS.GetProcessorName(),
                gpu=RenderingServer.GetVideoAdapterName(),engine=Engine.GetVersionInfo()["string"].AsString(),
                viewport=root.GetWindow().Size.ToString(),vsync=DisplayServer.WindowGetVsyncMode().ToString(),GameSettings.Msaa,GameSettings.RenderScale}));
        }
        catch (Exception e) { GD.PushError(e.ToString()); status="fail"; }
        if (status=="manual") return;
        try { if (status=="pass" && root.App.Review?.Finished(config)==true) return; }
        catch (Exception e) { GD.PushError(e.ToString()); status="fail"; }
        if (status=="pass") LeaveMatch(root);
        else root.GetTree().Quit(1);
    }
}
