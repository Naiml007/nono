using Godot;
using System.Collections.Generic;

public partial class TouchControls : CanvasLayer
{
    public static TouchControls Instance { get; private set; }

    [Signal] public delegate void DashPressedEventHandler();
    [Signal] public delegate void PauseRequestedEventHandler();

    public const float ButtonSize = 97.0f;
    public const float ButtonMargin = 18.0f;
    public const float JoystickRadius = 70.0f;
    public const float KnobRadius = 30.0f;
    public const float DeadZone = 0.18f;
    public const float JoystickZoneX = 0.62f;

    public static readonly string[] MoveActions = { "move_left", "move_right", "move_up", "move_down" };

    public bool Enabled { get; set; } = true;

    private bool _touchMode = false;
    private int _activeFinger = -1;
    private Vector2 _origin = Vector2.Zero;
    private Vector2 _vec = Vector2.Zero;
    private readonly Dictionary<string, bool> _held = new();
    private float _insetLeft, _insetTop, _insetRight, _insetBottom;

    private JoystickVisual _joystick;
    private Button _dashButton;
    private Button _pauseButton;

    public override void _Ready()
    {
        Instance = this;
        Layer = 5;
        ProcessMode = ProcessModeEnum.Always;
        _joystick = GetNode<JoystickVisual>("%Joystick");
        _dashButton = GetNode<Button>("%DashButton");
        _pauseButton = GetNode<Button>("%PauseButton");
        _joystick.Radius = JoystickRadius;
        _joystick.KnobRadius = KnobRadius;
        _dashButton.ButtonDown += OnDashDown;
        _pauseButton.ButtonDown += OnPauseDown;
        GetViewport().SizeChanged += ApplySafeArea;
        ApplySafeArea();
        ClearHeld();
        ReleaseAllMoveActions();
        SetTouchMode(false);
    }

    public override void _ExitTree()
    {
        if (IsInsideTree())
        {
            StopJoystick();
            ReleaseAllMoveActions();
        }
    }

    public override void _Process(double delta)
    {
        UpdateVisibility();
        UpdateActions();
    }

    public override void _Input(InputEvent @event)
    {
        if (!GameState.Instance.TouchControls) return;

        if (@event is InputEventScreenTouch touch)
            OnScreenTouch(touch);
        else if (@event is InputEventScreenDrag drag)
            OnScreenDrag(drag);
        else if (@event is InputEventKey)
            SetTouchMode(false);
        else if ((@event is InputEventMouseButton || @event is InputEventMouseMotion) && !Input.IsEmulatingMouseFromTouch())
            SetTouchMode(false);
        else if (_touchMode && Enabled && @event is InputEventMouseButton mb && Input.IsEmulatingMouseFromTouch())
        {
            if (!OverAnyButton(mb.Position) && InJoystickZone(mb.Position))
                GetViewport().SetInputAsHandled();
        }
    }

    private void OnScreenTouch(InputEventScreenTouch touch)
    {
        SetTouchMode(true);
        if (!Enabled) return;
        if (touch.Pressed)
        {
            if (OverAnyButton(touch.Position)) return;
            if (!InJoystickZone(touch.Position)) return;
            StartJoystick(touch.Index, touch.Position);
        }
        else
        {
            if (touch.Index == _activeFinger) StopJoystick();
        }
    }

    private void OnScreenDrag(InputEventScreenDrag drag)
    {
        if (drag.Index != _activeFinger || !Enabled) return;
        Vector2 delta = drag.Position - _origin;
        if (delta.Length() > JoystickRadius)
            delta = delta.Normalized() * JoystickRadius;
        SetStick(delta / JoystickRadius);
    }

    private void StartJoystick(int finger, Vector2 pos)
    {
        _activeFinger = finger;
        _origin = pos;
        SetStick(Vector2.Zero);
    }

    private void StopJoystick()
    {
        _activeFinger = -1;
        ClearHeld();
        SetStick(Vector2.Zero);
    }

    private void SetStick(Vector2 v)
    {
        _vec = v;
        _joystick.SetStick(_origin, _vec);
        UpdateActions();
    }

    private void UpdateActions()
    {
        if (_activeFinger < 0) return;
        Vector2 av = Vector2.Zero;
        if (_vec.Length() > DeadZone)
        {
            float s = Mathf.Clamp((_vec.Length() - DeadZone) / (1.0f - DeadZone), 0.0f, 1.0f);
            av = _vec.Normalized() * s;
        }
        ApplyAxis("move_left", "move_right", av.X);
        ApplyAxis("move_up", "move_down", av.Y);
    }

