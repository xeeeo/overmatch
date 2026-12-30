using Godot;

namespace Overmatch.Game;

/// <summary>Only claim fingers that begin on the battlefield. Leave HUD buttons and radar to Godot.</summary>
public partial class TouchOrders : Node
{
    public GameRoot Root { get; set; } = null!;
    private readonly Dictionary<int, Vector2> _fingers = new();
    private Vector2 _origin;
    private bool _multi, _drag, _double;
    private ulong _start;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventScreenTouch { Pressed: true, Canceled: false } tap ||
            Root.Result.IsOpen || Root.Hud.IsMouseOverBar(tap.Position)) return;
        _fingers[tap.Index] = tap.Position;
        if (_fingers.Count == 1)
        {
            _origin = tap.Position;
            if (Root.Selection.PendingTarget != null) Root.Selection.TouchAim = tap.Position;
            _start = Time.GetTicksMsec();
            _double = tap.DoubleTap;
            _multi = _drag = false;
        }
        else
        {
            Root.Selection.TouchAim = null;
            _multi = true; // No stray tap when the final finger lifts.
            Root.Selection.TouchBox(null, null);
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _Input(InputEvent e)
    {
        if (_fingers.Count == 0) return;
        if (Root.Result.IsOpen) { ResetGesture(); return; }
        if (e is InputEventScreenDrag drag && _fingers.TryGetValue(drag.Index, out var old))
        {
            _fingers[drag.Index] = drag.Position;
            if (_fingers.Count == 2)
            {
                var other = _fingers.First(pair => pair.Key != drag.Index).Value;
                Root.Camera.TouchPanZoom(old, drag.Position, other);
            }
            else if (!_multi)
            {
                _drag |= drag.Position.DistanceTo(_origin) > 12;
                if (Root.Placement.Active) Root.Placement.UpdateGhost(drag.Position);
                else if (Root.Selection.PendingTarget != null) Root.Selection.TouchAim = drag.Position;
                else if (_drag && !Root.Selection.AttackMoveArmed) Root.Selection.TouchBox(_origin, drag.Position);
            }
        }
        else if (e is InputEventScreenTouch up && (!up.Pressed || up.Canceled) && _fingers.Remove(up.Index))
        {
            Root.Selection.TouchBox(null, null);
            Root.Selection.TouchAim = null;
            if (!_multi && !up.Canceled && !Root.Hud.IsMouseOverBar(up.Position))
            {
                if (Root.Placement.Active) Root.Placement.PlaceAt(up.Position, false);
                else Root.Selection.TouchRelease(_origin, up.Position, _drag, _double, Time.GetTicksMsec() - _start >= 400);
            }
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    private void ResetGesture()
    {
        _fingers.Clear();
        Root.Selection.TouchAim = null;
        Root.Selection.TouchBox(null, null);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && _fingers.Count > 0) ResetGesture();
    }
}
