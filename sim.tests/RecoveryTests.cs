using Overmatch.Sim;

namespace Overmatch.Sim.Tests;

public class RecoveryTests
{
    [Fact]
    public void SearchVisitsSupplySitesWithoutKnowingWhichOneHasTheSurvivingBuilder()
    {
        var rules=RealDataTests.LoadShipped();
        var w=new World(rules,rules.Map("broken_crossing"),new[]{"directorate","network"},2030);
        w.PlaceBuilding("directorate_command_bunker",0,12,46);
        var scout=w.Spawn("directorate_vanguard",0,new Vec2(19,48));
        var worker=w.Spawn("network_worker",1,w.Piles.Last().Pos);
        var profile=rules.Ai("directorate","medium");
        profile.FirstWaveAt=0;
        w.AddAi(0,profile);
        TestRules.RunUntil(w,()=>scout.Move!=null,40);
        Assert.True(worker.Alive);
        Assert.False(w.CanSee(0,worker));
        Assert.Equal(w.Piles[0].Pos,scout.Move!.Target);
        Assert.False(w.Finished);
    }
}
