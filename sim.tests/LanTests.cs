using Overmatch.Game.Lan;

namespace Overmatch.Sim.Tests;

public class LanTests
{
    static World Match()
    {
        var r = RealDataTests.LoadShipped();
        var w = new World(r, r.Map("broken_crossing"), ["coalition","directorate"]);
        w.PlaceBuilding("coalition_command_post",0,12,46);
        w.PlaceBuilding("directorate_command_bunker",1,112,46);
        w.Spawn("coalition_dozer",0,new(19,48));
        w.Spawn("directorate_engineering_vehicle",1,new(109,48));
        w.Step();
        return w;
    }

    [Fact]
    public void GuestControlsLeadWithoutAdvancingTheHostClock()
    {
        var frames=new FrameWindow();
        Assert.False(frames.Full(0));
        Assert.True(frames.Full(FrameWindow.Limit));
        Assert.Throws<InvalidDataException>(()=>frames.Confirm(FrameWindow.Limit+1,FrameWindow.Limit));
        Assert.True(frames.Full(FrameWindow.Limit));
        frames.Confirm(3,FrameWindow.Limit);
        Assert.False(frames.Full(FrameWindow.Limit));
        Assert.True(frames.Full(FrameWindow.Limit+3));
        Assert.Throws<InvalidDataException>(()=>frames.Confirm(3,FrameWindow.Limit));
        Assert.Throws<InvalidDataException>(()=>frames.Confirm(2,FrameWindow.Limit));
    }

    [Fact]
    public void RoundTripOrdersAndFilteredFrame()
    {
        var w=Match();
        var mine=w.Entities.Single(e=>e.Owner==1 && e.IsBuilder);
        var order=new MoveCommand(1,[mine.Id],new(102,46));
        var received=Assert.IsType<MoveCommand>(LanProtocol.Decode(LanProtocol.Encode(new("order",Order:order))).Order);
        Assert.Equal(order.Target,received.Target);
        Assert.True(LanProtocol.Legal(w,1,received));
        Assert.False(LanProtocol.Legal(w,0,received));
        Assert.False(LanProtocol.Legal(w,1,new StopCommand(1,[w.Entities.First(e=>e.Owner==0).Id])));
        Assert.False(LanProtocol.Legal(w,1,new AttackCommand(1,[mine.Id],w.Entities.First(e=>e.Owner==0).Id)));
        Assert.False(LanProtocol.Legal(w,1,new MoveCommand(1,[mine.Id],new(float.NaN,2))));
        Assert.Equal(typeof(Command).Assembly.GetTypes().Count(t=>t.IsSubclassOf(typeof(Command))),LanProtocol.Commands.Length);
        w.Submit(received);
        w.Step();
        var frame=w.ViewFor(1);
        var decoded=LanProtocol.Decode(LanProtocol.Encode(new("frame",View:frame))).View!;
        Assert.DoesNotContain(decoded.Entities,c=>c.Owner==0);
        var replica=World.CreateReplica(w.Rules,w.MapDef,["coalition","directorate"]);
        replica.Present(decoded);
        Assert.Equal(mine.Pos,replica.Get(mine.Id)!.Pos);
        Assert.Equal(w.Vision.Raw(1).ToArray(),replica.Vision.Raw(1).ToArray());
        Assert.Throws<InvalidOperationException>(replica.Step);
        Assert.Throws<InvalidOperationException>(()=>replica.Submit(order));
    }

