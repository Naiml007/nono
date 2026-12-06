using Godot;

public partial class Debug : CanvasLayer
{
    public static Debug Instance { get; private set; }

    public const float OverlayLayer = 90;
    public const float OverlayWidth = 512.0f;

    public bool Available { get; set; } = OS.IsDebugBuild();
    public bool Active { get; set; } = false;
    public bool God { get; set; } = false;

    private Node _game;
    private PanelContainer _panel;
    private Label _label;

    public override void _Ready()
    {
        Instance = this;
        Layer = (int)OverlayLayer;
        ProcessMode = ProcessModeEnum.Always;
        BuildOverlay();
    }

    public override void _Process(double delta)
    {
        if (!IsLive()) return;
        _label.Text = OverlayText();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Available) return;
        if (@event.IsActionPressed("debug_toggle"))
        {
            Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!Active) return;
        if (@event.IsActionPressed("debug_boss")) GotoBoss();
        else if (@event.IsActionPressed("debug_skip")) SkipWave();
        else if (@event.IsActionPressed("debug_clear")) KillAllEnemies();
        else if (@event.IsActionPressed("debug_god")) SetGod(!God);
        else if (@event.IsActionPressed("debug_reset")) ResetRun();
        else return;
        GetViewport().SetInputAsHandled();
    }

    public void Register(Node game)
    {
        _game = game;
        if (_game != null)
        {
            var player = _game.Get("player");
            if (player.VariantType != Variant.Type.Nil)
            {
                var p = player.As<Player>();
                if (p != null) p.DebugGod = God;
            }
        }
        SetActive(Active);
    }

    public void Unregister(Node game)
    {
        if (_game == game) _game = null;
        if (_panel != null) _panel.Visible = false;
    }

    public void Toggle()
    {
        if (!Available) return;
        SetActive(!Active);
    }

    public void SetActive(bool value)
    {
        Active = Available && value;
        if (_panel != null) _panel.Visible = Active && IsLive();
    }

    public bool IsOverlayVisible() => _panel != null && _panel.Visible;

    public void GotoWave(int n)
    {
        if (!CanAct()) return;
        _game?.Call("DebugGotoWave", n);
    }

    public void GotoBoss() => GotoWave(50);

    public void SkipWave()
    {
        if (!CanAct()) return;
        _game?.Call("DebugSkipWave");
    }

    public void KillAllEnemies()
    {
        if (!CanAct()) return;
        _game?.Call("DebugKillAllEnemies");
    }

    public void ResetRun()
    {
        if (!CanAct()) return;
        _game?.Call("DebugResetRun");
    }

    public void SetGod(bool value)
    {
        if (!Available) return;
        God = value;
        if (_game != null)
        {
            var player = _game.Get("player");
            if (player.VariantType != Variant.Type.Nil)
            {
                var p = player.As<Player>();
                if (p != null) p.DebugGod = value;
            }
        }
    }

    private bool CanAct() => IsLive();

    private bool IsLive() => Available && Active && _game != null && IsInstanceValid(_game);

    private void BuildOverlay()
    {
        _panel = new PanelContainer
        {
            Name = "DebugOverlay",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _panel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _panel.OffsetLeft = -OverlayWidth;
        _panel.OffsetRight = -8.0f;
        _panel.OffsetTop = 8.0f;
        _panel.ThemeTypeVariation = "DebugPanel";

        _label = new Label { ThemeTypeVariation = "DebugInfo" };
        _panel.AddChild(_label);
        AddChild(_panel);
    }

    private string OverlayText()
    {
        return $"DEBUG  F1 hide  F2 boss  F3 skip  F4 clear  F5 god:{(God ? "on" : "off")}  F6 reset\n" +
               $"FPS {Engine.GetFramesPerSecond()}   wave {GameState.Instance.Wave}   nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)}";
    }
}