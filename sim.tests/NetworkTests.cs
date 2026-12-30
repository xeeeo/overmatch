using System.Text.Json;
using Overmatch.NetLab;

namespace Overmatch.Sim.Tests;

public class NetworkTests
{
    private static (World,Entity,Entity,Authority) Arena()
    {
        var rules=RealDataTests.LoadShipped();
        var w=new World(rules,rules.Map("broken_crossing"),["coalition","directorate"]);
        w.PlaceBuilding("coalition_command_post",0,12,46);
        w.PlaceBuilding("directorate_command_bunker",1,112,46);
        var mine=w.Spawn("coalition_bulwark",0,new Vec2(48,47));
        var other=w.Spawn("directorate_vanguard",1,new Vec2(80,47));
        w.Vision.Recompute(w.Entities);
        return (w,mine,other,new Authority(w,0));
    }

    [Fact]
    public void PerspectiveExcludesHiddenAndStealthedUnitsAndRejectsBlindAttacks()
    {
        var (w,mine,other,seat)=Arena();
        var stealth=w.Spawn("network_saboteur",1,new Vec2(50,47));
        Assert.True(w.Vision.IsVisible(0,stealth.Pos));
        var view=seat.Snapshot();
        Assert.DoesNotContain(view.Contacts,e=>e.Owner==1);
        Assert.Null(seat.Admit(new(1,0,"attack",[mine.Id],Target:other.Id)));
        Assert.Null(seat.Admit(new(2,0,"attack",[mine.Id],Target:stealth.Id)));
        other.Pos=new Vec2(52,47);
        Assert.Contains(seat.Snapshot().Contacts,e=>e.Id==other.Id);
        Assert.IsType<AttackCommand>(seat.Admit(new(3,0,"attack",[mine.Id],Target:other.Id)));
        other.Pos=new Vec2(80,47);
        Assert.DoesNotContain(seat.Snapshot().Contacts,e=>e.Id==other.Id);
        Assert.Null(seat.Admit(new(4,0,"attack",[mine.Id],Target:other.Id)));
    }

    [Fact]
    public void OrdersAreAtomicAndBoundToConnection()
    {
        var (w,mine,other,seat)=Arena();
        Assert.Null(seat.Admit(new(1,0,"stop",[mine.Id,other.Id])));
        Assert.Null(seat.Admit(new(2,0,"move",[mine.Id,mine.Id],5,5)));
        Assert.Null(seat.Admit(new(3,0,"move",[w.Entities.First(e=>e.Owner==0 && e.IsBuilding).Id],1,1)));
        var ids=new[] {mine.Id};
        var move=Assert.IsType<MoveCommand>(seat.Admit(new(4,0,"move",ids,55,47)));
        ids[0]=other.Id;
        Assert.Equal(0,move.Player);
        Assert.Equal(mine.Id,Assert.Single(move.Units));
        Assert.Equal(1,seat.Accepted);
    }

    [Fact]
    public void InvalidInputsConsumeSequenceAndRateLimitResetsPerTick()
    {
        var (w,mine,_,seat)=Arena();
        var order=new Order(1,0,"move",[mine.Id],57,47);
        Assert.Null(seat.Admit(order with { Sequence=2 }));
        Assert.Null(seat.Admit(order with { X=float.NaN }));
        Assert.Null(seat.Admit(order));
        Assert.Null(seat.Admit(order with { Sequence=2,Y=float.PositiveInfinity }));
        Assert.Null(seat.Admit(order with { Sequence=3,X=w.Grid.Width }));
        Assert.Null(seat.Admit(order with { Sequence=4,Units=new int[65] }));
        Assert.Null(seat.Admit(order with { Sequence=5 }));
        w.Step();
        Assert.NotNull(seat.Admit(order with { Sequence=6 }));
        Assert.Equal(6,seat.Ack);
        Assert.Equal(1,seat.Accepted);
    }

    [Fact]
    public void NoBackdatingOrFutureOrders()
    {
        var (w,mine,_,seat)=Arena();
        for (int i=0;i<21;i++) w.Step();
        Assert.Null(seat.Admit(new(1,0,"stop",[mine.Id])));
        Assert.Null(seat.Admit(new(2,22,"stop",[mine.Id])));
        Assert.Null(seat.Admit(new(3,21,"spawn",[mine.Id])));
        Assert.NotNull(seat.Admit(new(4,21,"stop",[mine.Id])));
    }

    [Fact]
    public void FogRunsReconstructOnlyThisPlayersGrid()
    {
        var (w,_,_,seat)=Arena();
        var fog=seat.Snapshot().Fog;
        var raw=new List<byte>();
        for(int i=0;i<fog.Length;i+=2) raw.AddRange(Enumerable.Repeat(fog[i+1],fog[i]));
        Assert.Equal(w.Vision.Raw(0).ToArray(),raw);
        Assert.False(w.Vision.Raw(1).SequenceEqual(raw.ToArray()));
    }

    [Fact]
    public async Task FramesRejectOversizeTruncationAndInjectedSlot()
    {
        using var bad=new MemoryStream([0,0,8,1]);
        await Assert.ThrowsAsync<InvalidDataException>(()=>Wire.Read<Order>(bad,Wire.InputLimit,default));
        using var cut=new MemoryStream([0,0,0,2,0]);
        await Assert.ThrowsAsync<EndOfStreamException>(()=>Wire.Read<Order>(cut,Wire.InputLimit,default));
        using var forged=new MemoryStream();
        await Wire.Send(forged,new { Sequence=1,SeenTick=0,Kind="stop",Units=new[]{1},Player=1 },Wire.InputLimit,default);
        forged.Position=0;
        await Assert.ThrowsAsync<JsonException>(()=>Wire.Read<Order>(forged,Wire.InputLimit,default));
    }
}
