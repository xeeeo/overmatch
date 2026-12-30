using Overmatch.Game;
using Overmatch.Sim;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Overmatch.Sim.Tests;

public class CrossingAcceptance
{
    [Fact]
    public void DefaultsAndInvalidManifests()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName,"tools","obc"))) root = root.Parent!;
        var path = Path.Combine(root.FullName,"tools","obc","run.json");
        var manifest = Manifest.Read(path);
        Assert.Equal(2030,manifest.Seed);
        Assert.Equal(6,manifest.Shots.Length);
        Assert.Equal(1700,manifest.Shots.Last().Tick);
        var file = Path.GetTempFileName();
        try
        {
            var plain = JsonNode.Parse(File.ReadAllText(path))!;
            plain["scenario"] = "plain";
            File.WriteAllText(file, plain.ToJsonString());
            Assert.Equal("plain", Manifest.Read(file).Scenario);
            plain["shots"]![0]!["focus"]![0] = 96;
            File.WriteAllText(file, plain.ToJsonString());
            Assert.Throws<InvalidDataException>(() => Manifest.Read(file));

            Action<JsonNode>[] mutations = [
                m=>m["unknown"]=true, m=>m["schema"]=2, m=>m["seed"]=-1,
                m=>m["seed"]=null, m=>m["scenario"]="missing_map", m=>m["mode"]="script",
                m=>m["quality"]="custom", m=>m["shots"]![1]!["id"]="approach",
                m=>m["shots"]![0]!["id"]="../escape", m=>m["shots"]![0]!["camera"]="free",
                m=>m["shots"]![1]!["second"]=4, m=>m["shots"]![2]!["extra"]=3,
                m=>m["shots"]![0]!["focus"]![0]=128, m=>m["shots"]![0]!["focus"]![1]=-1,
                m=>m["shots"]![0]!["hud"]=null
            ];
            foreach (var mutate in mutations)
            {
                var doc=JsonNode.Parse(File.ReadAllText(path))!;
                mutate(doc);
                File.WriteAllText(file,doc.ToJsonString());
                var failure = Record.Exception(()=>Manifest.Read(file));
                Assert.True(failure is InvalidDataException or JsonException, doc.ToJsonString());
            }
            File.WriteAllText(file,File.ReadAllText(path).Replace("2030","NaN"));
            Assert.Throws<JsonException>(()=>Manifest.Read(file));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void OpeningFundsBuildSupplyRouteAndProductionThenTankCrosses()
    {
        var rules=RealDataTests.LoadShipped();
        var w=new World(rules,rules.Map("broken_crossing"),new[]{"coalition","directorate"},2030);
        w.PlaceBuilding("coalition_command_post",0,12,46);
        w.PlaceBuilding("directorate_command_bunker",1,112,46);
        var builder=w.Spawn("coalition_dozer",0,new Vec2(19,48));
        Entity Build(string name,int x,int y)
        {
            w.Submit(new BuildCommand(0,builder.Id,name,x,y));
            w.Step();
            Assert.DoesNotContain(w.Events,e=>e is OrderRejectedEvent);
            var b=w.Entities.Single(e=>e.Def.Id==name);
            TestRules.RunUntil(w,()=>!b.UnderConstruction,1500);
            Assert.True(b.Operational);
            return b;
        }
        Build("coalition_power_plant",21,50);
        var supply=Build("coalition_supply_center",15,35);
        w.Submit(new ProduceCommand(0,supply.Id,"coalition_tiltrotor"));
        var pool=Build("coalition_motor_pool",21,42);
        var cargo=w.Entities.First(e=>e.Def.Id=="coalition_tiltrotor");
        var prev=w.Player(0).TotalEarned;
        w.Submit(new HarvestCommand(0,[cargo.Id],w.Piles[0].Id));
        w.Submit(new ProduceCommand(0,pool.Id,"coalition_bulwark"));
        TestRules.RunUntil(w,()=>w.Player(0).TotalEarned>prev && w.Entities.Any(e=>e.Def.Id=="coalition_bulwark"),1800);
        Assert.True(w.Player(0).TotalEarned>prev);
        var tank=w.Entities.Single(e=>e.Def.Id=="coalition_bulwark");
        w.Submit(new MoveCommand(0,[tank.Id],new Vec2(75,48)));
        TestRules.RunUntil(w,()=>tank.Pos.X>70,1000);
        Assert.True(tank.Pos.X>70);
        Assert.Throws<InvalidOperationException>(()=>Powers.BuyStartingPower(w,new BuyPowerCommand(0,"coalition_spy_satellite")));
    }
}
