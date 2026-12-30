using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

// Desktop-only convoy timing and fixed-clock inspection. No command is accepted from a network peer.
internal static class MotionStudy
{
    internal static async void Run(App app,GameRoot game)
    {
        var w=game.World;
        var tree=app.GetTree();
        try
        {
            game.Camera.SetProcess(false);
            game.Camera.SetProcessUnhandledInput(false);
            game.Hud.Visible=false;
            game.Overlay.Visible=false;
            w.Vision.RevealAll(0);
            if (OS.GetCmdlineUserArgs().Contains("--convoy"))
            {
                var tanks=Enumerable.Range(0,12).Select(i=>w.Spawn("coalition_bulwark",0,
                    new Vec2(51-3*(i/3),45.6f+2.4f*(i%3)))).ToArray();
                w.Submit(new AttackMoveCommand(0,tanks.Select(e=>e.Id).ToArray(),new Vec2(82,48)));
                foreach (int i in Enumerable.Range(0,6))
                    w.Spawn("directorate_vanguard",1,new Vec2(77+3*(i/2),46.5f+3*(i%2)),MathF.PI);
                game.Camera.Pose(new Vector3(57,0,-48),false);
                var args=OS.GetCmdlineUserArgs();
                bool measure=args.Contains("--convoy-timing");
                var shots=args.FirstOrDefault(a=>a.StartsWith("--convoy-shots="))?["--convoy-shots=".Length..];
                if (measure || shots!=null)
                {
                    bool fixedClock=OS.GetCmdlineArgs().Contains("--fixed-fps");
                    if (measure && (shots!=null || fixedClock || OS.GetCmdlineArgs().Contains("--write-movie")))
                        throw new ArgumentException("Use real time with no readbacks for --convoy-timing.");
                    if (measure && OS.GetEnvironment("OVERMATCH_TRACE_HOST")=="1") game.MeasureConvoyFrames();
                    if (shots!=null)
                    {
                        if (!Path.IsPathFullyQualified(shots) || Directory.Exists(shots))
                            throw new ArgumentException("Use a fresh absolute directory for --convoy-shots.");
                        Directory.CreateDirectory(shots);
                    }
                    game.Hud.Visible=true;
                    game.Overlay.Visible=true;
                }
                var window=game.GetWindow();
                void FocusIn() => GD.Print("[Focus] tick=",w.Tick," entered ",window.Mode," ",window.Size);
                void FocusOut() => GD.Print("[Focus] tick=",w.Tick," exited ",window.Mode," ",window.Size);
                if (measure)
                {
                    window.FocusEntered+=FocusIn;
                    window.FocusExited+=FocusOut;
                    GD.Print("[Focus] initial=",window.HasFocus()," mode=",window.Mode);
                }
                var intervals=new List<double>();
                ulong previousFrame=0;
                int previousTick=0, skipped=0;
                int nextShot=0;
                int[] shootAt=[49,94,199,256];
                bool withdraw=args.Contains("--withdraw"), sent=false;
                while(w.Tick<(withdraw?400:280))
                {
                    await app.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    if (withdraw && !sent && w.Tick>=150)
                    {
                        var lead=tanks.Where(t=>t.Alive).OrderByDescending(t=>t.Pos.X).Take(2).Select(t=>t.Id).ToArray();
                        w.Submit(new MoveCommand(0,lead,new Vec2(45,48)));
                        GD.Print("[Withdrawal] tick ",w.Tick," returning ",string.Join(",",lead));
                        sent=true;
                    }
                    float pan=withdraw ? Mathf.Clamp((w.Time-8)*2,0,13) : 0;
                    game.Camera.Position=new Vector3(Mathf.Min(69,57+w.Time*2)-pan,0,-48);
                    if (measure && w.Tick>=20)
                    {
                        ulong now=Time.GetTicksUsec();
                        if (previousFrame>0)
                        {
                            double interval=(now-previousFrame)*.001;
                            intervals.Add(interval);
                            if (!RenderingServer.RenderLoopEnabled) skipped++;
                            if (interval>=50)
                                GD.Print(FormattableString.Invariant($"[Convoy gap] tick={previousTick} frame={interval:F2}"));
                        }
                        previousFrame=now;
                        previousTick=w.Tick;
                    }
                    if (shots!=null && nextShot<shootAt.Length && w.Tick>=shootAt[nextShot])
                    {
                        await app.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        using var image=game.GetWindow().GetTexture().GetImage();
                        var result=image.SavePng(Path.Combine(shots,$"convoy-{shootAt[nextShot++]}.png"));
                        if (result!=Error.Ok) throw new IOException(result.ToString());
                    }
                }
                if (measure)
                {
                    window.FocusEntered-=FocusIn;
                    window.FocusExited-=FocusOut;
                    intervals.Sort();
                    var win=game.GetWindow();
                    int n=intervals.Count;
                    string rate=skipped==0 ? "FPS" : "loop_Hz";
                    GD.Print(FormattableString.Invariant($"[Timing] {win.Size} {win.Msaa3D} scale={win.Scaling3DScale} frames={n} {rate}={1000*n/intervals.Sum():F2} median={intervals[n/2]:F2} p95={intervals[(int)Math.Ceiling(n*.95)-1]:F2} worst={intervals[^1]:F2} thermal={LanSoak.Thermal()} suppressed={skipped}"));
                }
                GD.Print("[Convoy] ticks ",w.Tick," / survivors ",tanks.Count(t=>t.Alive));
                tree.Quit();
                return;
            }
            var column=new List<Entity>();
            void Send(string type,float x,float y,int owner=0)
            {
                var e=w.Spawn(type,owner,new Vec2(x,y),owner==0?0:Mathf.Pi);
                column.Add(e);
                w.Submit(new AttackMoveCommand(owner,[e.Id],new Vec2(owner==0?72:53,y)));
            }
            Send("coalition_rifleman",41,46);
            Send("coalition_rocket_trooper",40,47);
            Send("network_rebel",39,46);
            Send("directorate_conscript",38,47);
            Send("coalition_bulwark",36,49);
            Send("coalition_warden",23,44.8f);
            Send("directorate_vanguard",83,49,1);
            Send("directorate_vanguard",85,45.5f,1);
            Send("directorate_conscript",80,47,1);
            Send("directorate_rocket_squad",82,46,1);
            Send("coalition_bulwark",30,50.8f);
            game.Camera.Pose(new Vector3(41,0,-47),true);
            int fired=0, previous=-1;
            while(w.Tick<240)
            {
                await app.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                if (previous!=w.Tick)
                {
                    fired+=w.Events.Count(e=>e is WeaponFiredEvent);
                    previous=w.Tick;
                }
                float sec=w.Time;
                var focus=new Vector3(Mathf.Min(61,41+sec*2.64f),0,-47.6f);
                if (previous>=170 && previous<172) game.Camera.Pose(focus,false);
                game.Camera.Position=focus;
                if (w.Tick==30 && column.Take(4).Any(e=>game.Views[e.Id].FindChildren("*","Skeleton3D",true,false).Count!=1))
                    throw new InvalidOperationException("Missing infantry rig");
            }
            GD.Print("[Motion] ",w.Tick," ticks / ",fired," shots / ",column.Count(e=>e.Alive)," survivors");
            tree.Quit(fired==0?1:0);
        }
        catch(Exception e) { GD.PushError(e.ToString()); tree.Quit(1); }
    }
}
