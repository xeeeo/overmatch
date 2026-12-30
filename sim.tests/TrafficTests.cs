using Xunit.Abstractions;
using Overmatch.Sim;

namespace Overmatch.Sim.Tests;

public class TrafficTests(ITestOutputHelper output)
{
    static World Crossing()
    {
        var rules=RealDataTests.LoadShipped();
        return new World(rules,rules.Map("broken_crossing"),["coalition","directorate"],2030);
    }

    [Fact]
    public void AttackingFilesHoldTheirOrdersBehindTheFiringLine()
    {
        var w=Crossing();
        w.Vision.RevealAll(0);
        var tanks=Enumerable.Range(0,12).Select(i=>w.Spawn("coalition_bulwark",0,
            new Vec2(51-3*(i/3),45.6f+2.4f*(i%3)))).ToArray();
        w.Submit(new AttackMoveCommand(0,tanks.Select(e=>e.Id).ToArray(),new Vec2(82,48)));
        for(int i=0;i<6;i++)
            w.Spawn("directorate_vanguard",1,new Vec2(77+3*(i/2),46.5f+3*(i%2)),MathF.PI);

        bool fired=false;
        for(int tick=1;tick<=280;tick++)
        {
            w.Step();
            fired|=w.Events.OfType<WeaponFiredEvent>().Any(f=>tanks.Any(t=>t.Id==f.SourceId));
            foreach(var t in tanks)
            {
                if (!t.Alive || Math.Abs(t.Pos.X-64)>5) continue;
                Assert.True(t.IsMoving || t.TargetId!=0,$"Tank {t.Id} lost its order at tick {tick}");
                Assert.True(MathF.Cos(t.Facing)>.90f);
                foreach(var b in tanks)
                    if (b!=t && b.Alive) Assert.True((t.Pos-b.Pos).Length>=t.Radius+b.Radius+.10f);
            }
        }
        Assert.True(fired);
    }

    [Theory]
    [InlineData(48,1)]
    [InlineData(48,-1)]
    [InlineData(17,1)]
    [InlineData(79,-1)]
    public void Convoy(int y,int sign)
    {
        var w=Crossing();
        var tanks=Enumerable.Range(0,12).Select(i=>w.Spawn("coalition_bulwark",0,
            new Vec2(64-sign*(13+3*(i/3)),y+2.4f*(i%3-1)),sign==1?0:MathF.PI)).ToArray();
        w.Submit(new MoveCommand(0,tanks.Select(e=>e.Id).ToArray(),new Vec2(64+sign*18,y)));
        float min=10,edge=0;
        int close=0,deck=0,clear=0;
        for(int tick=1;tick<=400;tick++)
        {
            w.Step();
            foreach(var a in tanks)
            {
                if (Math.Abs(a.Pos.X-64)>4) continue;
                deck++;
                edge=Math.Max(edge,Math.Abs(a.Pos.Y-y));
                foreach(var b in tanks)
                {
                    if (a.Id==b.Id) continue;
                    float gap=(a.Pos-b.Pos).Length;
                    min=Math.Min(min,gap);
                    if (gap<2.12f) close++;
                }
            }
            if (clear==0 && tanks.All(t=>sign*(t.Pos.X-64)>5)) clear=tick;
        }
        int crossed=tanks.Count(t=>sign*(t.Pos.X-64)>5);
        output.WriteLine($"y={y} sign={sign} crossed={crossed} clearance={clear} min={min:F3} edge={edge:F3} close={close} deck={deck}");
        Assert.Equal(12,crossed);
        Assert.True(min>=2.12f && edge<=(y==48?2.3f:1.8f) && deck>0);
    }

