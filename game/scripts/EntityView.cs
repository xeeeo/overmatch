using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

/// <summary>Presentation of one sim entity. Interpolates between the last two sim ticks.</summary>
public partial class EntityView : Node3D
{
    public Entity Entity { get; private set; } = null!;

    private Node3D _model = null!;
    private MeshInstance3D _ring = null!;
    private Node3D? _turret, _recoil, _tracks;
    private float _kick, _travel, _velocity, _pitch;
    private Vector3 _rest;
    private bool _depot, _damaged, _volumeDamage;
    public void Fire() => _kick = 1f;

    private void AnimateHull(Vector3 position)
    {
        if (_recoil == null || _tracks == null || !IsInsideTree()) return;
        var dt = Mathf.Clamp((float)GetProcessDeltaTime(),.001f,.1f);
        var distance = (position-Position).Dot(Basis.X);
        var speed = Mathf.Clamp(distance/dt,-6,6);
        _travel += distance;
        // Pitch is damped separately from the authoritative pivot and selection ring.
        _pitch = Mathf.Lerp(_pitch, (_velocity-speed)*.013f+_kick*.046f,1-Mathf.Exp(-12*dt));
        _velocity = Mathf.Lerp(_velocity,speed,1-Mathf.Exp(-6*dt));
        _model.Rotation = Vector3.Back*_pitch;
        _tracks.Position = Vector3.Right*(Mathf.PosMod(_travel,.23f)-.115f);
        _recoil.Position = _rest - Vector3.Right*(.245f*_kick);
        _kick *= Mathf.Exp(-7*dt);
    }

    private void SyncDepot()
    {
        bool damaged = Entity.HpFraction<.5f && !Entity.UnderConstruction;
        if (!_depot || damaged==_damaged) return;
        var name = damaged ? "crossing/depot_hit" : "crossing/depot";
        if (!ResourceLoader.Exists($"res://assets/models/{name}.glb")) return;
        _damaged = damaged;
        _model.QueueFree();
        _model = LoadModel(name,_teamColour??Colors.White);
        AddChild(_model);
    }
    private readonly List<Node3D> _rotors = new();
    private bool _selected;
    private float _rotorAngle;
    private bool _wasUnderConstruction;
    private StandardMaterial3D? _buildTint;

    internal static string CrossingModel(string id, int siteX = -1)
    {
        var name = id switch {
            "coalition/bulwark"=>"bulwark", "directorate/supply_depot"=>"depot",
            "neutral/civilian_house" when siteX==79 => "mill",
            "neutral/civilian_house" when siteX is 40 or 55 or 85 => "lodge",
            "neutral/civilian_block" when siteX is 50 or 74 => "inn",
            "neutral/civilian_house"=>"house","neutral/civilian_block"=>"block",_=>null
        };
        return name!=null && ResourceLoader.Exists($"res://assets/models/crossing/{name}.glb") ? $"crossing/{name}" : id;
    }

