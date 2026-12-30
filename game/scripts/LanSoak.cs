using Godot;
using Overmatch.Sim;
using System.Runtime.InteropServices;

namespace Overmatch.Game;

// Local development launch only. The peer cannot enable the scenario.
internal sealed class LanSoak
{
    internal static bool Requested => OS.GetEnvironment("OVERMATCH_LAN_SOAK") is "balanced" or "quick";
    private readonly int _stageTicks = OS.GetEnvironment("OVERMATCH_LAN_SOAK")=="quick" ? 100 : 300*World.TicksPerSecond;
    private static readonly int[] Targets=[12,32,60,96,96,60,32,12];
    private readonly int[] _serial=[0,0];
    private int _lastUnit;
    internal int Target(int tick) => Targets[Math.Clamp((tick-1)/_stageTicks,0,Targets.Length-1)];

    // Only the host seeds reinforcements. The normal simulation handles casualties and fog.
    internal void Reinforce(World w)
    {
        if (w.Tick%100!=0 || w.Tick>=_stageTicks*Targets.Length) return;
        for (int seat=0;seat<2;seat++)
        {
            int alive=w.Entities.Count(e=>e.Alive && e.Owner==seat && !e.IsBuilding);
            for (int i=alive;i<Target(w.Tick+1);i++)
            {
                int n=_serial[seat]++;
                bool armour=n%3==0;
                string id=seat==0 ? (armour?"coalition_bulwark":"coalition_rifleman")
                                  : (armour?"directorate_vanguard":"directorate_conscript");
                int offset=10+(n/12)%8*2;
                var cell=w.Grid.NearestPassable(seat==0?63-offset:64+offset,37+n%12*2,w.Rules.Unit(id).LocomotorClass);
                if (cell is {} c) w.Spawn(id,seat,MapGrid.Centre(c.x,c.y),seat==0?0:MathF.PI);
            }
        }
    }

    // Each seat orders its own newly arrived troops via the regular command path.
    internal void Play(GameRoot game)
    {
        var w=game.World;
        if (w.Finished) return;
        if (w.Tick==1) game.Camera.Pose(MapView.ToWorld(new Vec2(64,48)),false);
        if (w.Tick==_stageTicks*Targets.Length && game.LocalPlayer==1) game.Surrender();
        if (w.Tick%100!=1) return;
        var ids=w.Entities.Where(e=>e.Owner==game.LocalPlayer && e.Id>_lastUnit &&
            e.Def.Id is "coalition_bulwark" or "coalition_rifleman" or "directorate_vanguard" or "directorate_conscript")
            .Select(e=>e.Id).ToArray();
        if (ids.Length==0) return;
        _lastUnit=ids.Max();
        game.Submit(new AttackMoveCommand(game.LocalPlayer,ids,new Vec2(game.LocalPlayer==0?70:58,48)));
    }

    // Public NSProcessInfo.thermalState is an ordinal indicator, not a temperature.
    private const string ObjC="/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC)] private static extern nint objc_getClass(string name);
    [DllImport(ObjC)] private static extern nint sel_registerName(string name);
    [DllImport(ObjC)] private static extern nint objc_msgSend(nint receiver,nint selector);
    internal static string Thermal()
    {
        if (!OS.HasFeature("ios") && !OperatingSystem.IsMacOS()) return "n/a";
        try
        {
            var info=objc_msgSend(objc_getClass("NSProcessInfo"),sel_registerName("processInfo"));
            if (info==0) return "unknown";
            return objc_msgSend(info,sel_registerName("thermalState")) switch
            {
                0=>"nominal",1=>"fair",2=>"serious",3=>"critical",_=>"unknown"
            };
        }
        catch (Exception) { return "unknown"; }
    }
}
