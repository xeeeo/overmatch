using Overmatch.Sim.Data;

namespace Overmatch.Sim;

/// <summary>Presentation data for one seat. No world references, future orders or enemy production.</summary>
public sealed record MatchView(int Tick, int Winner, int Seat, byte[] Fog, int[] Supplies, EconomyView Economy,
    ContactView[] Entities, ShotView[] Shots, Hazard[] Hazards, Crate[] Crates, GameEvent[] Events);

public sealed record EconomyView(int Cash, int Supply, int Demand, int Rank, int Points, int Xp, long Earned,
    int Lost, int Killed, float Discount, string[] Upgrades, Dictionary<string,float> Powers, int[] Tunnel);

public sealed record ContactView(int Id, string Type, int Owner, Vec2 Pos, float Facing, float Turret, float Hp,
    float MaxHp, int Xp, int X, int Y, bool Building, float Progress, bool Repair, bool Disabled,
    int Capture, float CaptureProgress, OwnView? Own, int GarrisonOwner);

public sealed record OwnView(Vec2? Rally, QueueItem[]? Queue, float[] Abilities, int[] Passengers, int Inside,
    int Ammo, int Carried, HarvestState Harvest, float Trickle, float Charge, int Kills, bool Rearming,
    bool Returning, bool Moving, int BuildTarget, int RepairTarget);

public sealed record ShotView(int Id, string Weapon, Vec2 Pos, Vec2 Previous, Vec2 Direction,
    bool Homing, float Progress, float Distance);

public sealed partial class World
{
    // A last sighting can be drawn, but never picked, targeted, queried for occupancy
    // or updated from hidden simulation state. Only presentation replicas fill this cache.
    private readonly Dictionary<int,Entity> _remembered = new();
    public IReadOnlyDictionary<int,Entity> RememberedBuildings => _remembered;
    private int _viewSeat = -1;
    public bool IsReplica { get; private init; }

    public static World CreateReplica(GameRules rules, MapDef map, IEnumerable<string> factions)
    {
        var w = new World(rules, map, factions) { IsReplica = true };
        // Even static neutrals are drawn only when the seat can see them.
        w._events.Clear();
        w._entities.Clear();
        w._byId.Clear();
        Array.Clear(w._cellBuilding);
        return w;
    }

