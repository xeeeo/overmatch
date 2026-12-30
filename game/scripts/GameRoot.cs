using Godot;
using Overmatch.Sim;
using Overmatch.Sim.Data;

namespace Overmatch.Game;

/// <summary>Owns the sim World, ticks it at a fixed rate, and keeps one view per entity and supply pile.</summary>
public partial class GameRoot : Node3D
{
    private bool CrossingMap => Settings.MapId == "broken_crossing";
    private bool _low;
    private ContactShadows? _contacts;
    private VehicleTrails _trails=null!;
    public World World { get; private set; } = null!;
    public RtsCamera Camera { get; private set; } = null!;
    public SelectionController Selection { get; private set; } = null!;
    public PlacementController Placement { get; private set; } = null!;
    public Hud Hud { get; private set; } = null!;
    public Dictionary<int, EntityView> Views { get; } = new();
    public int LocalPlayer => Settings.Link is { Host:false } ? 1 : 0;
    public Color LocalColour { get; private set; } = new(0.3f, 0.5f, 0.9f);
    /// <summary>Sim ticks per real-time tick; 1 is normal speed.</summary>
    public int Speed { get; set; } = 1;
    public bool Paused { get; set; }
    public MatchSettings Settings { get; set; } = MatchSettings.Default();
    public App App { get; set; } = null!;
    public string? SmokePath { get; set; }
    public ResultOverlay Result { get; private set; } = null!;
    public UnitOverlay Overlay { get; private set; } = null!;
    public AudioManager Audio { get; private set; } = null!;
    public Minimap Minimap { get; private set; } = null!;
    /// <summary>Where the last "under attack" alert happened (Space jumps there).</summary>
    public Vec2? LastAlert { get; private set; }
    private bool _resultShown;
    private float _attackAlertCooldown;

    private Node3D _entitiesRoot = null!;
    private Node3D _pilesRoot = null!;
    private readonly List<SupplyPileView> _pileViews = new();
    private Vfx _vfx = null!;
    private MeshInstance3D _marker = null!;
    private StandardMaterial3D _markerMat = null!;
    private float _markerTtl;
    private float _accumulator;
    private string? _smokePath;
    private int _smokeStage;