    private void ApplyAxis(string neg, string pos, float value)
    {
        if (value > 0.001f)
        {
            Input.ActionPress(pos, value);
            _held[pos] = true;
            ReleaseHeld(neg);
        }
        else if (value < -0.001f)
        {
            Input.ActionPress(neg, -value);
            _held[neg] = true;
            ReleaseHeld(pos);
        }
        else
        {
            ReleaseHeld(neg);
            ReleaseHeld(pos);
        }
    }

    private void Hold(string action) => _held[action] = true;

    private void ReleaseHeld(string action)
    {
        if (_held.ContainsKey(action))
        {
            _held.Remove(action);
            Input.ActionRelease(action);
        }
    }

    private void ClearHeld()
    {
        foreach (var action in new List<string>(_held.Keys))
            Input.ActionRelease(action);
        _held.Clear();
    }

    private void ReleaseAllMoveActions()
    {
        foreach (var action in MoveActions)
        {
            if (InputMap.HasAction(action))
                Input.ActionRelease(action);
        }
    }

    private void OnDashDown() { if (Enabled) EmitSignal(SignalName.DashPressed); }
    private void OnPauseDown() { if (Enabled) EmitSignal(SignalName.PauseRequested); }

    public void SetTouchMode(bool active)
    {
        _touchMode = active;
        if (!active) StopJoystick();
        UpdateVisibility();
    }

    public void SetControlsEnabled(bool active)
    {
        Enabled = active;
        if (!active) StopJoystick();
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        bool visibleNow = _touchMode && Enabled && GameState.Instance.TouchControls;
        _dashButton.Visible = visibleNow;
        _pauseButton.Visible = visibleNow;
        _joystick.Visible = visibleNow && _activeFinger >= 0;
    }

    private bool InJoystickZone(Vector2 pos)
    {
        return pos.X <= GetViewport().GetVisibleRect().Size.X * JoystickZoneX;
    }

    private bool OverAnyButton(Vector2 pos)
    {
        foreach (var btn in new[] { _dashButton, _pauseButton })
        {
            if (btn.Visible && btn.GetGlobalRect().HasPoint(pos))
                return true;
        }
        return false;
    }

    private void ApplySafeArea()
    {
        var win = GetWindow();
        var winPx = DisplayServer.WindowGetSize();
        var safe = DisplayServer.GetDisplaySafeArea();
        if (safe.Size == Vector2I.Zero)
            safe = new Rect2I(Vector2I.Zero, winPx);

        var css = new Vector2(win.ContentScaleSize.X, win.ContentScaleSize.Y);
        if (css.X <= 0 || css.Y <= 0 || winPx.X <= 0 || winPx.Y <= 0)
        {
            _insetLeft = _insetTop = _insetRight = _insetBottom = 0;
            LayoutButtons();
            return;
        }

        var scaleF = new Vector2(winPx.X, winPx.Y) / css;
        var safeLogical = new Rect2(new Vector2(safe.Position.X, safe.Position.Y) / scaleF, new Vector2(safe.Size.X, safe.Size.Y) / scaleF);
        var vp = GetViewport().GetVisibleRect().Size;
        _insetLeft = Mathf.Max(safeLogical.Position.X, 0);
        _insetTop = Mathf.Max(safeLogical.Position.Y, 0);
        _insetRight = Mathf.Max(vp.X - (safeLogical.Position.X + safeLogical.Size.X), 0);
        _insetBottom = Mathf.Max(vp.Y - (safeLogical.Position.Y + safeLogical.Size.Y), 0);
        LayoutButtons();
    }

    private void LayoutButtons()
    {
        _dashButton.OffsetLeft = -ButtonSize - ButtonMargin - _insetRight;
        _dashButton.OffsetTop = -ButtonSize - ButtonMargin - _insetBottom;
        _dashButton.OffsetRight = -ButtonMargin - _insetRight;
        _dashButton.OffsetBottom = -ButtonMargin - _insetBottom;

        _pauseButton.OffsetLeft = ButtonMargin + _insetLeft;
        _pauseButton.OffsetTop = -ButtonSize - ButtonMargin - _insetBottom;
        _pauseButton.OffsetRight = ButtonMargin + _insetLeft + ButtonSize;
        _pauseButton.OffsetBottom = -ButtonMargin - _insetBottom;
    }
}