    [Theory]
    [InlineData("coalition_rifleman",false)]
    [InlineData("coalition_rifleman",true)]
    [InlineData("coalition_warden",false)]
    [InlineData("coalition_warden",true)]
    public void LighterTrafficGoesAroundParkedArmour(string id,bool reversed)
    {
        var w=Crossing();
        Vec2 parked=new(40,48);
        Entity? mover=reversed?w.Spawn(id,0,new Vec2(34,48)):null;
        var tank=w.Spawn("directorate_colossus",0,parked);
        mover??=w.Spawn(id,0,new Vec2(34,48));
        w.Submit(new MoveCommand(0,[mover.Id],new Vec2(51,48)));
        float min=20;
        for(int t=0;t<240;t++)
        {
            w.Step();
            min=Math.Min(min,(mover.Pos-tank.Pos).Length);
        }
        Assert.Equal(parked,tank.Pos);
        Assert.True(mover.Pos.X>50,mover.Pos.ToString());
        Assert.True(min>=tank.Radius+mover.Radius-.01f);
    }

    [Fact]
    public void LighterHullYieldsMoreInMotion()
    {
        var w=Crossing();
        var light=w.Spawn("coalition_warden",0,new Vec2(39,48));
        var tank=w.Spawn("coalition_bulwark",0,new Vec2(40.9f,48),MathF.PI);
        w.Submit(new MoveCommand(0,[light.Id],new Vec2(50,48)));
        w.Submit(new MoveCommand(0,[tank.Id],new Vec2(30,48)));
        w.Step();
        float lightYield=39+light.Unit!.Speed*World.Dt-light.Pos.X;
        float tankYield=tank.Pos.X-(40.9f-tank.Unit!.Speed*World.Dt);
        Assert.True(lightYield>tankYield*2 && tankYield>0);
    }

    [Theory]
    [InlineData(48f,"coalition_bulwark")]
    [InlineData(49.3f,"coalition_bulwark")]
    [InlineData(16f,"coalition_bulwark")]
    [InlineData(48f,"directorate_colossus")]
    [InlineData(17f,"directorate_colossus")]
    public void OncomingFriendlyColumnsCanPass(float y,string type)
    {
        var w=Crossing();
        var tanks=new List<Entity>();
        for(int i=0;i<4;i++)
        foreach(int sign in new[]{1,-1})
        {
            var t=w.Spawn(type,0,new Vec2(64-sign*(14+i*3.5f),y),sign>0?0:MathF.PI);
            tanks.Add(t);
            w.Submit(new MoveCommand(0,[t.Id],new Vec2(64+sign*(22-i*3),y)));
        }
        TestRules.Run(w,400);
        for(int i=0;i<tanks.Count;i++)
            Assert.True((tanks[i].Pos.X-64)*(i%2==0?1:-1)>6,tanks[i].Pos.ToString());
    }

    [Theory]
    [InlineData(48)]
    [InlineData(17)]
    public void ParkedTankLeavesOneLane(int y)
    {
        var w=Crossing();
        var parked=new Vec2(64,y-1.2f);
        var tank=w.Spawn("coalition_bulwark",0,parked);
        var mover=w.Spawn("coalition_warden",0,new Vec2(50,parked.Y));
        w.Submit(new MoveCommand(0,[mover.Id],new Vec2(80,parked.Y)));
        TestRules.Run(w,220);
        Assert.Equal(parked,tank.Pos);
        Assert.True(mover.Pos.X>79,mover.Pos.ToString());
    }

    [Theory]
    [InlineData(48)]
    [InlineData(17)]
    public void InfantryCanPassAStoppedColumn(int y)
    {
        var w=Crossing();
        var armour=new List<Entity>();
        for(int i=0;i<3;i++)
        foreach(int side in new[]{-1,1})
            armour.Add(w.Spawn("coalition_bulwark",0,new Vec2(61+i*2.7f,y+side*(y==48?1.6f:1.25f))));
        var people=Enumerable.Range(0,6).Select(i=>w.Spawn("coalition_rifleman",0,
            new Vec2(56-i/3,y+(i%3-1)*1.3f))).ToArray();
        var initial=armour.Select(t=>t.Pos).ToArray();
        w.Submit(new MoveCommand(0,people.Select(e=>e.Id).ToArray(),new Vec2(76,y)));
        TestRules.Run(w,320);
        Assert.Equal(initial,armour.Select(t=>t.Pos));
        Assert.True(people.All(u=>u.Pos.X>69),string.Join(" ",people.Select(u=>u.Pos)));
    }
}
