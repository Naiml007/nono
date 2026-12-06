using Godot;
using System.Collections.Generic;

public partial class Game : Node2D
{
    [Signal] public delegate void UpgradeChosenEventHandler(string id);

    public const int BossWave = 50;
    public const int BattleTierSize = 5;
    public static readonly Vector2 Arena = new Vector2(1280, 720);
    public const float BossZoom = 1.2f;
    public const float ComboWindow = 3.0f;
    public const int ComboStep = 4;
    public const int CameraProcessPriority = 400;

    private static readonly PackedScene CoinScene = GD.Load<PackedScene>("res://scenes/coin.tscn");
    private static readonly PackedScene EnemyScene = GD.Load<PackedScene>("res://scenes/enemy.tscn");
    private static readonly PackedScene PowerupScene = GD.Load<PackedScene>("res://scenes/power_up.tscn");
    private static readonly PackedScene BossScene = GD.Load<PackedScene>("res://scenes/boss.tscn");

    private GameState _gs => GameState.Instance;
    private Sfx _sfx => Sfx.Instance;
    private Fx _fx => Fx.Instance;
    private Music _music => Music.Instance;
    private Achievements _ach => Achievements.Instance;
    private Debug _debug => Debug.Instance;

    private Player _player;
    private Node2D _enemies;
    private DebrisFieldSpawner _debrisField;
    private Camera2D _camera;
    private Label _scoreLabel;
    private Label _waveLabel;
    private Label _comboLabel;
    private HBoxContainer _hearts;
    private Panel _heartsBacking;
    private TextureRect _shieldIcon;
    private TextureRect _magnetIcon;
    private Label _banner;
    private ColorRect _hitTint;
    private Control _gameOverPanel;
    private Label _finalScore;
    private Label _finalBest;
    private Label _newBest;
    private Button _retryButton;
    private Button _menuButton;
    private Control _upgradePanel;
    private HBoxContainer _upgradeCards;
    private Label _upgradeHint;
    private Control _bossBar;
    private ProgressBar _bossHealth;
    private Node2D _playerCam;
    private Node2D _bossCam;
    private PauseMenu _pausePanel;
    private Button _gameOverMenuButton;
    private Button _pauseResumeButton;
    private Button _pauseMenuButton;
    private TouchControls _touchControls;
    private CanvasLayer _hudCanvas;

    private RandomNumberGenerator _rng = new();
    private int _wave = 0;
    private int _battleTier = 1;
    private int _aliveEnemies = 0;
    private int _combo = 0;
    private float _comboLeft = 0.0f;
    private bool _gameOver = false;
    private bool _pendingWave = false;
    private float _comboWindow = ComboWindow;
    private int _coinValueBonus = 0;
    private readonly List<string> _takenOneOffs = new();
    private readonly Dictionary<string, int> _stackCounts = new();
    private readonly Dictionary<string, int> _repeatCounts = new();
    private Tween _bannerTween;
    private List<string> _currentChoices = new();
    private int _coinsCollected = 0;
    private int _maxComboMult = 0;
    private bool _hitThisWave = false;
    private bool _lowHp = false;
    private Tween _lowHpTween;
    private Texture2D _heartTex;
    private readonly List<TextureRect> _heartRects = new();
    private readonly List<Coin> _coins = new();
    private float _cameraFloor = 1.0f;
    private int _waveEpoch = 0;

    public Player Player => _player;
    public Control BossBar => _bossBar;
    public ProgressBar BossHealth => _bossHealth;
    public Node2D BossCam => _bossCam;

