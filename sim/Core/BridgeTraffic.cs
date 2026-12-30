namespace Overmatch.Sim;

/// <summary>Road decks bounded by water. Discover once, before structures occupy the grid.</summary>
internal readonly record struct BridgeTraffic(bool Vertical,float Start,float End,float Centre,float HalfWidth)
{
    private Vec2 Local(Vec2 p) => Vertical ? new Vec2(p.Y,p.X) : p;

    internal static BridgeTraffic[] Find(MapGrid grid)
    {
        var spans=new List<BridgeTraffic>();
        foreach(bool vertical in new[]{false,true})
        {
            int length=vertical?grid.Height:grid.Width, width=vertical?grid.Width:grid.Height;
            CellType At(int x,int y) => vertical?grid.Get(y,x):grid.Get(x,y);
            for(int y=1;y<width-1;y++)
            for(int x=1;x<length-1;x++)
            {
                if (At(x,y-1)!=CellType.Water || At(x,y)!=CellType.Road) continue;
                int top=y+1;
                while (At(x,top)==CellType.Road) top++;
                if (At(x,top)!=CellType.Water || top-y is <4 or >10) continue;
                int end=x+1;
                while (At(end,y-1)==CellType.Water && At(end,top)==CellType.Water)
                {
                    int row=y;
                    while(row<top && At(end,row)==CellType.Road) row++;
                    if (row<top) break;
                    end++;
                }
                if (end-x>=3 && At(x-1,y)==CellType.Road && At(end,y)==CellType.Road)
                    spans.Add(new(vertical,x,end,(top+y)*.5f,(top-y)*.5f));
                x=end-1;
            }
        }
        return spans.ToArray();
    }

    // Keep centres away from the rails, including after contact resolution.
    internal Vec2 Constrain(Vec2 position,float radius)
    {
        var p=Local(position);
        float outside=Math.Max(0,Math.Max(Start-p.X,p.X-End));
        if (outside>=2 || Math.Abs(p.Y-Centre)>HalfWidth) return position;
        // Sacrifice the extra margin only when two heavy hulls need the whole deck.
        float margin=Math.Clamp(HalfWidth-2*radius,0,.60f);
        float limit=Math.Max(0,HalfWidth-radius-margin+outside*1.1f);
        return Local(new Vec2(p.X,Math.Clamp(p.Y,Centre-limit,Centre+limit)));
    }

    // Merge on the approach. Use the current side to avoid weaving across the deck.
    // The underlying flow field still selects the crossing and handles blocked approaches.
    internal bool Guide(World world,Entity e,MoveOrder order,ref Vec2 desired,ref float step)
    {
        var p=Local(e.Pos);
        if (p.X<Start-9 || p.X>End+9 || Math.Abs(p.Y-Centre)>HalfWidth+2) return false;
        var target=Local(order.Target);
        int sign=Math.Sign(target.X-p.X);
        if (sign==0 || (sign>0 ? target.X<Start || p.X>=End+.6f : target.X>End || p.X<=Start-.6f)) return false;
        if (Local(desired).X*sign<.2f || Math.Abs(target.X-p.X)<1.5f) return false;
        float offset=p.Y-Centre;
        float room=HalfWidth-e.Radius;
        float lane=room<e.Radius ? 0 : Math.Clamp(HalfWidth*.37f,e.Radius,Math.Max(e.Radius,room-.63f));
        float side=Math.Abs(offset)<.18f ? -sign : Math.Sign(offset);
        var nearby=world.Spatial.Query(e.Pos,9,world.TrafficNeighbours);
        // With armour in the way, route foot traffic along the closest shoulder.
        if (!e.IsVehicle)
        {
            if (target.X>=Start && target.X<=End) return false;
            foreach (var b in nearby)
            {
                if (!b.IsVehicle || b.IsInside || b.Owner!=e.Owner) continue;
                var q=Local(b.PrevPos);
                if (Math.Abs(q.Y-Centre)>HalfWidth || (q.X-p.X)*sign< -3) continue;
                var via=Local(new Vec2(p.X+sign*1.8f,Centre+side*(HalfWidth-e.Radius)));
                if (!world.Grid.LineClear(e.Pos,via,e.Unit!.LocomotorClass)) return false;
                desired=(via-e.Pos).Normalized;
                return true;
            }
            return false;
        }
        // Share both lanes until a friendly column approaches from the far bank.
        // Pick complementary sides early enough to turn before the hulls meet.
        foreach (var b in nearby)
        {
            if (b==e || !b.IsVehicle || b.IsInside || b.Owner!=e.Owner || b.Move is not {} route) continue;
            var q=Local(b.PrevPos);
            if (Math.Abs(q.Y-Centre)>HalfWidth+2 || (q.X-p.X)*sign< -2) continue;
            if ((Local(route.Target).X-q.X)*sign>=0) continue;
            side=-sign;
            break;
        }
        float laneY=Centre+side*lane;
        var aim=new Vec2(p.X+sign*Math.Min(3.5f,Math.Abs(target.X-p.X)),laneY);
        if (!world.Grid.LineClear(e.Pos,Local(aim),e.Unit!.LocomotorClass)) return false;
        desired=Local((aim-p).Normalized);

        // Brake before contact rather than driving the leader into the fight.
        foreach(var other in nearby)
        {
            if (other==e || !other.IsVehicle || other.IsInside || e.Owner!=other.Owner) continue;
            if (!other.IsMoving && other.TargetId==0) continue;
            var q=Local(other.PrevPos);
            if (other.Move is {} opposing && (Local(opposing.Target).X-q.X)*sign<0) continue;
            float ahead=(q.X-p.X)*sign;
            float otherSide=q.Y-Centre;
            // A third column must merge behind the vehicle already in the lane.
            if (Math.Abs(otherSide)<.18f) otherSide=-sign*.18f;
            if (Math.Abs(otherSide)>HalfWidth+2) continue;
            bool sameLane=side*otherSide>0 || lane==0;
            if (ahead<0 || (ahead==0 && other.Id>e.Id)) continue;
            float lateral=Math.Abs(q.Y-p.Y);
            float spacing=e.Radius+other.Radius;
            if (sameLane && lateral<spacing+1) lateral=0;
            if (lateral>spacing*.88f) continue;
            float free=ahead-MathF.Sqrt(spacing*spacing-lateral*lateral);
            // Snap the final centimetres to rest. A floating-point crawl below
            // position precision would otherwise expire a valid queued order.
            step=free<=.40f ? 0 : Math.Min(step,(free-.38f)*.32f);
        }
        return true;
    }
}
