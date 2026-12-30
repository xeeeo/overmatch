namespace Overmatch.Sim;

/// <summary>Flow-field steering with hull turning, cell collision, separation and stuck detection.</summary>
public static class Movement
{
    /// <summary>Units only drive forward once they are within this many radians of their heading.</summary>
    private const float DriveCone = 0.7f;
    /// <summary>Within this distance of the goal, steer straight at it if the line is clear.</summary>
    private const float DirectRange = 2.5f;
    /// <summary>Inside this range a unit steers straight for a visible goal, and uses its own exact field otherwise.</summary>
    private const float NearRange = 12f;
    private const int CoarseCell = 8;
    internal const int LargeMapCells = 20_000;
    private const int StuckLimitTicks = World.TicksPerSecond * 3;

    /// <summary>Build independent exact fields concurrently for a burst of formation orders.</summary>
    internal static void PrepareGroup(World world)
    {
        var grid = world.Grid;
        // Preserve the existing large-map budget and skip ordinary small skirmishes.
        if (world.Fields.BuildWorkers < 2 || world.Entities.Count < 64 ||
            grid.Width * grid.Height > LargeMapCells) return;
        for (int i = 0; i < world.Entities.Count; i++)
        {
            var e = world.Entities[i];
            if (e.Move is not { Field: null } order || !e.Alive || e.IsInside || e.Disabled ||
                e.FollowId != 0 || e.Unit is not { } unit || unit.LocomotorClass == Locomotor.Air) continue;
            var target = world.ClampToMap(order.Target);
            if ((target - e.Pos).LengthSq < DirectRange * DirectRange) continue;
            var (x, y) = MapGrid.CellOf(target);
            if (grid.IsPassable(x, y, unit.LocomotorClass))
                world.Fields.Request(x, y, unit.LocomotorClass, e.Pos);
        }
        world.Fields.Prepare();
    }

    public static void Update(Entity e, World world)
    {
        var order = e.Move;
        if (order is null || e.Unit is not { } unit || e.Disabled) return;

        var dt = World.Dt;
        var loco = unit.LocomotorClass;
        var grid = world.Grid;
        // Targets always lie on the map, whatever produced them (approach points, leaders near an edge, ...).
        order.Target = world.ClampToMap(order.Target);

        var toTarget = order.Target - e.Pos;
        var dist = toTarget.Length;
        if (dist <= order.ArriveRadius)
        {
            e.Pos = order.Target;
            Arrive(e);
            return;
        }

        // Snap the goal to the nearest passable cell, once.
        if (!order.Snapped && loco != Locomotor.Air)
        {
            var (tx, ty) = MapGrid.CellOf(order.Target);
            var goal = grid.NearestPassable(tx, ty, loco);
            if (goal is null) { Arrive(e); return; }
            if (goal.Value != (tx, ty)) order.Target = MapGrid.Centre(goal.Value.x, goal.Value.y);
            order.Snapped = true;
            toTarget = order.Target - e.Pos;
            dist = toTarget.Length;
        }

        // Close to the goal with nothing in the way: steer straight at it, no path field needed.
        // Large maps only (see LargeMapCells): on the small ones a search costs about a millisecond, and the measured
        // faction balance there is sensitive to any change in how groups arrive, so their movement is left exactly as it was.
        var big = grid.Width * grid.Height > LargeMapCells;
        var direct = loco == Locomotor.Air;
        if (!direct && dist < (big ? NearRange : DirectRange))
        {
            if (dist < DirectRange || (world.Tick + e.Id) % 4 == 0) order.DirectOk = grid.LineClear(e.Pos, order.Target, loco);
            direct = order.DirectOk;
        }

        // A flow field is a whole-map search. A group ordered somewhere is given one spread-out goal per unit, and one
        // search per unit stalls the game on a big map. So while far away, units share the field of a coarse goal
        // (when that coarse cell has a clear line to the real one); near the goal they take their own if they need one.
        if (!direct)
        {
            var wantCoarse = dist > NearRange && big;
            if (order.Field is null || (order.FieldIsCoarse && !wantCoarse))
            {
                var (gx, gy) = MapGrid.CellOf(order.Target);
                order.FieldIsCoarse = false;
                if (wantCoarse)
                {
                    var (sx, sy) = (gx / CoarseCell * CoarseCell + CoarseCell / 2, gy / CoarseCell * CoarseCell + CoarseCell / 2);
                    if (grid.IsPassable(sx, sy, loco) && grid.LineClear(MapGrid.Centre(sx, sy), order.Target, loco)) { (gx, gy) = (sx, sy); order.FieldIsCoarse = true; }
                }
                order.Field = big ? world.Fields.TryGet(gx, gy, loco) : world.Fields.Get(gx, gy, loco);
                // Over this tick's search budget: hold still and ask again next tick. A group sets off over a few ticks.
                if (order.Field is null) return;
            }
        }

        Vec2 desired;
        if (direct)
            desired = toTarget.Normalized;
        else
        {
            desired = order.Field!.Sample(e.Pos);
            if (desired == Vec2.Zero)
            {
                // Unreachable from here (e.g. pushed into a pocket): give up cleanly.
                if (!order.Field.Reachable(MapGrid.CellOf(e.Pos).x, MapGrid.CellOf(e.Pos).y)) { Arrive(e); return; }
                desired = toTarget.Normalized;
            }
        }

        float step=MathF.Min(unit.Speed*world.Player(e.Owner).SpeedMult(unit)*dt,dist);
        bool shoulder=false, reverse=false;
        if (loco!=Locomotor.Air)
            foreach(var bridge in world.Bridges)
                if (bridge.Guide(world,e,order,ref desired,ref step))
                {
                    shoulder=loco==Locomotor.Infantry;
                    reverse=order.Retreat==bridge;
                    break;
                }

        if (step==0) return;
        if (!shoulder && !reverse && loco!=Locomotor.Air && dist>e.Radius && order.Kind!=MoveKind.Work)
            desired=AvoidParked(e,world,desired);
        // A tighter steering cone keeps the rear clear of the next hull
        // during the turn into a reserved return lane.
        if (reverse) step*=.8f;
        var desiredAngle = reverse ? (desired * -1).Angle : desired.Angle;
        var maxTurn = Angles.DegToRad(unit.TurnRate) * dt;
        e.Facing = Angles.TurnToward(e.Facing, desiredAngle, maxTurn);
        if (!e.Def.HasTurret) e.TurretFacing = e.Facing;

        var headingError = MathF.Abs(Angles.Wrap(desiredAngle - e.Facing));
        if (headingError <= (reverse ? .12f : DriveCone) || loco == Locomotor.Air)
        {
            var next = e.Pos + Vec2.FromAngle(e.Facing) * (reverse ? -step : step);
            // Aircraft ignore terrain entirely; they are only kept over the map. This also rescues one that starts outside it.
            if (loco == Locomotor.Air) e.Pos = world.ClampToMap(next);
            else if (grid.IsPassable(next, loco)) e.Pos = next;
            else if (grid.IsPassable(new Vec2(next.X, e.Pos.Y), loco)) e.Pos = new Vec2(next.X, e.Pos.Y);
            else if (grid.IsPassable(new Vec2(e.Pos.X, next.Y), loco)) e.Pos = new Vec2(e.Pos.X, next.Y);
        }

        // Stuck detection: no progress toward the goal for a while means something is in the way for good.
        var now = (order.Target - e.Pos).Length;
        if (now < order.BestDist - 0.01f) { order.BestDist = now; order.StuckTicks = 0; }
        // A convoy halted behind an active leader still has a valid order.
        else if (step>0 && ++order.StuckTicks > StuckLimitTicks) Arrive(e);
    }