    // Buffs dictionary
    private static readonly Dictionary<string, Dictionary<string, object>> Buffs = new()
    {
        { "speed", new Dictionary<string, object> { { "name", "Speed Boost" }, { "desc", "+20% move speed" }, { "icon", "res://assets/generated/icon_bolt_frame_0.png" }, { "stack", 5 } } },
        { "dash", new Dictionary<string, object> { { "name", "Dash Mastery" }, { "desc", "-25% dash cooldown, +35% dash distance" }, { "icon", "res://assets/generated/icon_swirl_frame_0.png" }, { "stack", 4 } } },
        { "magnet", new Dictionary<string, object> { { "name", "Magnet Coil" }, { "desc", "Permanent magnet radius +110" }, { "icon", "res://assets/generated/powerup_magnet_frame_0.png" }, { "stack", 4 } } },
        { "shield", new Dictionary<string, object> { { "name", "Shield Charge" }, { "desc", "Absorb one hit" }, { "icon", "res://assets/generated/powerup_shield_frame_0.png" }, { "one_off", true } } },
        { "heal", new Dictionary<string, object> { { "name", "Nano Repair" }, { "desc", "Repair +2 HP" }, { "icon", "res://assets/generated/powerup_heart_frame_0.png" }, { "one_off", true } } },
        { "maxhp", new Dictionary<string, object> { { "name", "Overclock" }, { "desc", "+1 max HP and repair 1" }, { "icon", "res://assets/generated/powerup_heart_frame_0.png" }, { "one_off", true } } },
        { "combo", new Dictionary<string, object> { { "name", "Combo Sense" }, { "desc", "Combo window +2.0s" }, { "icon", "res://assets/generated/icon_star_frame_0.png" }, { "stack", 4 } } },
        { "value", new Dictionary<string, object> { { "name", "Coin Value" }, { "desc", "Coins are worth +2 each" }, { "icon", "res://assets/generated/icon_arrow_frame_0.png" }, { "stack", 6 } } },
        { "shock", new Dictionary<string, object> { { "name", "Shockwave" }, { "desc", "Dash blasts enemies nearby" }, { "icon", "res://assets/generated/icon_shock_frame_0.png" }, { "one_off", true } } },
        { "overcharge", new Dictionary<string, object> { { "name", "Overcharge" }, { "desc", "+250 score, +3% move speed" }, { "icon", "res://assets/generated/icon_bolt_frame_0.png" }, { "repeat", true } } },
        { "repair", new Dictionary<string, object> { { "name", "Nano Patch" }, { "desc", "Repair +2 HP (or +150 score if full)" }, { "icon", "res://assets/generated/powerup_heart_frame_0.png" }, { "repeat", true } } },
        { "reserve", new Dictionary<string, object> { { "name", "Reserve Cells" }, { "desc", "Gain a shield (or +250 score if shielded)" }, { "icon", "res://assets/generated/powerup_shield_frame_0.png" }, { "repeat", true } } }
    };

    public override void _Ready()
    {
        _rng.Randomize();
        Engine.TimeScale = 1.0;
        _gs.ResetRun();

        _player = GetNode<Player>("%Player");
        _enemies = GetNode<Node2D>("%Enemies");
        _debrisField = GetNode<DebrisFieldSpawner>("%DebrisFieldSpawner");
        _camera = GetNode<Camera2D>("Camera");
        _scoreLabel = GetNode<Label>("%ScoreLabel");
        _waveLabel = GetNode<Label>("%WaveLabel");
        _comboLabel = GetNode<Label>("%ComboLabel");
        _hearts = GetNode<HBoxContainer>("%Hearts");
        _heartsBacking = GetNode<Panel>("%HeartsBacking");
        _shieldIcon = GetNode<TextureRect>("%ShieldIcon");
        _magnetIcon = GetNode<TextureRect>("%MagnetIcon");
        _banner = GetNode<Label>("%Banner");
        _hitTint = GetNode<ColorRect>("%HitTint");
        _gameOverPanel = GetNode<Control>("%GameOverPanel");
        _finalScore = GetNode<Label>("%FinalScore");
        _finalBest = GetNode<Label>("%FinalBest");
        _newBest = GetNode<Label>("%NewBest");
        _retryButton = GetNode<Button>("%RetryButton");
        _menuButton = GetNode<Button>("%MenuButton");
        _gameOverMenuButton = GetNode<Button>("GameOver/GameOverPanel/Center/Panel/VBox/GameOverMenuButton");
        _pauseResumeButton = GetNode<Button>("%ResumeButton");
        _pauseMenuButton = GetNode<Button>("PauseLayer/PausePanel/Center/PauseSurface/VBox/PauseMenuButton");
        _upgradePanel = GetNode<Control>("%UpgradePanel");
        _upgradeCards = GetNode<HBoxContainer>("%Cards");
        _upgradeHint = GetNode<Label>("%Hint");
        _bossBar = GetNode<Control>("%BossBar");
        _bossHealth = GetNode<ProgressBar>("%BossHealth");
        _playerCam = GetNode<Node2D>("%PlayerCam");
        _bossCam = GetNode<Node2D>("%BossCam");
        _pausePanel = GetNode<PauseMenu>("%PausePanel");
        _touchControls = GetNode<TouchControls>("%TouchControls");
        _hudCanvas = GetNode<CanvasLayer>("HUD");

        _heartTex = GD.Load<Texture2D>("res://assets/generated/powerup_heart_frame_0.png");

        _fx.Setup(this, _camera);

        _upgradePanel.ProcessMode = ProcessModeEnum.Always;
        BuildHearts();
        Wire();
        UpdateHearts();
        UpdatePowerIcons();
        UpdateUI();
        UpdateHudLayout();
        GetViewport().SizeChanged += UpdateHudLayout;

        ProcessPriority = CameraProcessPriority;
        ApplyCameraBounds();
        GetViewport().SizeChanged += ApplyCameraBounds;

        _debug.Register(this);
        _music.Play("battle");
        StartWave(1);
    }

    public override void _ExitTree()
    {
        _debug.Unregister(this);
        if (_fx._world == this)
            _fx.Setup(null, null);
    }

