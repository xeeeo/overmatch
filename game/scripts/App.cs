using Godot;

namespace Overmatch.Game;

/// <summary>Scene root: shows the menu, starts and ends matches.</summary>
public partial class App : Node
{
    private MainMenu? _menu;
    private GameRoot? _game;
    private LanLobby? _lobby;
    private string? _smokePath;
    private int _speed = 1;
    private string? _autoDifficulty;
    private string _faction = "coalition";
    private string _enemy = "coalition";
    private string _mapId = "plain";
    private string? _menuShot;
    private int _ais = 1;
    private int _frames;

#if TOOLS
    internal Driver? Run;
    internal Review? Review;
    public override void _Input(InputEvent e)
    {
        if (Run == null) return;
        if (e is InputEventKey { Keycode:Key.F8, Pressed:true, Echo:false })
        {
            Run.TakeControl();
            Run = null;
            _speed = 1;
        }
        GetViewport().SetInputAsHandled();
    }
#endif
    public override void _Ready()
    {
#if TOOLS
        var args = OS.GetCmdlineUserArgs();
        if (args.Any(a=>a.StartsWith("--obc-")))
        {
            try
            {
                var speed = args.SingleOrDefault(a=>a.StartsWith("--speed="));
                if (speed != null) _speed = int.Parse(speed[8..]);
                Run = Driver.Open(args,_speed);
                Review = Run.Review;
                var settings = Run.Setup();
                GetWindow().SizeChanged += () => UiScaler.Apply(GetWindow());
                Hotkeys.Install();
                GameSettings.ApplyAll(GetWindow(), window:false);
                StartMatch(settings);
            }
            catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
            return;
        }
#endif
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--smoke=")) _smokePath = arg["--smoke=".Length..];
            else if (arg.StartsWith("--speed=")) _speed = int.Parse(arg["--speed=".Length..]);
            else if (arg.StartsWith("--ai=")) _autoDifficulty = arg["--ai=".Length..];
            else if (arg.StartsWith("--faction=")) _faction = arg["--faction=".Length..];
            else if (arg.StartsWith("--enemy=")) _enemy = arg["--enemy=".Length..];
            else if (arg.StartsWith("--map=")) _mapId = arg["--map=".Length..];
            else if (arg.StartsWith("--menu-shot=")) _menuShot = arg["--menu-shot=".Length..];
            else if (arg.StartsWith("--ais=")) _ais = int.Parse(arg["--ais=".Length..]);
        }
        var scripted = _smokePath is not null || _menuShot is not null;
        GameSettings.ConfigureTablet();
        if (!GameSettings.Tablet || OS.HasFeature("ios")) GameSettings.Load();
        if (scripted) { GameSettings.UiScale = 0f; GameSettings.Music = GameSettings.Master = 0f; }
        Hotkeys.Install();
        var win = GetWindow();
        if (!GameSettings.Tablet) win.MinSize = new Vector2I(1024, 640);
        win.SizeChanged += () => UiScaler.Apply(win);
        bool keepWindow=scripted || OS.GetCmdlineArgs().Contains("--resolution");
#if TOOLS
        // Some Godot launchers consume --resolution before the app reads its arguments.
        keepWindow |= args.Contains("--motion-study") && args.Contains("--keep-window");
        keepWindow |= LanSoak.Requested && OS.GetEnvironment("OVERMATCH_BENCH_WINDOW")=="1";
#endif
        GameSettings.ApplyAll(win, window: !keepWindow);
#if TOOLS
        if (args.Contains("--motion-study"))
        {
            GameSettings.Master=0;
            GameSettings.ApplyAudio();
            var s=MatchSettings.Default();
            s.MapId="broken_crossing";
            s.Players[1].IsAi=false;
            s.Players[1].Faction="directorate";
            StartMatch(s);
            MotionStudy.Run(this,_game!);
            return;
        }
#endif
        var trial = OS.GetEnvironment("OVERMATCH_GRAPHICS_TRIAL");
        if (trial is "matrix" or "stress" or "legacy" or "native" or "smooth" or "rich" or "full")
        {
            GraphicsTrial(trial);
            return;
        }
        if (_smokePath is not null || _autoDifficulty is not null)
        {
            var s = MatchSettings.Default(_ais, _autoDifficulty ?? "medium");
            s.Players[0].Faction = _faction;
            string[] rotation = { _enemy, "directorate", "network", "coalition" };
            for (var i = 1; i < s.Players.Count; i++) s.Players[i].Faction = i == 1 ? _enemy : rotation[i % rotation.Length];
            s.MapId = _mapId;
            StartMatch(s);
        }
        else
        {
            // A wired development launch can prefill an invitation. Only the explicit soak driver auto-joins.
            var invitation = GameSettings.Tablet ? OS.GetEnvironment("OVERMATCH_LAN_INVITE") : "";
            if (invitation.Length is >0 and <=100) OpenLanRoom(invitation);
            else ShowMenu();
#if TOOLS
            if (args.FirstOrDefault(a=>a.StartsWith("--lan-test=")) is {} test)
                LanTest.Run(this,test["--lan-test=".Length..],args.Contains("--guest"));
#endif
        }
    }

    /// <summary>`--menu-shot=/path.png` photographs the title screen and the skirmish setup, then quits.</summary>
    public override void _Process(double delta)
    {
#if TOOLS
        Review?.Process(this);
#endif
        if (_menuShot is null) return;
        _frames++;
        if (_frames == 40) GetViewport().GetTexture().GetImage().SavePng(_menuShot.Replace(".png", "_title.png"));
        if (_frames == 41) { _menu?.QueueFree(); _menu = new MainMenu { App = this, StartOnSetup = true, InitialMap = _mapId }; AddChild(_menu); }
        if (_frames == 80) _menu?.OpenSettings();
        if (_frames == 110) GetViewport().GetTexture().GetImage().SavePng(_menuShot.Replace(".png", "_settings.png"));
        if (_frames == 79) GetViewport().GetTexture().GetImage().SavePng(_menuShot);
        if (_frames == 111) { GD.Print("[Menu] screenshots saved"); GetTree().Quit(); }
    }

    public void OpenLan() => OpenLanRoom("");

    private void OpenLanRoom(string invitation)
    {
        _menu?.QueueFree();
        _menu = null;
        _lobby = new LanLobby { App=this, Name="LanLobby", Invitation=invitation };
        AddChild(_lobby);
    }

    public void ShowMenu()
    {
        _lobby?.QueueFree();
        _lobby = null;
        _game?.QueueFree();
        _game = null;
        UiScaler.InGame = false;
        UiScaler.Apply(GetWindow());
        _menu = new MainMenu { App = this };
        AddChild(_menu);
    }

    public void StartMatch(MatchSettings settings)
    {
        _menu?.QueueFree();
        _menu = null;
        _lobby?.QueueFree();
        _lobby = null;
        UiScaler.InGame = true;
        UiScaler.Apply(GetWindow());
        _game = new GameRoot { Settings = settings, App = this, Speed = _speed, SmokePath = _smokePath };
        AddChild(_game);
    }
}
