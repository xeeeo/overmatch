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
        w.Submit(new RepairCommand(0,[b.Id],depot.Id));
        for(int i=0;i<1400 && depot.Hp<depot.MaxHp;i++) w.Step();
        e.Sync(1);
        Check(Has(e,"depot") && !Has(e,"depot_hit") && depot.Hp==depot.MaxHp,"builder restored model");
        Check(Columns().Length==0,"repair retires smoke and fire");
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
        fx._Process(35);
        Check(!crate.IsQueuedForDeletion(),"salvage survives cosmetic expiry");
        w.Submit(new MoveCommand(0,[tech.Id],w.Crates[0].Pos));
        for(int i=0;i<400 && tech.SalvageLevel==0;i++) w.Step();
        fx.SyncWorldObjects(w);
        Check(tech.SalvageLevel==1 && w.Crates.Count==0 && crate.IsQueuedForDeletion(),"collection removes only salvage");
    }
}