    public MatchView ViewFor(int seat)
    {
        var p = Player(seat);
        bool Seen(Vec2 pos) => Vision.IsVisible(seat, pos);
        bool Known(int id) => Get(id) is { } e && CanSee(seat, e);
        var economy = new EconomyView(p.Cash, p.PowerSupply, p.PowerDemand, p.Rank, p.Points, p.Xp,
            p.TotalEarned, p.UnitsLost, p.UnitsKilled, p.DiscountMult, p.Upgrades.ToArray(),
            p.PowersOwned.ToDictionary(id => id, p.PowerReadyAt), p.TunnelPool.ToArray());
        var contacts = new List<ContactView>();
        foreach (var e in _entities)
        {
            if (!e.Alive || !CanSee(seat, e)) continue;
            OwnView? own = null;
            if (e.Owner == seat)
            {
                var queue = e.Queue?.Items.Select(i => new QueueItem { Id=i.Id, Cost=i.Cost,
                    Time=i.Time, Progress=i.Progress, IsUpgrade=i.IsUpgrade }).ToArray();
                own = new(e.Rally, queue, e.AbilityCooldowns.ToArray(), e.Passengers.ToArray(), e.InsideId,
                    e.Ammo, e.Carried, e.HarvestState, e.TrickleTimer, e.SuperweaponCharge, e.Kills,
                    e.Rearming, e.ReturningToBase, e.IsMoving, e.BuildTargetId, e.RepairTargetId);
            }
            bool capturing = e.CaptureTargetId != 0 && Known(e.CaptureTargetId);
            contacts.Add(new(e.Id, e.Def.Id, e.Owner, e.Pos, e.Facing, e.TurretFacing, e.Hp, e.MaxHp, e.Xp,
                e.CellX, e.CellY, e.UnderConstruction, e.BuildProgress, e.BeingRepaired, e.Disabled,
                capturing ? e.CaptureTargetId : 0, capturing ? e.CaptureProgress : 0, own, e.GarrisonOwner));
        }

        // Select events independently. Even a visible hit must not identify a hidden attacker.
        var events = new List<GameEvent>();
        foreach (var ev in Events)
        {
            GameEvent? visible = ev switch
            {
                WeaponFiredEvent f when Known(f.SourceId) && Seen(f.To) => f,
                HitEvent h when Seen(h.Pos) => h with { TargetId = Known(h.TargetId) ? h.TargetId : 0 },
                DamagedEvent d when Get(d.EntityId)?.Owner == seat => d with { AttackerId = d.AttackerId == 0 ? 0 : -1 },
                DiedEvent d when d.Owner == seat || (Seen(d.Pos) && !Rules.Object(d.DefId).Stealth &&
                    (d.Owner < 0 || !Player(d.Owner).StealthFor(Rules.Object(d.DefId)))) => d with { KillerId = 0 },
                StrikeImpactEvent s when Seen(s.Pos) => s,
                HazardEvent h when Seen(h.Pos) => h,
                ConstructionStartedEvent c when c.Owner == seat || Known(c.BuildingId) => c,
                ConstructionCompletedEvent c when c.Owner == seat => c,
                ProductionCompletedEvent c when c.Owner == seat => c,
                UpgradeCompletedEvent u when u.Owner == seat => u,
                IncomeEvent i when i.Owner == seat => i,
                SupplyDeliveredEvent s when s.Owner == seat => s,
                OrderRejectedEvent o when o.Player == seat => o,
                RankUpEvent r when r.Player == seat => r,
                PowerUsedEvent u when u.Player == seat || Seen(u.Target) => u,
                SuperweaponFiredEvent s => s, // public warning, as in skirmish
                SuperweaponReadyEvent s when s.Player == seat => s,
                CapturedEvent c when c.NewOwner == seat || c.OldOwner == seat || Known(c.BuildingId) => c,
                GarrisonEvent g when Get(g.UnitId)?.Owner == seat => g,
                AbilityUsedEvent a when Known(a.UnitId) && Seen(a.Target) => a,
                MatchEndedEvent or PlayerEliminatedEvent => ev,
                _ => null
            };
            if (visible != null) events.Add(visible);
        }
        var shots = Projectiles.Where(q => Seen(q.Pos)).Select(q => new ShotView(q.Id, q.Weapon.Id, q.Pos,
            Seen(q.PrevPos) ? q.PrevPos : q.Pos, (q.Aim-q.Pos).Normalized, q.Homing, q.Progress, q.TotalDistance)).ToArray();
        var hazards = Hazards.Where(h => Seen(h.Pos)).Select(h => new Hazard { Id=h.Id, Pos=h.Pos, Radius=h.Radius,
            DamageType=h.DamageType, Remaining=h.Remaining, Duration=h.Duration }).ToArray();
        var crates = Crates.Where(c => Seen(c.Pos)).Select(c => new Crate { Id=c.Id, Pos=c.Pos, Remaining=c.Remaining }).ToArray();
        return new(Tick, Winner, seat, Vision.Raw(seat).ToArray(), Piles.Select(s => Seen(s.Pos) ? s.Remaining : -1).ToArray(),
            economy, contacts.ToArray(), shots, hazards, crates, events.ToArray());
    }

    /// <summary>Applied on the authoritative two-player match after its normal step.</summary>
    public void ConcedeDuel(int seat)
    {
        if (IsReplica || PlayerCount!=2 || seat is not (0 or 1)) throw new InvalidOperationException();
        if (Finished) return;
        Player(seat).Eliminated = true;
        Winner = 1-seat;
        _events.Add(new PlayerEliminatedEvent(seat));
        _events.Add(new MatchEndedEvent(Winner));
    }

