using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Overmatch.Sim;

namespace Overmatch.Game.Lan;

internal record Room(int Revision, string Map, string HostFaction, string GuestFaction, bool HostReady, bool GuestReady)
{
    internal Room Changed(string map, string host, string guest) => new(Revision+1,map,host,guest,false,false);
}

internal record Packet(string Kind, string? Value=null, int Number=0, Room? Room=null,
    Command? Order=null, MatchView? View=null);

// Control the lead of the authoritative clock over the guest presentation.
// Stop at the window edge instead of losing a tick or accumulating catch-up time.
internal sealed class FrameWindow
{
    internal const int Limit = 12;
    internal int LastPresented { get; private set; }
    internal bool Full(int tick) => tick - LastPresented >= Limit;

    internal void Confirm(int tick, int sent)
    {
        if (tick <= LastPresented || tick > sent) throw new InvalidDataException("Invalid presentation tick.");
        LastPresented=tick;
    }
}

internal static class LanProtocol
{
    internal const int Version = 2;
    internal static readonly string[] Factions = ["coalition", "directorate", "network"];

    // Closed lists, no type names supplied by the peer are loaded by the runtime.
    internal static readonly Type[] Commands = [
        typeof(MoveCommand), typeof(AttackMoveCommand), typeof(AttackCommand), typeof(GuardCommand),
        typeof(ScatterCommand), typeof(StopCommand), typeof(BuildCommand), typeof(ProduceCommand),
        typeof(CancelProduceCommand), typeof(RallyCommand), typeof(SellCommand), typeof(HarvestCommand),
        typeof(AssistBuildCommand), typeof(RepairCommand), typeof(ReturnToBaseCommand), typeof(AbilityCommand),
        typeof(GarrisonCommand), typeof(UngarrisonCommand), typeof(CaptureCommand), typeof(BuyPowerCommand),
        typeof(UsePowerCommand), typeof(FireSuperweaponCommand)
    ];
    private static readonly Type[] Events = [
        typeof(WeaponFiredEvent), typeof(HitEvent), typeof(DamagedEvent), typeof(DiedEvent),
        typeof(ConstructionStartedEvent), typeof(ConstructionCompletedEvent), typeof(ProductionCompletedEvent),
        typeof(UpgradeCompletedEvent), typeof(IncomeEvent), typeof(SupplyDeliveredEvent), typeof(OrderRejectedEvent),
        typeof(PlayerEliminatedEvent), typeof(MatchEndedEvent), typeof(StrikeImpactEvent), typeof(PowerUsedEvent),
        typeof(SuperweaponFiredEvent), typeof(SuperweaponReadyEvent), typeof(RankUpEvent), typeof(CapturedEvent),
        typeof(GarrisonEvent), typeof(HazardEvent), typeof(AbilityUsedEvent)
    ];
    private static readonly JsonSerializerOptions Options = new()
    {
        IgnoreReadOnlyProperties=true, MaxDepth=12, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        TypeInfoResolver = LanJson.Default.WithAddedModifier(info =>
        {
            var types = info.Type==typeof(Command) ? Commands : info.Type==typeof(GameEvent) ? Events : null;
            if (types == null) return;
            info.PolymorphismOptions = new JsonPolymorphismOptions();
            for (int i=0;i<types.Length;i++) info.PolymorphismOptions.DerivedTypes.Add(new(types[i],i+1));
        })
    };
    private static readonly JsonTypeInfo<Packet> Metadata = GetMetadata();
    private static JsonTypeInfo<Packet> GetMetadata()
    {
        Options.MakeReadOnly();
        return (JsonTypeInfo<Packet>)Options.GetTypeInfo(typeof(Packet));
    }

    internal static byte[] Encode(Packet packet) => JsonSerializer.SerializeToUtf8Bytes(packet,Metadata);
    internal static Packet Decode(byte[] data) => JsonSerializer.Deserialize(data,Metadata) ?? throw new InvalidDataException();

