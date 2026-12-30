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
}
