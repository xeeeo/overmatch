using Godot;
using Overmatch.Sim;
using Overmatch.Sim.Data;

namespace Overmatch.Game;

public partial class UnitOverlay
{
    internal readonly record struct TargetArea(Vec2 Centre, float Radius, float Scatter, Color Colour,
        string Name, int First, int Last);
    private readonly List<TargetArea> _targets = new();
    internal IReadOnlyList<TargetArea> Targets => _targets;
    private readonly Vector2[] _outline = new Vector2[65];
    private readonly Vector2[] _fill = new Vector2[64];
    private readonly List<Rect2> _labels = new();

    private TargetArea Area(Vec2 centre, EffectSpec fx, string name, bool hostile)
    {
        var now = Root.World.Tick;
        bool strike = fx.Type == "strike";
        float radius = fx.Type == "spawn" ? Effects.SpawnRadius(fx) : fx.Radius;
        // The outer limit includes the splash of a shell landing at maximum scatter.
        float scatter = strike ? fx.Scatter : 0;
        var colour = hostile ? new Color("ff6453") : strike ? new Color("ffbe57") : new Color("74e6da");
        return new TargetArea(centre, radius + scatter, scatter, colour, name.ToUpperInvariant(),
            strike ? Effects.ImpactTick(fx, now, 0) : now,
            strike ? Effects.ImpactTick(fx, now, fx.Impacts - 1) : now + World.TicksPerSecond);
    }

    // Called once per presented tick, including when several arrive in a single render frame.
    internal void UpdateTargets()
    {
        var w = Root.World;
        for (int i = _targets.Count - 1; i >= 0; i--)
            if (w.Tick >= _targets[i].Last) _targets.RemoveAt(i);
        foreach (var ev in w.Events)
        {
            if (ev is PowerUsedEvent power && power.Player == Root.LocalPlayer)
            {
                var def = w.Rules.Power(power.PowerId);
                if (def.Target == "point")
                    _targets.Add(Area(w.ClampToMap(power.Target), def.Effect, def.Name, false));
            }
            else if (ev is SuperweaponFiredEvent shot)
            {
                // This warning is already public. Never inspect hidden launchers or future shell positions.
                foreach (var building in w.Rules.Buildings.Values)
                    if (building.Superweapon is { } sw && sw.Name == shot.Name)
                    {
                        _targets.Add(Area(shot.Target, sw.Effect, sw.Name, shot.Player != Root.LocalPlayer));
                        break;
                    }
            }
        }
    }

    internal TargetArea? AimAt(Vector2 screen)
    {
        var pending = Root.Selection.PendingTarget;
        var w = Root.World;
        var effect = pending?.Kind switch
        {
            "power" => w.Rules.Power(pending.Id).Effect,
            "superweapon" => w.Get(pending.BuildingId)?.Building?.Superweapon?.Effect,
            _ => null
        };
        if (effect == null || Root.Hud.IsMouseOverBar(screen) || Root.Camera.GroundPoint(screen) is not { } ground)
            return null;
        return Area(w.ClampToMap(MapView.ToSim(ground)), effect, pending!.Label, false);
    }

    private void DrawTargets(Camera3D cam)
    {
        _labels.Clear();
        foreach (var area in _targets) DrawArea(cam, area, false);
        if (Root.Selection.PendingTarget == null) return;
        Vector2? screen = GameSettings.Tablet ? Root.Selection.TouchAim : GetViewport().GetMousePosition();
        if (screen is { } point && AimAt(point) is { } preview) DrawArea(cam, preview, true);
    }

    private void DrawArea(Camera3D cam, TargetArea area, bool aiming)
    {
        var origin = MapView.ToWorld(area.Centre);
        if (cam.IsPositionBehind(origin)) return;
        var centre = cam.UnprojectPosition(origin);
        var ink = new Color(.025f, .045f, .05f, .88f);
        var tint = area.Colour;
        void Outline(float radius, bool dashed)
        {
            // Project a circle on the map plane so it follows camera zoom, rotation and pitch.
            for (int i = 0; i < _outline.Length - 1; i++)
            {
                float angle = Mathf.Tau * i / (_outline.Length - 1);
                var edge = origin + radius * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                if (cam.IsPositionBehind(edge)) return;
                _outline[i] = cam.UnprojectPosition(edge);
            }
            _outline[^1] = _outline[0];
            if (dashed)
            {
                for (int i = 0; i < _outline.Length - 1; i += 2)
                    DrawLine(_outline[i], _outline[i + 1], new Color(tint, .78f), 1.5f, true);
                return;
            }
            Array.Copy(_outline, _fill, _fill.Length);
            DrawColoredPolygon(_fill, new Color(tint, aiming ? .12f : .075f));
            DrawPolyline(_outline, ink, 4f, true);
            DrawPolyline(_outline, tint, 2f, true);
        }
        Outline(area.Radius, false);
        if (area.Scatter > 0) Outline(area.Scatter, true);
        for (int i = 0; i < 4; i++)
        {
            var d = Vector2.Right.Rotated(i * Mathf.Pi / 2);
            DrawLine(centre + 4*d, centre + 14*d, ink, 5);
            DrawLine(centre + 4*d, centre + 14*d, tint, 2);
        }
        int tick = Root.World.Tick;
        string label = area.Name;
        if (!aiming && area.First != area.Last && tick >= area.First && area.Scatter > 0)
            label += $"   /   SALVO  {(area.Last - tick) * World.Dt:0.0}s";
        else if (!aiming && tick < area.First)
            label += $"   /   {(area.First - tick) * World.Dt:0.0}s";
        float width = Font.GetStringSize(label, fontSize: 18).X + 22;
        // Leave the impact point clear and stack simultaneous warnings on the same target.
        if (!GetViewportRect().HasPoint(centre)) return;
        float x = Mathf.Clamp(centre.X - width / 2, 4, Mathf.Max(4, GetViewportRect().Size.X - width - 4));
        var box = new Rect2(x, centre.Y - 100, width, 26);
        bool Fits(Rect2 rect)
        {
            if (Root.Hud.IsMouseOverBar(rect.Position) || Root.Hud.IsMouseOverBar(rect.End)) return false;
            foreach (var other in _labels)
                if (other.Grow(2).Intersects(rect)) return false;
            return true;
        }
        for (int row = 0; !Fits(box) && row < 10; row++)
        {
            float offset = row % 2 == 0 ? -131 - row / 2 * 31 : 50 + row / 2 * 31;
            box.Position = new Vector2(x, centre.Y + offset);
        }
        _labels.Add(box);
        DrawRect(box, ink);
        DrawRect(new Rect2(box.Position, new Vector2(3, 26)), tint);
        DrawString(Font, box.Position + new Vector2(0, 20), label, HorizontalAlignment.Center, width, 18, tint);
    }
}
