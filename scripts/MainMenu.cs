using Godot;
using System.Collections.Generic;

public partial class MainMenu : Control
{
    [Signal] public delegate void SomeSignalEventHandler();

    private Button _playButton;
    private Button _settingsButton;
    private Button _achievementsButton;
    private Button _quitButton;
    private Label _bestLabel;
    private Label _controlsHint;
    private Control _settingsOverlay;
    private CheckButton _wasdToggle;
    private CheckButton _mouseDashToggle;
    private CheckButton _touchToggle;
    private HSlider _masterSlider;
    private HSlider _musicSlider;
    private HSlider _sfxSlider;
    private Label _masterValue;
    private Label _musicValue;
    private Label _sfxValue;
    private CheckButton _fullscreenToggle;
    private Button _resetButton;
    private ConfirmationDialog _resetConfirm;
    private Button _backButton;
    private Button _tabControlsButton;
    private Button _tabAudioButton;
    private Button _tabDisplayButton;
    private Button _tabDataButton;
    private Control _controlsPage;
    private Control _audioPage;
    private Control _displayPage;
    private Control _dataPage;
    private Label _controlsActiveHint;
    private Label _displayStatusLabel;
    private Label _bestScoreValue;
    private Button _audioTestButton;
    private Button _resetDefaultsButton;
    private TextureRect _titleLogo;
    private CheckButton _reduceMotionToggle;
    private Control _achievementsOverlay;
    private Label _achievementsTitle;
    private VBoxContainer _achievementsList;
    private Button _achievementsBack;

