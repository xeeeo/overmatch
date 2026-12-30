using Overmatch.Sim;

namespace Overmatch.NetLab;

// Deliberately small wire types. Never deserialize a sim Command or send a World.
internal sealed record Order(int Sequence, int SeenTick, string Kind, int[] Units, float X=0, float Y=0, int Target=0);
internal sealed record Contact(int Id, int Owner, string Type, float X, float Y, float Facing, float Turret, float Hp);
internal sealed record View(int Tick, int Slot, int Ack, int Accepted, int Cash, int Winner, byte[] Fog, Contact[] Contacts);

/// <summary>One instance per host-owned connection. Called on the simulation thread only.</summary>
internal sealed class Authority(World world, int slot)
{
    public int Ack { get; private set; }
    public int Accepted { get; private set; }
    private int _lastTick = -1, _count;

    public Command? Admit(Order input)
    {
        // Reliable stream. A refused action still consumes its sequence number.
        if (world.Finished || input.Sequence <= 0 || input.Sequence != Ack + 1) return null;
        Ack++;
        if (_lastTick != world.Tick) { _lastTick = world.Tick; _count = 0; }
        if (++_count > 4 || input.SeenTick < 0 || input.SeenTick > world.Tick || world.Tick-input.SeenTick > 20 ||
            input.Units is not { Length: > 0 and <= 64 } || !float.IsFinite(input.X) || !float.IsFinite(input.Y) ||
            input.X < 0 || input.Y < 0 || input.X >= world.Grid.Width || input.Y >= world.Grid.Height) return null;

        var unique = new HashSet<int>();
        foreach (int id in input.Units)
        {
            var unit = world.Get(id);
            if (!unique.Add(id) || unit == null || unit.Owner != slot || unit.IsBuilding || unit.IsInside) return null;
        }
        var units = input.Units.ToArray();
        var point = new Vec2(input.X,input.Y);
        Command? result = input.Kind switch
        {
            "move" when input.Target==0 => new MoveCommand(slot,units,point),
            "advance" when input.Target==0 => new AttackMoveCommand(slot,units,point),
            "stop" when input.Target==0 => new StopCommand(slot,units),
            "attack" when world.Get(input.Target) is { Owner: >=0 } enemy && enemy.Owner!=slot &&
                          world.CanSee(slot,enemy) && units.All(id=>world.Get(id)!.HasWeapons)
                => new AttackCommand(slot,units,enemy.Id),
            _ => null
        };
        if (result != null) Accepted++;
        return result;
    }

    public View Snapshot()
    {
        var contacts = world.Entities.Where(e => e.Alive && !e.IsInside && world.CanSee(slot,e))
            .Select(e => new Contact(e.Id,e.Owner,e.Def.Id,e.Pos.X,e.Pos.Y,e.Facing,e.TurretFacing,e.Hp)).ToArray();
        return new View(world.Tick,slot,Ack,Accepted,world.Player(slot).Cash,world.Winner,PackFog(world.Vision.Raw(slot)),contacts);
    }

    // [run length, visibility] pairs. No other player's fog, orders, economy or events.
    private static byte[] PackFog(ReadOnlySpan<byte> cells)
    {
        var result = new List<byte>();
        for (int start=0;start<cells.Length;)
        {
            int n=1;
            while (n<255 && start+n<cells.Length && cells[start+n]==cells[start]) n++;
            result.Add((byte)n);
            result.Add(cells[start]);
            start+=n;
        }
        return result.ToArray();
    }
}
