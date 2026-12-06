using Godot;

public partial class Player : CharacterBody2D
{
    [Signal] public delegate void HealthChangedEventHandler(int current, int maxHp);
    [Signal] public delegate void ShieldChangedEventHandler(bool active);
    [Signal] public delegate void MagnetChangedEventHandler(bool active);
    [Signal] public delegate void DiedEventHandler();
    [Signal] public delegate void TookHitEventHandler();

    public static readonly Vector2 Arena = new Vector2(1280, 720);

    [Export] public float Speed { get; set; } = 250.0f;
    [Export] public float DashSpeed { get; set; } = 820.0f;
    [Export] public float DashTime { get; set; } = 0.14f;
    [Export] public float DashCooldown { get; set; } = 1.0f;
    [Export] public float InvulnTime { get; set; } = 1.4f;
    [Export] public float MagnetRadius { get; set; } = 250.0f;

    public int MaxHp { get; set; } = 4;
    public int Hp { get; set; } = 4;
    public bool HasShield { get; set; } = false;
    public float MagnetLeft { get; set; } = 0.0f;
    public bool IsDashing { get; set; } = false;

    // Persistent buffs
    public float SpeedMult { get; set; } = 1.0f;
    public float DashCdMult { get; set; } = 1.0f;
    public float DashSpeedMult { get; set; } = 1.0f;
    public float MagnetRadiusBonus { get; set; } = 0.0f;
    public bool Shockwave { get; set; } = false;

    public bool DebugGod { get; set; } = false;

    public float InvulnLeft { get => _invulnLeft; set => _invulnLeft = value; }
    public Vector2 Facing { get => _facing; set => _facing = value; }

    private Vector2 _facing = Vector2.Right;
    private Vector2 _dashDir = Vector2.Right;
    private float _dashLeft = 0.0f;
    private float _cdLeft = 0.0f;
    private float _invulnLeft = 0.0f;
    private float _flash = 0.0f;
    private float _hurtFlash = 0.0f;
    private float _trailAcc = 0.0f;
    private bool _dead = false;

    private Sprite2D _sprite;

    public override void _Ready()
    {
        MotionMode = MotionModeEnum.Floating;
        _sprite = GetNode<Sprite2D>("Sprite2D");
        EmitSignal(SignalName.HealthChanged, Hp, MaxHp);
        EmitSignal(SignalName.ShieldChanged, false);
    }