    public override void _Ready()
    {
        _playButton = GetNode<Button>("%PlayButton");
        _settingsButton = GetNode<Button>("%SettingsButton");
        _achievementsButton = GetNode<Button>("%AchievementsButton");
        _quitButton = GetNode<Button>("%QuitButton");
        _bestLabel = GetNode<Label>("%BestLabel");
        _controlsHint = GetNode<Label>("%ControlsHint");
        _settingsOverlay = GetNode<Control>("%SettingsOverlay");
        _wasdToggle = GetNode<CheckButton>("%WasdToggle");
        _mouseDashToggle = GetNode<CheckButton>("%MouseDashToggle");
        _touchToggle = GetNode<CheckButton>("%TouchToggle");
        _masterSlider = GetNode<HSlider>("%MasterVolumeSlider");
        _musicSlider = GetNode<HSlider>("%MusicVolumeSlider");
        _sfxSlider = GetNode<HSlider>("%SfxVolumeSlider");
        _masterValue = GetNode<Label>("%MasterVolumeValue");
        _musicValue = GetNode<Label>("%MusicVolumeValue");
        _sfxValue = GetNode<Label>("%SfxVolumeValue");
        _fullscreenToggle = GetNode<CheckButton>("%FullscreenToggle");
        _resetButton = GetNode<Button>("%ResetProgressButton");
        _resetConfirm = GetNode<ConfirmationDialog>("%ResetConfirm");
        _backButton = GetNode<Button>("%BackButton");
        _tabControlsButton = GetNode<Button>("%TabControlsButton");
        _tabAudioButton = GetNode<Button>("%TabAudioButton");
        _tabDisplayButton = GetNode<Button>("%TabDisplayButton");
        _tabDataButton = GetNode<Button>("%TabDataButton");
        _controlsPage = GetNode<Control>("%ControlsPage");
        _audioPage = GetNode<Control>("%AudioPage");
        _displayPage = GetNode<Control>("%DisplayPage");
        _dataPage = GetNode<Control>("%DataPage");
        _controlsActiveHint = GetNode<Label>("%ControlsActiveHint");
        _displayStatusLabel = GetNode<Label>("%DisplayStatusLabel");
        _bestScoreValue = GetNode<Label>("%BestScoreValue");
        _audioTestButton = GetNode<Button>("%AudioTestButton");
        _resetDefaultsButton = GetNode<Button>("%ResetDefaultsButton");
        _titleLogo = GetNode<TextureRect>("%Logo");
        _reduceMotionToggle = GetNode<CheckButton>("%ReduceMotionToggle");
        _achievementsOverlay = GetNode<Control>("%AchievementsOverlay");
        _achievementsTitle = GetNode<Label>("%AchievementsTitle");
        _achievementsList = GetNode<VBoxContainer>("%AchievementsList");
        _achievementsBack = GetNode<Button>("%AchievementsBack");

        _playButton.FocusMode = Control.FocusModeEnum.All;
        _playButton.GrabFocus();
        SetResponsiveLayout();
        GetViewport().SizeChanged += SetResponsiveLayout;

        _wasdToggle.ButtonPressed = GameState.Instance.WasdControls;
        _mouseDashToggle.ButtonPressed = GameState.Instance.MouseDash;
        _touchToggle.ButtonPressed = GameState.Instance.TouchControls;
        _reduceMotionToggle.ButtonPressed = GameState.Instance.ReduceMotion;
        _fullscreenToggle.ButtonPressed = GameState.Instance.Fullscreen;
        _masterSlider.Value = GameState.Instance.MasterVolume;
        _musicSlider.Value = GameState.Instance.MusicVolume;
        _sfxSlider.Value = GameState.Instance.SfxVolume;
        _masterValue.Text = $"{Mathf.RoundToInt(GameState.Instance.MasterVolume * 100)}%";
        _musicValue.Text = $"{Mathf.RoundToInt(GameState.Instance.MusicVolume * 100)}%";
        _sfxValue.Text = $"{Mathf.RoundToInt(GameState.Instance.SfxVolume * 100)}%";

        _playButton.Pressed += OnPlayPressed;
        _settingsButton.Pressed += OpenSettings;
        _achievementsButton.Pressed += OpenAchievements;
        _quitButton.Pressed += OnQuitPressed;
        _backButton.Pressed += CloseSettings;
        _achievementsBack.Pressed += CloseAchievements;
        _wasdToggle.Toggled += OnWasdToggled;
        _mouseDashToggle.Toggled += OnMouseDashToggled;
        _touchToggle.Toggled += OnTouchToggled;
        _reduceMotionToggle.Toggled += OnReduceMotionToggled;
        _masterSlider.ValueChanged += OnMasterVolumeChanged;
        _musicSlider.ValueChanged += OnMusicVolumeChanged;
        _sfxSlider.ValueChanged += OnSfxVolumeChanged;
        _fullscreenToggle.Toggled += OnFullscreenToggled;
        _resetButton.Pressed += OnResetPressed;
        _resetConfirm.Confirmed += OnResetConfirmed;
        _tabControlsButton.Pressed += () => ShowSettingsPage(0);
        _tabAudioButton.Pressed += () => ShowSettingsPage(1);
        _tabDisplayButton.Pressed += () => ShowSettingsPage(2);
        _tabDataButton.Pressed += () => ShowSettingsPage(3);
        _audioTestButton.Pressed += OnAudioTestPressed;
        _resetDefaultsButton.Pressed += OnResetDefaultsPressed;
        ShowSettingsPage(0);
        RefreshSettingsStatus();

        _bestLabel.Text = $"BEST SCORE: {GameState.Instance.BestScore}";
        UpdateControlsHint();
        AnimateTitle();
        Music.Instance.Play("menu");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("pause")) return;
        GetViewport().SetInputAsHandled();
        if (_settingsOverlay.Visible) CloseSettings();
        else if (_achievementsOverlay.Visible) CloseAchievements();
    }

    private void OnPlayPressed() => GetTree().ChangeSceneToFile("res://scenes/game.tscn");
    private void OnQuitPressed() => GetTree().Quit();

    private void SetResponsiveLayout()
    {
        // Simplified - full implementation mirrors GDScript
        var viewportSize = GetViewportRect().Size;
        // ... (layout logic would go here)
    }

    private void OpenSettings() { _bestScoreValue.Text = $"{GameState.Instance.BestScore}"; _settingsOverlay.Visible = true; _tabControlsButton.GrabFocus(); }
    private void CloseSettings() { _settingsOverlay.Visible = false; _settingsButton.GrabFocus(); }

    private void ShowSettingsPage(int index)
    {
        _controlsPage.Visible = index == 0;
        _audioPage.Visible = index == 1;
        _displayPage.Visible = index == 2;
        _dataPage.Visible = index == 3;
        _tabControlsButton.ThemeTypeVariation = index == 0 ? "Primary" : "Ghost";
        _tabAudioButton.ThemeTypeVariation = index == 1 ? "Primary" : "Ghost";
        _tabDisplayButton.ThemeTypeVariation = index == 2 ? "Primary" : "Ghost";
        _tabDataButton.ThemeTypeVariation = index == 3 ? "Primary" : "Ghost";
    }
    private void OpenAchievements() { PopulateAchievements(); _achievementsOverlay.Visible = true; _achievementsBack.GrabFocus(); }
    private void CloseAchievements() { _achievementsOverlay.Visible = false; _achievementsButton.GrabFocus(); }

    private void OnWasdToggled(bool value) { GameState.Instance.SetWasdControls(value); UpdateControlsHint(); }
    private void OnMouseDashToggled(bool value) { GameState.Instance.SetMouseDash(value); UpdateControlsHint(); }
    private void OnTouchToggled(bool value) { GameState.Instance.SetTouchControls(value); UpdateControlsHint(); }
    private void OnReduceMotionToggled(bool value) { GameState.Instance.SetReduceMotion(value); RefreshSettingsStatus(); }
    private void OnMasterVolumeChanged(double value) { GameState.Instance.SetMasterVolume((float)value); _masterValue.Text = $"{Mathf.RoundToInt((float)value * 100)}%"; }
    private void OnMusicVolumeChanged(double value) { GameState.Instance.SetMusicVolume((float)value); _musicValue.Text = $"{Mathf.RoundToInt((float)value * 100)}%"; }
    private void OnSfxVolumeChanged(double value) { GameState.Instance.SetSfxVolume((float)value); _sfxValue.Text = $"{Mathf.RoundToInt((float)value * 100)}%"; }
    private void OnFullscreenToggled(bool value) { GameState.Instance.SetFullscreen(value); RefreshSettingsStatus(); }
    private void OnResetPressed() => _resetConfirm.PopupCentered();
    private void OnResetConfirmed()
    {
        GameState.Instance.ResetProgress();
        _bestLabel.Text = $"BEST SCORE: {GameState.Instance.BestScore}";
        _bestScoreValue.Text = $"{GameState.Instance.BestScore}";
    }

    private void OnAudioTestPressed() => Sfx.Instance.Play("coin");

    private void OnResetDefaultsPressed()
    {
        GameState.Instance.SetWasdControls(true);
        GameState.Instance.SetMouseDash(true);
        GameState.Instance.SetTouchControls(true);
        GameState.Instance.SetReduceMotion(false);
        GameState.Instance.SetFullscreen(false);
        GameState.Instance.SetMasterVolume(1.0f);
        GameState.Instance.SetMusicVolume(1.0f);
        GameState.Instance.SetSfxVolume(1.0f);
        SyncSettingsControls();
        RefreshSettingsStatus();
        UpdateControlsHint();
    }

    private void SyncSettingsControls()
    {
        _wasdToggle.SetPressedNoSignal(GameState.Instance.WasdControls);
        _mouseDashToggle.SetPressedNoSignal(GameState.Instance.MouseDash);
        _touchToggle.SetPressedNoSignal(GameState.Instance.TouchControls);
        _reduceMotionToggle.SetPressedNoSignal(GameState.Instance.ReduceMotion);
        _fullscreenToggle.SetPressedNoSignal(GameState.Instance.Fullscreen);
        _masterSlider.SetValueNoSignal(GameState.Instance.MasterVolume);
        _musicSlider.SetValueNoSignal(GameState.Instance.MusicVolume);
        _sfxSlider.SetValueNoSignal(GameState.Instance.SfxVolume);
        _masterValue.Text = $"{Mathf.RoundToInt(GameState.Instance.MasterVolume * 100)}%";
        _musicValue.Text = $"{Mathf.RoundToInt(GameState.Instance.MusicVolume * 100)}%";
        _sfxValue.Text = $"{Mathf.RoundToInt(GameState.Instance.SfxVolume * 100)}%";
    }

    private void RefreshSettingsStatus()
    {
        string move = GameState.Instance.WasdControls ? "WASD / Arrows" : "Arrows";
        string dash = "Space / Shift";
        if (GameState.Instance.MouseDash) dash += " / Click";
        if (GameState.Instance.TouchControls) dash += " / Touch";
        _controlsActiveHint.Text = $"Active: {move} · {dash}";
        string display = GameState.Instance.Fullscreen ? "Fullscreen" : "Windowed";
        string motion = GameState.Instance.ReduceMotion ? "Reduced motion" : "Full motion";
        _displayStatusLabel.Text = $"{display} · {motion}";
        _bestScoreValue.Text = $"{GameState.Instance.BestScore}";
    }

    private void UpdateControlsHint()
    {
        string move = GameState.Instance.WasdControls ? "WASD / Arrows" : "Arrows";
        string dash = "Space / Shift";
        if (GameState.Instance.MouseDash) dash += " / Click";
        if (GameState.Instance.TouchControls) dash += " / Touch";
        _controlsHint.Text = $"{move} to move   ·   {dash} to dash";
        RefreshSettingsStatus();
    }

    private void PopulateAchievements()
    {
        foreach (var child in _achievementsList.GetChildren())
        {
            _achievementsList.RemoveChild(child);
            child.QueueFree();
        }
        var all = Achievements.Instance.GetAll();
        _achievementsTitle.Text = $"ACHIEVEMENTS   {Achievements.Instance.UnlockedCount()} / {Achievements.Instance.TotalCount()}";
        foreach (var entry in all)
        {
            _achievementsList.AddChild(BuildAchievementRow(entry));
        }
    }

    private Control BuildAchievementRow(Dictionary<string, object> entry)
    {
        bool unlocked = (bool)entry["unlocked"];
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        row.CustomMinimumSize = new Vector2(0, 52);
        if (!unlocked) row.Modulate = new Color(1, 1, 1, 0.55f);

        var icon = new Label { Text = unlocked ? "★" : "○", ThemeTypeVariation = "AchIcon", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        row.AddChild(icon);

        var textBox = new VBoxContainer();
        textBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        textBox.AddThemeConstantOverride("separation", 4);
        var nameLabel = new Label { Text = entry["name"].ToString(), ThemeTypeVariation = "AchName" };
        textBox.AddChild(nameLabel);
        var descLabel = new Label { Text = entry["desc"].ToString(), ThemeTypeVariation = "AchDesc", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        textBox.AddChild(descLabel);
        row.AddChild(textBox);

        var state = new Label { Text = unlocked ? "UNLOCKED" : "LOCKED", ThemeTypeVariation = "AchState", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        row.AddChild(state);
        return row;
    }

    private void AnimateTitle()
    {
        _titleLogo.PivotOffset = _titleLogo.Size * 0.5f;
        var tw = _titleLogo.CreateTween().SetLoops();
        tw.TweenProperty(_titleLogo, "scale", new Vector2(1.03f, 1.03f), 1.5).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenProperty(_titleLogo, "scale", Vector2.One, 1.5).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }
}