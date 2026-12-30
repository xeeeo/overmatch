using Xunit.Abstractions;
using Overmatch.Sim;

namespace Overmatch.Sim.Tests;

public class EngagementTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(1,48,2)]
    [InlineData(-1,48,2)]
    [InlineData(1,17,2)]
    [InlineData(-1,79,2)]
    [InlineData(1,48,1)]
    [InlineData(-1,48,1)]
    [InlineData(1,48,4)]
    [InlineData(1,48,12)]
    [InlineData(1,17,12)]
    [InlineData(1,79,2)]
    [InlineData(-1,17,2)]
    public void WithdrawThroughAttackingFiles(int sign,int y,int count)
    {
        var rules=RealDataTests.LoadShipped();
        var w=new World(rules,rules.Map("broken_crossing"),["coalition","directorate"],2030);
        w.Vision.RevealAll(0);
        var tanks=Enumerable.Range(0,12).Select(i=>w.Spawn("coalition_bulwark",0,
            new Vec2(64-sign*(13+3*(i/3)),y+2.4f*(i%3-1)),sign>0?0:MathF.PI)).ToArray();
        w.Submit(new AttackMoveCommand(0,tanks.Select(e=>e.Id).ToArray(),new Vec2(64+18*sign,y)));
        for(int i=0;i<6;i++)
            w.Spawn("directorate_vanguard",1,new Vec2(64+sign*(13+3*(i/2)),y-1.5f+3*(i%2)),sign>0?MathF.PI:0);
        Entity[] lead=[];
        Vec2[] destinations=[];
        float min=20;
        int firstShot=0;
        int duration=count switch { 12=>600, 4=>480, _=>400 };
        for(int tick=1;tick<=duration;tick++)
        {
            w.Step();
            if (firstShot==0 && w.Events.OfType<WeaponFiredEvent>().Any(f=>tanks.Any(t=>t.Id==f.SourceId)))
                firstShot=tick;
            if (tick==150)
            {
                lead=tanks.Where(t=>t.Alive).OrderByDescending(t=>sign*t.Pos.X).Take(count).ToArray();
                Assert.Equal(count,lead.Length);
                var rally=new Vec2(64-19*sign,y);
                destinations=Formation.Spread(lead,rally);
                w.Submit(new MoveCommand(0,lead.Select(t=>t.Id).ToArray(),rally));
            }
            foreach(var t in tanks)
            {
                if (!t.Alive || Math.Abs(t.Pos.X-64)>5) continue;
                if (!lead.Contains(t))
                    Assert.True(t.IsMoving || t.TargetId!=0,$"Lost cover order at {tick} on {t.Id}");
                foreach(var b in tanks)
                    if (b!=t && b.Alive) min=Math.Min(min,(t.Pos-b.Pos).Length);
            }
        }
        output.WriteLine($"sign={sign} y={y} count={count} min={min:F3} first shot={firstShot}");
        Assert.InRange(firstShot,1,150);
        Assert.True(min>=2*tanks[0].Radius-.01f);
        for(int i=0;i<count;i++)
        {
            Assert.True(lead[i].Alive);
            Assert.True((lead[i].Pos-destinations[i]).Length<.6f,$"{lead[i].Pos} expected {destinations[i]}");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DamagedTankGetsFirstUseOfGap(bool damagedFirst)
    {
        var rules=RealDataTests.LoadShipped();
        var w=new World(rules,rules.Map("broken_crossing"),["coalition","directorate"],2030);
        var a=w.Spawn("coalition_bulwark",0,new Vec2(67,45.71f));
        var b=w.Spawn("coalition_bulwark",0,new Vec2(67,50.29f));
        var damaged=damagedFirst ? a : b;
        var intact=damagedFirst ? b : a;
        damaged.Hp*=.5f;
        var cover=w.Spawn("coalition_bulwark",0,new Vec2(64,45.71f));
        var initial=cover.Pos;
        w.Submit(new MoveCommand(0,[a.Id,b.Id],new Vec2(45,48)));
        TestRules.Run(w,28);
        Assert.True(damaged.Pos.X<intact.Pos.X && Math.Abs(damaged.Pos.Y-48)<.2f,$"{damaged.Pos} vs {intact.Pos}");
        Assert.True(MathF.Cos(damaged.Facing)>.95f);
        TestRules.Run(w,200);
        Assert.Equal(initial,cover.Pos);
        Assert.True(a.Pos.X<47 && b.Pos.X<47);
    }
}
