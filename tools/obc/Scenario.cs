using Overmatch.Sim;

namespace Overmatch.Game;

/// <summary>Only the fixture constructor can stage entities. All subsequent activity uses the sim queue.</summary>
internal sealed class Scenario
{
    readonly World world;
    readonly Entity[] tanks;
    readonly Entity scout, helicopter, battery, shed, depot;
    const string Recon = "coalition_spy_satellite", Strike = "coalition_precision_strike";
    readonly Vec2 yard = new(81,58);
    public Dictionary<string,int> Beats { get; } = new();
    public bool Manual { get; private set; }
    public void Cancel() => Manual = true;
    readonly bool column;
    public Scenario(World w,bool column=false)
    {
        world = w;
        this.column = column;
        if (w.Tick != 0 || w.MapDef.Id != "broken_crossing") throw new InvalidOperationException();
        var p = w.Player(0);
        Powers.AddXp(w,p,(int)p.Faction.RankXp[1]);
        foreach (var id in new[]{Recon,Strike})
            Powers.BuyStartingPower(w,new BuyPowerCommand(0,w.Rules.Power(id).Id));
        tanks = Enumerable.Range(0,4).Select(i=>w.Spawn("coalition_bulwark",0,new Vec2(36-i*3,47))).ToArray();
        scout = w.Spawn("coalition_warden",0,new Vec2(33,50));
        helicopter = w.Spawn("coalition_kestrel",0,new Vec2(18,53));
        w.Spawn("directorate_vanguard",1,new Vec2(69,47),MathF.PI);
        w.Spawn("directorate_vanguard",1,new Vec2(72,50),MathF.PI);
        battery = w.Spawn("directorate_typhoon",1,new Vec2(79.5f,58),MathF.PI);
        shed = Site(69,52,720);
        depot = Site(81,57,620);

        Entity Site(int x,int y,int hp)
        {
            var def = w.Rules.Building("directorate_supply_depot");
            if (!w.CanPlace(def,x,y,out var reason)) throw new InvalidOperationException(reason);
            var site = w.PlaceBuilding(def.Id,1,x,y);
            site.Hp = hp;
            return site;
        }
    }

    // Keep the original group-order workload intact. In the optional column
    // study each surviving hull receives a separate legal destination, as
    // with four right clicks. No render offsets or changes to separation.
    IEnumerable<Command> Advance(int[] survivors,Vec2 target,bool attack=false)
    {
        if (!column)
        {
            yield return attack ? new AttackMoveCommand(0,survivors,target) : new MoveCommand(0,survivors,target);
            yield break;
        }
        for (int i=0;i<survivors.Length;i++)
        {
            var slot=attack ? new Vec2(target.X-4f*i,50.5f-(i%2)*3f)
                : new Vec2(target.X+.5f-4f*i,47.5f);
            yield return attack ? new AttackMoveCommand(0,[survivors[i]],slot) : new MoveCommand(0,[survivors[i]],slot);
        }
    }

    public IEnumerable<Command> Orders()
    {
        if (Manual) yield break;
        int[] survivors = tanks.Where(t=>t.Alive && t.Owner==0).Select(t=>t.Id).ToArray();
        switch (world.Tick)
        {
            case 0:
                foreach (var order in Advance(survivors,new Vec2(46,47))) yield return order;
                yield return new MoveCommand(0,[scout.Id],new Vec2(50,50));
                break;
            case 2*World.TicksPerSecond:
                yield return new MoveCommand(0,[helicopter.Id],new Vec2(54,53));
                break;
            case 7*World.TicksPerSecond:
                yield return new MoveCommand(0,[helicopter.Id],new Vec2(30,61));
                foreach (var order in Advance(survivors,new Vec2(56,48))) yield return order;
                yield return new MoveCommand(0,[scout.Id],new Vec2(58,50));
                break;
            case 14*World.TicksPerSecond:
                foreach (var order in Advance(survivors,new Vec2(column?66.5f:65f,48),true)) yield return order;
                yield return new MoveCommand(0,[scout.Id],new Vec2(64,49));
                break;
            case 29*World.TicksPerSecond:
                if (shed.Alive && world.CanSee(0,shed)) yield return new AttackCommand(0,column ? survivors.Take(2).ToArray() : survivors,shed.Id);
                break;
            case 45*World.TicksPerSecond:
                yield return new UsePowerCommand(0,Recon,yard);
                break;
            case 63*World.TicksPerSecond-5:
                if (!battery.Alive || !world.CanSee(0,battery) || !world.Vision.IsVisible(0,yard))
                    throw new InvalidOperationException("Battery lost before targeting");
                yield return new UsePowerCommand(0,Strike,yard);
                break;
            case 77*World.TicksPerSecond:
                foreach (var order in Advance(survivors,new Vec2(column?75.5f:75f,48),true)) yield return order;
                if (scout.Alive) yield return new MoveCommand(0,[scout.Id],new Vec2(78,50));
                break;
        }
    }

    public void Observe()
    {
        if (Manual) return;
        void Mark(string name) => Beats.TryAdd(name,world.Tick);
        if (world.CanSee(0,battery) && battery.Alive) Mark("detection");
        if (tanks.Any(t=>t.Alive && t.Pos.X>=68)) Mark("crossed");
        foreach (var ev in world.Events)
            switch(ev)
            {
                case OrderRejectedEvent r: throw new InvalidOperationException(r.Reason);
                case WeaponFiredEvent f when f.SourceId==battery.Id: Mark("artillery"); break;
                case DamagedEvent d when tanks.Any(t=>t.Id==d.EntityId): Mark("damage"); break;
                case DiedEvent d when d.EntityId==shed.Id: Mark("shed"); break;
                case DiedEvent d when d.EntityId==battery.Id: Mark("battery"); break;
                case DiedEvent d when d.EntityId==depot.Id: Mark("depot"); break;
                case StrikeImpactEvent s when s.Kind==Strike: Mark("strike"); break;
            }
    }

    public bool Complete => Beats.Count==8;
}
