using Godot;
using System.Collections.Generic;

public partial class GameState : Node
{
    public static GameState Instance { get; private set; }

    [Signal] public delegate void ScoreChangedEventHandler(int newScore);
    [Signal] public delegate void BestChangedEventHandler(int newBest);
    [Signal] public delegate void SettingsChangedEventHandler();

    public int Score { get; set; } = 0;
    public int BestScore { get; set; } = 0;
    public int Kills { get; set; } = 0;
    public int Wave { get; set; } = 0;

    // Control settings
    public bool WasdControls { get; set; } = true;
    public bool MouseDash { get; set; } = true;
    public bool TouchControls { get; set; } = true;
    public bool ReduceMotion { get; set; } = false;

    // Audio + display
    public float MasterVolume { get; set; } = 1.0f;
    public float MusicVolume { get; set; } = 1.0f;
    public float SfxVolume { get; set; } = 1.0f;
    public bool Fullscreen { get; set; } = false;

    // Debounce
    private const float SaveDebounce = 0.5f;
    private bool _saveQueued = false;
    private float _saveLeft = 0.0f;

    private const string SavePath = "user://nono_save.cfg";
    private const string SettingsPath = "user://nono_settings.cfg";
    private const string BusMaster = "Master";
    private const string BusMusic = "Music";
    private const string BusSfx = "Sfx";

    private static readonly Dictionary<string, Key> ArrowKeys = new()
    {
        { "move_left", Key.Left },
        { "move_right", Key.Right },
        { "move_up", Key.Up },
        { "move_down", Key.Down }
    };

    private static readonly Dictionary<string, Key> WasdKeys = new()
    {
        { "move_left", Key.A },
        { "move_right", Key.D },
        { "move_up", Key.W },
        { "move_down", Key.S }
    };

    private static readonly Dictionary<string, Key> DebugKeys = new()
    {
        { "debug_toggle", Key.F1 },
        { "debug_boss", Key.F2 },
        { "debug_skip", Key.F3 },
        { "debug_clear", Key.F4 },
        { "debug_god", Key.F5 },
        { "debug_reset", Key.F6 }
    };

    public override void _Ready()
    {
        Instance = this;
        DisplayServer.WindowSetTitle("NONO - Endless Space Survival");
        LoadBest();
        LoadSettings();
        SetupInputActions();
    }

    public override void _Process(double delta)
    {
        if (!_saveQueued) return;
        _saveLeft -= (float)delta;
        if (_saveLeft <= 0.0f)
        {
            _saveQueued = false;
            SaveSettings();
        }
    }

    public override void _ExitTree()
    {
        if (_saveQueued)
        {
            _saveQueued = false;
            SaveSettings();
        }
    }

