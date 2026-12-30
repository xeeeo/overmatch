using Godot;
using Overmatch.Sim;
namespace Overmatch.Game;
public partial class Lifecycle : Node
{
    public override void _Ready()
    {
        try { Verify(); GetTree().Quit(); }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }
    void Verify()
    {
        var rules = DataLoader.LoadRules();
        var map=rules.Map("broken_crossing");
        var w=new World(rules,map,["directorate","coalition"],2030);
        var camera=new RtsCamera {Position=MapView.ToWorld(new Vec2(34,48))};
        AddChild(camera);
        var fx=new Vfx {Camera=camera};
        AddChild(fx);
        void Check(bool ok,string name)
        {
            if (!ok) throw new Exception(name);
            GD.Print("PASS ",name);
        }
        bool Has(Node n,string asset)=>n.GetChildren().Any(c=>!c.IsQueuedForDeletion() && c.SceneFilePath.EndsWith("/"+asset+".glb"));
        MeshInstance3D[] Columns()
        {
            fx.SyncWorldObjects(w);
            fx._Process(.05);
            return fx.GetChildren().OfType<MeshInstance3D>().Where(m=>m.Visible && m.Mesh is BoxMesh &&
                m.MaterialOverride is ShaderMaterial mat && mat.Shader.ResourcePath.EndsWith("/combustion.gdshader")).ToArray();
        }
        // Verify the imported models, footprint mapping and the shared terrain mesh.
        foreach (var (x,name) in new[]{(50,"inn"),(55,"lodge"),(79,"mill"),(72,"block"),(46,"house")})
        {
            var neutral=w.Entities.Single(n=>n.CellX==x && n.Def.Id.StartsWith("civilian"));
            var building=EntityView.Create(neutral,Colors.White,true);
            AddChild(building);
            Check(Has(building,name) && neutral.Building!.GarrisonSlots>0,"garrison variant "+name);
            building.QueueFree();
        }
        using var surface=Scenery.Surface(map);
        var vertices=surface.GetFaces();
        Check(vertices.Length==36 && vertices.Count(v=>v.Y<0)==6,"one recessed channel and five road-height patches");
        foreach(int north in new[]{17,48,79})
            Check(vertices.Count(v=>v.Y==0 && Math.Abs(v.X)==4 && Math.Abs(v.Z+ north-48)==(north==48?4:3))==6,
                "deck corners align at "+north);

        w.PlaceBuilding("directorate_command_bunker",0,12,46);
        w.PlaceBuilding("coalition_command_post",1,112,46);
        var b=w.Spawn("directorate_engineering_vehicle",0,new Vec2(19,49));
        var depot=w.PlaceBuilding("directorate_supply_depot",0,21,50);
        var e=EntityView.Create(depot,Colors.Blue,true);
        AddChild(e);
        w.Step();
        fx.Consume(w,_=>Colors.Blue);
        depot.Hp=800;
        e.Sync(1);
        Check(Has(e,"depot_hit"),"damaged depot");
        var volume=Columns().Single();
        var mat=(ShaderMaterial)volume.MaterialOverride;
        Check(mat.GetShaderParameter("heat").AsSingle()==0 && mat.GetShaderParameter("turbulence").AsGodotObject() is ImageTexture3D,
            "smoke-only damage uses 3D density");
        depot.Hp=300;
        e.Sync(1);
        Check(Columns().Single()==volume && mat.GetShaderParameter("heat").AsSingle()==1,
            "critical damage ignites the same volume");
        Check(fx.GetChildren().OfType<OmniLight3D>().Any(n=>n.Visible),"damaged building casts firelight");
        w.Submit(new RepairCommand(0,[b.Id],depot.Id));
        for(int i=0;i<1400 && depot.Hp<depot.MaxHp;i++) w.Step();
        e.Sync(1);
        Check(Has(e,"depot") && !Has(e,"depot_hit") && depot.Hp==depot.MaxHp,"builder restored model");
        Check(Columns().Length==0,"repair retires smoke and fire");
        Check(!fx.GetChildren().OfType<OmniLight3D>().Any(n=>n.Visible),"repair retires firelight");
        Combat.Kill(w,depot,null);
        fx.Consume(w,_=>Colors.Blue);
        e.QueueFree();
        Check(Has(fx,"depot_ruin"),"death produced ruin");
        Check(Columns().Single()==volume,"wreck reuses the pooled volume");
        w.Step();
        w.Submit(new BuildCommand(0,b.Id,depot.Def.Id,21,50));
        w.Step();
        fx.Consume(w,_=>Colors.Blue);
        fx._Process(.05);
        var replacement=w.Entities.Single(x=>x.Def.Id==depot.Def.Id && x.Alive);
        Check(!Has(fx,"depot_ruin") && replacement.UnderConstruction,"rebuilding clears ruin at foundation");
        Check(Columns().Length==0,"foundation extinguishes ruined depot");
        var site=EntityView.Create(replacement,Colors.Blue,true);
        AddChild(site);
        site.Sync(1);
        Check(Has(site,"depot") && !Has(site,"depot_hit"),"unfinished building uses construction model");
        for(int i=0;i<1400 && replacement.UnderConstruction;i++) w.Step();
        site.Sync(1);
        Check(replacement.Operational && Has(site,"depot"),"rebuilt depot");
        w.Submit(new SellCommand(0,replacement.Id));
        w.Step();
        fx.Consume(w,_=>Colors.Blue);
        Check(!replacement.Alive && !Has(fx,"depot_ruin"),"sale leaves no ruin");
        var hidden=w.PlaceBuilding(depot.Def.Id,1,81,57);
        w.Step();
        hidden.Hp=250;
        Check(Columns().Length==0,"no smoke or fire from hidden damage");
        Combat.Kill(w,hidden,null);
        fx.Consume(w,_=>Colors.Blue);
        Check(!w.Vision.IsVisible(0,hidden.Pos) && !Has(fx,"depot_ruin"),"hidden death emits no ruin");
        w.Step();
        w.Submit(new MoveCommand(0,[b.Id],new Vec2(82,54)));
        for(int i=0;i<1700 && !w.Vision.IsVisible(0,hidden.Pos);i++) w.Step();
        fx.Consume(w,_=>Colors.Blue);
        Check(w.Vision.IsVisible(0,hidden.Pos) && !Has(fx,"depot_ruin") && w.BuildingAt(81,57)==0,"re-entered fogged site without stale visuals");
        fx.Camera=null;
        w=new World(rules,map,["network","coalition"],2030);
        var tech=w.Spawn("network_technical",0,new Vec2(30,48));
        var victim=w.Spawn("coalition_dozer",1,new Vec2(34,48));
        w.Submit(new AttackCommand(0,[tech.Id],victim.Id));
        for(int i=0;i<1200 && w.Crates.Count==0;i++) w.Step();
        fx.Consume(w,_=>Colors.Blue);
        int old=fx.GetChildCount();
        fx.SyncWorldObjects(w);
        Check(w.Crates.Count==1 && fx.GetChildCount()==old+1,"salvage crate appears");
        var crate=fx.GetChild(-1);
        var wreck=fx.GetChildren().OfType<Node3D>().Single(n=>Has(n,"dozer"));
        Check(!wreck.IsQueuedForDeletion(),"wreck present before overrun");
        // A Technical collects salvage at a greater distance than wreck clearance.
        // First drive a non-salvager over the site, then send in the Technical.
        var passer=w.Spawn("coalition_dozer",0,new Vec2(34,44));
        w.Submit(new MoveCommand(0,[passer.Id],new Vec2(34,52)));
        for(int i=0;i<100 && !wreck.IsQueuedForDeletion();i++)
        {
            w.Step();
            fx.Consume(w,_=>Colors.Blue);
            fx._Process(.05);
        }
        fx.SyncWorldObjects(w);
        Check(wreck.IsQueuedForDeletion() && w.Crates.Count==1 && !crate.IsQueuedForDeletion(),
            "vehicle overrun clears only the cosmetic wreck");
        fx._Process(35);
        Check(!crate.IsQueuedForDeletion(),"salvage survives cosmetic expiry");
        w.Submit(new MoveCommand(0,[tech.Id],w.Crates[0].Pos));
        for(int i=0;i<400 && tech.SalvageLevel==0;i++) w.Step();
        fx.SyncWorldObjects(w);
        Check(tech.SalvageLevel==1 && w.Crates.Count==0 && crate.IsQueuedForDeletion(),"collection removes only salvage");

        // Ordinary matches must exercise the same pooled damage path without
        // loading the crossing-specific depot. Repeat with the low graphics preset.
        foreach(var id in new[]{"twin_rivers","twilight_frost","plain","oil_rush","open_steppe","crossroads","highlands"})
        {
            var terrain=rules.Map(id);
            w=new World(rules,terrain,["coalition","directorate"],2030);
            var spawn=terrain.Spawns[0];
            var pos=new Vec2(spawn.X,spawn.Y);
            camera.Position=MapView.ToWorld(pos,15);
            fx=new Vfx {Camera=camera,Low=id=="plain"};
            AddChild(fx);
            var tank=w.Spawn("coalition_bulwark",0,pos);
            var enemy=w.Spawn("directorate_vanguard",1,new Vec2(terrain.Width-5,terrain.Height-5));
            enemy.Hp=1;
            w.Vision.Recompute(w.Entities);
            var view=EntityView.Create(tank,Colors.Blue);
            AddChild(view);
            Check(EntityView.FindNamed(view,"Recoil")!=null && EntityView.FindNamed(view,"Tracks")!=null,id+" articulated Bulwark");
            Check(Columns().Length==0,id+" no hidden damage volume");
            tank.Hp=1;
            Check(Columns().Length==1,id+" one visible damaged vehicle");
            tank.Hp=tank.MaxHp;
            Check(Columns().Length==0,id+" retire repaired damage");
            fx.QueueFree();
            view.QueueFree();
        }
    }
}