    [Fact]
    public async Task InviteConnectsOnceAndStreamsOrdersAndViews()
    {
        using var host=new LanLink(true,"127.0.0.1","content");
        async Task Wait(Func<bool> done, LanLink? peer=null)
        {
            for(int i=0;i<500 && !done();i++)
            {
                Assert.Null(host.Error);
                Assert.Null(peer?.Error);
                await Task.Delay(10);
            }
            Assert.True(done());
        }
        await Wait(()=>host.Invite!=null);
        using var wrong=new LanLink(false,host.Invite!,"other");
        await Wait(()=>wrong.Error!=null);
        Assert.Contains("differs",wrong.Error);
        using var guest=new LanLink(false,host.Invite!,"content");
        await Wait(()=>guest.Connected && host.Connected,guest);
        Assert.Null(host.Invite);
        guest.Send(new("order",Order:new StopCommand(1,[1])));
        Packet? command=null;
        await Wait(()=>command!=null || host.Read(out command),guest);
        Assert.IsType<StopCommand>(command!.Order);
        var w=Match();
        w.Submit(new BuyPowerCommand(1,"missing"));
        w.Step();
        host.Send(new("frame",View:w.ViewFor(1)));
        Packet? view=null;
        await Wait(()=>view!=null || guest.Read(out view),guest);
        Assert.Contains(view!.View!.Events,e=>e is OrderRejectedEvent);
    }
    [Fact]
    public void AllMapsAndFactionPairingsReplicateOpeningProduction()
    {
        var rules=RealDataTests.LoadShipped();
        Assert.Equal(8,rules.Maps.Count);
        foreach (var map in rules.Maps.Values)
        foreach (string a in LanProtocol.Factions)
        foreach (string b in LanProtocol.Factions)
        {
            var w=new World(rules,map,[a,b]);
            int[] ids=new int[2];
            for (int seat=0;seat<2;seat++)
            {
                var spawn=map.Spawns[seat];
                var faction=w.Player(seat).Faction;
                var hq=rules.Building(faction.Hq);
                ids[seat]=w.PlaceBuilding(hq.Id,seat,(int)spawn.X-hq.Width/2,(int)spawn.Y-hq.Height/2).Id;
                var order=new ProduceCommand(seat,ids[seat],faction.Builder);
                Assert.True(LanProtocol.Legal(w,seat,order));
                Assert.False(LanProtocol.Legal(w,1-seat,order));
                w.Submit(order);
            }
            w.Step();
            for (int seat=0;seat<2;seat++)
            {
                var replica=World.CreateReplica(rules,map,[a,b]);
                var packet=new Packet("frame",View:w.ViewFor(seat));
                replica.Present(LanProtocol.Decode(LanProtocol.Encode(packet)).View!);
                var hq=replica.Get(ids[seat])!;
                Assert.Equal(w.Player(seat).Faction.Builder,Assert.Single(hq.Queue!.Items).Id);
                Assert.Equal(w.Player(seat).Cash,replica.Player(seat).Cash);
                Assert.Equal(ids[seat],replica.BuildingAt(hq.CellX,hq.CellY));
                Assert.Null(replica.Get(ids[1-seat]));
            }
        }
    }

    [Fact]
    public void CombatEventsAndAnnihilationReachBothViews()
    {
        var w=Match();
        var mirrors=Enumerable.Range(0,2).Select(i=>World.CreateReplica(w.Rules,w.MapDef,["coalition","directorate"])).ToArray();
        int[] tanks=Enumerable.Range(0,8).Select(i=>w.Spawn("coalition_bulwark",0,new Vec2(106,40+i*2)).Id).ToArray();
        w.Step();
        var attack=new AttackMoveCommand(0,tanks,new(114,48));
        Assert.True(LanProtocol.Legal(w,0,attack));
        w.Submit(attack);
        bool[] fire=new bool[2], deaths=new bool[2];
        for(int tick=0;tick<1800 && !w.Finished;tick++)
        {
            w.Step();
            for(int seat=0;seat<2;seat++)
            {
                var frame=LanProtocol.Decode(LanProtocol.Encode(new("frame",View:w.ViewFor(seat)))).View!;
                mirrors[seat].Present(frame);
                fire[seat]|=frame.Events.Any(e=>e is WeaponFiredEvent);
                deaths[seat]|=frame.Events.Any(e=>e is DiedEvent);
                Assert.Equal(w.Tick,mirrors[seat].Tick);
            }
        }
        Assert.Equal(0,w.Winner);
        for(int seat=0;seat<2;seat++)
        {
            Assert.True(fire[seat] && deaths[seat]);
            Assert.Equal(0,mirrors[seat].Winner);
            Assert.Contains(mirrors[seat].Events,e=>e is MatchEndedEvent { Winner:0 });
            Assert.Equal(w.Player(seat).UnitsLost,mirrors[seat].Player(seat).UnitsLost);
            Assert.Equal(w.Player(seat).UnitsKilled,mirrors[seat].Player(seat).UnitsKilled);
        }
    }

    [Fact]
    public void RevealedStealthAndLostContactsFollowTheAuthoritativeSeat()
    {
        var w=Match();
        var spy=w.Spawn("network_saboteur",1,new(18,50));
        var replica=World.CreateReplica(w.Rules,w.MapDef,["coalition","directorate"]);
        replica.Present(w.ViewFor(0));
        Assert.Null(replica.Get(spy.Id));
        Effects.AddStatus(spy,"revealed",1f);
        w.Step();
        replica.Present(w.ViewFor(0));
        Assert.True(replica.CanSee(0,replica.Get(spy.Id)!));
        for(int i=0;i<22;i++) w.Step();
        replica.Present(w.ViewFor(0));
        Assert.Null(replica.Get(spy.Id));
        Assert.Throws<InvalidDataException>(()=>replica.Present(w.ViewFor(1)));
    }