    // Steer around friendly parked hulls. Use the start-of-tick pose so ordering
    // the same convoy in reverse entity order does not change its passing side.
    private static Vec2 AvoidParked(Entity e,World world,Vec2 forward)
    {
        var goal=(e.Move!.Target-e.Pos).Normalized;
        if (Vec2.Dot(goal,forward)<.6f) return forward;
        var left=new Vec2(-goal.Y,goal.X);
        float nearest=4.6f;
        Vec2 choice=forward;
        foreach(var b in world.Spatial.Query(e.Pos,nearest,world.TrafficNeighbours))
        {
            if (b==e || b.Owner!=e.Owner || !b.IsVehicle || b.IsInside || b.IsMoving || (e.IsVehicle && b.TargetId!=0 && e.Move.Kind!=MoveKind.Move)) continue;
            var offset=b.PrevPos-e.Pos;
            float along=Vec2.Dot(offset,goal);
            float across=Vec2.Dot(offset,left);
            float width=e.Radius+b.Radius+.22f;
            if (along<=0 || along>=nearest || Math.Abs(across)>=width) continue;
            var side=across>=0 ? -1 : 1;
            var via=b.PrevPos+left*(side*width);
            var loco=e.Unit!.LocomotorClass;
            if (!world.Grid.LineClear(e.Pos,via,loco))
            {
                via=b.PrevPos-left*(side*width);
                if (!world.Grid.LineClear(e.Pos,via,loco)) continue;
            }
            var radial=offset.Normalized;
            var tangent=new Vec2(-radial.Y,radial.X);
            float sine=Math.Min(1,width/offset.Length);
            float cosine=MathF.Sqrt(Math.Max(0,1-sine*sine));
            choice=radial*cosine+tangent*(sine*Math.Sign(Vec2.Dot(via-b.PrevPos,left)));
            nearest=along;
        }
        return choice;
    }

