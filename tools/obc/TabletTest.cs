using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

// Editor-only integration test. Inject actual screen events through the viewport in design coordinates.
internal static class TabletTest
{
    internal static async void Run(GameRoot game, string path)
    {
        var tree = game.GetTree();
        var vp = game.GetViewport();
        var w = game.World;
        void Check(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException(what);
            GD.Print("PASS ", what);
        }
        void Touch(Vector2 p, bool pressed, int index = 0, bool cancel = false) =>
            vp.PushInput(new InputEventScreenTouch { Position=p, Pressed=pressed, Index=index, Canceled=cancel }, true);
        void Tap(Vector2 p) { Touch(p,true); Touch(p,false); }
        void Drag(Vector2 p, int index=0) =>
            vp.PushInput(new InputEventScreenDrag { Position=p, Index=index }, true);
        Vector2 At(Vec2 p, float y=0) => game.Camera.Camera.UnprojectPosition(MapView.ToWorld(p,y));
        async Task Frames(int count)
        {
            for (int i=0;i<count;i++) await game.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        async Task Capture(string name)
        {
            await game.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var img = vp.GetTexture().GetImage();
            Check(img.SavePng(Path.Combine(path,name+".png")) == Error.Ok, name);
        }
        async Task Step()
        {
            int tick=w.Tick;
            while (w.Tick==tick) await Frames(1);
        }
        try
        {
            await Frames(30);
            var builder = w.Entities.Single(e=>e.Owner==0 && e.IsBuilder);
            var at = At(builder.Pos,.7f);
            Tap(at);
            Check(game.Selection.Selected.Contains(builder.Id), "tap dozer");
            await Frames(6);
            await Capture("builder");
            Tap(new Vector2(1360,32));
            Touch(at,true); Touch(at,false,0,true);
            Check(game.Selection.Selected.Contains(builder.Id), "HUD tap and cancelled touch");
            var old = game.Camera.Position;
            var a = new Vector2(550,400);
            var b = new Vector2(850,400);
            var distance=game.Camera.Camera.Position.Length();
            Touch(a,true); Touch(b,true,1);
            Drag(b+new Vector2(105,45),1);
            Touch(a,false); Touch(b,false,1);
            await Step();
            Check(game.Camera.Position.DistanceTo(old)>.1f && game.Camera.Camera.Position.Length()<distance, "two-finger pan and zoom");
            Check(builder.Move==null && game.Selection.Selected.Contains(builder.Id), "no pinch order");
            await Frames(15);
            at = At(builder.Pos,.5f);
            game.Selection.CancelTouch();
            Touch(at-new Vector2(64,64),true);
            Drag(at+new Vector2(64,64));
            Touch(at+new Vector2(64,64),false);
            Check(game.Selection.Selected.Contains(builder.Id), "drag selection");
            var dest=At(new Vec2(17,53));
            Check(!game.Hud.IsMouseOverBar(dest), $"move target on battlefield {dest}");
            Tap(dest);
            await Step();
            Check(builder.Move!=null, "tap to move");
            // The viewport test bypasses OS touch-to-mouse synthesis, so send the paired emulated
            // mouse events explicitly to exercise the live construction card.
            var card=new Vector2(790,game.Hud.ConsoleTopScreenY+80);
            foreach (bool press in new[]{true,false})
                vp.PushInput(new InputEventMouseButton { ButtonIndex=MouseButton.Left, Position=card,
                    GlobalPosition=card, Pressed=press, Device=(int)InputEvent.DeviceIdEmulation },true);
            await Frames(2);
            Check(game.Placement.Active,"power plant card");
            Touch(at,true); Touch(at,false,0,true);
            Check(game.Placement.Active, "cancelled touch never places a building");
            var site=At(new Vec2(22.5f,51.5f));
            Check(!game.Hud.IsMouseOverBar(site), $"build target on battlefield {site}");
            Touch(at,true); Drag(site); Touch(site,false);
            await Step();
            Check(w.Entities.Any(e=>e.Owner==0 && e.Def.Id=="coalition_power_plant"), "drag and release to build");
            await Frames(8);
            await Capture("construction");
            game.Result.TogglePause();
            Tap(At(new Vec2(14,48)));
            Check(game.Selection.Selected.Contains(builder.Id), "pause blocks battlefield");
            var panel=new SettingsPanel();
            game.AddChild(panel);
            await Frames(4);
            await Capture("tablet-settings");
            foreach (var (preset,scale,aa) in new[] {
                (0,.75f,Viewport.Msaa.Disabled), (2,1f,Viewport.Msaa.Msaa2X), (1,.9f,Viewport.Msaa.Msaa2X)
            })
            {
                var choice=panel.FindChildren("*","OptionButton",true,false).OfType<OptionButton>()
                    .Single(o=>o.GetItemText(0).StartsWith("Performance"));
                choice.Select(preset);
                choice.EmitSignal(OptionButton.SignalName.ItemSelected,preset);
                await Frames(3);
                Check(GameSettings.TabletPreset==preset && Mathf.IsEqualApprox(vp.Scaling3DScale,scale) &&
                    vp.Msaa3D==aa, $"tablet preset {preset} applied");
            }
            panel.QueueFree();
            GD.Print("TABLET PASS");
            tree.Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); tree.Quit(1); }
    }
}