    public override void _PhysicsProcess(double delta)
    {
        float d = (float)delta;
        if (IsDashing)
        {
            _dashLeft -= d;
            Velocity = _dashDir * DashSpeed * DashSpeedMult;
            _trailAcc += d;
            if (_trailAcc > 0.025f)
            {
                _trailAcc = 0.0f;
                Fx.Instance.Afterimage(_sprite.Texture, GlobalPosition, _sprite.GlobalRotation, _sprite.GlobalScale, new Color(0.35f, 0.85f, 1.0f, 0.42f), 0.14f);
            }
            if (_dashLeft <= 0.0f)
            {
                IsDashing = false;
                Velocity = Vector2.Zero;
            }
        }
        else
        {
            _cdLeft = Mathf.Max(_cdLeft - d, 0.0f);
            Vector2 input = Input.GetVector("move_left", "move_right", "move_up", "move_down");
            if (input != Vector2.Zero)
                _facing = input;
            Velocity = input * Speed * SpeedMult;
            if (CanDash() && Input.IsActionJustPressed("dash"))
                TryDash();
        }
        MoveAndSlide();
        ClampToScreen();
        Tick(d);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed &&
            mb.ButtonIndex == MouseButton.Left && GameState.Instance.MouseDash)
        {
            TryDash();
        }
    }

    private bool CanDash()
    {
        return (DebugGod || _cdLeft <= 0.0f) && !IsDashing;
    }

    public void TryDash()
    {
        TryDashInternal();
    }

    private void TryDashInternal()
    {
        if (_dead || !CanDash()) return;
        IsDashing = true;
        _dashDir = _facing.Normalized();
        _dashLeft = DashTime;
        _cdLeft = DashCooldown * DashCdMult;
        _invulnLeft = Mathf.Max(_invulnLeft, DashTime + 0.05f);
        Sfx.Instance.Play("dash");
        Fx.Instance.Shake(4.0f, 0.15f);
        Fx.Instance.Flash(GlobalPosition, new Color(0.4f, 0.9f, 1.0f), 0.7f, 0.10f);
        Fx.Instance.Ring(GlobalPosition, new Color(0.4f, 0.9f, 1.0f, 0.8f), 42.0f, 3.0f, 0.18f);
        Fx.Instance.Burst(GlobalPosition, new Color(0.4f, 0.9f, 1.0f), 10, 200, 0.45f, 1.0f);
        if (Shockwave)
        {
            foreach (var node in GetTree().GetNodesInGroup("enemies"))
            {
                if (node is Enemy e && IsInstanceValid(e) && e.GlobalPosition.DistanceTo(GlobalPosition) <= 95.0f)
                    e.Die(true);
            }
            foreach (var node in GetTree().GetNodesInGroup("boss"))
            {
                if (node is Boss b && IsInstanceValid(b) && b.GlobalPosition.DistanceTo(GlobalPosition) <= 95.0f)
                    b.TakeDamage(3, SourceId());
            }
            Fx.Instance.Burst(GlobalPosition, new Color(0.5f, 0.85f, 1.0f), 26, 340, 0.5f, 1.5f);
            Fx.Instance.Ring(GlobalPosition, new Color(0.4f, 0.85f, 1.0f, 0.9f), 100.0f, 5.0f, 0.3f);
            Fx.Instance.Hitstop(0.045f);
            Fx.Instance.Shake(7.0f, 0.22f);
        }
    }

    public void OnEnemyContact(Enemy enemy)
    {
        if (_dead) return;
        if (enemy is Boss)
        {
            if (!IsDashing && _invulnLeft <= 0.0f)
                ApplyBossDamage();
            return;
        }
        if (IsInvulnerable())
        {
            enemy.Die(IsDashing || DebugGod);
            return;
        }
        if (HasShield)
        {
            HasShield = false;
            EmitSignal(SignalName.ShieldChanged, false);
            _invulnLeft = 0.8f;
            _hurtFlash = 0.18f;
            Sfx.Instance.Play("powerup");
            Fx.Instance.Ring(GlobalPosition, new Color(0.35f, 1.0f, 0.78f, 0.9f), 48.0f, 3.0f, 0.2f);
            Fx.Instance.Flash(GlobalPosition, new Color(0.35f, 1.0f, 0.78f), 0.65f, 0.08f);
            Fx.Instance.Shake(4.0f, 0.15f);
            enemy.Die(true);
            return;
        }
        Hp -= 1;
        EmitSignal(SignalName.HealthChanged, Hp, MaxHp);
        _invulnLeft = InvulnTime;
        _flash = 0.0f;
        _hurtFlash = 0.22f;
        EmitSignal(SignalName.TookHit);
        enemy.Die(true);
        Fx.Instance.Shake(10.0f, 0.3f);
        Fx.Instance.ScreenFlash(new Color(0.95f, 0.16f, 0.18f), 0.22f, 0.18f);
        Fx.Instance.Vignette(Hp <= 2);
        Fx.Instance.Slowmo(0.32f, 0.12f);
        Fx.Instance.Ring(GlobalPosition, new Color(1.0f, 0.25f, 0.2f, 0.9f), 54.0f, 4.0f, 0.23f);
        if (Hp <= 0)
        {
            Fx.Instance.Hitstop(0.12f);
            Die();
        }
    }

    public bool ApplyBossDamage()
    {
        if (_dead || IsInvulnerable()) return false;
        if (HasShield)
        {
            HasShield = false;
            EmitSignal(SignalName.ShieldChanged, false);
            _invulnLeft = 0.8f;
            _hurtFlash = 0.18f;
            Sfx.Instance.Play("powerup");
            Fx.Instance.Ring(GlobalPosition, new Color(0.35f, 1.0f, 0.78f, 0.9f), 48.0f, 3.0f, 0.2f);
            Fx.Instance.Flash(GlobalPosition, new Color(0.35f, 1.0f, 0.78f), 0.65f, 0.08f);
            Fx.Instance.Shake(4.0f, 0.15f);
            return true;
        }
        Hp -= 1;
        EmitSignal(SignalName.HealthChanged, Hp, MaxHp);
        _invulnLeft = InvulnTime;
        _hurtFlash = 0.22f;
        EmitSignal(SignalName.TookHit);
        Fx.Instance.Shake(10.0f, 0.3f);
        Fx.Instance.ScreenFlash(new Color(0.95f, 0.16f, 0.18f), 0.22f, 0.18f);
        Fx.Instance.Vignette(Hp <= 2);
        Fx.Instance.Slowmo(0.32f, 0.12f);
        Fx.Instance.Ring(GlobalPosition, new Color(1.0f, 0.25f, 0.2f, 0.9f), 54.0f, 4.0f, 0.23f);
        if (Hp <= 0)
        {
            Fx.Instance.Hitstop(0.12f);
            Die();
        }
        return true;
    }

    public int SourceId()
    {
        return (int)Multiplayer.GetUniqueId();
    }

    private void Die()
    {
        if (_dead) return;
        _dead = true;
        Velocity = Vector2.Zero;
        IsDashing = false;
        SetPhysicsProcess(false);
        EmitSignal(SignalName.Died);
    }

    private void Tick(float delta)
    {
        if (MagnetLeft > 0.0f)
        {
            MagnetLeft -= delta;
            if (MagnetLeft <= 0.0f)
                EmitSignal(SignalName.MagnetChanged, false);
        }
        if (_invulnLeft > 0.0f)
        {
            _invulnLeft -= delta;
            _flash += delta;
        }
        if (_hurtFlash > 0.0f)
            _hurtFlash -= delta;

        Color baseColor = Colors.White;
        if (_hurtFlash > 0.0f)
        {
            float k = Mathf.Clamp(_hurtFlash / 0.2f, 0.0f, 1.0f);
            baseColor = baseColor.Lerp(new Color(2.0f, 0.35f, 0.35f), k);
        }
        if (Hp > 2 && Fx.VignetteRect != null)
            Fx.Instance.Vignette(false);
        if (_invulnLeft > 0.0f && (int)(_flash * 14.0f) % 2 == 0)
            baseColor.A = 0.35f;
        _sprite.Modulate = baseColor;
    }

    private void ClampToScreen()
    {
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, 0.0f, Arena.X),
            Mathf.Clamp(GlobalPosition.Y, 0.0f, Arena.Y));
    }

    public bool IsInvulnerable()
    {
        return _invulnLeft > 0.0f || IsDashing || DebugGod;
    }

    public void Heal(int amount)
    {
        if (_dead) return;
        Hp = Mathf.Min(Hp + amount, MaxHp);
        EmitSignal(SignalName.HealthChanged, Hp, MaxHp);
    }

    public void IncreaseMaxHp(int amount)
    {
        MaxHp += amount;
        Hp = Mathf.Min(Hp + amount, MaxHp);
        EmitSignal(SignalName.HealthChanged, Hp, MaxHp);
    }

    public float EffectiveMagnetRadius()
    {
        return MagnetRadius + MagnetRadiusBonus;
    }
}