    public override void _Process(double delta)
    {
        EnforceCameraFloor();
        if (_gameOver) return;
        TickCombo((float)delta);
        TickMagnet((float)delta);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_gameOver || _upgradePanel.Visible) return;
        if (@event.IsActionPressed("pause"))
        {
            GetViewport().SetInputAsHandled();
            SetPaused(true);
        }
    }

    public override void _Notification(int what)
    {
        if (what == (int)DisplayServer.WindowEvent.FocusIn && GetTree().Paused && _pausePanel != null && _pausePanel.Visible)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            _pauseResumeButton?.CallDeferred("grab_focus");
        }
    }

    // Simplified implementations - full game logic would mirror game.gd
    // This is a compilation-ready skeleton that preserves the structure

    public void DebugGotoWave(int n) { if (_gameOver) return; _waveEpoch++; _pendingWave = false; ClearEnemiesNow(); StartWave(Mathf.Clamp(n, 1, BossWave)); }
    public void DebugSkipWave() { if (_gameOver) return; _waveEpoch++; _pendingWave = false; ClearEnemiesNow(); StartWave(Mathf.Min(_wave + 1, BossWave)); }
    public void DebugKillAllEnemies()
    {
        foreach (var node in GetTree().GetNodesInGroup("enemies")) { if (node is Enemy e && IsInstanceValid(e)) e.Die(false); }
        foreach (var node in GetTree().GetNodesInGroup("boss")) { if (node is Boss b && IsInstanceValid(b)) b.Die(false); }
    }
    public void DebugResetRun()
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        if (GetTree().CurrentScene == this) { GetTree().ReloadCurrentScene(); return; }
        _waveEpoch++;
        _gs.ResetRun();
        ClearEnemiesNow();
        ClearLeftoverPowerups();
        ClearLeftoverCoins();
        _pendingWave = false;
        _gameOver = false;
        _gameOverPanel.Visible = false;
        _player.Hp = _player.MaxHp;
        _player.HasShield = false;
        _player.MagnetLeft = 0.0f;
        _player.EmitSignal(Player.SignalName.ShieldChanged, false);
        UpdatePowerIcons();
        StartWave(1);
    }

    public Rect2 ArenaRect() => new Rect2(Vector2.Zero, Arena);

    private void Wire()
    {
        _menuButton.Pressed += ToMenu;
        _retryButton.Pressed += Retry;
        _gameOverMenuButton.Pressed += ToMenu;
        _pauseResumeButton.Pressed += OnResumePressed;
        _pauseMenuButton.Pressed += ToMenu;
        _pausePanel.ResumeRequested += OnResumePressed;
        _gs.ScoreChanged += OnScoreChanged;
        _player.HealthChanged += OnHealthChanged;
        _player.ShieldChanged += OnShieldChanged;
        _player.MagnetChanged += OnMagnetChanged;
        _player.TookHit += OnPlayerHit;
        _player.Died += OnPlayerDied;
        _touchControls.DashPressed += _player.TryDash;
        _touchControls.PauseRequested += OnTouchPauseRequested;
    }

    private void SetPaused(bool paused)
    {
        GetTree().Paused = paused;
        _pausePanel.Visible = paused;
        if (_touchControls != null) _touchControls.SetControlsEnabled(!paused);
        if (paused)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
            _pauseResumeButton?.CallDeferred("grab_focus");
        }
    }

    private void OnResumePressed() => SetPaused(false);
    private void OnTouchPauseRequested() { if (_gameOver || _upgradePanel.Visible) return; SetPaused(true); }

    private void StartWave(int n)
    {
        ClearLeftoverHearts();
        ClearLeftoverCoins();
        ClearLeftoverPowerups();
        if (n == BossWave) { StartBossWave(); return; }
        _wave = n;
        _gs.Wave = n;
        _hitThisWave = false;
        if (_wave >= 10) _ach.Unlock("wave_10");
        if (_wave >= 25) _ach.Unlock("wave_25");
        ShowBanner($"WAVE {n}");
        _sfx.Play("wave");
        ScatterCoins();
        int count = Mathf.Min(2 + n, 24);
        _aliveEnemies = count;
        for (int i = 0; i < count; i++)
            SpawnEnemyLater(i * 0.35f + _rng.RandfRange(0.0f, 0.2f), _waveEpoch);
        UpdateUI();
        MaybeSwitchBattleTier();
    }

    private void SpawnEnemyLater(float delay, int epoch)
    {
        var t = GetTree().CreateTimer(delay);
        t.Timeout += () =>
        {
            if (_gameOver || !IsInsideTree() || epoch != _waveEpoch) return;
            SpawnEnemy();
        };
    }

    private void SpawnEnemy()
    {
        var e = EnemyScene.Instantiate<Enemy>();
        e.Speed = Mathf.Min(120.0f + _wave * 8.0f, 210.0f);
        e.GlobalPosition = EdgeSpawnPos();
        e.Died += OnEnemyDied;
        _enemies.AddChild(e);
    }

    private Vector2 EdgeSpawnPos()
    {
        int edge = _rng.RandiRange(0, 3);
        switch (edge)
        {
            case 0: return new Vector2(_rng.RandfRange(0, Arena.X), -40);
            case 1: return new Vector2(_rng.RandfRange(0, Arena.X), Arena.Y + 40);
            case 2: return new Vector2(-40, _rng.RandfRange(0, Arena.Y));
            default: return new Vector2(Arena.X + 40, _rng.RandfRange(0, Arena.Y));
        }
    }

    public void StartBossWave()
    {
        _wave = BossWave;
        _gs.Wave = BossWave;
        _hitThisWave = false;
        ShowBanner("WAVE 50 — BOSS");
        _music.Play("boss");
        _sfx.Play("wave");
        ScatterCoins();
        _aliveEnemies = 1;
        SpawnBoss();
        UpdateUI();
    }

    private void SpawnBoss()
    {
        var b = BossScene.Instantiate<Boss>();
        b.GlobalPosition = new Vector2(Arena.X * 0.5f, -70);
        b.BossDied += (Boss boss) => OnBossDied(boss);
        b.HealthChanged += OnBossHealthChanged;
        _enemies.AddChild(b);
        ShowBossUI(b);
        if (_bossCam != null) _bossCam.Set("priority", 40);
        _fx.Burst(b.GlobalPosition, new Color(1, 0.5f, 0.2f), 40, 420, 0.8f, 1.4f);
        _fx.ScreenFlash(new Color(1, 0.42f, 0.18f), 0.10f, 0.26f);
        _fx.ZoomPunch(0.055f, 0.24f);
        _fx.Shake(7, 0.32f);
        _fx.Ring(b.GlobalPosition, new Color(1, 0.48f, 0.2f, 0.9f), 120, 5, 0.42f);
    }

    private void OnBossHealthChanged(int current, int maxHp)
    {
        if (_bossBar.Visible) { _bossHealth.MaxValue = maxHp; _bossHealth.Value = current; }
    }

    private void ShowBossUI(Boss boss)
    {
        _fx.AimLine(boss.GlobalPosition, _player.GlobalPosition, new Color(1, 0.34f, 0.23f, 0.7f), 0.5f);
        _fx.Ring(boss.GlobalPosition, new Color(1, 0.45f, 0.2f, 0.65f), 160, 3, 0.65f);
        _bossBar.Visible = true;
        _bossHealth.MaxValue = boss.MaxHp;
        _bossHealth.Value = boss.Hp;
    }

    private void HideBossUI() => _bossBar.Visible = false;
    private void ResetBossCam() { if (_bossCam != null) _bossCam.Set("priority", 0); }

    private void OnBossDied(Boss boss)
    {
        _aliveEnemies--;
        HideBossUI();
        ResetBossCam();
        _music.PlayBattleTier(_battleTier);
        MaybeDropPowerup(boss.GlobalPosition);
        MaybeDropPowerup(boss.GlobalPosition + new Vector2(26, -22));
        _gs.AddScore(500);
        _fx.Popup(boss.GlobalPosition, "+500", new Color(1, 0.7f, 0.3f), 30);
        _fx.ScreenFlash(new Color(1, 0.56f, 0.18f), 0.16f, 0.32f);
        _fx.ZoomPunch(0.07f, 0.3f);
        _fx.Vignette(false);
        if (boss.SoloAttackerId() != -1) _ach.Unlock("let_me_solo_her");
        if (_aliveEnemies <= 0 && !_gameOver && !_pendingWave)
        {
            MaybeUnlockUntouchable();
            _pendingWave = true;
            StartNextWave();
        }
    }

    public void ClearLeftoverHearts() { foreach (var node in GetTree().GetNodesInGroup("heart_pickup")) if (IsInstanceValid(node)) node.QueueFree(); }
    private void ClearLeftoverCoins() { foreach (var node in GetTree().GetNodesInGroup("coins")) if (IsInstanceValid(node)) node.QueueFree(); }
    public void ClearLeftoverPowerups() { foreach (var node in GetTree().GetNodesInGroup("powerups")) if (IsInstanceValid(node)) node.QueueFree(); }

    private void OnEnemyDied(Enemy e)
    {
        _aliveEnemies--;
        MaybeDropPowerup(e.GlobalPosition);
        if (_aliveEnemies <= 0 && !_gameOver && !_pendingWave)
        {
            MaybeUnlockUntouchable();
            _pendingWave = true;
            StartNextWave();
        }
    }

    private void MaybeUnlockUntouchable() { if (_wave >= 2 && !_hitThisWave) _ach.Unlock("untouchable"); }

    private async void StartNextWave()
    {
        int epoch = _waveEpoch;
        await ToSignal(GetTree().CreateTimer(1.0f), SceneTreeTimer.SignalName.Timeout);
        if (_gameOver || !IsInsideTree() || epoch != _waveEpoch) return;
        _pendingWave = false;
        await OfferUpgrades();
        if (_gameOver || !IsInsideTree() || epoch != _waveEpoch) return;
        StartWave(_wave + 1);
    }

    private void MaybeSwitchBattleTier()
    {
        if (_wave >= BossWave) return;
        int tier = Mathf.Clamp(1 + Mathf.FloorToInt((float)(_wave - 1) / BattleTierSize), 1, 10);
        if (tier != _battleTier) { _battleTier = tier; _music.PlayBattleTier(tier); }
    }

    private int BattleTierForWave(int n) => Mathf.Clamp(1 + Mathf.FloorToInt((float)(n - 1) / BattleTierSize), 1, 10);

    private void ApplyCameraBounds()
    {
        Vector2 view = GetViewport().GetVisibleRect().Size;
        float floorZoom = 1.0f;
        if (view.X > 0 && view.Y > 0) floorZoom = Mathf.Max(view.X / Arena.X, view.Y / Arena.Y);
        _cameraFloor = Mathf.Max(floorZoom, 1.0f);
        _playerCam.Set("zoom", new Vector2(_cameraFloor, _cameraFloor));
        _bossCam.Set("zoom", new Vector2(BossZoom * _cameraFloor, BossZoom * _cameraFloor));
        ApplyHostLimits();
        foreach (var pcam in new[] { _playerCam, _bossCam })
        {
            pcam.Set("limit_left", 0); pcam.Set("limit_top", 0);
            pcam.Set("limit_right", (int)Arena.X); pcam.Set("limit_bottom", (int)Arena.Y);
        }
        EnforceCameraFloor();
    }

    private void ApplyHostLimits() { _camera.LimitLeft = 0; _camera.LimitTop = 0; _camera.LimitRight = (int)Arena.X; _camera.LimitBottom = (int)Arena.Y; }
    private void EnforceCameraFloor()
    {
        if (_camera.Zoom.X >= _cameraFloor && _camera.Zoom.Y >= _cameraFloor) return;
        Vector2 z = _camera.Zoom;
        if (z.X < _cameraFloor) z.X = _cameraFloor;
        if (z.Y < _cameraFloor) z.Y = _cameraFloor;
        _camera.Zoom = z;
    }

    private void ClearEnemiesNow()
    {
        foreach (var node in GetTree().GetNodesInGroup("enemies")) if (IsInstanceValid(node)) node.QueueFree();
        foreach (var node in GetTree().GetNodesInGroup("boss")) if (IsInstanceValid(node)) node.QueueFree();
        _aliveEnemies = 0;
    }

    private void ScatterCoins()
    {
        _debrisField.CoinPrefab = CoinScene;
        _debrisField.CellSize = 140;
        _debrisField.MaxJitter = 44;
        _debrisField.SpawnDensity = 0.5f;
        _debrisField.GenerateDebrisField((int)Arena.X, (int)Arena.Y);
        _coins.Clear();
        foreach (var node in GetTree().GetNodesInGroup("coins"))
        {
            if (node is Coin c)
            {
                _coins.Add(c);
                if (!c.IsConnected(Coin.SignalName.Collected, Callable.From<Coin>(OnCoinCollected)))
                    c.Collected += OnCoinCollected;
            }
        }
    }

    private void OnCoinCollected(Coin c)
    {
        int prevMult = ComboMultiplier();
        _combo++;
        _comboLeft = _comboWindow;
        int mult = ComboMultiplier();
        int pts = (1 + _coinValueBonus) * mult;
        _gs.AddScore(pts);
        UpdateComboUI();
        _fx.Burst(c.GlobalPosition, new Color(1, 0.85f, 0.25f), 6, 150, 0.35f, 0.7f);
        _fx.Ring(c.GlobalPosition, new Color(1, 0.82f, 0.22f, 0.8f), 30, 2, 0.16f);
        _fx.Popup(c.GlobalPosition, $"+{pts}", new Color(1, 0.85f, 0.25f), 22);
        _sfx.Play("coin", _rng.RandfRange(0.92f, 1.2f));
        if (mult > prevMult && mult >= 2)
        {
            _maxComboMult = Mathf.Max(_maxComboMult, mult);
            _fx.Popup(_player.GlobalPosition + new Vector2(0, -48), $"COMBO x{mult}!", new Color(1, 0.62f, 0.2f), 30);
            _fx.Burst(_player.GlobalPosition, new Color(1, 0.62f, 0.2f), 14, 260, 0.5f, 1.0f);
            _fx.Ring(_player.GlobalPosition, new Color(1, 0.62f, 0.2f, 0.9f), 72, 3, 0.24f);
            _fx.Hitstop(0.035f);
            _fx.Shake(3, 0.12f);
            _sfx.Play("powerup", 1.05f + 0.08f * mult);
            if (_maxComboMult >= 5) _ach.Unlock("combo_x5");
        }
        _coinsCollected++;
        _coins.Remove(c);
        if (_coinsCollected >= 100) _ach.Unlock("coins_100");
        UpdateUI();
    }

    private int ComboMultiplier() => Mathf.Min(1 + _combo / ComboStep, 5);

    private void TickCombo(float delta)
    {
        if (_combo > 0) { _comboLeft -= delta; if (_comboLeft <= 0) { _combo = 0; UpdateComboUI(); } }
    }

    private void UpdateComboUI()
    {
        int mult = ComboMultiplier();
        if (_combo > 0 && mult > 1)
        {
            string label = $"COMBO x{mult}";
            bool steppedUp = _comboLabel.Text != label;
            _comboLabel.Text = label;
            _comboLabel.Modulate = new Color(1, 0.62f, 0.2f);
            if (steppedUp)
            {
                _comboLabel.PivotOffset = _comboLabel.Size * 0.5f;
                _comboLabel.Scale = new Vector2(1.25f, 1.25f);
                var tw = _comboLabel.CreateTween();
                tw.TweenProperty(_comboLabel, "scale", Vector2.One, 0.25f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            }
        }
        else { _comboLabel.Text = ""; _comboLabel.Scale = Vector2.One; }
    }

    private void TickMagnet(float delta)
    {
        if (_player.MagnetLeft <= 0) return;
        float radius = _player.EffectiveMagnetRadius();
        if (radius <= 0) return;
        float radiusSq = radius * radius;
        Vector2 target = _player.GlobalPosition;
        foreach (var coinRef in _coins)
        {
            if (!IsInstanceValid(coinRef)) continue;
            Vector2 offset = target - coinRef.GlobalPosition;
            float distSq = offset.LengthSquared();
            if (distSq < radiusSq && distSq > 1.0f)
                coinRef.GlobalPosition = coinRef.GlobalPosition.MoveToward(target, 640.0f * delta);
        }
    }

    private void MaybeDropPowerup(Vector2 at)
    {
        float roll = _rng.Randf();
        if (roll < 0.12f) DropPowerup(at, PowerUp.Type.Magnet);
        else if (roll < 0.22f) DropPowerup(at, PowerUp.Type.Shield);
        else if (roll < 0.29f) DropPowerup(at, PowerUp.Type.Heart);
    }

    private void DropPowerup(Vector2 at, PowerUp.Type type)
    {
        if (_gameOver || !IsInstanceValid(_enemies)) return;

        var p = PowerupScene.Instantiate<PowerUp>();
        p.TypeValue = type;
        p.GlobalPosition = at;
        p.Collected += OnPowerCollected;
        _enemies.CallDeferred("add_child", p);
        _sfx.Play("powerup");
    }

    private void OnPowerCollected(PowerUp p)
    {
        _fx.Burst(p.GlobalPosition, new Color(0.4f, 0.9f, 1.0f), 12, 220, 0.5f, 1.1f);
        _sfx.Play("powerup");
        switch (p.TypeValue)
        {
            case PowerUp.Type.Magnet: _player.MagnetLeft = 9.0f; _player.EmitSignal(Player.SignalName.MagnetChanged, true); _fx.Popup(p.GlobalPosition, "MAGNET!", new Color(0.4f, 0.9f, 1.0f), 26); break;
            case PowerUp.Type.Shield: _player.HasShield = true; _player.EmitSignal(Player.SignalName.ShieldChanged, true); _fx.Popup(p.GlobalPosition, "SHIELD!", new Color(0.4f, 1.0f, 0.85f), 26); break;
            case PowerUp.Type.Heart: _player.Heal(2); _fx.Popup(p.GlobalPosition, "+2 HP", new Color(1, 0.4f, 0.55f), 26); break;
        }
        UpdatePowerIcons();
    }

    private async System.Threading.Tasks.Task OfferUpgrades()
    {
        _currentChoices = PickUpgradeChoices();
        if (_currentChoices.Count == 0) return;
        ShowUpgradePanel(_currentChoices);
        GetTree().Paused = true;
        if (_touchControls != null) _touchControls.SetControlsEnabled(false);
        var result = await ToSignal(this, SignalName.UpgradeChosen);
        string id = ((Godot.Variant[])result)[0].ToString();
        if (!IsInsideTree()) return;
        HideUpgradePanel();
        GetTree().Paused = false;
        if (_gameOver) return;
        if (_touchControls != null) _touchControls.SetControlsEnabled(true);
        ApplyBuff(id);
    }

    private List<string> PickUpgradeChoices()
    {
        var pool = new List<string>();
        foreach (var id in Buffs.Keys)
        {
            var meta = Buffs[id];
            if (meta.ContainsKey("repeat") && (bool)meta["repeat"]) { pool.Add(id); continue; }
            if (meta.ContainsKey("one_off") && _takenOneOffs.Contains(id)) continue;
            if (meta.ContainsKey("stack") && _stackCounts.GetValueOrDefault(id, 0) >= (int)meta["stack"]) continue;
            pool.Add(id);
        }
        // Shuffle
        for (int i = pool.Count - 1; i > 0; i--) { int j = _rng.RandiRange(0, i); (pool[i], pool[j]) = (pool[j], pool[i]); }
        var choices = new List<string>();
        while (choices.Count < 3 && pool.Count > 0)
        {
            int lastIndex = pool.Count - 1;
            choices.Add(pool[lastIndex]);
            pool.RemoveAt(lastIndex);
        }
        return choices;
    }

    private void ShowUpgradePanel(List<string> choices)
    {
        foreach (var child in _upgradeCards.GetChildren()) child.QueueFree();
        foreach (var id in choices) _upgradeCards.AddChild(BuildCard(id));
        if (choices.Count >= 3) _upgradeHint.Text = "Press 1 / 2 / 3 or click to choose";
        else
        {
            var keys = new List<string>();
            for (int i = 0; i < choices.Count; i++) keys.Add((i + 1).ToString());
            _upgradeHint.Text = $"Press {string.Join(" / ", keys)} or click to choose";
        }
        _upgradePanel.Visible = true;
    }

    private void HideUpgradePanel() { _upgradePanel.Visible = false; foreach (var child in _upgradeCards.GetChildren()) child.QueueFree(); }

    private Button BuildCard(string id)
    {
        var meta = Buffs[id];
        var btn = new Button { CustomMinimumSize = new Vector2(230, 300), FocusMode = Control.FocusModeEnum.All, ThemeTypeVariation = "Card" };
        var box = new VBoxContainer();
        box.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        box.Alignment = BoxContainer.AlignmentMode.Center;
        box.AddThemeConstantOverride("separation", 12);
        var icon = new TextureRect { Texture = GD.Load<Texture2D>((string)meta["icon"]), CustomMinimumSize = new Vector2(64, 64), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        box.AddChild(icon);
        var nameLabel = new Label { Text = (string)meta["name"], HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "Heading" };
        box.AddChild(nameLabel);
        var descLabel = new Label { Text = (string)meta["desc"], HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, ThemeTypeVariation = "Small" };
        box.AddChild(descLabel);
        var chip = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        if (meta.ContainsKey("one_off")) { chip.Text = "ONCE PER RUN"; chip.ThemeTypeVariation = "ChipOnce"; }
        else if (meta.ContainsKey("repeat") && (bool)meta["repeat"]) { chip.Text = $"REPEATABLE  (taken {_repeatCounts.GetValueOrDefault(id, 0)})"; chip.ThemeTypeVariation = "ChipRepeat"; }
        else { int used = _stackCounts.GetValueOrDefault(id, 0); chip.Text = $"STACK  {used + 1} / {(int)meta["stack"]}"; chip.ThemeTypeVariation = "ChipStack"; }
        box.AddChild(chip);
        btn.AddChild(box);
        btn.Pressed += () => OnUpgradeChosen(id);
        return btn;
    }

    private void OnUpgradeChosen(string id)
    {
        if (!GetTree().Paused) return;
        EmitSignal(SignalName.UpgradeChosen, id);
    }

    private void ApplyBuff(string id)
    {
        var meta = Buffs[id];
        _sfx.Play("powerup");
        _fx.Popup(_player.GlobalPosition, (string)meta["name"], new Color(0.55f, 0.9f, 1.0f), 24);
        switch (id)
        {
            case "speed": _player.SpeedMult *= 1.20f; break;
            case "dash": _player.DashCdMult *= 0.75f; _player.DashSpeedMult *= 1.35f; break;
            case "magnet": _player.MagnetRadiusBonus += 110; break;
            case "shield": _player.HasShield = true; _player.EmitSignal(Player.SignalName.ShieldChanged, true); break;
            case "heal": _player.Heal(2); break;
            case "maxhp": _player.IncreaseMaxHp(1); BuildHearts(); break;
            case "combo": _comboWindow += 2.0f; break;
            case "value": _coinValueBonus += 2; break;
            case "shock": _player.Shockwave = true; break;
            case "overcharge": _gs.AddScore(250); _player.SpeedMult = Mathf.Min(_player.SpeedMult * 1.03f, 2.6f); break;
            case "repair": if (_player.Hp < _player.MaxHp) _player.Heal(2); else _gs.AddScore(150); break;
            case "reserve": if (!_player.HasShield) { _player.HasShield = true; _player.EmitSignal(Player.SignalName.ShieldChanged, true); } else _gs.AddScore(250); break;
        }
        if (meta.ContainsKey("one_off")) _takenOneOffs.Add(id);
        else if (meta.ContainsKey("repeat") && (bool)meta["repeat"]) _repeatCounts[id] = _repeatCounts.GetValueOrDefault(id, 0) + 1;
        else _stackCounts[id] = _stackCounts.GetValueOrDefault(id, 0) + 1;
        UpdatePowerIcons();
        UpdateHearts();
    }

    private void OnPlayerHit()
    {
        _combo = 0;
        _hitThisWave = true;
        UpdateComboUI();
        FlashTint();
        _sfx.Play("hurt");
        _fx.Shake(8, 0.25f);
        _fx.Hitstop(0.12f);
    }

    private async void OnPlayerDied()
    {
        _gameOver = true;
        ResetBossCam();
        _touchControls.SetControlsEnabled(false);
        _fx.Burst(_player.GlobalPosition, new Color(1, 0.5f, 0.3f), 42, 460, 1.0f, 1.8f);
        _fx.Shake(16, 0.5f);
        _fx.Hitstop(0.28f);
        _sfx.Play("gameover");
        _music.Play("gameover");
        bool isNewBest = _gs.Score > 0 && _gs.Score >= _gs.BestScore;
        _gs.SaveBest();
        await ToSignal(GetTree().CreateTimer(0.8f), SceneTreeTimer.SignalName.Timeout);
        if (!IsInsideTree()) return;
        _gameOverPanel.Visible = true;
        GetTree().Paused = true;
        _finalScore.Text = $"Score: {_gs.Score}";
        _finalBest.Text = $"Best: {_gs.BestScore}";
        _newBest.Visible = isNewBest;
    }

    private void FlashTint()
    {
        _hitTint.Color = new Color(_hitTint.Color.R, _hitTint.Color.G, _hitTint.Color.B, 0.4f);
        var tw = _hitTint.CreateTween();
        tw.TweenProperty(_hitTint, "color:a", 0.0f, 0.45f);
    }

    private void BuildHearts()
    {
        foreach (var child in _hearts.GetChildren()) { _hearts.RemoveChild(child); child.QueueFree(); }
        _heartRects.Clear();
        for (int i = 0; i < _player.MaxHp; i++)
        {
            var rect = new TextureRect { Texture = _heartTex, CustomMinimumSize = new Vector2(26, 26), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            _hearts.AddChild(rect);
            _heartRects.Add(rect);
        }
    }

    private void OnHealthChanged(int current, int maxHp) => UpdateHearts();

    private void UpdateHearts()
    {
        for (int i = 0; i < _heartRects.Count; i++)
            _heartRects[i].Modulate = i < _player.Hp ? Colors.White : new Color(1, 1, 1, 0.22f);
        SetLowHp(_player.Hp <= 1);
    }

    private void SetLowHp(bool low)
    {
        if (low == _lowHp) return;
        _lowHp = low;
        if (_lowHpTween != null && _lowHpTween.IsValid()) _lowHpTween.Kill();
        if (low)
        {
            _heartsBacking.PivotOffset = _heartsBacking.Size * 0.5f;
            _lowHpTween = _heartsBacking.CreateTween().SetLoops();
            _lowHpTween.SetParallel(true);
            _lowHpTween.TweenProperty(_heartsBacking, "modulate", new Color(1, 0.45f, 0.4f, 1), 0.35f);
            _lowHpTween.TweenProperty(_heartsBacking, "scale", new Vector2(1.06f, 1.06f), 0.35f);
            _lowHpTween.Chain().SetParallel(true);
            _lowHpTween.TweenProperty(_heartsBacking, "modulate", Colors.White, 0.35f);
            _lowHpTween.TweenProperty(_heartsBacking, "scale", Vector2.One, 0.35f);
        }
        else { _heartsBacking.Modulate = Colors.White; _heartsBacking.Scale = Vector2.One; }
    }

    private void OnShieldChanged(bool active) => UpdatePowerIcons();
    private void OnMagnetChanged(bool active) => UpdatePowerIcons();

    private void UpdatePowerIcons()
    {
        _shieldIcon.Visible = _player.HasShield;
        _magnetIcon.Visible = _player.MagnetLeft > 0;
    }

    private void OnScoreChanged(int newScore) => UpdateUI();

    private void UpdateHudLayout() { if (!IsNodeReady()) return; GameUILayout.Apply(_hudCanvas, GetViewportRect().Size); }

    private void UpdateUI() { _scoreLabel.Text = $"Score: {_gs.Score}"; _waveLabel.Text = $"Wave: {_wave}"; }

    private void ShowBanner(string text)
    {
        _banner.Text = text;
        _banner.Modulate = new Color(1, 1, 1, 0);
        _banner.Scale = new Vector2(0.6f, 0.6f);
        _banner.Visible = true;
        if (_bannerTween != null && _bannerTween.IsValid()) _bannerTween.Kill();
        var tw = _banner.CreateTween();
        _bannerTween = tw;
        tw.SetParallel(true);
        tw.TweenProperty(_banner, "modulate:a", 1.0f, 0.15f);
        tw.TweenProperty(_banner, "scale", Vector2.One, 0.28f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.Chain().TweenInterval(0.7);
        tw.TweenProperty(_banner, "modulate:a", 0.0f, 0.2f);
        tw.TweenCallback(Callable.From(() => _banner.Visible = false));
    }

    private void Retry()
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        GetTree().ReloadCurrentScene();
    }

    private void ToMenu()
    {
        Engine.TimeScale = 1.0;
        SetPaused(false);
        GetTree().ChangeSceneToFile("res://scenes/main_menu.tscn");
    }

}