    /// <summary>Keep references held by entity views, production progress bars and callbacks stable.</summary>
    public void Present(MatchView frame)
    {
        if (!IsReplica || frame.Tick < Tick || frame.Supplies.Length != Piles.Count)
            throw new InvalidDataException("Invalid presentation frame");
        if (_viewSeat != -1 && frame.Seat != _viewSeat) throw new InvalidDataException("View seat changed");
        _viewSeat = frame.Seat;
        Tick = frame.Tick;
        Winner = frame.Winner;
        Vision.Replace(frame.Seat, frame.Fog);
        for (int i=0; i<Piles.Count; i++)
            if (frame.Supplies[i] >= 0) _piles[i].Remaining = frame.Supplies[i];
        var p = Player(frame.Seat);
        var money = frame.Economy;
        if (Finished)
            foreach (var player in Players) player.Eliminated = player.Id != Winner;
        p.Cash = money.Cash;
        p.PowerSupply = money.Supply;
        p.PowerDemand = money.Demand;
        p.Rank = money.Rank;
        p.Points = money.Points;
        p.Xp = money.Xp;
        p.TotalEarned = money.Earned;
        p.UnitsLost = money.Lost;
        p.UnitsKilled = money.Killed;
        p.DiscountMult = money.Discount;
        foreach (var id in money.Upgrades) p.GrantUpgrade(Rules.Upgrade(id));
        foreach (var (id, time) in money.Powers) { p.GrantPower(id); p.SetPowerReadyAt(id,time); }
        p.TunnelPool.Clear();
        p.TunnelPool.AddRange(money.Tunnel);
        foreach (var pair in _remembered)
            if (Vision.Get(frame.Seat,pair.Value.Pos)!=Visibility.Explored) _remembered.Remove(pair.Key);
        foreach (var e in _entities) e.Alive = false;
        _entities.Clear();
        Array.Clear(_cellBuilding);
        foreach (var c in frame.Entities)
        {
            if (!_byId.TryGetValue(c.Id, out var e))
            {
                if (!_remembered.Remove(c.Id,out e))
                    e = new Entity { Id=c.Id, Def=Rules.Object(c.Type), Pos=c.Pos, Facing=c.Facing, TurretFacing=c.Turret };
                _byId.Add(e.Id,e);
            }
            e.Alive = true;
            e.Owner = c.Owner;
            e.GarrisonOwner = c.GarrisonOwner;
            e.PrevPos = e.Pos; e.Pos = c.Pos;
            e.PrevFacing = e.Facing; e.Facing = c.Facing;
            e.PrevTurretFacing = e.TurretFacing; e.TurretFacing = c.Turret;
            e.Hp = c.Hp; e.MaxHp = c.MaxHp; e.Xp = c.Xp;
            e.CellX = c.X; e.CellY = c.Y;
            e.UnderConstruction = c.Building; e.BuildProgress = c.Progress;
            e.BeingRepaired = c.Repair;
            e.CaptureTargetId = c.Capture; e.CaptureProgress = c.CaptureProgress;
            e.Statuses.Clear();
            if (c.Disabled) e.Statuses.Add(new Status { Type="disabled" });
            if (e.Building is { } b)
            {
                if (c.X < 0 || c.Y < 0 || c.X > Grid.Width-b.Width || c.Y > Grid.Height-b.Height)
                    throw new InvalidDataException("Invalid footprint");
                for (int y=c.Y; y<c.Y+b.Height; y++)
                    for (int x=c.X; x<c.X+b.Width; x++) _cellBuilding[y*Grid.Width+x] = e.Id;
            }
            e.Passengers.Clear();
            if (c.Own is { } own)
            {
                e.Rally = own.Rally;
                e.AbilityCooldowns = own.Abilities;
                e.Passengers.AddRange(own.Passengers);
                e.InsideId = own.Inside; e.Ammo = own.Ammo; e.Carried = own.Carried;
                e.HarvestState = own.Harvest; e.TrickleTimer = own.Trickle;
                e.SuperweaponCharge = own.Charge; e.Kills = own.Kills;
                e.Rearming = own.Rearming; e.ReturningToBase = own.Returning;
                e.Move = own.Moving ? e.Move ?? new MoveOrder() : null;
                e.BuildTargetId = own.BuildTarget; e.RepairTargetId = own.RepairTarget;
                if (own.Queue is { } items)
                {
                    var list = (e.Queue ??= new ProductionQueue()).Items;
                    if (list.Count > items.Length) list.RemoveRange(items.Length, list.Count-items.Length);
                    for (int i=0; i<items.Length; i++)
                    {
                        if (list.Count == i) list.Add(items[i]);
                        else if (list[i].Id == items[i].Id) list[i].Progress = items[i].Progress;
                        else list[i] = items[i];
                    }
                }
            }
            else e.Queue = null;
            _entities.Add(e);
        }
        // A neutral building has no OwnView. Rebuild just our roster from the
        // soldiers we received, after every container has cleared its old list.
        foreach (var unit in _entities)
            if (unit.Owner == frame.Seat && unit.IsInside &&
                Get(unit.InsideId) is { Owner: < 0 } house && house.GarrisonOwner == frame.Seat)
                house.Passengers.Add(unit.Id);
        foreach (var (id,e) in _byId)
        {
            if (e.Alive) continue;
            _byId.Remove(id);
            if (e.IsBuilding && e.Owner!=frame.Seat && !e.Def.Stealth &&
                Vision.Get(frame.Seat,e.Pos)==Visibility.Explored)
                _remembered[id]=e;
        }
        Spatial.Rebuild(_entities);
        _events.Clear(); _events.AddRange(frame.Events);
        HazardList.Clear(); HazardList.AddRange(frame.Hazards);
        CrateList.Clear(); CrateList.AddRange(frame.Crates);
        _projectiles.Clear();
        foreach (var s in frame.Shots) _projectiles.Add(new Projectile { Id=s.Id, Weapon=Rules.Weapon(s.Weapon),
            Pos=s.Pos, PrevPos=s.Previous, Aim=s.Pos+s.Direction, Homing=s.Homing, Progress=s.Progress, TotalDistance=s.Distance });
    }
}
