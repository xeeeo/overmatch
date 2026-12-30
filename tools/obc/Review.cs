using Godot;
using Overmatch.Sim;
using System.Diagnostics;
using System.Text;

namespace Overmatch.Game;

// Exercise the same F8, selection and context-order paths as a player. Never a benchmark.
internal sealed class Review(string check,string output)
{
    GameRoot game = null!;
    int stage;
    int lastClick;
    int selected;
    int goal;
    int cycle;
    int menuFrames;
    Driver? next;
    Recorder? recording;
    bool Turned => check=="orders" || check=="early" || check=="late" || check=="mid";
    readonly StringBuilder log=new();

    public void Start(GameRoot root)
    {
        game=root;
        if (check is "orders" or "film") recording=new Recorder(root,output);
    }

    public void Process(App app)
    {
        try
        {
            if (menuFrames>0)
            {
                if (--menuFrames!=0) return;
                log.AppendLine($"menu {cycle}, nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}, orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)}, memory {Performance.GetMonitor(Performance.Monitor.MemoryStatic)}");
                File.WriteAllText(Path.Combine(output,"cycles.log"),log.ToString());
                if (next==null) { app.GetTree().Quit(); return; }
                app.Run=next;
                app.StartMatch(next.Setup());
                next=null;
                return;
            }
            if (!Turned) return;
            var at = check switch { "early"=>5, "mid"=>64, "late"=>84, _=>16 };
            float time=game.World.Time-at;
            if (time<0) return;
            if (stage==0)
            {
                game.GetViewport().PushInput(new InputEventKey { Keycode=Key.F8,Pressed=true },true);
                stage++;
                return;
            }
            if (stage==1 && time>.25f)
            {
                if (app.Run!=null || !game.Hud.Visible || !game.Camera.IsProcessing() || game.Speed!=1)
                    throw new InvalidOperationException("F8 did not return control");
                if (check!="orders") { stage=5; return; }
                var tank=game.World.Entities.First(e=>e.Def.Id=="coalition_bulwark");
                game.Selection.SelectOnly(tank.Id);
                selected = tank.Id;
                log.AppendLine($"selected {tank.Id} at tick {game.World.Tick}");
                stage++;
            }
            if (lastClick>0 && game.World.Tick>lastClick)
            {
                var target=game.World.Get(selected)?.Move?.Target;
                log.AppendLine($"observed destination {target}, tick {game.World.Tick}");
                if (!target.HasValue || Math.Abs(target.Value.X-goal)>2) throw new InvalidOperationException("Context order did not apply");
                lastClick=0;
            }
            if (stage==2 && time>1) { Click(56,51); stage++; }
            if (stage==3 && time>4) { Click(66,47); stage++; }
            if (stage==4 && time>9)
            {
                game.Camera.RotateY(.26f);
                game.Camera._UnhandledInput(new InputEventMouseButton {ButtonIndex=MouseButton.WheelUp,Pressed=true,Factor=1});
                stage++;
            }
            if (stage==5 && time>(check=="orders"?14:2))
            {
                recording?.Stop();
                File.WriteAllText(Path.Combine(output,"control.log"),log.AppendLine($"manual through {game.World.Tick}").ToString());
                Driver.LeaveMatch(game);
            }
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(output,"control.log"),log.AppendLine(ex.Message).ToString());
            GD.PushError(ex.ToString());
            app.GetTree().Quit(1);
        }
    }

    void Click(int x,int y)
    {
        lastClick=game.World.Tick;
        goal=x;
        var screen=game.Camera.Camera.UnprojectPosition(MapView.ToWorld(new Vec2(x,y)));
        if (game.Hud.IsMouseOverBar(screen)) throw new InvalidOperationException($"Order hidden by HUD at {screen}");
        game.GetViewport().PushInput(new InputEventMouseButton {
            Position=screen,GlobalPosition=screen,ButtonIndex=MouseButton.Right,Pressed=true
        },true);
        game.GetViewport().PushInput(new InputEventMouseButton {
            Position=screen,GlobalPosition=screen,ButtonIndex=MouseButton.Right,Pressed=false
        },true);
        log.AppendLine($"right click {x},{y} at {screen}, tick {game.World.Tick}");
    }

    public bool Finished(Manifest config)
    {
        recording?.Stop();
        if (check=="film") { Driver.LeaveMatch(game); return true; }
        if (check!="cycles") return false;
        var app=game.App;
        app.Run=null;
        if (++cycle<10)
        {
            var dir=Path.Combine(output,$"cycle-{cycle+1}");
            Directory.CreateDirectory(Path.Combine(dir,"shots"));
            next=new Driver(config,dir);
        }
        menuFrames=90;
        app.CallDeferred(App.MethodName.ShowMenu);
        return true;
    }
}

/// <summary>Real-time game-window capture. Only the game's own mixer and viewport are recorded.</summary>
internal sealed class Recorder
{
    readonly GameRoot root;
    readonly string dir;
    readonly Stopwatch clock=new();
    readonly AudioEffectRecord audio=new();
    readonly StringBuilder list=new("ffconcat version 1.0\n");
    int number;
    double previous;
    double longest;
    Task writer=Task.CompletedTask;

    public Recorder(GameRoot game,string output)
    {
        root=game;
        dir=Path.Combine(output,"movie");
        Directory.CreateDirectory(dir);
        AudioServer.AddBusEffect(0,audio);
        audio.SetRecordingActive(true);
        clock.Start();
        RenderingServer.FramePostDraw+=Capture;
    }

    void Capture()
    {
        var now=clock.Elapsed.TotalSeconds;
        // Keep only one detached image in flight. After a stall preserve real time
        // instead of recording a burst of near-identical frames to catch up.
        if (!writer.IsCompleted || (number>0 && now-previous<1.0/31)) return;
        try
        {
            writer.GetAwaiter().GetResult();
            var image=root.GetViewport().GetTexture().GetImage();
            string file=$"{number:D5}.jpg";
            writer=Task.Run(() =>
            {
                using (image)
                    if (image.SaveJpg(Path.Combine(dir,file),.94f)!=Error.Ok)
                        throw new IOException("Recording frame");
            });
            // The mixer starts before the first presentation. Cover the
            // initial wait with that first image so later shots stay in sync.
            if (number==0)
            {
                GD.Print(FormattableString.Invariant($"First image at {now:F6}s"));
                if (now>.001)
                {
                    list.AppendLine($"file {file}");
                    list.AppendLine(FormattableString.Invariant($"duration {now:F6}"));
                }
            }
            if (number>0) longest=Math.Max(longest,now-previous);
            if (number>0) list.AppendLine(FormattableString.Invariant($"duration {now-previous:F6}"));
            list.AppendLine($"file {file}");
            previous=now;
            number++;
        }
        catch (Exception e) { GD.PushError(e.ToString()); root.GetTree().Quit(1); }
    }

    public void Stop()
    {
        RenderingServer.FramePostDraw-=Capture;
        audio.SetRecordingActive(false);
        using var wav=audio.GetRecording();
        AudioServer.RemoveBusEffect(0,AudioServer.GetBusEffectCount(0)-1);
        writer.GetAwaiter().GetResult();
        GD.Print(FormattableString.Invariant($"Recorded {number} frames, peak gap {longest:F4}s"));
        if (wav==null || wav.SaveToWav(Path.Combine(dir,"game.wav"))!=Error.Ok) throw new IOException("Recording game audio");
        File.WriteAllText(Path.Combine(dir,"frames.ffconcat"),list.ToString());
    }
}
