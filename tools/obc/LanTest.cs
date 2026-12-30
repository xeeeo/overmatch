using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

// Editor-only paired UI test. The invitation stays on this computer.
internal static class LanTest
{
    internal static async void Run(App app,string dir,bool guest)
    {
        var tree=app.GetTree();
        var vp=app.GetViewport();
        bool alternate=OS.GetCmdlineUserArgs().Contains("--lan-alt");
        bool localInterface=OS.GetCmdlineUserArgs().Contains("--lan-interface");
        var role=guest?"guest":"host";
        string FileName(string suffix)=>Path.Combine(dir,role+"-"+suffix);
        T? Find<T>(string name) where T:Node => app.FindChild(name,true,false) as T;
        async Task Wait(Func<bool> done,string phase,int seconds=30)
        {
            var until=Time.GetTicksMsec()+(ulong)seconds*1000;
            while (!done())
            {
                if (Time.GetTicksMsec()>until) throw new TimeoutException(phase);
                await app.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            }
            GD.Print("PASS ",phase);
        }
        void Check(bool ok,string phase)
        {
            if (!ok) throw new InvalidOperationException(phase);
            GD.Print("PASS ",phase);
        }
        void Mouse(Vector2 at, MouseButton button=MouseButton.Left)
        {
            foreach (bool down in new[]{true,false})
                vp.PushInput(new InputEventMouseButton { Position=at,GlobalPosition=at,ButtonIndex=button,Pressed=down },true);
        }
        Overmatch.Game.Lan.Room Room()=>Find<LanLobby>("LanLobby")!.Current;
        void Press(string name)
        {
            var button=Find<Button>(name)!;
            Check(!button.Disabled,name+" enabled");
            Mouse(button.GetGlobalRect().GetCenter());
        }
        void Pick(string name,int index)
        {
            var o=Find<OptionButton>(name)!;
            Check(!o.Disabled,name+" enabled");
            o.Select(index);
            o.EmitSignal(OptionButton.SignalName.ItemSelected,index);
        }
        async Task Frames(int n=3)
        {
            for (int i=0;i<n;i++) await app.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
        }
        async Task Shot(string name)
        {
            await Frames(4);
            if (DisplayServer.GetName()=="headless") return;
            await app.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=vp.GetTexture().GetImage();
            Check(image.SavePng(FileName(name+".png"))==Error.Ok,name);
        }
        try
        {
            await Frames(10);
            Press("LanSkirmish");
            await Frames();
            var invite=Path.Combine(dir,"invite");
            if (!guest)
            {
                await Shot("entry");
                var interfaces=Find<OptionButton>("Interface")!;
                interfaces.Select(localInterface ? 0 : interfaces.ItemCount-1);
                var ip=interfaces.GetItemText(interfaces.Selected).Split(' ')[0];
                Press("Create");
                await Wait(()=>Find<LineEdit>("HostInvite")?.Text.StartsWith(ip+":")==true,"private listener");
                File.WriteAllText(invite+".new",Find<LineEdit>("HostInvite")!.Text);
                File.Move(invite+".new",invite);
                await Wait(()=>Find<Button>("Ready") is {Disabled:false},"joined");
                Pick("HostFaction",1);
                await Frames();
                Pick("HostFaction",alternate?2:0);
                await Frames();
                await Wait(()=>Room().GuestReady,"guest ready on host");
                Press("Ready");
                await Wait(()=>Find<Button>("Start") is {Disabled:false},"both ready");
                var map=Find<OptionButton>("Map")!;
                var original=map.Selected;
                int finalIndex=alternate ? Enumerable.Range(0,map.ItemCount).Single(n=>map.GetItemText(n).Contains("Dry Plain")) : original;
                Pick("Map",(original+1)%map.ItemCount);
                Check(Find<Button>("Start")!.Disabled,"map resets readiness");
                await Frames();
                Pick("Map",finalIndex);
                await Frames();
                Press("Ready");
                await Wait(()=>Find<Button>("Start") is {Disabled:false},"ready after map change");
                await Shot("lobby");
                Press("Start");
            }
            else
            {
                await Wait(()=>File.Exists(invite),"invitation");
                Find<LineEdit>("Invitation")!.Text=File.ReadAllText(invite);
                Press("Join");
                await Wait(()=>Find<OptionButton>("GuestFaction")!=null,"guest lobby");
                await Wait(()=>Room().Revision==3,"host changes confirmed");
                Pick("GuestFaction",2);
                await Wait(()=>Room().GuestFaction=="network" && Find<Button>("Ready")?.Text=="READY","guest choice");
                await Frames(10);
                Pick("GuestFaction",alternate?0:1);
                await Frames(12);
                await Wait(()=>Room().GuestFaction==(alternate?"coalition":"directorate"),"guest faction confirmed");
                Press("Ready");
                await Wait(()=>Find<Button>("Ready")?.Text=="CANCEL READY","guest ready");
                await Wait(()=>Find<Button>("Ready")?.Text=="READY","guest reset");
                await Wait(()=>Room().Revision==7,"map confirmed");
                Press("Ready");
            }
            await Wait(()=>app.GetChildren().OfType<GameRoot>().Any(g=>g.World.Tick>=4),"first ticks");
            var game=app.GetChildren().OfType<GameRoot>().Single();
            var w=game.World;
            int me=guest?1:0;
            Check(game.LocalPlayer==me && game.Settings.Players.All(p=>!p.IsAi) && w.MapDef.Id==(alternate?"plain":"broken_crossing"),"two human slots");
            Check(w.Player(me).Faction.Id==(alternate?(guest?"coalition":"network"):(guest?"directorate":"coalition")),"correct faction");
            Check(!w.Entities.Any(e=>e.Owner==1-me),"opponent concealed");
            Vector2 At(Vec2 pos,float height=0)=>game.Camera.Camera.UnprojectPosition(MapView.ToWorld(pos,height));
            var hq=w.Entities.Single(e=>e.Owner==me && e.IsBuilding);
            var builder=w.Entities.Single(e=>e.Owner==me && e.IsBuilder);
            Mouse(At(hq.Pos,1));
            await Frames();
            Check(game.Selection.Selected.Contains(hq.Id),"select own HQ");
            Mouse(new(660,game.Hud.ConsoleTopScreenY+79));
            await Wait(()=>hq.Queue?.Items.Count==1,"queue builder");
            await Shot("production");
            Mouse(new(1294,game.Hud.ConsoleTopScreenY+180));
            await Wait(()=>hq.Queue?.Items.Count==0 && w.Player(me).Cash==10000,"cancel and refund");
            Mouse(At(builder.Pos,.7f));
            await Frames();
            Check(game.Selection.Selected.Contains(builder.Id),"select own builder");
            var destination=At(alternate?new Vec2(guest?73:23,guest?79:18):new Vec2(builder.Pos.X,52));
            Check(!game.Hud.IsMouseOverBar(destination),"move destination on battlefield");
            Mouse(destination,MouseButton.Right);
            await Wait(()=>builder.IsMoving,"move order");
            var title=alternate?(guest?"Power Plant":"Safehouse"):(guest?"Reactor":"Power Plant");
            var card=game.Hud.FindChildren("*","Label",true,false).OfType<Label>().Single(n=>n.Text==title);
            Mouse(card.GetGlobalRect().GetCenter());
            Check(game.Placement.Active,"construction card");
            var site=alternate ? new Vec2(guest?73.5f:22.5f,guest?76.5f:20.5f) : new Vec2(guest?105.5f:22.5f,51.5f);
            Check(!game.Hud.IsMouseOverBar(At(site)),"site on battlefield");
            Mouse(At(site));
            await Wait(()=>w.Entities.Any(e=>e.Owner==me && e.UnderConstruction),"foundation");
            await Wait(()=>w.Entities.Any(e=>e.Owner==me && e.BuildProgress>.04f),"construction progresses");
            await Shot("building");
            int tick=w.Tick;
            game.Result.TogglePause();
            await Wait(()=>w.Tick>tick+6,"menu does not pause LAN");
            game.Result.TogglePause();
            File.WriteAllText(FileName("done"),w.Tick.ToString());
            if (alternate)
            {
                await Wait(()=>w.Entities.Any(e=>e.Owner==me && e.Operational && e.IsBuilding && e.Id!=hq.Id),"completed building",45);
                await Shot("completed");
                File.WriteAllText(FileName("built"),"ok");
                if (guest)
                {
                    await Wait(()=>File.Exists(Path.Combine(dir,"host-built")),"both completed");
                    game.Result.TogglePause();
                    await Frames();
                    Press("Surrender");
                    await Frames();
                    Press("Surrender");
                }
                await Wait(()=>w.Finished && game.Result.IsOpen,"result");
                Check(w.Winner==0 && w.Player(1).Eliminated,"host wins");
                await Shot("result");
                app.ShowMenu();
            }
            else if (!guest)
            {
                await Wait(()=>File.Exists(Path.Combine(dir,"guest-done")),"guest complete");
                app.ShowMenu();
            }
            else
            {
                await Wait(()=>game.Result.IsOpen,"peer departure");
                await Shot("departure");
                app.ShowMenu();
            }
            await Frames();
            app.QueueFree();
            await tree.ToSignal(tree.CreateTimer(.3),SceneTreeTimer.SignalName.Timeout);
            GD.Print("LAN PASS ",role);
            tree.Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); tree.Quit(1); }
    }
}