    public static EntityView Create(Entity entity, Color team, bool crossing=false)
    {
        var view = new EntityView { Entity = entity, Name = $"E{entity.Id}_{entity.Def.Id}" };
        string id = entity.Def.Model;
        if (crossing) id=CrossingModel(id,entity.CellX);
        else if (id.StartsWith("neutral/civilian_"))
        {
            // Stable by site, including a rebuilt or recaptured garrison.
            int variant=(entity.CellX*13+entity.CellY*7)%5;
            id=id switch {
                "neutral/civilian_house" => variant switch { 0=>"crossing/mill", 1 or 2=>"crossing/lodge", _=>"crossing/house" },
                "neutral/civilian_block" => variant<2 ? "crossing/inn" : "crossing/block",
                _ => id
            };
        }
        var model=LoadModel(id,team);
        view._model = model;
        view._teamColour = team;
        view._volumeDamage = crossing;
        view._depot = crossing && entity.Def.Id=="directorate_supply_depot";
        if (entity.Def.Id=="coalition_bulwark" && model.SceneFilePath.Contains("/crossing/"))
        {
            // Fit the dressed hull (2.3 × 1.96 before scaling) to the 2.2-cell
            // contact diameter. Keep the aiming pivot and selection ring at full scale.
            model.Scale = new Vector3(.81f,.91f,.81f);
            view._recoil = FindNamed(model,"Recoil");
            view._tracks = FindNamed(model,"Tracks");
            view._rest = view._recoil?.Position ?? Vector3.Zero;
        }
        view.AddChild(model);
        view._turret = FindNamed(model, "Turret");
        CollectRotors(model, view._rotors);

        var ringR = entity.Radius * (entity.IsBuilding ? 1.1f : 1.5f);
        view._ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = ringR, OuterRadius = ringR + 0.08f, Rings = 32, RingSegments = 6 },
            Position = new Vector3(0, 0.05f, 0),
            Visible = false,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.4f, 1f, 0.4f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
        };
        view.AddChild(view._ring);
        if (entity.UnderConstruction) view.BeginConstructionLook();
        view.Sync(1f);
        return view;
    }

    /// <summary>Loads res://assets/models/{id}.glb if it exists, recolouring any material named "TeamColour"; otherwise a primitive placeholder.</summary>
    public static Node3D LoadModel(string modelId, Color team)
    {
        if (modelId=="coalition/bulwark") modelId = CrossingModel(modelId);
        var path = $"res://assets/models/{modelId}.glb";
        if (!ResourceLoader.Exists(path)) return PlaceholderModels.Build(modelId, team);
        var scene = ResourceLoader.Load<PackedScene>(path);
        if (scene is null) return PlaceholderModels.Build(modelId, team);
        var node = scene.Instantiate<Node3D>();
        ApplyTeamColour(node, team);
        Weather(node);
        return node;
    }

    // Share finishes between instances. Team paint and lamps use the authored material.
    private static readonly Dictionary<(string,Color,int),ShaderMaterial> Finishes = new();
    internal static ShaderMaterial Finish(string name, Color tint, int kind)
    {
        if (Finishes.TryGetValue((name,tint,kind),out var existing)) return existing;
        var mat=new ShaderMaterial { Shader=GD.Load<Shader>("res://assets/shaders/patina.gdshader") };
        mat.SetShaderParameter("base",tint);
        mat.SetShaderParameter("finish",kind);
        return Finishes[(name,tint,kind)]=mat;
    }

    internal static void Weather(Node node)
    {
        if (node is MeshInstance3D mi && mi.Mesh is {} mesh)
            for (int i=0;i<mesh.GetSurfaceCount();i++)
            {
                if (mi.GetActiveMaterial(i) is not BaseMaterial3D mat) continue;
                int kind=mat.ResourceName switch {
                    "BulwarkArmour" or "BulwarkEdge" or "Steel" or "Zinc"=>0,
                    "Limestone" or "OldBrick" or "Render"=>1, "Slate" or "Tile" or "Terracotta"=>2, "Soot"=>3,
                    "CoalitionArmour" or "DirectorateArmour" or "NetworkDustPaint"=>5,
                    "ArmourEdge" or "CoalitionEdge" or "NetworkSalvage" or "WeatheredSteel" or "IndustrialSteel"=>0,
                    "Optics" or "NetworkOptics" or "Glass"=>6,
                    "Mechanics" or "NetworkRecess" or "Recess" or "Track"=>7,
                    "Oxide" or "NetworkOxide" or "Timber"=>8,
                    "NetworkCanvas" or "ReinforcedConcrete" or "PaleStone"=>9, _=>-1 };
                if (kind>=0) mi.SetSurfaceOverrideMaterial(i,Finish(mat.ResourceName,mat.AlbedoColor,kind));
            }
        foreach(var child in node.GetChildren()) Weather(child);
    }

    private static void ApplyTeamColour(Node node, Color team)
    {
        if (node is MeshInstance3D mi && mi.Mesh is { } mesh)
        {
            for (var i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                var mat = mi.GetActiveMaterial(i);
                if (mat is BaseMaterial3D bm && bm.ResourceName == "TeamColour")
                {
                    var copy = (BaseMaterial3D)bm.Duplicate();
                    copy.AlbedoColor = team;
                    mi.SetSurfaceOverrideMaterial(i, copy);
                }
            }
        }
        foreach (var child in node.GetChildren()) ApplyTeamColour(child, team);
    }

    /// <summary>Replaces every material with a dark, burnt one. Used for wrecks.</summary>
    public static void ApplyWreckLook(Node node, bool crossing=false)
    {
        if (crossing) { ApplyOverride(node,Finish("Wreck",Colors.Black,3)); return; }
        var burnt = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.11f, 0.10f), Roughness = 1f };
        ApplyOverride(node, burnt);
    }

    private static void ApplyOverride(Node node, Material? mat)
    {
        if (node is MeshInstance3D mi && mi.Mesh is { } mesh)
            for (var i = 0; i < mesh.GetSurfaceCount(); i++) mi.SetSurfaceOverrideMaterial(i, mat);
        foreach (var child in node.GetChildren()) ApplyOverride(child, mat);
    }

    public static Node3D? FindNamed(Node node, string name)
    {
        if (node.Name == name && node is Node3D n3) return n3;
        foreach (var child in node.GetChildren())
        {
            var found = FindNamed(child, name);
            if (found is not null) return found;
        }
        return null;
    }

    private static void CollectRotors(Node node, List<Node3D> into)
    {
        if (node is Node3D n3 && node.Name.ToString().StartsWith("Rotor")) into.Add(n3);
        foreach (var child in node.GetChildren()) CollectRotors(child, into);
    }

    public bool Selected
    {
        get => _selected;
        set { _selected = value; _ring.Visible = value; }
    }

    private void BeginConstructionLook()
    {
        _wasUnderConstruction = true;
        _buildTint = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.7f, 0.85f, 1f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        ApplyOverride(_model, _buildTint);
    }

    private void EndConstructionLook()
    {
        _wasUnderConstruction = false;
        // Drop the tint but keep team-colour overrides: reload is simplest.
        var team = ((StandardMaterial3D?)null)?.AlbedoColor ?? Colors.White;
        ApplyOverride(_model, null);
        _model.Scale = Vector3.One;
        // Re-apply team colour lost by the override reset.
        if (_teamColour is { } tc) ApplyTeamColour(_model, tc);
        Weather(_model);
    }

    private Color? _teamColour;
    public void SetTeamColour(Color c) => _teamColour = c;

    private CpuParticles3D? _smoke;
    private CpuParticles3D? _fire;

    private CpuParticles3D MakeEmitter(Color colour, float size, float speed, float life, int amount)
    {
        var p = new CpuParticles3D
        {
            Amount = amount, Lifetime = life, Position = new Vector3(0, Entity.IsBuilding ? 1.2f : 0.9f, 0),
            Direction = Vector3.Up, Spread = 18f, InitialVelocityMin = speed * 0.6f, InitialVelocityMax = speed,
            Gravity = new Vector3(0.6f, 0.4f, 0), ScaleAmountMin = size * 0.6f, ScaleAmountMax = size,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = MathF.Max(0.3f, Entity.Radius * 0.5f),
            Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 3 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha },
            Emitting = false,
        };
        AddChild(p);
        return p;
    }

    /// <summary>Battle damage reads at a glance: smoke under half health, fire under a quarter.</summary>
    private void UpdateDamageLook()
    {
        // A unit can arrive already damaged; emitters need the tree, so wait for the first frame inside it.
        if (Entity.IsInfantryLike() || !IsInsideTree()) return;
        var f = Entity.HpFraction;
        var wantSmoke = f < 0.5f && !Entity.UnderConstruction;
        var wantFire = f < 0.25f && !Entity.UnderConstruction;
        if (wantSmoke && _smoke is null) _smoke = MakeEmitter(new Color(0.18f, 0.17f, 0.16f, 0.55f), Entity.IsBuilding ? 1.1f : 0.6f, 2.2f, 1.8f, Entity.IsBuilding ? 14 : 8);
        if (wantFire && _fire is null) _fire = MakeEmitter(new Color(1f, 0.55f, 0.15f, 0.8f), Entity.IsBuilding ? 0.7f : 0.4f, 1.6f, 0.6f, Entity.IsBuilding ? 12 : 6);
        if (_smoke is not null) _smoke.Emitting = wantSmoke;
        if (_fire is not null) _fire.Emitting = wantFire;
    }

    private float _lookAlpha = 1f;
    private bool _lookDisabled;
    private StandardMaterial3D? _ghostMat;
    private MeshInstance3D? _disabledMark;

    /// <summary>Own stealth units render translucent; disabled things get a blue marker.</summary>
    public void SetLook(float alpha, bool disabled)
    {
        if (Mathf.Abs(alpha - _lookAlpha) > 0.01f && !Entity.UnderConstruction)
        {
            _lookAlpha = alpha;
            if (alpha < 0.99f)
            {
                _ghostMat ??= new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.9f, 1f, alpha), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
                ApplyOverride(_model, _ghostMat);
            }
            else
            {
                ApplyOverride(_model, null);
                if (_teamColour is { } tc) ApplyTeamColour(_model, tc);
                Weather(_model);
            }
        }
        if (disabled != _lookDisabled)
        {
            _lookDisabled = disabled;
            if (disabled)
            {
                _disabledMark ??= new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 8, Rings = 4 },
                    Position = new Vector3(0, Entity.IsBuilding ? Entity.Radius + 1.5f : 2.4f, 0),
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.6f, 1f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                };
                if (_disabledMark.GetParent() is null) AddChild(_disabledMark);
                _disabledMark.Visible = true;
            }
            else if (_disabledMark is not null) _disabledMark.Visible = false;
        }
    }

    public void Sync(float alpha)
    {
        var e = Entity;
        if (e.IsBuilding)
        {
            if (IsInsideTree()) SyncDepot();
            Position = MapView.ToWorld(e.Pos);
            if (e.UnderConstruction)
            {
                if (!_wasUnderConstruction) BeginConstructionLook();
                _model.Scale = new Vector3(1f, 0.08f + 0.92f * e.BuildProgress, 1f);
            }
            else if (_wasUnderConstruction) EndConstructionLook();
        }
        else
        {
            var p = Vec2.Lerp(e.PrevPos, e.Pos, alpha);
            var f = Angles.LerpAngle(e.PrevFacing, e.Facing, alpha);
            var h = e.Unit?.FlightHeight ?? 0f;
            // Sim: X east, Y north. Godot: X east, -Z north. Facing 0 = +X; rotate about Y so that +X model forward points along the heading.
            AnimateHull(new Vector3(p.X,h,-p.Y));
            Position = new Vector3(p.X, h, -p.Y);
            Rotation = new Vector3(0f, f, 0f);
            if (h > 0f) _ring.Position = new Vector3(0, -h + 0.05f, 0);
        }

        if (_turret is not null)
        {
            var t = Angles.LerpAngle(e.PrevTurretFacing, e.TurretFacing, alpha);
            _turret.Rotation = new Vector3(0f, Angles.Wrap(t - Rotation.Y), 0f);
        }
        if (!_volumeDamage) UpdateDamageLook();
        if (_rotors.Count > 0)
        {
            if (IsInsideTree())
                _rotorAngle = Mathf.PosMod(_rotorAngle + 29f*(float)GetProcessDeltaTime(),Mathf.Tau);
            foreach (var r in _rotors)
                r.Rotation = r.Name == "RotorTail" ? Vector3.Back*(2*_rotorAngle) : Vector3.Up*_rotorAngle;
        }
    }
}