    [Fact]
    public void ScoutedStructuresFreezeUntilRevisitedWithoutBecomingTargets()
    {
        var w=Match();
        var house=w.PlaceBuilding("civilian_house",-1,55,32);
        var hq=w.Entities.Single(e=>e.Owner==1 && e.IsBuilding);
        var tank=w.Spawn("coalition_bulwark",1,new Vec2(56,38));
        var replica=World.CreateReplica(w.Rules,w.MapDef,["coalition","directorate"]);
        void Show() => replica.Present(LanProtocol.Decode(LanProtocol.Encode(new("frame",View:w.ViewFor(0)))).View!);
        Show();
        Assert.Empty(replica.RememberedBuildings);
        w.Vision.RevealAll(0);
        Show();
        var previous=replica.Get(hq.Id)!;
        Assert.NotNull(replica.Get(house.Id));
        Assert.NotNull(replica.Get(tank.Id));
        w.Vision.Recompute(w.Entities);
        hq.Hp/=2;
        Show();
        Assert.Null(replica.Get(hq.Id));
        Assert.False(replica.CanSee(0,previous));
        Assert.Equal(previous.MaxHp,replica.RememberedBuildings[hq.Id].Hp);
        Assert.Equal(0,replica.BuildingAt(hq.CellX,hq.CellY));
        Assert.False(replica.RememberedBuildings.ContainsKey(tank.Id));
        Combat.Kill(w,house,null);
        w.Step();
        Show();
        Assert.True(replica.RememberedBuildings.ContainsKey(house.Id));
        w.Vision.RevealAll(0);
        Show();
        Assert.Empty(replica.RememberedBuildings);
        Assert.Equal(hq.Hp,replica.Get(hq.Id)!.Hp);
        Assert.Null(replica.Get(house.Id));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CivilianGarrisonIsHostileUntilEvacuated(bool direct)
    {
        var rules=RealDataTests.LoadShipped();
        var w=new World(rules,new Overmatch.Sim.Data.MapDef {Id="test",Width=80,Height=80},["coalition","coalition"]);
        var home=w.PlaceBuilding("civilian_house",-1,30,30);
        var occupant=w.Spawn("coalition_rifleman",1,new Vec2(29,31));
        var tank=w.Spawn("coalition_bulwark",0,new Vec2(25,31));
        var attack=new AttackCommand(0,[tank.Id],home.Id);
        var exit=new UngarrisonCommand(1,home.Id);
        w.Step();
        Assert.False(LanProtocol.Legal(w,0,attack));
        w.Submit(new GarrisonCommand(1,[occupant.Id],home.Id));
        w.Step();
        Assert.True(occupant.IsInside);
        Assert.True(LanProtocol.Legal(w,0,attack));
        Assert.False(LanProtocol.Legal(w,0,new UngarrisonCommand(0,home.Id)));
        Assert.True(LanProtocol.Legal(w,1,exit));
        Assert.False(Garrison.CanEnter(w.Spawn("coalition_rifleman",0,new Vec2(2,3)),home));
        var replica=World.CreateReplica(rules,w.MapDef,["coalition","coalition"]);
        replica.Present(LanProtocol.Decode(LanProtocol.Encode(new("frame",View:w.ViewFor(0)))).View!);
        var contact=replica.Get(home.Id)!;
        Assert.Equal(-1,contact.Owner);
        Assert.Equal(1,contact.CombatOwner);
        Assert.Null(replica.Get(occupant.Id));
        Assert.Empty(contact.Passengers);
        var own = World.CreateReplica(rules,w.MapDef,["coalition","coalition"]);
        void Refresh() => own.Present(LanProtocol.Decode(LanProtocol.Encode(new("frame",View:w.ViewFor(1)))).View!);
        Refresh();
        Refresh();
        Assert.Equal(new[] { occupant.Id }, own.Get(home.Id)!.Passengers);
        Assert.Equal(1, Garrison.FriendlyCount(own,own.Get(home.Id)!,1));
        Assert.Equal(0, Garrison.FriendlyCount(w,home,0));
        if (direct) w.Submit(attack);
        TestRules.RunUntil(w,()=>home.Hp<home.MaxHp,120);
        Assert.True(home.Hp<home.MaxHp);
        Assert.Equal(home.Id,tank.TargetId);
        w.Submit(exit);
        w.Step();
        Assert.Equal(-1,home.CombatOwner);
        Refresh();
        Assert.Empty(own.Get(home.Id)!.Passengers);
        Assert.False(own.Get(occupant.Id)!.IsInside);
        Assert.False(LanProtocol.Legal(w,0,attack));
        Assert.NotEqual(home.Id,tank.TargetId);
        Assert.False(occupant.IsInside);
    }
}
