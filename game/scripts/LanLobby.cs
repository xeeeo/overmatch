using Godot;
using Overmatch.Game.Lan;
using Overmatch.Game.UiReview;
using Overmatch.Sim.Data;
using static Overmatch.Game.UiReview.CommandTheme;

namespace Overmatch.Game;

public partial class LanLobby : CanvasLayer
{
    public App App { get; set; } = null!;
    private readonly Control _page = new() { MouseFilter=Control.MouseFilterEnum.Ignore };
    private readonly Backdrop _backdrop = new() { Setup=true };
    private MapDef[] _maps = [];
    private readonly string[] _names = ["Coalition","Directorate","Network"];
    private Room _room = new(1,"broken_crossing","coalition","directorate",false,false);
#if TOOLS
    internal Room Current => _room;
#endif
    internal string Invitation { get; set; } = "";
    private LanLink? _link;
    private string _content = "";
    private bool _joined, _leaving, _soak;
    private Label _status = null!;
    private string _shownPhase = "";
    private LineEdit _invite = null!;
    private Button _copy = null!;

    public override void _Ready()
    {
        AddChild(_backdrop);
        AddChild(_page);
        GetViewport().SizeChanged += Layout;
        Layout();
        _maps=DataLoader.LoadRules().Maps.Values.Where(m=>m.Spawns.Count>=2).OrderBy(m=>m.Name).ToArray();
        _content=DataLoader.ContentId();
        _soak=LanSoak.Requested && (!GameSettings.Tablet || Invitation.Length>0);
        Entrance();
        if (_soak && GameSettings.Tablet) JoinHost((LineEdit)_page.FindChild("Invitation",true,false));
    }

    private void Layout()
    {
        _backdrop.Size=GetViewport().GetVisibleRect().Size;
        Ui.Fit(_page,_backdrop.Size);
    }

    private void Header(string title,string lead)
    {
        Ui.Clear(_page);
        _shownPhase="";
        Ui.Text(_page,"OVERMATCH    /    LOCAL NETWORK",64,17,670,24,17,Gold,true);
        Ui.Text(_page,"PRIVATE SKIRMISH    /    2 PLAYERS",1020,17,515,24,17,Muted,true,HorizontalAlignment.Right);
        Ui.Text(_page,title,64,88,1200,78,62,Text,true);
        Ui.Text(_page,lead,66,169,1400,38,23,Muted);
        Ui.Button(_page,_link==null?"‹   MAIN MENU":"‹   LEAVE LOBBY",64,773,240,58,Back).Name="Back";
        _status=Ui.Text(_page,"",330,783,854,48,19,Gold);
    }

    private static LineEdit Entry(Node parent,string name,float x,float y,float width)
    {
        var field=new LineEdit { Name=name,Position=new(x,y),Size=new(width,58),MaxLength=100,ClearButtonEnabled=true };
        field.AddThemeStyleboxOverride("normal",Box(Ink,Line));
        field.AddThemeStyleboxOverride("focus",Box(Ink,Gold));
        field.AddThemeFontOverride("font",Body);
        field.AddThemeFontSizeOverride("font_size",19);
        parent.AddChild(field);
        return field;
    }