    // The connection fixes the seat. The sim still arbitrates cost, prerequisites, queues and cooldowns.
    internal static bool Legal(World world, int seat, Command c)
    {
        if (c.Player != seat || world.Finished) return false;
        bool Point(Vec2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) &&
            p.X>=0 && p.Y>=0 && p.X<world.Grid.Width && p.Y<world.Grid.Height;
        bool Owned(int id) => world.Get(id) is { IsInside:false } e && e.Owner == seat;
        bool Building(int id) => Owned(id) && world.Get(id)!.IsBuilding;
        bool Known(int id) => world.Get(id) is { IsInside:false } e && world.CanSee(seat,e);
        bool Units(int[] ids) => ids is { Length: >0 and <=512 } && ids.Distinct().Count()==ids.Length &&
            ids.All(i=>Owned(i) && !world.Get(i)!.IsBuilding);
        bool Power(string id) => world.Player(seat).Faction.Powers.Contains(id);
        return c switch
        {
            MoveCommand m => Units(m.Units) && Point(m.Target),
            AttackMoveCommand m => Units(m.Units) && Point(m.Target),
            AttackCommand a => Units(a.Units) && Known(a.TargetId) && world.Get(a.TargetId)!.Owner!=seat,
            GuardCommand g => Units(g.Units) && Point(g.Target),
            ScatterCommand s => Units(s.Units),
            StopCommand s => Units(s.Units),
            BuildCommand b => Owned(b.BuilderId) && world.Get(b.BuilderId)!.IsBuilder &&
                world.Grid.InBounds(b.CellX,b.CellY) && b.BuildingId!=null &&
                world.Rules.Buildings.TryGetValue(b.BuildingId,out var d) && d.Faction==world.Player(seat).Faction.Id &&
                !d.IsHole && (!d.Hq || !world.Entities.Any(e=>e.Owner==seat && e.Building?.Hq==true)),
            ProduceCommand p => Building(p.BuildingId) && p.ItemId is {Length:>0 and <128},
            CancelProduceCommand p => Building(p.BuildingId) && p.Index is >=0 and <ProductionQueue.MaxItems,
            RallyCommand r => Building(r.BuildingId) && Point(r.Target),
            SellCommand s => Building(s.BuildingId) && world.Get(s.BuildingId)!.Def.Cost>0,
            HarvestCommand h => Units(h.Units) && (h.PileId==0 || world.Pile(h.PileId)!=null),
            AssistBuildCommand a => Units(a.Units) && Building(a.BuildingId),
            RepairCommand r => Units(r.Units) && Building(r.BuildingId),
            ReturnToBaseCommand r => Units(r.Units),
            AbilityCommand a => Units(a.Units) && Point(a.Target) && a.AbilityId is {Length:>0 and <128} &&
                (a.TargetId==0 || Known(a.TargetId)),
            GarrisonCommand g => Units(g.Units) && Known(g.ContainerId),
            UngarrisonCommand u => Known(u.ContainerId) && (Owned(u.ContainerId) ||
                world.Get(u.ContainerId)!.Passengers.Any(id=>world.Get(id)?.Owner==seat)),
            CaptureCommand t => Units(t.Units) && Known(t.BuildingId),
            BuyPowerCommand p => Power(p.PowerId),
            UsePowerCommand p => Power(p.PowerId) && Point(p.Target),
            FireSuperweaponCommand f => Building(f.BuildingId) && Point(f.Target),
            _ => false
        };
    }
}

[JsonSourceGenerationOptions(GenerationMode=JsonSourceGenerationMode.Metadata, IgnoreReadOnlyProperties=true)]
[JsonSerializable(typeof(Packet))]
[JsonSerializable(typeof(MoveCommand))]
[JsonSerializable(typeof(AttackMoveCommand))]
[JsonSerializable(typeof(AttackCommand))]
[JsonSerializable(typeof(GuardCommand))]
[JsonSerializable(typeof(ScatterCommand))]
[JsonSerializable(typeof(StopCommand))]
[JsonSerializable(typeof(BuildCommand))]
[JsonSerializable(typeof(ProduceCommand))]
[JsonSerializable(typeof(CancelProduceCommand))]
[JsonSerializable(typeof(RallyCommand))]
[JsonSerializable(typeof(SellCommand))]
[JsonSerializable(typeof(HarvestCommand))]
[JsonSerializable(typeof(AssistBuildCommand))]
[JsonSerializable(typeof(RepairCommand))]
[JsonSerializable(typeof(ReturnToBaseCommand))]
[JsonSerializable(typeof(AbilityCommand))]
[JsonSerializable(typeof(GarrisonCommand))]
[JsonSerializable(typeof(UngarrisonCommand))]
[JsonSerializable(typeof(CaptureCommand))]
[JsonSerializable(typeof(BuyPowerCommand))]
[JsonSerializable(typeof(UsePowerCommand))]
[JsonSerializable(typeof(FireSuperweaponCommand))]
[JsonSerializable(typeof(WeaponFiredEvent))]
[JsonSerializable(typeof(HitEvent))]
[JsonSerializable(typeof(DamagedEvent))]
[JsonSerializable(typeof(DiedEvent))]
[JsonSerializable(typeof(ConstructionStartedEvent))]
[JsonSerializable(typeof(ConstructionCompletedEvent))]
[JsonSerializable(typeof(ProductionCompletedEvent))]
[JsonSerializable(typeof(UpgradeCompletedEvent))]
[JsonSerializable(typeof(IncomeEvent))]
[JsonSerializable(typeof(SupplyDeliveredEvent))]
[JsonSerializable(typeof(OrderRejectedEvent))]
[JsonSerializable(typeof(PlayerEliminatedEvent))]
[JsonSerializable(typeof(MatchEndedEvent))]
[JsonSerializable(typeof(StrikeImpactEvent))]
[JsonSerializable(typeof(PowerUsedEvent))]
[JsonSerializable(typeof(SuperweaponFiredEvent))]
[JsonSerializable(typeof(SuperweaponReadyEvent))]
[JsonSerializable(typeof(RankUpEvent))]
[JsonSerializable(typeof(CapturedEvent))]
[JsonSerializable(typeof(GarrisonEvent))]
[JsonSerializable(typeof(HazardEvent))]
[JsonSerializable(typeof(AbilityUsedEvent))]
internal partial class LanJson : JsonSerializerContext { }
