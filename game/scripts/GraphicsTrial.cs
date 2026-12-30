using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

// Opt-in, offline development run. Uses only fixed scenarios and app-local output paths.
// Screenshots and disk writes are outside the frame interval samples.
public partial class App
{
    private async void GraphicsTrial(string mode)
    {
        const string dir = "user://graphics";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));
        using var log = Godot.FileAccess.Open(dir+"/frames.csv",Godot.FileAccess.ModeFlags.Write);
        void Record(string line) { log.StoreLine(line); log.Flush(); GD.Print(line); }
        var tree = GetTree();
        async Task Frames(int count)
        {
            for (int i=0;i<count;i++) await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
        }
        try
        {
            var win=GetWindow();
            var profiles = new (string name,float scale,int aa,bool low)[] {
                ("legacy",.75f,0,true), ("native",1f,0,true), ("smooth",.9f,1,true),
                ("rich",.9f,1,false), ("full",1f,1,false)
            };
            int savedPreset=GameSettings.TabletPreset;
            var saved=(GameSettings.RenderScale,GameSettings.Msaa,GameSettings.Master,GameSettings.EdgeScroll);
            GameSettings.Master=0;
            GameSettings.EdgeScroll=false;
            Record("profile,stage,width,height,scale,msaa,low,frames,fps,p50_ms,p95_ms,worst_ms,ticks,objects,draws");
            await Frames(4);
            foreach (var profile in profiles)
            {
                if (mode=="stress")
                {
                    if (profile.name is "native" or "smooth") continue;
                }
                else if (mode!="matrix" && mode!=profile.name) continue;
                var (name,scale,aa,low)=profile;
                if (GameSettings.Tablet) GameSettings.SetTabletPreset(low ? 0 : name=="full" ? 2 : 1);
                GameSettings.RenderScale=scale;
                GameSettings.Msaa=aa;
                GameSettings.ApplyAll(win,false);
                var s=MatchSettings.Default();
                s.Players[1].IsAi=false;
                s.Players[1].Faction="directorate";
                s.MapId="broken_crossing";
                s.TrialLow=low;
                StartMatch(s);
                var game=_game!;
                var world=game.World;
                game.Paused=true;
                for (int side=0;side<2;side++)
                for (int i=0;i<12;i++)
                {
                    float x=64+(side==0?-1:1)*(2+3.4f*(i/2));
                    var unit=world.Spawn(side==0?"coalition_bulwark":"directorate_vanguard",side,
                        new Vec2(x, i%2==0?46.5f:49.5f),side==0?0:MathF.PI);
                    if (side==0 && i==0) game.Selection.SelectOnly(unit.Id);
                }
                world.Spawn("coalition_kestrel",0,new Vec2(57,53));
                world.Vision.RevealAll(0);
                game.Camera.Pose(MapView.ToWorld(new Vec2(61,46)),false);
                await Frames(35);
                void Shot(string stage)
                {
                    using var img=win.GetTexture().GetImage();
                    var result=img.SavePng($"{dir}/{name}-{stage}.png");
                    if (result!=Error.Ok) throw new IOException(result.ToString());
                }
                async Task Measure(string stage,int duration)
                {
                    var times=new List<double>(480);
                    var ticks=world.Tick;
                    var begin=Time.GetTicksUsec();
                    var prev=begin;
                    do
                    {
                        await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                        var now=Time.GetTicksUsec();
                        times.Add((now-prev)*.001);
                        prev=now;
                    } while (prev-begin<(ulong)duration*1000);
                    times.Sort();
                    var n=times.Count;
                    var draws=win.GetRenderInfo(Viewport.RenderInfoType.Visible,Viewport.RenderInfo.DrawCallsInFrame);
                    Record(FormattableString.Invariant($"{name},{stage},{win.Size.X},{win.Size.Y},{win.Scaling3DScale:F2},{aa},{low},{n},{n*1e6/(prev-begin):F2},{times[n/2]:F2},{times[(int)Math.Ceiling(n*.95)-1]:F2},{times[^1]:F2},{world.Tick-ticks},{world.Entities.Count},{draws}"));
                }
                await Measure("bridge",2300);
                Shot("bridge");
                game.Camera.Pose(MapView.ToWorld(new Vec2(59,47)),true);
                await Frames(10);
                Shot("detail");
                game.Camera.Pose(MapView.ToWorld(new Vec2(61,46)),false);
                await Frames(12);
                game.Paused=false;
                await Measure("battle",5500);
                Shot("battle");
                if (mode=="stress")
                {
                    // Attack from both banks down the central road with an additional 64 infantry.
                    for (int side=0;side<2;side++)
                    {
                        var group=new int[32];
                        for(int i=0;i<group.Length;i++)
                        {
                            float x=64+(side==0?-1:1)*(10+(i/8)*1.1f);
                            var f=world.Spawn(side==0?"coalition_rifleman":"directorate_conscript",side,
                                new Vec2(x,44.7f+(i%8)*.92f),side==0?0:MathF.PI);
                            group[i]=f.Id;
                        }
                        world.Submit(new AttackMoveCommand(side,group,new Vec2(side==0?72:56,48)));
                    }
                    await Measure("reinforcements",8000);
                    Shot("reinforcements");
                    await Frames(8);
                    await Measure("crossing",12000);
                    Shot("crossing");
                }
                game.QueueFree();
                _game=null;
                await Frames(4);
            }
            if (GameSettings.Tablet) GameSettings.SetTabletPreset(savedPreset);
            (GameSettings.RenderScale,GameSettings.Msaa,GameSettings.Master,GameSettings.EdgeScroll)=saved;
            GameSettings.ApplyAll(win,false);
            Record("done");
            if (OS.HasFeature("ios")) ShowMenu(); else tree.Quit();
        }
        catch (Exception ex) { Record("error,"+ex); if (!OS.HasFeature("ios")) tree.Quit(1); }
    }
}