    private void Entrance(string message="")
    {
        _link?.Dispose();
        _link=null;
        _joined=false;
        _room=_room with { HostReady=false,GuestReady=false };
        Header("LAN SKIRMISH","Two commanders on the same local network. Each player chooses a faction.");
        if (GameSettings.Tablet)
        {
            TabletEntrance(message);
            return;
        }
        var h=Ui.Panel(_page,64,241,716,476,CommandTheme.Panel,true);
        var j=Ui.Panel(_page,818,241,716,476,CommandTheme.Panel);
        Ui.Text(h,"01    HOST A MATCH",36,27,620,49,35,Gold,true);
        Ui.Text(j,"02    JOIN A MATCH",36,27,620,49,35,Text,true);
        Ui.Text(h,"Choose your computer’s local address. Share the invitation with one other player on your network.",36,98,625,85,21,Muted,wrap:true);
        Ui.Text(j,"Paste the invitation from your host. Both computers need matching game data and LAN protocol versions.",36,98,625,85,21,Muted,wrap:true);
        Ui.Text(h,"LISTEN ON",36,194,600,26,17,Blue,true);
        Ui.Text(j,"HOST INVITATION",36,194,600,26,17,Blue,true);
        var addresses=LanLink.Addresses();
        var choice=Ui.Picker(h,addresses.Select(ip=>ip=="127.0.0.1" ? ip+"    /    This computer only" : ip).ToArray(),0,36,230,644,58);
        choice.Name="Interface";
        var entry=Entry(j,"Invitation",36,230,644);
        entry.PlaceholderText="Address and invitation code";
        entry.Text=Invitation;
        Ui.Text(h,"The invitation expires in 10 minutes or when a guest joins.",36,305,640,38,17,Muted);
        Ui.Text(j,"Keep the invitation private. No online account is required.",36,305,640,38,17,Muted);
        Ui.Button(h,"CREATE LOBBY",36,374,644,66,()=>
        {
            _link=new LanLink(true,addresses[choice.Selected],_content);
            ShowRoom();
        },true,23).Name="Create";
        void Join() => JoinHost(entry);
        Ui.Button(j,"JOIN LOBBY",36,374,644,66,Join,false,23).Name="Join";
        entry.TextSubmitted+=_=>Join();
        _status.Text=message;
    }

    private void TabletEntrance(string message)
    {
        var panel=Ui.Panel(_page,194,229,1212,465,CommandTheme.Panel,true);
        Ui.Text(panel,"JOIN A MATCH",40,26,1100,49,35,Gold,true);
        Ui.Text(panel,"On the Mac or PC, create a lobby and copy the invitation. Use the same local network.",40,90,1132,42,22,Muted);
        Ui.Text(panel,"HOST INVITATION",40,164,350,30,19,Blue,true);
        var addresses=IP.GetLocalAddresses()
            .Where(a=>System.Net.IPAddress.TryParse(a,out var ip) && LanLink.Local(ip) && !System.Net.IPAddress.IsLoopback(ip));
        var local=string.Join("   /   ",addresses);
        Ui.Text(panel,local.Length>0 ? "This device    "+local : "No local IPv4 address. Check Wi-Fi.",
            400,164,772,30,18,Muted,false,HorizontalAlignment.Right);
        var field=Entry(panel,"Invitation",40,201,936);
        field.Text=Invitation;
        field.PlaceholderText="Paste or enter the complete invitation";
        Ui.Button(panel,"PASTE",992,201,180,58,()=>
        {
            field.Text=DisplayServer.ClipboardGet().Trim();
            _status.Text=field.Text.Length==0 ? "Clipboard empty. Copy the host invitation first." : "";
        },false,21).Name="Paste";
        Ui.Text(panel,"Allow Local Network access when prompted. Keep Overmatch in the foreground during play.",40,282,1132,42,21,Muted);
        Ui.Button(panel,"JOIN LOBBY",40,348,1132,76,()=>JoinHost(field),true,24).Name="Join";
        field.TextSubmitted+=_=>JoinHost(field);
        _status.Text=message;
    }

