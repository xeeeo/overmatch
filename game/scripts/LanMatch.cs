using Godot;
using Overmatch.Game.Lan;
using Overmatch.Sim;

namespace Overmatch.Game;

public partial class GameRoot
{
    internal bool IsLan => Settings.Link != null;
    private World? _authority;
    private bool _started, _closed;
    private float _interpolation, _loadWait;
    private int _nextSequence, _received;
    private int _conceding = -1;
    private readonly FrameWindow _frames = new();
    private int _confirmed;
    private float _stalled;
#if TOOLS
    // Same phase boundaries for the offline convoy. No network or CSV required.
    internal void MeasureConvoyFrames()
    {
        if (!IsLan) _metrics??=new LanMetrics();
    }
    internal World TestAuthority => _authority!;
    internal bool HoldingForGuest => _frames.Full(World.Tick);
#endif

    internal void Surrender()
    {
        if (Settings.Link is not {} link || !_started || _closed || World.Finished) return;
        if (link.Host) _conceding=0;
        else link.Send(new("concede"));
    }
    private readonly Queue<Command>[] _orders = [new(), new()];

    internal World? SoakHost => _authority;
    internal int GuestOrders => _received;
    internal int GuestTick => _confirmed;
    private LanMetrics? _metrics;
    public override void _ExitTree()
    {
        if (_drawingSuppressed) RenderingServer.RenderLoopEnabled=true;
        _metrics?.Dispose();
        Settings.Link?.Dispose();
    }

    // All live HUD, minimap, placement and battlefield actions meet here.
    public void Submit(Command order)
    {
        if (Settings.Link is not {} link) { World.Submit(order); return; }
        if (!_started || _closed || World.Finished || Result.IsOpen) return;
        if (link.Host) Enqueue(0,order);
        else link.Send(new("order",Number:++_nextSequence,Order:order));
    }

    private void Enqueue(int seat,Command order)
    {
        if (_orders[seat].Count>=32) { Settings.Link!.Fail("Too many orders pending."); return; }
        _orders[seat].Enqueue(order);
    }

    private void Present(MatchView view)
    {
        if (view.Seat!=LocalPlayer || view.Tick!=World.Tick+1)
            throw new InvalidDataException("Unexpected frame");
        World.Present(view);
        if (view.Tick==1 || view.Tick==100) GD.Print("[LAN] Player ",LocalPlayer+1," tick ",view.Tick);
        _interpolation=0;
        foreach (var (id,viewNode) in Views)
            if (viewNode.TeamOwner!=viewNode.Entity.Owner ||
                (World.Get(id)!=viewNode.Entity && World.RememberedBuildings.GetValueOrDefault(id)!=viewNode.Entity))
                RemoveView(id);
        Selection.DropLost();
        HandleEvents();
        Settings.Soak?.Play(this);
    }

    private void HostStep(LanLink link)
    {
        var match=_authority!;
        for (int seat=0;seat<2;seat++)
        {
            for (int i=0;i<8 && _orders[seat].TryDequeue(out var order);i++)
            {
                if (LanProtocol.Legal(match,seat,order)) match.Submit(order);
                else if (seat==0) Hud.Say("Order no longer available");
                else link.Send(new("refused"));
            }
        }
        Settings.Soak?.Reinforce(match);
        match.Step();
        if (_conceding!=-1) match.ConcedeDuel(_conceding);
        link.Send(new("frame",View:match.ViewFor(1)));
        Present(match.ViewFor(0));
    }

    private void NetworkFrame(float seconds)
    {
        if (_closed || World.Finished) return;
        UpdateLink(seconds);
        // The host keeps drawing frames even when it must pause simulation for the guest.
        bool done=_closed || World.Finished;
        _metrics?.Sample(World,LocalPlayer,done,this);
        if (done && Settings.Soak!=null)
        {
            GD.Print("[Soak] End tick ",World.Tick," finished ",World.Finished);
            if (!OS.HasFeature("ios")) GetTree().CreateTimer(3).Timeout+=()=>GetTree().Quit();
        }
    }

    private void UpdateLink(float seconds)
    {
        var link=Settings.Link!;
        _interpolation+=seconds;
        try
        {
            for (int i=0; i<32 && link.Read(out var packet); i++)
            {
                switch (packet)
                {
                    case { Kind:"loaded" } when link.Host && !_started:
                        _started=true;
                        link.Send(new("go"));
                        Hud.Say("Both commanders online");
                        break;
                    case { Kind:"go" } when !link.Host && !_started:
                        _started=true;
                        Hud.Say("Both commanders online");
                        break;
                    case { Kind:"frame", View:{} view } when !link.Host && _started:
                        Present(view);
                        if (World.Finished) return;
                        break;
                    case { Kind:"presented" } when link.Host && _started:
                        _frames.Confirm(packet.Number,World.Tick);
                        if (_confirmed==0 || packet.Number/400 > _confirmed/400)
                            GD.Print("[LAN] Guest presented tick ",packet.Number);
                        _confirmed=packet.Number;
                        _metrics?.Resume();
                        _stalled=0;
                        break;
                    case { Kind:"order", Order:{} action } when link.Host && _started && packet.Number==_received+1:
                        _received++;
                        Enqueue(1,action);
                        break;
                    case { Kind:"concede" } when link.Host && _started:
                        if (_conceding==-1) _conceding=1;
                        break;
                    case { Kind:"refused" } when !link.Host:
                        Hud.Say("Order no longer available");
                        break;
                    default: throw new InvalidDataException("Unexpected match message");
                }
            }
            // Acknowledge after presentation on the main thread, never on socket receipt.
            if (!link.Host && _started && World.Tick>0 && (_confirmed==0 || World.Tick-_confirmed>=3))
            {
                _confirmed=World.Tick;
                link.Send(new("presented",Number:_confirmed));
            }
            if (!_started && (_loadWait+=seconds)>90) link.Fail("The other commander did not finish loading.");
            if (link.Error==null && link.Host && _started)
            {
                if (_frames.Full(World.Tick))
                {
                    _metrics?.Hold();
                    _accumulator=0;
                    if (_stalled==0) GD.Print("[LAN] Waiting for guest at tick ",World.Tick);
                    if ((_stalled+=seconds)>45) link.Fail("The guest stopped processing the match.");
                    return;
                }
                _accumulator+=seconds;
                for (int i=0; i<5 && _accumulator>=World.Dt && !World.Finished && !_frames.Full(World.Tick); i++)
                {
                    _accumulator-=World.Dt;
                    HostStep(link);
                }
                _interpolation=_accumulator;
            }
        }
        catch (Exception e)
        {
            GD.PushError($"LAN match stopped: {e.GetType().Name}");
            link.Fail("Invalid match data.");
        }
        if (link.Error is {} error && !World.Finished)
        {
            GD.Print("[LAN] Link closed at ",World.Tick," / ",error);
            _closed=true;
            Result.Disconnected(error);
        }
    }
}
