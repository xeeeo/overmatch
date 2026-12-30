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
        bool headless=DisplayServer.GetName()=="headless";
        GameSettings.EdgeScroll=false;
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
        void FieldOrder(Vector2 at, MouseButton button=MouseButton.Left)
        {
            if (!GameSettings.Tablet) { Mouse(at,button); return; }
            foreach (bool down in new[]{true,false})
                vp.PushInput(new InputEventScreenTouch { Index=0,Position=at,Pressed=down },true);
        }
        Overmatch.Game.Lan.Room Room()=>Find<LanLobby>("LanLobby")!.Current;
        void Press(string name)
        {
            var button=Find<Button>(name)!;
            Check(!button.Disabled,name+" enabled");
            Activate(button);
        }
        void Activate(Button button)
        {
            if (headless) button.EmitSignal(Button.SignalName.Pressed);
            else Mouse(button.GetGlobalRect().GetCenter());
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
            // A completely obscured second window can stop emitting FramePostDraw on macOS.
            RenderingServer.ForceDraw(false);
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
                if (GameSettings.Tablet)
                {
                    Check(Find<Button>("Paste")!=null && Find<Button>("Create")==null,"tablet guest controls");
                    await Shot("join");
                }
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
                if (GameSettings.Tablet) await Shot("lobby");
                Press("Ready");
            }
            await Wait(()=>app.GetChildren().OfType<GameRoot>().Any(g=>g.World.Tick>=4),"first ticks");
            var game=app.GetChildren().OfType<GameRoot>().Single();
            var w=game.World;
            if (OS.GetCmdlineUserArgs().Contains("--lan-stall"))
            {
                if (guest)
                {
                    // Simulate a mobile first draw blocking the main thread while networking continues.
                    System.Threading.Thread.Sleep(4500);
                }
                else
                {
                    await Wait(()=>game.HoldingForGuest,"host paused for slow guest");
                    int held=w.Tick;
                    await app.ToSignal(tree.CreateTimer(3.5),SceneTreeTimer.SignalName.Timeout);
                    Check(w.Tick==held,"clock stayed within presentation window");
                    await Wait(()=>w.Tick>held,"guest caught up");
                }
            }
            int me=guest?1:0;
            Check(game.LocalPlayer==me && game.Settings.Players.All(p=>!p.IsAi) && w.MapDef.Id==(alternate?"plain":"broken_crossing"),"two human slots");
            Check(w.Player(me).Faction.Id==(alternate?(guest?"coalition":"network"):(guest?"directorate":"coalition")),"correct faction");
            Check(!w.Entities.Any(e=>e.Owner==1-me),"opponent concealed");
            Vector2 At(Vec2 pos,float height=0)=>game.Camera.Camera.UnprojectPosition(MapView.ToWorld(pos,height));
            if (OS.GetCmdlineUserArgs().Contains("--lan-visibility"))
            {
                var evac=Path.Combine(dir,"evacuated");
                if (!guest)
                {
                    var authority=game.TestAuthority;
                    var home=authority.Entities.Single(e=>e.CellX==46 && e.Def.Id=="civilian_house");
                    var troops=Enumerable.Range(0,2).Select(i=>authority.Spawn("directorate_conscript",1,home.Pos)).ToArray();
                    foreach (var unit in troops) Garrison.Enter(authority,unit,home);
                    await Wait(()=>File.Exists(evac),"guest evacuated house");
                    Check(troops.All(u=>!u.IsInside) && home.Passengers.Count==0,"evacuation confirmed on authority");
                    foreach (var unit in troops) Combat.Kill(authority,unit,null,silent:true);
                }
                else
                {
                    Entity? Home()=>w.Entities.FirstOrDefault(e=>e.GarrisonOwner==me);
                    await Wait(()=>Home()?.Passengers.Count==2,"two occupants on guest");
                    var home=Home()!;
                    game.Camera.Position=MapView.ToWorld(home.Pos);
                    game.Selection.SelectOnly(w.Entities.Single(e=>e.IsBuilder && e.Owner==me).Id);
                    await Frames();
                    var badge=UnitOverlay.Badge(At(home.Pos,UnitOverlay.BarHeight(home))).GetCenter();
                    Check(Picking.PickAt(game,badge,e=>true)==home,"occupancy badge picks house");
                    FieldOrder(At(home.Pos,1));
                    await Wait(()=>game.Selection.InspectId==home.Id,"inspect friendly house");
                    await Frames();
                    var button=game.Hud.FindChildren("*","Label",true,false).OfType<Label>()
                        .Single(l=>l.Text=="Evacuate").GetParent<Button>();
                    Check(!button.Disabled && button.GetChildren().OfType<Label>().Any(l=>l.Text=="2 INSIDE"),"evacuation card and count");
                    await Shot("occupied");
                    Activate(button);
                    await Wait(()=>home.GarrisonOwner<0 && home.Passengers.Count==0 &&
                        w.Entities.Count(e=>e.Owner==me && e.Def.Id=="directorate_conscript" && !e.IsInside)==2,"troops outside");
                    game.Selection.SelectOnly(0);
                    File.WriteAllText(evac,"ok");
                }
                var done=Path.Combine(dir,"sight-verified");
                if (!guest)
                {
                    var authority=game.TestAuthority;
                    var house=authority.Entities.Single(e=>e.CellX==46 && e.Def.Id=="civilian_house");
                    var rifle=authority.Spawn("directorate_conscript",1,new Vec2(45,40));
                    Garrison.Enter(authority,rifle,house);
                    var scout=authority.Spawn("coalition_bulwark",0,new Vec2(46,46));
                    var red=authority.Spawn("directorate_vanguard",1,new Vec2(53,48));
                    game.Camera.Position=MapView.ToWorld(new Vec2(46,45));
                    await Wait(()=>game.Views.ContainsKey(house.Id) && w.Get(red.Id)!=null,"scout reveals village");
                    game.Selection.SelectOnly(scout.Id);
                    FieldOrder(At(house.Pos),MouseButton.Right);
                    await Wait(()=>scout.ExplicitTarget && scout.TargetId==house.Id,"attack occupied house via viewport");
                    await Shot("village");
                    scout.Pos=new Vec2(20,48);
                    authority.Submit(new StopCommand(0,[scout.Id]));
                    await Wait(()=>w.Get(house.Id)==null && w.Get(red.Id)==null,"withdraw to base");
                    await Frames();
                    Check(game.Views[house.Id].Visible && !game.Views.ContainsKey(red.Id),"remember structure only");
                    Check(Picking.PickAt(game,At(house.Pos),e=>e.Id==house.Id)==null,"memory cannot be picked");
                    await Shot("fog");
                    Combat.Kill(authority,house,null);
                    await Frames();
                    Check(game.Views.ContainsKey(house.Id),"unseen loss stays hidden");
                    scout.Pos=new Vec2(46,46);
                    await Wait(()=>!game.Views.ContainsKey(house.Id) && w.Get(red.Id)!=null,"rescout clears destroyed house");
                    game.Selection.SelectOnly(0);
                    File.WriteAllText(done,"ok");
                }
                else await Wait(()=>File.Exists(done),"host sight trial");
                game.Camera.Position=MapView.ToWorld(w.Entities.Single(e=>e.Owner==me && e.IsBuilding).Pos);
                await Frames();
            }
            var hq=w.Entities.Single(e=>e.Owner==me && e.IsBuilding);
            var builder=w.Entities.Single(e=>e.Owner==me && e.IsBuilder);
            FieldOrder(At(hq.Pos,1));
            await Frames();
            Check(game.Selection.Selected.Contains(hq.Id),"select own HQ");
            var production=game.Hud.FindChildren("*","Label",true,false).OfType<Label>()
                .Single(n=>n.Text=="PRODUCTION").GetParent();
            Activate(production.GetChildren().OfType<Button>().First());
            await Wait(()=>hq.Queue?.Items.Count==1,"queue builder");
            await Shot("production");
            Activate(game.Hud.FindChildren("*","Button",true,false).OfType<Button>()
                .Single(b=>b.TooltipText.EndsWith("(refund)")));
            await Wait(()=>hq.Queue?.Items.Count==0 && w.Player(me).Cash==10000,"cancel and refund");
            FieldOrder(At(builder.Pos,.7f));
            await Frames();
            Check(game.Selection.Selected.Contains(builder.Id),"select own builder");
            var destination=At(alternate?new Vec2(guest?73:23,guest?79:18):new Vec2(builder.Pos.X,52));
            Check(!game.Hud.IsMouseOverBar(destination),"move destination on battlefield");
            FieldOrder(destination,MouseButton.Right);
            await Wait(()=>builder.IsMoving,"move order");
            var title=alternate?(guest?"Power Plant":"Safehouse"):(guest?"Reactor":"Power Plant");
            var card=game.Hud.FindChildren("*","Label",true,false).OfType<Label>().Single(n=>n.Text==title);
            Activate(card.GetParent<Button>());
            Check(game.Placement.Active,"construction card");
            var site=alternate ? new Vec2(guest?73.5f:22.5f,guest?76.5f:20.5f) : new Vec2(guest?105.5f:22.5f,51.5f);
            // At some tablet aspect ratios the construction point falls behind the HUD.
            if (game.Hud.IsMouseOverBar(At(site)))
            {
                game.Camera.Position=MapView.ToWorld(site);
                await Frames();
            }
            Check(!game.Hud.IsMouseOverBar(At(site)),"site on battlefield");
            FieldOrder(At(site));
            await Wait(()=>w.Entities.Any(e=>e.Owner==me && e.UnderConstruction),"foundation");
            await Wait(()=>w.Entities.Any(e=>e.Owner==me && e.BuildProgress>.04f),"construction progresses");
            await Shot("building");
            var foundation=w.Entities.Single(e=>e.Owner==me && e.UnderConstruction);
            var cash=w.Player(me).Cash;
            game.Submit(new StopCommand(me,[builder.Id]));
            await Wait(()=>builder.BuildTargetId==0,"builder interrupted");
            var stopped=foundation.BuildProgress;
            int stopTick=w.Tick;
            await Wait(()=>w.Tick>stopTick+4,"wait at foundation");
            Check(foundation.BuildProgress==stopped,"work paused");
            FieldOrder(At(foundation.Pos),MouseButton.Right);
            await Wait(()=>builder.BuildTargetId==foundation.Id && foundation.BuildProgress>stopped,"resume same foundation");
            Check(w.Player(me).Cash==cash && game.Selection.Selected.Contains(builder.Id),"resume without repaying or losing selection");
            int tick=w.Tick;
            game.Result.TogglePause();
            await Wait(()=>w.Tick>tick+6,"menu does not pause LAN");
            game.Result.TogglePause();
            if (OS.GetCmdlineUserArgs().Contains("--lan-targets"))
            {
                var target=new Vec2(54,48);
                game.Camera.Position=MapView.ToWorld(new Vec2(54,45));
                await Frames();
                var point=At(target);
                var ready=Path.Combine(dir,"barrage");
                Button PowerButton(string title)=>game.Hud.FindChildren("*","Label",true,false).OfType<Label>()
                    .Single(l=>l.Text==title).GetParent<Button>();
                if (!guest)
                {
                    var auth=game.TestAuthority;
                    var uplink=auth.PlaceBuilding("coalition_orbital_uplink",0,24,25);
                    uplink.SuperweaponCharge=uplink.Building!.Superweapon!.ChargeTime;
                    Effects.Apply(auth,new Overmatch.Sim.Data.EffectSpec { Type="reveal",Radius=16,Duration=30 },1,target,null,"test");
                    await Wait(()=>w.Get(uplink.Id)?.SuperweaponCharge>=uplink.Building!.Superweapon!.ChargeTime,"uplink charge presented");
                    await Frames();
                    await Wait(()=>File.Exists(ready),"guest strike accepted");
                    Check(game.Overlay.Targets.Count==0,"private guest order hidden");
                    Activate(PowerButton("ORBITAL KINETIC STRIKE"));
                    Check(game.Overlay.AimAt(point) is {Radius:7},"orbital footprint");
                    Mouse(point,MouseButton.Right);
                    Check(game.Selection.PendingTarget==null && game.Overlay.Targets.Count==0,"cancel leaves no target");
                    Activate(PowerButton("ORBITAL KINETIC STRIKE"));
                    Mouse(point);
                }
                else
                {
                    Activate(PowerButton("ARTILLERY BARRAGE"));
                    if (GameSettings.Tablet)
                    {
                        var start=point+new Vector2(80,0);
                        vp.PushInput(new InputEventScreenTouch { Index=0,Position=start,Pressed=true },true);
                        vp.PushInput(new InputEventScreenDrag { Index=0,Position=point,Relative=point-start },true);
                        Check(game.Selection.TouchAim==point && game.Overlay.Targets.Count==0,"drag aims without firing");
                        await Shot("aim");
                        vp.PushInput(new InputEventScreenTouch { Index=0,Position=point,Pressed=false },true);
                    }
                    else Mouse(point);
                    await Wait(()=>game.Overlay.Targets.Count==1,"barrage confirmed");
                    var area=game.Overlay.Targets.Single();
                    Check(area.Radius==9 && area.Scatter==6 && area.Last-area.First==300 &&
                        Vec2.Distance(area.Centre,target)<.1f,"barrage area and interval");
                    await Shot("barrage");
                    File.WriteAllText(ready,"ok");
                }
                await Wait(()=>game.Overlay.Targets.Any(a=>a.Radius==7),"public orbital warning");
                var orbital=game.Overlay.Targets.Single(a=>a.Radius==7);
                Check(Vec2.Distance(orbital.Centre,target)<.1f,"warning centre");
                await Shot("orbital");
                await Wait(()=>w.Tick>=orbital.Last,"orbital impact");
                Check(!game.Overlay.Targets.Contains(orbital),"orbital warning cleared");
                if (guest)
                {
                    var barrage=game.Overlay.Targets.Single();
                    Check(w.Tick>barrage.First && w.Tick<barrage.Last,"barrage persists after first shell");
                    await Shot("salvo");
                    await Wait(()=>w.Tick>=barrage.Last,"last shell");
                    Check(game.Overlay.Targets.Count==0,"last shell clears overlay");
                }
            }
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