    private void JoinHost(LineEdit field)
    {
        if (_link!=null) return;
        Invitation=field.Text.Trim();
        if (Invitation.Length==0) { _status.Text="Enter an invitation first."; return; }
        field.ReleaseFocus();
        if (GameSettings.Tablet && DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard)) DisplayServer.VirtualKeyboardHide();
        _link=new LanLink(false,Invitation,_content);
        Header("JOINING LOBBY","Checking the host and game data…");
    }

    private void ShowRoom()
    {
        bool host=_link!.Host;
        Header("SKIRMISH LOBBY",host?"Choose a map and faction. Deploy when both players are ready.":"Choose your faction and mark yourself ready. The host starts the match.");
        var left=Ui.Panel(_page,64,225,640,507,CommandTheme.Panel,true);
        Ui.Text(left,"BATTLEFIELD",26,20,400,32,23,Gold,true);
        int index=Array.FindIndex(_maps,m=>m.Id==_room.Map);
        var picker=Ui.Picker(left,_maps.Select(m=>m.Name).ToArray(),index,26,65,588);
        picker.Name="Map";
        picker.Disabled=!host;
        picker.ItemSelected+=i=>UpdateRoom(_room.Changed(_maps[i].Id,_room.HostFaction,_room.GuestFaction));
        left.AddChild(new MapSchematic { Map=_maps[index],ActiveSlots=[0,1],Position=new(26,137),Size=new(588,290) });
        Ui.Text(left,"ANNIHILATION    /    $10,000 EACH    /    NORMAL SPEED",26,450,590,30,18,Muted,true);
        for (int i=0;i<2;i++)
        {
            bool mine=host==(i==0);
            string faction=i==0?_room.HostFaction:_room.GuestFaction;
            bool ready=i==0?_room.HostReady:_room.GuestReady;
            var card=Ui.Panel(_page,738,225+i*157,796,138,CommandTheme.Panel,mine);
            Ui.Icon(card,faction,28,31,76,MatchSettings.Palette[i].Lightened(.28f));
            Ui.Text(card,(i==0?"01    HOST":"02    GUEST")+(mine?"    /    YOU":""),130,18,340,31,23,Text,true);
            var factionPicker=Ui.Picker(card,_names,Array.IndexOf(LanProtocol.Factions,faction),130,60,390);
            factionPicker.Name=i==0?"HostFaction":"GuestFaction";
            factionPicker.Disabled=!mine;
            factionPicker.ItemSelected+=n=>
            {
                var id=LanProtocol.Factions[n];
                if (host) UpdateRoom(_room.Changed(_room.Map,id,_room.GuestFaction));
                else _link.Send(new("choice",id,_room.Revision));
            };
            Ui.Text(card,i==1 && !_joined?"OPEN SEAT":ready?"READY":"NOT READY",531,56,235,40,24,ready?Green:Muted,true,HorizontalAlignment.Center);
        }
        var info=Ui.Panel(_page,738,539,796,193,CommandTheme.Panel);
        if (host && !_joined)
        {
            Ui.Text(info,"PRIVATE INVITATION    /    SHARE WITH YOUR GUEST",24,17,740,35,20,Gold,true);
            _invite=Entry(info,"HostInvite",24,64,563);
            _invite.Editable=false;
            _invite.ClearButtonEnabled=false;
            _invite.AddThemeFontSizeOverride("font_size",17);
            _copy=Ui.Button(info,"COPY",601,64,170,58,()=>
            {
                DisplayServer.ClipboardSet(_invite.Text);
                _status.Text="Invitation copied.";
            });
            Ui.Text(info,"Valid for one guest. Leave the lobby to close the invitation.",24,138,755,30,18,Muted);
            UpdateInvite();
        }
        else
        {
            Ui.Text(info,"MATCH RULES",24,17,700,34,21,Gold,true);
            Ui.Text(info,"Destroy all enemy structures and builders to win. The match continues while either player opens the menu.",24,60,742,73,20,Text,wrap:true);
            Ui.Text(info,"Changing the map or either faction makes both players unready.",24,142,745,28,18,Muted);
        }
        bool selfReady=host?_room.HostReady:_room.GuestReady;
        var toggle=Ui.Button(_page,selfReady?"CANCEL READY":"READY",host?1020:1284,773,250,58,()=>
        {
            if (host) UpdateRoom(_room with { HostReady=!selfReady });
            else _link.Send(new("ready",selfReady?"no":"yes",_room.Revision));
        },!selfReady,21);
        toggle.Name="Ready";
        toggle.Disabled=!_joined;
        if (host)
        {
            var start=Ui.Button(_page,"DEPLOY   ›",1284,773,250,58,()=>
            {
                if (!_room.HostReady || !_room.GuestReady) return;
                _link.Send(new("start",Number:_room.Revision));
                Deploy();
            },true,22);
            start.Disabled=!_joined || !_room.HostReady || !_room.GuestReady;
            start.Name="Start";
        }
        _status.Text=!_joined?"Waiting for a guest…":_room.HostReady && _room.GuestReady?"Both commanders ready.":"Connected   /   Waiting for readiness";
    }

    private void UpdateInvite()
    {
        _invite.Text=_link!.Invite ?? "Preparing invitation…";
        _copy.Disabled=_link.Invite==null;
    }

    private void UpdateRoom(Room room)
    {
        _room=room;
        if (_link!.Host && _joined) _link.Send(new("room",Room:room));
        ShowRoom();
    }

    public override void _Process(double delta)
    {
        if (_link==null || _leaving) return;
        if (_link.Error is { } error)
        {
            GD.Print("[LAN] ",error);
            _soak=false;
            Entrance(error);
            return;
        }
        if (!_joined && _shownPhase!=_link.Phase) _status.Text=_shownPhase=_link.Phase;
        if (_link.Host && !_joined)
        {
            if (!_link.Connected) { if (_copy.Disabled && _link.Invite!=null) UpdateInvite(); return; }
            _joined=true;
            UpdateRoom(_soak ? _room with { HostReady=true } : _room);
        }
        if (!_link.Read(out var data) || data==null) return;
        if (_link.Host)
        {
            if (data.Number!=_room.Revision) { _link.Send(new("room",Room:_room)); return; }
            if (data.Kind=="choice" && LanProtocol.Factions.Contains(data.Value))
                UpdateRoom(_room.Changed(_room.Map,_room.HostFaction,data.Value!));
            else if (data.Kind=="ready") UpdateRoom(_room with { GuestReady=data.Value=="yes" });
            else Entrance("Unexpected lobby request.");
            if (_soak && _room.HostReady && _room.GuestReady)
            {
                _link.Send(new("start",Number:_room.Revision));
                Deploy();
            }
        }
        else if (data.Kind=="room" && data.Room is {} room && _maps.Any(m=>m.Id==room.Map)
            && LanProtocol.Factions.Contains(room.HostFaction) && LanProtocol.Factions.Contains(room.GuestFaction))
        {
            if (!_joined) GD.Print("[LAN] Guest connected");
            _joined=true;
            Invitation="";
            UpdateRoom(room);
            if (_soak && !room.GuestReady) _link.Send(new("ready","yes",room.Revision));
        }
        else if (data.Kind=="start" && _joined && _room.HostReady && _room.GuestReady && data.Number==_room.Revision) Deploy();
        else Entrance("The lobby changed. Please join again.");
    }

    private void Deploy()
    {
        GD.Print("[LAN] Deploy ",_room.Map," / ",_room.HostFaction," vs ",_room.GuestFaction);
        var settings=MatchSettings.Default();
        settings.MapId=_room.Map;
        settings.Players[0].Name="Host";
        settings.Players[0].Faction=_room.HostFaction;
        settings.Players[1].Name="Guest";
        settings.Players[1].Faction=_room.GuestFaction;
        settings.Players[1].IsAi=false;
        if (_soak && _room.Map=="broken_crossing")
        {
            settings.Soak=new LanSoak();
            GameSettings.Master=0;
            GameSettings.EdgeScroll=false;
            if (GameSettings.Tablet) GameSettings.SetTabletPreset(1);
            GameSettings.ApplyAll(GetWindow(),false);
        }
        settings.Link=_link;
        _link=null;
        _leaving=true;
        App.StartMatch(settings);
    }

    private void Back()
    {
        if (_link!=null) Entrance();
        else { _leaving=true; App.ShowMenu(); }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("cancel")) { GetViewport().SetInputAsHandled(); Back(); }
    }

    public override void _ExitTree() => _link?.Dispose();
}