    public override void _Ready()
    {
        _smokePath = SmokePath;
        _guardFullscreen=OperatingSystem.IsMacOS() && DisplayServer.GetName()!="headless" && SmokePath==null;
#if TOOLS
        // A capture may require a FramePostDraw even if another app has focus.
        _guardFullscreen &= App.Run==null && !OS.GetCmdlineArgs().Contains("--fixed-fps") &&
            !OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--convoy-shots="));
#endif
        var rules = DataLoader.LoadRules();
        var map = rules.Map(Settings.MapId);
        int seed = 0;
#if TOOLS
        seed = App.Run?.Seed ?? 0;
#endif
        World = new World(rules, map, Settings.Players.Select(p => p.Faction), seed);
        for (var i = 0; i < Settings.Players.Count; i++)
        {
            var slot = Settings.Players[i];
            var player = World.Player(i);
            player.Name = slot.Name;
            player.Cash = Settings.StartingCash;
            if (slot.IsAi) World.AddAi(i, rules.Ai(slot.Faction, slot.Difficulty));
        }
        LocalColour = Settings.Players[LocalPlayer].Colour;

        if (Settings.Link is { Host:true }) SetUpStartPositions(map);
        if (Settings.Link is { } connection)
        {
            if (connection.Host) _authority=World;
            World=World.CreateReplica(rules,map,Settings.Players.Select(p=>p.Faction));
            for (int i=0;i<Settings.Players.Count;i++) World.Player(i).Name=Settings.Players[i].Name;
        }

        var mapView = new MapView { Name = "Map" };
        AddChild(mapView);
        _low = Settings.TrialLow ?? (GameSettings.Tablet ? GameSettings.TabletPreset == 0 : GameSettings.Msaa == 0);
        mapView.Build(World, LocalPlayer,_low);
        BattlefieldLight.Build(this,Settings.MapId,_low);

        var spawn = map.Spawns.Count > LocalPlayer ? new Vec2(map.Spawns[LocalPlayer].X, map.Spawns[LocalPlayer].Y) : new Vec2(map.Width / 2f, map.Height / 2f);
        Camera = new RtsCamera
        {
            Position = MapView.ToWorld(spawn),
            MinBounds = new Vector2(0, -map.Height),
            MaxBounds = new Vector2(map.Width, 0),
        };
        AddChild(Camera);

        _entitiesRoot = new Node3D { Name = "Entities" };
        AddChild(_entitiesRoot);
        if (RenderingServer.GetCurrentRenderingMethod() == "mobile")
            _contacts = new ContactShadows(this);
        _trails=new VehicleTrails(this,_low);
        _pilesRoot = new Node3D { Name = "Piles" };
        AddChild(_pilesRoot);
        foreach (var pile in World.Piles)
        {
            var v = SupplyPileView.Create(pile);
            _pilesRoot.AddChild(v);
            _pileViews.Add(v);
        }
        _vfx = new Vfx { Viewer = LocalPlayer, Name = "Vfx", Camera = Camera, Low = _low, Balanced = GameSettings.Balanced };
        AddChild(_vfx);
        Audio = new AudioManager { Name = "Audio", Root = this };
        AddChild(Audio);
        Placement = new PlacementController { Name = "Placement", Root = this };
        AddChild(Placement);

        BuildMarker();
        if (!IsLan) SetUpStartPositions(map);
        BuildUi();
        if (Settings.Link is {} link)
        {
#if TOOLS
            if (link.Host && OS.GetCmdlineUserArgs().Contains("--lan-targets"))
                Powers.BuyStartingPower(TestAuthority, new BuyPowerCommand(1, "directorate_artillery_barrage"));
#endif
            PrepareLanGraphics();
        }
#if TOOLS
        if (GameSettings.Tablet && OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--touch-test=")) is { } test)
            TabletTest.Run(this, test["--touch-test=".Length..]);
        try { App.Run?.Start(this); }
        catch (Exception e) { App.Run?.Fail(e); }
#endif
    }

    /// <summary>Generals-style start: every player gets a Command Post and one Dozer at their spawn.</summary>
    private void SetUpStartPositions(MapDef map)
    {
        for (var p = 0; p < World.PlayerCount; p++)
        {
            var spawn = map.Spawns[p % map.Spawns.Count];
            var s = new Vec2(spawn.X, spawn.Y);
            var faction = World.Player(p).Faction;
            var hqId = faction.Hq != "" ? faction.Hq : "coalition_command_post";
            var hqDef = World.Rules.Building(hqId);
            var hq = World.PlaceBuilding(hqId, p, (int)s.X - hqDef.Width / 2, (int)s.Y - hqDef.Height / 2);
            var toCentre = (new Vec2(map.Width / 2f, map.Height / 2f) - s).Normalized;
            hq.Rally = s + toCentre * 7f;
            var builder = faction.Builder != "" ? faction.Builder : "coalition_dozer";
            World.Spawn(builder, p, s + toCentre * 5f, toCentre.Angle);
        }
    }

    private void SmokeStep()
    {
        if (_smokePath is null) return;
        var w = World;
        if (Settings.Players.Any(p => p.IsAi))
        {
            // Skirmish smoke: watch the AI for six minutes of game time, then photograph its base.
            var minutes = w.Time / 60f;
            // Exercise the interface as a player would, so HUD exceptions surface here and not in a play test.
            if (_uiStage == 0 && minutes >= 0.5f)
            {
                _uiStage = 1;
                var hq = w.Entities.FirstOrDefault(e => e.Owner == LocalPlayer && e.IsBuilding);
                if (hq is not null) Selection.SelectOnly(hq.Id);
            }
            else if (_uiStage == 1 && minutes >= 1f)
            {
                _uiStage = 2;
                var builder = w.Entities.FirstOrDefault(e => e.Owner == LocalPlayer && e.IsBuilder);
                if (builder is not null) Selection.SelectOnly(builder.Id);
                var size = GetViewport().GetVisibleRect().Size;
                for (var x = 0.1f; x < 1f; x += 0.2f)
                    for (var y = 0.1f; y < 0.8f; y += 0.2f)
                        Selection.HoverHint(new Vector2(size.X * x, size.Y * y));
                foreach (var d in w.Rules.Units.Values.Cast<Overmatch.Sim.Data.ObjectDef>().Concat(w.Rules.Buildings.Values)) Hud.Describe(d);
// Picking must survive interface scaling: the point a unit projects to has to pick that unit, and the ground under it.
                if (builder is not null)
                {
                    var at = Camera.Camera.UnprojectPosition(MapView.ToWorld(builder.Pos, 0.5f));
                    var picked = Picking.PickAt(this, at, e => true);
                    var ground = Camera.GroundPoint(at);
                    var off = ground is { } gp ? (MapView.ToSim(gp) - builder.Pos).Length : 999f;
                    if (picked?.Id != builder.Id || off > 2.5f) GD.PushError($"[Smoke] picking is off under UI scale {UiScaler.Factor:0.00}: picked {picked?.Def.Id}, ground error {off:0.0}");
                    else GD.Print($"[Smoke] picking ok at UI scale {UiScaler.Factor:0.00}, ground error {off:0.00}");
                }
                // Control groups and their number tags.
                var army = w.Entities.Where(e => e.Owner == LocalPlayer && !e.IsBuilding).Select(e => e.Id).ToArray();
                Selection.DebugSetGroup(1, army);
                GD.Print("[Smoke] UI paths exercised");
            }
            else if (_uiStage == 2 && minutes >= 1.2f)
            {
                _uiStage = 3;
                GetViewport().GetTexture().GetImage().SavePng(_smokePath!.Replace(".png", "_ui.png"));
                // Now a production building with a live queue.
                var hq = w.Entities.FirstOrDefault(e => e.Owner == LocalPlayer && e.Building is { Hq: true });
                if (hq is not null)
                {
                    Selection.SelectOnly(hq.Id);
                    var unit = hq.Building!.Produces.FirstOrDefault();
                    if (unit is not null) for (var q = 0; q < 3; q++) w.Submit(new ProduceCommand(LocalPlayer, hq.Id, unit));
                }
            }
            else if (_uiStage == 3 && minutes >= 1.35f)
            {
                _uiStage = 4;
                GetViewport().GetTexture().GetImage().SavePng(_smokePath!.Replace(".png", "_queue.png"));
                Result.TogglePause();
            }
            else if (_uiStage == 4)
            {
                _uiStage = 5;
                _pauseShotFrames = 8;
            }
            if (_pauseShotFrames > 0 && --_pauseShotFrames == 0)
            {
                GetViewport().GetTexture().GetImage().SavePng(_smokePath!.Replace(".png", "_pause.png"));
                Result.TogglePause();
            }
            // An income building, photographed just after it pays so the countdown and the cash popup are both checked.
            if (_uiStage == 22 && !Paused)
            {
                _uiStage = 6;
                var me = w.Player(LocalPlayer);
                var def = w.Rules.Buildings.Values.FirstOrDefault(b => b.Faction == me.Faction.Id && b.Trickle is not null);
                var spawn = w.MapDef.Spawns[LocalPlayer];
                if (def is not null)
                    for (var r = 8; r < 20 && _incomeId == 0; r++)
                        for (var a = 0; a < 16 && _incomeId == 0; a++)
                        {
                            var cx = (int)(spawn.X + r * Mathf.Cos(a * Mathf.Tau / 16f));
                            var cy = (int)(spawn.Y + r * Mathf.Sin(a * Mathf.Tau / 16f));
                            if (w.CanPlace(def, cx, cy, out _)) _incomeId = w.PlaceBuilding(def.Id, LocalPlayer, cx, cy).Id;
                        }
            }
            else if (_uiStage == 6 && _incomeId != 0 && w.Get(_incomeId) is { } bank && Views.ContainsKey(_incomeId))
            {
                _uiStage = 7;
                Selection.SelectOnly(_incomeId);
                Camera.Position = MapView.ToWorld(bank.Pos);
            }
            else if (_uiStage == 7 && w.Events.OfType<IncomeEvent>().Any(i => i.BuildingId == _incomeId)) { _uiStage = 8; _incomeShotFrames = 14; }
            if (_incomeShotFrames > 0 && --_incomeShotFrames == 0)
            {
                GetViewport().GetTexture().GetImage().SavePng(_smokePath!.Replace(".png", "_income.png"));
            }
            // A damaged aircraft ordered home, photographed while the airfield repairs it.
            if (_uiStage == 5 && _pauseShotFrames == 0 && !Paused)
            {
                _uiStage = 20;
                var me = w.Player(LocalPlayer);
                var field = w.Rules.Buildings.Values.FirstOrDefault(b => b.Faction == me.Faction.Id && b.Pads > 0);
                var craft = w.Rules.Units.Values.FirstOrDefault(u => u.Faction == me.Faction.Id && u.IsAir && u.Weapons.Count > 0 && !u.Tags.Contains("drone"));
                var spawn = w.MapDef.Spawns[LocalPlayer];
                if (field is not null && craft is not null)
                    for (var r = 10; r < 24 && _repairId == 0; r++)
                        for (var a = 0; a < 16 && _repairId == 0; a++)
                        {
                            var cx = (int)(spawn.X + r * Mathf.Cos(a * Mathf.Tau / 16f));
                            var cy = (int)(spawn.Y + r * Mathf.Sin(a * Mathf.Tau / 16f));
                            if (!w.CanPlace(field, cx, cy, out _)) continue;
                            var pad = w.PlaceBuilding(field.Id, LocalPlayer, cx, cy);
                            var plane = w.Spawn(craft.Id, LocalPlayer, pad.Pos + new Vec2(9, 3));
                            plane.Hp = plane.MaxHp * 0.3f;
                            _repairId = plane.Id;
                            w.Submit(new ReturnToBaseCommand(LocalPlayer, new[] { plane.Id }));
                        }
                if (_repairId == 0) _uiStage = 22;
            }
            else if (_uiStage == 20 && _repairId != 0 && w.Get(_repairId) is { BeingRepaired: true } fixing && Views.ContainsKey(_repairId))
            {
                _uiStage = 21;
                Selection.SelectOnly(_repairId);
                Camera.Position = MapView.ToWorld(fixing.Pos);
                _repairShotFrames = 10;
            }
            if (_repairShotFrames > 0 && --_repairShotFrames == 0)
            {
                GetViewport().GetTexture().GetImage().SavePng(_smokePath!.Replace(".png", "_repair.png"));
                _uiStage = 22;
            }
            if (w.Tick / 600 != _lastLogged)
            {
                _lastLogged = w.Tick / 600;
                GD.Print($"[Smoke] real={Time.GetTicksMsec() / 1000f:0.0}s t={minutes:0.0}min tick={w.Tick} fps={Engine.GetFramesPerSecond()} ai='{w.Ais[0].Status}' aiBuildings={w.Entities.Count(e => e.Owner == 1 && e.IsBuilding)} aiUnits={w.Entities.Count(e => e.Owner == 1 && !e.IsBuilding)} cash={w.Player(1).Cash} entities={w.Entities.Count}");
            }
            if (_smokeStage == 0 && minutes >= 6f)
            {
                var ai = w.Entities.FirstOrDefault(e => e.Owner == 1 && e.Building is { Hq: true });
                if (ai is not null) Camera.Position = MapView.ToWorld(ai.Pos + new Vec2(-4, -6));
                w.Vision.RevealAll(LocalPlayer); // photograph the AI base without fog
                _smokeStage = 101;
                _smokeTick = w.Tick;
            }
            else if (_smokeStage == 101 && w.Tick >= _smokeTick + 3)
            {
                GetViewport().GetTexture().GetImage().SavePng(_smokePath!);
                var ai = w.Ais[0];
                GD.Print($"[Smoke] saved {_smokePath} at {w.Time / 60f:0.0} min; AI cash {w.Player(1).Cash}; buildings {w.Entities.Count(e => e.Owner == 1 && e.IsBuilding)}; units {w.Entities.Count(e => e.Owner == 1 && !e.IsBuilding)}; status '{ai.Status}'; finished {w.Finished} winner {w.Winner}");
                GetTree().Quit();
                _smokeStage = 102;
            }
            return;
        }
        var dozers = w.Entities.Where(e => e.Owner == LocalPlayer && e.IsBuilder).ToList();
        var s0 = new Vec2(w.MapDef.Spawns[0].X, w.MapDef.Spawns[0].Y);
        int Building(string id) => w.Entities.FirstOrDefault(e => e.Owner == LocalPlayer && e.Building?.Id == id && e.Operational)?.Id ?? 0;

        switch (_smokeStage)
        {
            case 0 when w.Tick >= 5:
                w.Submit(new BuildCommand(LocalPlayer, dozers[0].Id, "coalition_power_plant", (int)s0.X + 6, (int)s0.Y + 2));
                w.Submit(new BuildCommand(LocalPlayer, dozers[1].Id, "coalition_supply_center", (int)s0.X + 4, (int)s0.Y + 7));
                _smokeStage = 1;
                GD.Print("[Smoke] ordered power plant + supply center");
                break;
            case 1 when Building("coalition_supply_center") != 0:
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_supply_center"), "coalition_tiltrotor"));
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_supply_center"), "coalition_tiltrotor"));
                var free = dozers.FirstOrDefault(d => d.BuildTargetId == 0) ?? dozers[0];
                w.Submit(new BuildCommand(LocalPlayer, free.Id, "coalition_barracks", (int)s0.X - 9, (int)s0.Y + 2));
                _smokeStage = 2;
                GD.Print("[Smoke] supply center up; queued tiltrotors, ordered barracks");
                break;
            case 2 when Building("coalition_barracks") != 0 && Building("coalition_power_plant") != 0:
                var d0 = dozers.FirstOrDefault(d => d.BuildTargetId == 0) ?? dozers[0];
                w.Submit(new BuildCommand(LocalPlayer, d0.Id, "coalition_motor_pool", (int)s0.X + 10, (int)s0.Y + 8));
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_barracks"), "coalition_rifleman"));
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_barracks"), "coalition_rifleman"));
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_barracks"), "coalition_rocket_trooper"));
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_power_plant"), "coalition_turbine_overdrive"));
                _smokeStage = 3;
                GD.Print("[Smoke] ordered motor pool, infantry, overdrive");
                break;
            case 3 when Building("coalition_motor_pool") != 0:
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_motor_pool"), "coalition_bulwark"));
                w.Submit(new ProduceCommand(LocalPlayer, Building("coalition_motor_pool"), "coalition_warden"));
                var d1 = dozers.FirstOrDefault(d => d.BuildTargetId == 0) ?? dozers[0];
                w.Submit(new BuildCommand(LocalPlayer, d1.Id, "coalition_sentry_battery", (int)s0.X - 2, (int)s0.Y - 10));
                _smokeStage = 4;
                _smokeTick = w.Tick;
                GD.Print("[Smoke] motor pool up; queued vehicles, ordered sentry");
                break;
            case 4 when w.Tick >= _smokeTick + 20 * 30:
                Camera.Position = MapView.ToWorld(s0 + new Vec2(2, 0));
                foreach (var e in w.Entities.Where(e => e.Owner == LocalPlayer && e.Building?.Id == "coalition_supply_center"))
                    Views[e.Id].Selected = true;
                Selection.SelectOnly(Building("coalition_supply_center"));
                _smokeStage = 5;
                _smokeTick = w.Tick;
                break;
            case 5 when w.Tick >= _smokeTick + 3:
                GetViewport().GetTexture().GetImage().SavePng(_smokePath!);
                GD.Print($"[Smoke] saved {_smokePath} at tick {w.Tick}; cash {w.Player(LocalPlayer).Cash}; buildings {w.Entities.Count(e => e.Owner == 0 && e.IsBuilding)}; units {w.Entities.Count(e => e.Owner == 0 && !e.IsBuilding)}");
                GetTree().Quit();
                _smokeStage = 6;
                break;
        }
    }

    private int _smokeTick;
    private int _lastLogged = -1;
    private int _uiStage;
    private int _pauseShotFrames;
    private int _incomeId;
    private int _incomeShotFrames;
    private int _repairId;
    private int _repairShotFrames;

    // During a macOS Space transition Metal can block in nextDrawable before
    // the fullscreen window reports occlusion. Let networking and simulation
    // advance, then resume drawing if still visible (e.g. a second display).
    private bool _guardFullscreen, _drawingSuppressed;
    private ulong _lostFocusAt;
    private void CheckPresentation()
    {
        var window=GetWindow();
        bool background=window.Mode==Window.ModeEnum.Fullscreen && !window.HasFocus();
        if (!background && _lostFocusAt==0) return;
        var now=Time.GetTicksMsec();
        if (!background) _lostFocusAt=0;
        else if (_lostFocusAt==0) _lostFocusAt=now;
        bool hide=background && (now-_lostFocusAt<600 || !DisplayServer.WindowCanDraw());
        if (hide==_drawingSuppressed || (hide && !RenderingServer.RenderLoopEnabled)) return;
        RenderingServer.RenderLoopEnabled=!hide;
        _drawingSuppressed=hide;
#if TOOLS
        GD.Print("[Draw] tick=",World.Tick," suspended=",hide);
#endif
    }

    public override void _Process(double delta)
    {
#if TOOLS
        // A hidden or throttled window can process several frames without drawing.
        // Leave the already-synchronised view and world on the requested tick.
        if (App.Run?.WaitingForDraw == true) return;
#endif
        if (_loadingScreen!=null && !FinishLanGraphics()) return;
        // Leave initial fullscreen negotiation and graphics preparation alone.
        if (_guardFullscreen && World.Tick>=World.TicksPerSecond) CheckPresentation();
        _metrics?.Begin(World.Tick);
        if (IsLan) NetworkFrame((float)delta);
        else AdvanceOffline(delta);
        _metrics?.NetworkDone();
        var alpha = Mathf.Clamp((IsLan ? _interpolation : _accumulator * Speed) / World.Dt, 0f, 1f);
        SmokeStep();
        _trails.Begin((World.Tick+alpha)*World.Dt);
        _contacts?.Begin(World.Entities.Count + World.RememberedBuildings.Count);

        foreach (var e in World.Entities)
        {
            var view = ViewOf(e);
            view.Sync(alpha);
            view.Visible = !e.IsInside && (World.CanSee(LocalPlayer,e) ||
                (e.IsBuilding && !e.Def.Stealth && World.Vision.Get(LocalPlayer,e.Pos)==Visibility.Explored));
            _trails.Add(view,World.Grid,CrossingMap);
            _contacts?.Add(view);
            view.SetLook(e.Def.Stealth || World.Player(LocalPlayer).StealthFor(e.Def) ? (e.Owner == LocalPlayer ? 0.55f : 1f) : 1f, e.Disabled);
        }
        foreach (var e in World.RememberedBuildings.Values)
        {
            var view=ViewOf(e);
            view.Visible=true;
            view.SetLook(1f,false);
            _contacts?.Add(view);
        }
        _contacts?.End();
        _metrics?.EntitiesDone();
        foreach (var pv in _pileViews) pv.Refresh();
        _vfx.SyncProjectiles(World, alpha);
        _vfx.SyncWorldObjects(World);

        if (_markerTtl > 0)
        {
            _markerTtl -= (float)delta;
            _marker.Visible = _markerTtl > 0;
            _marker.Scale = Vector3.One * (0.6f + _markerTtl);
        }
        if (_attackAlertCooldown > 0) _attackAlertCooldown -= (float)delta;
        _metrics?.End();
    }

    private void AdvanceOffline(double delta)
    {
        if (!Paused) _accumulator += (float)delta;
        var steps = 0;
        var maxSteps = 5 * Speed;
        while (!Paused && _accumulator >= World.Dt / Speed && steps < maxSteps)
        {
#if TOOLS
            try { App.Run?.Before(); }
            catch (Exception e) { App.Run?.Fail(e); return; }
#endif
            World.Step();
            Selection.DropLost();
            _accumulator -= World.Dt / Speed;
            steps++;
            HandleEvents();
#if TOOLS
            try { if (App.Run?.After() == true) break; }
            catch (Exception e) { App.Run?.Fail(e); return; }
#endif
        }
    }

    private void HandleEvents()
    {
        Overlay.UpdateTargets();
        _vfx.Consume(World, PlayerColour);
        Audio.Consume(World);
        foreach (var ev in World.Events)
        {
            switch (ev)
            {
                case WeaponFiredEvent f when Views.TryGetValue(f.SourceId,out var firing):
                    firing.Fire();
                    break;
                case DiedEvent d:
                    RemoveView(d.EntityId);
                    break;
                case SoldEvent s:
                    RemoveView(s.BuildingId);
                    break;
                case IncomeEvent inc when inc.Owner == LocalPlayer:
                    Overlay.Popup(inc.Pos, $"+${inc.Amount}", 3.5f);
                    break;
                case SupplyDeliveredEvent sd when sd.Owner == LocalPlayer && World.Get(sd.HarvesterId) is { } hv:
                    Overlay.Popup(hv.Pos, $"+${sd.Amount}", 2.2f);
                    break;
                case OrderRejectedEvent r when r.Player == LocalPlayer:
                    Hud.Say(r.Reason switch
                    {
                        "insufficient funds" => "Insufficient funds",
                        "occupied" => "Cannot build there",
                        "terrain" => "Cannot build on that terrain",
                        "no_airfield" => "No airfield to return to",
                        _ => r.Reason,
                    });
                    break;
                case ConstructionCompletedEvent c when c.Owner == LocalPlayer && World.Tick > 1:
                    Hud.Say($"{World.Get(c.BuildingId)?.Def.Name} complete");
                    break;
                case UpgradeCompletedEvent u when u.Owner == LocalPlayer:
                    Hud.Say($"{World.Rules.Upgrade(u.UpgradeId).Name} researched");
                    break;
                case DamagedEvent dmg when _attackAlertCooldown <= 0 && dmg.AttackerId != 0 && World.Get(dmg.EntityId) is { } hurt && hurt.Owner == LocalPlayer:
                    // Only alert for things happening off screen.
                    var onScreen = !Camera.Camera.IsPositionBehind(MapView.ToWorld(hurt.Pos)) && GetViewport().GetVisibleRect().HasPoint(Camera.Camera.UnprojectPosition(MapView.ToWorld(hurt.Pos)));
                    LastAlert = hurt.Pos;
                    Minimap.Ping(hurt.Pos);
                    if (!onScreen)
                    {
                        Hud.Say(hurt.IsBuilding ? "Base under attack  (Space to look)" : "Units under attack  (Space to look)");
                        Audio.PlayUi("alert");
                        Audio.Announce(hurt.IsBuilding ? "base_under_attack" : "unit_under_attack", 15000);
                    }
                    _attackAlertCooldown = 8f;
                    break;
                case PlayerEliminatedEvent pe when pe.Player != LocalPlayer:
                    Hud.Say($"{World.Player(pe.Player).Name} eliminated");
                    break;
                case MatchEndedEvent m when !_resultShown:
                    _resultShown = true;
                    var won = m.Winner == LocalPlayer;
                    var detail = m.Winner >= 0 ? $"{World.Player(m.Winner).Name} wins at {UiReview.Ui.Clock(World.Time)}" : "Draw";
                    Result.ShowResult(won, detail);
                    break;
            }
        }
    }

    private EntityView ViewOf(Entity e)
    {
        if (Views.TryGetValue(e.Id,out var view)) return view;
        view=EntityView.Create(e,PlayerColour(e.Owner),CrossingMap);
        view.SetTeamColour(PlayerColour(e.Owner));
        view.Selected = Selection.Selected.Contains(e.Id);
        _entitiesRoot.AddChild(view);
        Views[e.Id]=view;
        return view;
    }

    private void RemoveView(int id)
    {
        if (!Views.TryGetValue(id, out var view)) return;
        view.QueueFree();
        Views.Remove(id);
    }

    public Color PlayerColour(int owner) => owner >= 0 && owner < Settings.Players.Count ? Settings.Players[owner].Colour : new Color(0.5f, 0.5f, 0.5f);

    public void ShowMarker(Vector3 at, Color colour)
    {
        _marker.Position = new Vector3(at.X, 0.06f, at.Z);
        _markerMat.AlbedoColor = colour;
        _marker.Visible = true;
        _markerTtl = 0.6f;
    }

    private void BuildMarker()
    {
        _markerMat = new StandardMaterial3D { AlbedoColor = new Color(0.4f, 1f, 0.4f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _marker = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.5f, OuterRadius = 0.6f, Rings = 24, RingSegments = 6 },
            Visible = false,
            MaterialOverride = _markerMat,
        };
        AddChild(_marker);
    }

    private void BuildUi()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        Selection = new SelectionController { Player = LocalPlayer, Root = this };
        layer.AddChild(Selection);
        Overlay = new UnitOverlay { Root = this };
        layer.AddChild(Overlay);
        Hud = new Hud { Root = this, Layer = 2 };
        AddChild(Hud);
        Result = new ResultOverlay { Root = this };
        AddChild(Result);
        Minimap = new Minimap { Root = this };
        Hud.MinimapSlot.AddChild(Minimap);
        if (GameSettings.Tablet) AddChild(new TouchOrders { Root = this });
        if (_smokePath is null) Audio.Announce("welcome", 1000);
    }
}
