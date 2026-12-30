using Overmatch.Sim;
namespace Overmatch.Game;

// Six columns per army advance, engage in the centre and manoeuvre on the flanks.
internal sealed class Army
{
    readonly List<(int owner,int lane,Entity[] units)> groups = new();

    public Army(World world)
    {
        for (int owner=0;owner<2;owner++)
        for (int lane=0;lane<3;lane++)
        for (int row=0;row<(lane==1?4:5);row++)
        {
            var platoon = new List<Entity>();
            for (int file=0;file<12;file++)
            {
                int x = 25+2*file, y = new[]{17,48,79}[lane]+row*2-3;
                if (owner==1) x=128-x;
                if (world.BuildingAt(x,y)!=0) continue;
                platoon.Add(world.Spawn(owner==0?"coalition_bulwark":"directorate_vanguard",
                    owner,new Vec2(x,y),owner*MathF.PI));
            }
            groups.Add((owner,lane,platoon.ToArray()));
        }
    }

    public IEnumerable<Command> Orders(int tick)
    {
        if (tick%(World.TicksPerSecond*12)!=0) yield break;
        foreach (var (owner,lane,units) in groups)
        {
            var ids = units.Where(e=>e.Alive).Select(e=>e.Id).ToArray();
            if (ids.Length==0) continue;
            int goal = lane==1 ? 78 : (tick/(12*World.TicksPerSecond)%2==0?44:29);
            yield return new AttackMoveCommand(owner,ids,new Vec2(owner==0?goal:128-goal,new[]{17,48,79}[lane]));
        }
    }
}