    private const int GhostAfterTicks = World.TicksPerSecond;
    private static bool IsGhosting(Entity e) => e.Move is { StuckTicks: > GhostAfterTicks };

    private static void Arrive(Entity e)
    {
        e.Move = null;
    }

    /// <summary>Spawned escorts (drones) stay near their leader when idle; they die when the leader does.</summary>
    public static void Follow(Entity e, World world)
    {
        var leader = world.Get(e.FollowId);
        if (leader is null) { Combat.Kill(world, e, null, silent: true); return; }
        if (e.TargetId != 0 || e.Move is { Kind: not MoveKind.Chase }) return;
        var d = (leader.Pos - e.Pos).Length;
        if (d > 6f && (e.Move is null || (world.Tick + e.Id) % 10 == 0))
            e.Move = new MoveOrder { Target = leader.Pos + Vec2.FromAngle(e.Id * 2.1f) * 2f, Kind = MoveKind.Chase, ArriveRadius = 1f };
    }

    /// <summary>Push overlapping units apart, then keep everyone out of impassable cells.</summary>
    public static void Separate(World world)
    {
        var entities = world.Entities;
        var grid = world.Grid;
        foreach (var a in entities)
        {
            if (!a.Alive || a.Def.IsAir || a.IsBuilding || a.IsInside) continue;
            var near = world.Spatial.Query(a.Pos, a.Radius + 2f,world.TrafficNeighbours);
            foreach (var b in near)
            {
                if (b.Id <= a.Id || !b.Alive || b.Def.IsAir || b.IsBuilding || b.IsInside) continue;
                // Preserve the supply route exemption and the infantry shuffle in tight spaces.
                if (a.HarvestState != HarvestState.Idle && b.HarvestState != HarvestState.Idle && a.Owner == b.Owner) continue;
                if ((IsGhosting(a) || IsGhosting(b)) && !a.IsVehicle && !b.IsVehicle) continue;
                if (a.Unit?.Speed==0 || b.Unit?.Speed==0) continue; // Buried mines are not roadblocks.
                // Crushing: a heavy vehicle rolling over enemy infantry kills it.
                if (a.Def.Crusher && b.Def.IsInfantry && world.AreEnemies(a, b) && a.IsMoving && (b.Pos - a.Pos).Length < a.Radius)
                { Combat.DirectDamage(world, b, 1000f, "crush", a); continue; }
                if (b.Def.Crusher && a.Def.IsInfantry && world.AreEnemies(a, b) && b.IsMoving && (b.Pos - a.Pos).Length < b.Radius)
                { Combat.DirectDamage(world, a, 1000f, "crush", b); continue; }
                var minDist = a.Radius + b.Radius;
                var delta = b.Pos - a.Pos;
                var d2 = delta.LengthSq;
                if (d2 >= minDist * minDist) continue;
                Vec2 dir;
                float d;
                if (d2 < 1e-8f)
                {
                    // Exactly overlapping: pick a deterministic direction from the ids.
                    dir = Vec2.FromAngle((a.Id * 0.7f + b.Id * 1.3f) % Angles.Tau);
                    d = 0f;
                }
                else
                {
                    d = MathF.Sqrt(d2);
                    dir = delta / d;
                }
                var overlap = minDist - d;
                // Resolve along the contact normal using inverse mass. A person cannot move
                // a vehicle, even when running into a stationary or disabled hull.
                float share;
                if (a.IsVehicle!=b.IsVehicle) share=a.IsVehicle ? 0 : 1;
                else if (a.IsVehicle)
                {
                    float ma=a.ContactWeight, mb=b.ContactWeight;
                    if (ma>mb && !a.IsMoving) share=0;
                    else if (mb>ma && !b.IsMoving) share=1;
                    else share=mb/(ma+mb);
                }
                else share=a.IsMoving==b.IsMoving ? .5f : a.IsMoving ? .35f : .65f;
                a.Pos-=dir*(overlap*share);
                b.Pos+=dir*(overlap*(1-share));
            }
        }

        foreach (var e in entities)
        {
            if (!e.Alive || e.Def.IsAir || e.IsInside || e.Unit is not { } u) continue;
            var loco = u.LocomotorClass;
            if (e.IsVehicle)
                foreach(var bridge in world.Bridges) e.Pos=bridge.Constrain(e.Pos,e.Radius);
            if (grid.IsPassable(e.Pos, loco)) continue;
            // Pushed into a wall: fall back to where we were at the start of the tick, else nearest free cell centre.
            if (grid.IsPassable(e.PrevPos, loco)) { e.Pos = e.PrevPos; continue; }
            var (cx, cy) = MapGrid.CellOf(e.Pos);
            var free = grid.NearestPassable(cx, cy, loco);
            if (free is not null) e.Pos = MapGrid.Centre(free.Value.x, free.Value.y);
        }
    }
}
