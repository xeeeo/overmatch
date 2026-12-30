using Godot;
using Overmatch.Sim;

namespace Overmatch.Game;

/// <summary>Cheap effects: flashes, sparks, smoke, tracers and wrecks. All maps use a bounded pool of volumetric effects.</summary>
public partial class Vfx : Node3D
{
    private readonly List<(MeshInstance3D node,float life)> _beams = new();
    private readonly Dictionary<int, MeshInstance3D> _projectiles = new();
    private readonly Dictionary<int, Vec2> _vehicleSites = new();
    private readonly Dictionary<int, double> _wrecks = new();
    private readonly Dictionary<int, Node3D> _wreckNodes = new();
    private readonly BoxMesh _tracer = new() { Size = new Vector3(0.6f, 0.08f, 0.08f) };
    private readonly StandardMaterial3D _tracerMat = new()
    {
        AlbedoColor = new Color(1f, 0.85f, 0.4f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    public int Viewer { get; set; }
    public RtsCamera? Camera { get; set; }

    private void Kick(Vector3 at, float power)
    {
        if (Camera is null) return;
        var d = (at - Camera.GlobalPosition).Length();
        if (d < 70f) Camera.Shake(power * (1f - d / 70f));
    }

    private void Ring(Vector3 at, float radius, float life)
    {
        var mat = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.9f, 0.7f, 0.8f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        var node = new MeshInstance3D { Mesh = _ringMesh, MaterialOverride = mat, Position = new Vector3(at.X, 0.15f, at.Z), Scale = Vector3.One * 0.2f };
        AddChild(node);
        _rings.Add((node, mat, life, life, radius));
    }

    private readonly TorusMesh _ringMesh = new() { InnerRadius = 0.92f, OuterRadius = 1f, Rings = 32, RingSegments = 4 };
    private readonly List<(MeshInstance3D node, StandardMaterial3D mat, float life, float max, float radius)> _rings = new();
    private int _trailTick;

    public void Consume(World world, Func<int, Color> team)
    {
        ClearRebuilt(world);
        foreach (var ev in world.Events)
        {
            if (ev switch {
                WeaponFiredEvent fire => world.Get(fire.SourceId) is not {} source || !world.CanSee(Viewer,source),
                DiedEvent death => !world.Vision.IsVisible(Viewer,death.Pos),
                HitEvent hit => !world.Vision.IsVisible(Viewer,hit.Pos),
                StrikeImpactEvent strike => !world.Vision.IsVisible(Viewer,strike.Pos),
                AbilityUsedEvent ability => !world.Vision.IsVisible(Viewer,ability.Target),
                _ => false
            }) continue;
            switch (ev)
            {
                case WeaponFiredEvent f:
                    if (world.Get(f.SourceId) is { } src)
                        PuffAt(MapView.ToWorld(src.Pos + Vec2.FromAngle(src.TurretFacing)*Math.Min(1.5f,src.Radius*1.36f), 1.25f), new Color(1f, 0.8f, 0.4f), 0.35f, 0.9f, 0.08f);
                    if (f.ProjectileId == 0 && world.Vision.IsVisible(Viewer,f.To)) Beam(MapView.ToWorld(f.From, 1.25f), MapView.ToWorld(f.To, 0.9f));
                    break;
                case HitEvent h:
                    if (world.Rules.Weapon(h.WeaponId).Splash is { Radius:>1 }) Blast(h.Pos,1.55f);
                    PuffAt(MapView.ToWorld(h.Pos, 0.8f), new Color(1f, 0.6f, 0.2f), 0.5f, 1.4f, 0.18f);
                    Sparks(MapView.ToWorld(h.Pos, 0.8f), 5, new Color(1f, 0.7f, 0.3f), 3f, 0.5f);
                    break;
                case StrikeImpactEvent si:
                {
                    var at = MapView.ToWorld(si.Pos, 0.5f);
                    Blast(si.Pos,si.Radius);
                    var big = si.Radius >= 6f;
                    Sparks(at, big ? 40 : 10, new Color(1f, 0.6f, 0.2f), si.Radius * 1.5f, big ? 1.8f : 0.8f);
                    if (big) Sparks(at, 30, new Color(0.25f, 0.22f, 0.2f), si.Radius, 3f);
                    Kick(at, big ? 1.4f : 0.35f);
                    break;
                }
                case SuperweaponFiredEvent sf:
                    Ring(MapView.ToWorld(sf.Target),3f,sf.Delay);
                    break;
                case AbilityUsedEvent au:
                    PuffAt(MapView.ToWorld(au.Target, 0.6f), new Color(0.5f, 0.8f, 1f), 0.4f, 2.5f, 0.35f);
                    break;
                case DiedEvent d:
                {
                    var at = MapView.ToWorld(d.Pos, 0.6f);
                    Blast(d.Pos,d.WasBuilding?3.5f:1.7f);
                    Sparks(at, 14, new Color(0.25f, 0.22f, 0.2f), 5f, 1.6f);
                    Sparks(at, 8, new Color(1f, 0.6f, 0.2f), 7f, 0.6f);
                    if (d.WasBuilding)
                    {
                        Kick(at, 0.6f);
                        Sparks(at, 24, new Color(0.3f, 0.28f, 0.26f), 8f, 2.2f);
                        if (world.Rules.Buildings.TryGetValue(d.DefId, out var bdef)) Rubble(d, bdef.Width, bdef.Height,world.MapDef.Id=="broken_crossing");
                    }
                    else if (world.Rules.Units.TryGetValue(d.DefId, out var def) && def.Tags.Contains("vehicle"))
                        Wreck(d, def.Model, team(d.Owner));
                    BurnWreck(d);
                    break;
                }
            }
        }
    }

    private void Wreck(DiedEvent d, string model, Color team)
    {
        var node = EntityView.LoadModel(model, team);
        EntityView.ApplyWreckLook(node);
        var wreck = new Node3D
        {
            Position = MapView.ToWorld(d.Pos, -0.08f),
            Rotation = new Vector3(Mathf.DegToRad(3f), d.Facing, Mathf.DegToRad(-4f)),
        };
        _vehicleSites[d.EntityId] = d.Pos;
        node.Scale = new Vector3(.78f,.76f,.78f);
        wreck.AddChild(node);
        if (EntityView.FindNamed(node, "Turret") is { } turret)
            turret.Rotation = new Vector3(Mathf.DegToRad(8f), Angles.Wrap(d.TurretFacing - d.Facing) + 0.3f, 0f);
        AddChild(wreck);
        _wreckNodes[d.EntityId] = wreck;
        _wrecks[d.EntityId] = 30.0;
    }

    private void Rubble(DiedEvent d, int w, int h, bool crossing)
    {
        _sites[d.EntityId]=((int)d.Pos.X-w/2,(int)d.Pos.Y-h/2,w,h);
        if (crossing && d.DefId=="directorate_supply_depot" && ResourceLoader.Exists("res://assets/models/crossing/depot_ruin.glb"))
        {
            var shell = EntityView.LoadModel("crossing/depot_ruin",Colors.Black);
            shell.Position=MapView.ToWorld(d.Pos);
            AddChild(shell);
            _wreckNodes[d.EntityId]=shell;
            _wrecks[d.EntityId]=180;
            return;
        }
        var rubble = new Node3D { Position = MapView.ToWorld(d.Pos) };
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.15f, 0.14f), Roughness = 1f };
        var rng = new Random(d.EntityId);
        rubble.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w - 0.3f, 0.25f, h - 0.3f) }, Position = new Vector3(0, 0.12f, 0), MaterialOverride = mat });
        for (var i = 0; i < w * h / 2; i++)
        {
            var s = 0.4f + (float)rng.NextDouble() * 0.7f;
            rubble.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(s, s * 0.6f, s * 0.8f) },
                Position = new Vector3(((float)rng.NextDouble() - 0.5f) * (w - 1f), 0.25f + s * 0.3f, ((float)rng.NextDouble() - 0.5f) * (h - 1f)),
                RotationDegrees = new Vector3(0, (float)rng.NextDouble() * 90f, (float)rng.NextDouble() * 15f),
                MaterialOverride = mat,
            });
        }
        AddChild(rubble);
        _wreckNodes[d.EntityId] = rubble;
        _wrecks[d.EntityId] = 45.0;
    }

    private void Beam(Vector3 from, Vector3 to)
    {
        var dir = to - from;
        var len = dir.Length();
        if (len < 0.01f) return;
        var beam = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(len, 0.05f, 0.05f) },
            MaterialOverride = _tracerMat,
            Position = from + dir * 0.5f,
        };
        beam.LookAtFromPosition(beam.Position, to, Vector3.Up);
        beam.RotateObjectLocal(Vector3.Up, Mathf.Pi / 2f);
        AddChild(beam);
        _beams.Add((beam,.06f));
    }

    private int _fragments;
    private void Sparks(Vector3 at, int amount, Color colour, float speed, float life)
    {
        if (_fragments+amount> (Low?64:160)) return;
        _fragments+=amount;
        var p = new CpuParticles3D
        {
            Amount = amount,
            OneShot = true,
            Explosiveness = 1f,
            Lifetime = life,
            Position = at,
            Direction = Vector3.Up,
            Spread = 70f,
            InitialVelocityMin = speed * 0.4f,
            InitialVelocityMax = speed,
            Gravity = new Vector3(0, -6f, 0),
            ScaleAmountMin = .025f,
            ScaleAmountMax = .091f,
            Mesh = _tracer,
            Emitting = true,
        };
        p.MaterialOverride = new StandardMaterial3D { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AddChild(p);
        GetTree().CreateTimer(life + 0.2f).Timeout += () => { _fragments-=amount; if (IsInstanceValid(p)) p.QueueFree(); };
    }

    private readonly Dictionary<int, MeshInstance3D> _hazards = new();
    private readonly Dictionary<int, MeshInstance3D> _crates = new();

    /// <summary>Hazard discs and salvage crates mirror the sim lists.</summary>
    public void SyncWorldObjects(World world)
    {
        SyncColumns(world);
        var seen = new HashSet<int>();
        foreach (var h in world.Hazards)
        {
            seen.Add(h.Id);
            if (!_hazards.TryGetValue(h.Id, out var node))
            {
                var toxin = h.DamageType == "toxin";
                node = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = h.Radius, BottomRadius = h.Radius, Height = 0.08f, RadialSegments = 20 },
                    Position = MapView.ToWorld(h.Pos, 0.08f),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor = toxin ? new Color(0.45f, 0.9f, 0.2f, 0.45f) : new Color(0.9f, 0.85f, 0.2f, 0.4f),
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    },
                };
                AddChild(node);
                _hazards[h.Id] = node;
            }
            var f = h.Duration > 0 ? h.Remaining / h.Duration : 1f;
            ((StandardMaterial3D)node.MaterialOverride).AlbedoColor = new Color(((StandardMaterial3D)node.MaterialOverride).AlbedoColor, 0.15f + 0.35f * f);
        }
        foreach (var (id, node) in _hazards.ToArray()) if (!seen.Contains(id)) { node.QueueFree(); _hazards.Remove(id); }

        seen.Clear();
        foreach (var c in world.Crates)
        {
            seen.Add(c.Id);
            if (_crates.ContainsKey(c.Id)) continue;
            var node = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.7f, 0.5f, 0.7f) },
                Position = MapView.ToWorld(c.Pos, 0.25f),
                RotationDegrees = new Vector3(0, c.Id * 37 % 90, 0),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.45f, 0.2f) },
            };
            AddChild(node);
            _crates[c.Id] = node;
        }
        foreach (var (id, node) in _crates.ToArray()) if (!seen.Contains(id)) { node.QueueFree(); _crates.Remove(id); }
    }

    public void SyncProjectiles(World world, float alpha)
    {
        var seen = new HashSet<int>();
        foreach (var p in world.Projectiles)
        {
            if (!world.Vision.IsVisible(Viewer,p.Pos)) continue;
            seen.Add(p.Id);
            if (!_projectiles.TryGetValue(p.Id, out var node))
            {
                node = new MeshInstance3D { Mesh = _tracer, MaterialOverride = _tracerMat };
                AddChild(node);
                _projectiles[p.Id] = node;
            }
            var pos = Vec2.Lerp(p.PrevPos, p.Pos, alpha);
            var arc = p.Weapon.Projectile.Arc ? Mathf.Sin(Mathf.Clamp(p.Progress, 0, 1) * Mathf.Pi) * p.TotalDistance * 0.15f : 0f;
            node.Position = MapView.ToWorld(pos, 1.2f + arc);
            // Missiles and lobbed rockets leave a smoke trail.
            if ((p.Homing || p.Weapon.Projectile.Arc) && (_trailTick + p.Id) % 3 == 0)
                PuffAt(node.Position, new Color(0.75f, 0.75f, 0.75f, 0.45f), 0.18f, 0.55f, 0.5f);
            var dir = p.Aim - p.Pos;
            if (dir.LengthSq > 1e-4f) node.Rotation = new Vector3(0, dir.Angle, 0);
        }
        foreach (var (id, node) in _projectiles.ToArray())
        {
            if (seen.Contains(id)) continue;
            node.QueueFree();
            _projectiles.Remove(id);
        }
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        AdvanceEffects(dt);
        _trailTick++;
        for (var i = _rings.Count - 1; i >= 0; i--)
        {
            var (node, mat, life, max, radius) = _rings[i];
            life -= dt;
            if (life <= 0f) { node.QueueFree(); _rings.RemoveAt(i); continue; }
            var t = 1f - life / max;
            node.Scale = Vector3.One * Mathf.Lerp(0.2f, radius, Mathf.Sqrt(t));
            mat.AlbedoColor = new Color(1f, 0.9f, 0.7f, 0.8f * (1f - t));
            _rings[i] = (node, mat, life, max, radius);
        }
        for (var i = _beams.Count - 1; i >= 0; i--)
        {
            var (beam,life) = _beams[i];
            if (life <= dt) { beam.QueueFree(); _beams.RemoveAt(i); }
            else _beams[i]=(beam,life-dt);
        }
        foreach (var (id, ttl) in _wrecks.ToArray())
        {
            var left = ttl - delta;
            if (left <= 0)
            {
                _wreckNodes[id].QueueFree();
                _wreckNodes.Remove(id);
                _vehicleSites.Remove(id);
                _wrecks.Remove(id);
            }
            else
            {
                _wrecks[id] = left;
                if (left < 3.0) _wreckNodes[id].Position += new Vector3(0, -(float)delta * 0.3f, 0); // sink away
            }
        }
    }
}