    // Settings methods
    public void SetWasdControls(bool value)
    {
        if (WasdControls == value) return;
        WasdControls = value;
        ApplyWasdBinding();
        SaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void SetMouseDash(bool value)
    {
        if (MouseDash == value) return;
        MouseDash = value;
        SaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void SetTouchControls(bool value)
    {
        if (TouchControls == value) return;
        TouchControls = value;
        SaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void SetReduceMotion(bool value)
    {
        if (ReduceMotion == value) return;
        ReduceMotion = value;
        SaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void SetMasterVolume(float value)
    {
        if (Mathf.IsEqualApprox(MasterVolume, value)) return;
        MasterVolume = Mathf.Clamp(value, 0.0f, 1.0f);
        ApplyAudio();
        QueueSaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void SetMusicVolume(float value)
    {
        if (Mathf.IsEqualApprox(MusicVolume, value)) return;
        MusicVolume = Mathf.Clamp(value, 0.0f, 1.0f);
        ApplyAudio();
        QueueSaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void SetSfxVolume(float value)
    {
        if (Mathf.IsEqualApprox(SfxVolume, value)) return;
        SfxVolume = Mathf.Clamp(value, 0.0f, 1.0f);
        ApplyAudio();
        QueueSaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void SetFullscreen(bool value)
    {
        if (Fullscreen == value) return;
        Fullscreen = value;
        ApplyDisplay();
        SaveSettings();
        EmitSignal(SignalName.SettingsChanged);
    }

    public void ApplyAudio()
    {
        ApplyBusVolume(BusMaster, MasterVolume);
        ApplyBusVolume(BusMusic, MusicVolume);
        ApplyBusVolume(BusSfx, SfxVolume);
    }

    private void ApplyBusVolume(string busName, float linear)
    {
        int idx = AudioServer.GetBusIndex(busName);
        if (idx < 0) return;
        AudioServer.SetBusVolumeDb(idx, linear <= 0.0f ? -80.0f : Mathf.LinearToDb(Mathf.Clamp(linear, 0.0001f, 1.0f)));
    }

    public void ApplyDisplay()
    {
        if (DisplayServer.GetName() == "headless") return;
        DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    public void SaveSettings()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("controls", "wasd", WasdControls);
        cfg.SetValue("controls", "mouse_dash", MouseDash);
        cfg.SetValue("controls", "touch", TouchControls);
        cfg.SetValue("visuals", "reduce_motion", ReduceMotion);
        cfg.SetValue("audio", "master", MasterVolume);
        cfg.SetValue("audio", "music", MusicVolume);
        cfg.SetValue("audio", "sfx", SfxVolume);
        cfg.SetValue("display", "fullscreen", Fullscreen);
        cfg.Save(SettingsPath);
    }

    public void LoadSettings()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) != Error.Ok)
        {
            WasdControls = true;
            MouseDash = true;
            TouchControls = true;
            ReduceMotion = false;
            MasterVolume = 1.0f;
            MusicVolume = 1.0f;
            SfxVolume = 1.0f;
            Fullscreen = false;
            ApplyWasdBinding();
            ApplyAudio();
            ApplyDisplay();
            return;
        }
        WasdControls = CoerceBool(cfg.GetValue("controls", "wasd", true), true);
        MouseDash = CoerceBool(cfg.GetValue("controls", "mouse_dash", true), true);
        TouchControls = CoerceBool(cfg.GetValue("controls", "touch", true), true);
        ReduceMotion = CoerceBool(cfg.GetValue("visuals", "reduce_motion", false), false);
        MasterVolume = CoerceVolume(cfg.GetValue("audio", "master", 1.0f), 1.0f);
        MusicVolume = CoerceVolume(cfg.GetValue("audio", "music", 1.0f), 1.0f);
        SfxVolume = CoerceVolume(cfg.GetValue("audio", "sfx", 1.0f), 1.0f);
        Fullscreen = CoerceBool(cfg.GetValue("display", "fullscreen", false), false);
        ApplyWasdBinding();
        ApplyAudio();
        ApplyDisplay();
    }

    private bool CoerceBool(Variant value, bool defaultValue)
    {
        switch (value.VariantType)
        {
            case Variant.Type.Bool: return (bool)value;
            case Variant.Type.Int: return (int)value != 0;
            case Variant.Type.Float: return (float)value != 0.0f;
            case Variant.Type.String:
                string s = ((string)value).ToLower().Trim();
                if (s == "true" || s == "1" || s == "yes" || s == "on") return true;
                if (s == "false" || s == "0" || s == "no" || s == "off") return false;
                break;
        }
        return defaultValue;
    }

    private float CoerceVolume(Variant value, float defaultValue)
    {
        switch (value.VariantType)
        {
            case Variant.Type.Float:
            case Variant.Type.Int:
                return Mathf.Clamp((float)value, 0.0f, 1.0f);
            case Variant.Type.String:
                string s = (string)value;
                if (float.TryParse(s, out float f))
                    return Mathf.Clamp(f, 0.0f, 1.0f);
                break;
        }
        return defaultValue;
    }

    private void QueueSaveSettings()
    {
        _saveQueued = true;
        _saveLeft = SaveDebounce;
    }

    public void ResetProgress()
    {
        BestScore = 0;
        SaveBest();
        EmitSignal(SignalName.BestChanged, BestScore);
        var ach = GetNodeOrNull("/root/Achievements") as Achievements;
        ach?.Reset();
    }

    public void SetupInputActions()
    {
        foreach (var action in ArrowKeys)
            BindKey(action.Key, action.Value);
        BindKey("dash", Key.Space);
        BindKey("dash", Key.Shift);
        BindKey("pause", Key.Escape);
        foreach (var action in DebugKeys)
            BindKey(action.Key, action.Value);
        ApplyWasdBinding();
    }

    public void ApplyWasdBinding()
    {
        foreach (var action in WasdKeys)
            UnbindKey(action.Key, action.Value);
        if (WasdControls)
        {
            foreach (var action in WasdKeys)
                BindKey(action.Key, action.Value);
        }
    }

    private void BindKey(string action, Key keycode)
    {
        if (!InputMap.HasAction(action))
            InputMap.AddAction(action);
        var ev = new InputEventKey { PhysicalKeycode = keycode };
        foreach (var existing in InputMap.ActionGetEvents(action))
        {
            if (existing is InputEventKey k && k.PhysicalKeycode == keycode)
                return;
        }
        InputMap.ActionAddEvent(action, ev);
    }

    private void UnbindKey(string action, Key keycode)
    {
        if (!InputMap.HasAction(action)) return;
        foreach (var existing in InputMap.ActionGetEvents(action))
        {
            if (existing is InputEventKey k && k.PhysicalKeycode == keycode)
                InputMap.ActionEraseEvent(action, existing);
        }
    }

    public void ResetRun()
    {
        Score = 0;
        Kills = 0;
        Wave = 0;
        EmitSignal(SignalName.ScoreChanged, Score);
    }

    public void AddScore(int amount)
    {
        Score += amount;
        EmitSignal(SignalName.ScoreChanged, Score);
        if (Score > BestScore)
        {
            BestScore = Score;
            EmitSignal(SignalName.BestChanged, BestScore);
        }
    }

    public void RegisterKill()
    {
        Kills += 1;
    }

    public void SaveBest()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("meta", "best", BestScore);
        cfg.Save(SavePath);
    }

    public void LoadBest()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(SavePath) == Error.Ok)
            BestScore = Mathf.Max(0, (int)cfg.GetValue("meta", "best", 0));
        else
            BestScore = 0;
    }
}