using Overmatch.Sim;

namespace Overmatch.Sim.Tests;

public class CrossingTests
{
    [Theory]
    [InlineData(17,1)]
    [InlineData(48,1)]
    [InlineData(79,1)]
    [InlineData(17,-1)]
    [InlineData(48,-1)]
    [InlineData(79,-1)]
    public void PlatoonTraversesSelectedDeck(int y, int direction)
    {
        var rules = RealDataTests.LoadShipped();
        var w = new World(rules,rules.Map("broken_crossing"),new[]{"coalition","directorate"});
        int owner = direction == 1 ? 0 : 1;
        var tanks = Enumerable.Range(0,4).Select(i=>w.Spawn(owner==0?"coalition_bulwark":"directorate_vanguard",
            owner,new Vec2(64-direction*(14+i*3),y),MathF.PI*owner)).ToArray();
        w.Submit(new MoveCommand(owner,tanks.Select(e=>e.Id).ToArray(),new Vec2(64+direction*16,y)));
        for (int t=0;t<World.TicksPerSecond*25;t++)
        {
            w.Step();
            foreach (var e in tanks)
                if (e.Pos.X is >=60 and <68) Assert.InRange(e.Pos.Y,y-3f,y+2.99999f);
        }
        Assert.All(tanks,e=>Assert.True(direction*(e.Pos.X-64)>6,e.Pos.ToString()));
    }
}

public class ShowcaseTests
{
    [Theory]
    [InlineData(5)]
    [InlineData(64)]
    [InlineData(84)]
    [InlineData(91)]
    public void LiveOrders(int takeover)
    {
        var rules = RealDataTests.LoadShipped();
        var w = new World(rules,rules.Map("broken_crossing"),new[]{"coalition","directorate"},2030);
        w.PlaceBuilding("coalition_command_post",0,12,46);
        w.PlaceBuilding("directorate_command_bunker",1,112,46);
        var scene = new Overmatch.Game.Scenario(w);
        for (int tick=0;tick<90*World.TicksPerSecond;tick++)
        {
            if (tick==takeover*World.TicksPerSecond) scene.Cancel();
            var orders = scene.Orders().ToArray();
            if (scene.Manual) Assert.Empty(orders);
            foreach (var order in orders) w.Submit(order);
            w.Step();
            scene.Observe();
        }
        if (!scene.Manual) Assert.True(scene.Complete,string.Join(",",scene.Beats));
    }
}

public class ArmyTests
{
    [Fact]
    public void StressWindowStaysPopulatedAndFights()
    {
        var rules = RealDataTests.LoadShipped();
        var w = new World(rules,rules.Map("broken_crossing"),new[]{"coalition","directorate"},2030);
        w.PlaceBuilding("coalition_command_post",0,12,46);
        w.PlaceBuilding("directorate_command_bunker",1,112,46);
        var army = new Overmatch.Game.Army(w);
        int hits=0;
        for(int i=0;i<76*World.TicksPerSecond;i++)
        {
            foreach (var order in army.Orders(i)) w.Submit(order);
            w.Step();
            if (w.Time>=15) hits+=w.Events.OfType<DamagedEvent>().Count();
        }
        Assert.True(hits>0);
        Assert.InRange(w.Entities.Count(e=>e.Alive && !e.IsBuilding),200,340);
    }
}
