using Godot;
using System.Collections.Generic;

public partial class Boss : Enemy
{
    [Signal] public delegate void BossDiedEventHandler(Boss boss);
    [Signal] public delegate void HealthChangedEventHandler(int current, int maxHp);

    private static readonly PackedScene BoltScene = GD.Load<PackedScene>("res://scenes/boss_bolt.tscn");

    public enum State { Chase, TelegraphCharge, TelegraphBurst, Charge }

    [Export] public int MaxHp { get; set; } = 35;
    [Export] public float ChaseSpeed { get; set; } = 82.0f;
    [Export] public float ChargeSpeed { get; set; } = 560.0f;
    [Export] public int BurstCount { get; set; } = 8;
    [Export] public float BoltSpeed { get; set; } = 190.0f;
    [Export] public float TelegraphTime { get; set; } = 0.65f;
    [Export] public float ChargeTime { get; set; } = 0.42f;

    public int Hp { get; set; } = 35;
    public State CurrentState { get; set; } = State.Chase;

    private float _stateLeft = 0.0f;
    private float _attackCd = 1.2f;
    private float _flash = 0.0f;
    private float _dashHitCd = 0.0f;
    private Vector2 _chargeDir = Vector2.Right;
    private Color _telegraphTint = Colors.White;
    private Dictionary<int, int> _damageSources = new();

    private Sprite2D _sprite;

    public override void _Ready()
    {
        base._Ready();
        Hp = MaxHp;
        EmitSignal(SignalName.HealthChanged, Hp, MaxHp);
        _sprite = GetNode<Sprite2D>("Sprite2D");
        _sprite.Scale = Vector2.One;
        _sprite.Modulate = Colors.White;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_dead) return;

        _t += (float)delta * WobbleFreq;
        if (_flash > 0.0f) _flash -= (float)delta;
        UpdateVisuals();
        TickDashDamage((float)delta);
        TickContactDamage();

        if (_player == null || !IsInstanceValid(_player))
        {
            Velocity = Vector2.Zero;
            MoveAndSlide();
            return;
        }

        switch (CurrentState)
        {
            case State.Chase:
                PhysicsChase((float)delta);
                break;
            case State.TelegraphCharge:
            case State.TelegraphBurst:
                _stateLeft -= (float)delta;
                Velocity = Vector2.Zero;
                MoveAndSlide();
                if (_stateLeft <= 0.0f)
                {
                    if (CurrentState == State.TelegraphCharge)
                        StartCharge();
                    else
                        FireBurst();
                }
                break;
            case State.Charge:
                Velocity = _chargeDir * ChargeSpeed;
                MoveAndSlide();
                _sprite.Rotation = _chargeDir.Angle();
                _stateLeft -= (float)delta;
                if (_stateLeft <= 0.0f)
                    FinishAttack();
                break;
        }
    }

    private void PhysicsChase(float delta)
    {
        _attackCd -= delta;
        Vector2 toPlayer = _player.GlobalPosition - GlobalPosition;
        float dist = toPlayer.Length();
        if (dist > 0.01f)
        {
            Vector2 dir = toPlayer / dist;
            Vector2 perp = new Vector2(-dir.Y, dir.X);
            Velocity = dir * ChaseSpeed + perp * Mathf.Sin(_t) * 22.0f;
        }
        MoveAndSlide();
        if (Velocity.Length() > 10.0f)
        {
            _sprite.Rotation = Velocity.Angle();
        }
        if (_attackCd <= 0.0f)
        {
            PickAttack();
        }
    }

    private void PickAttack()
    {
        _sprite.Rotation = 0.0f;
        if (GD.Randf() < 0.55f)
        {
            CurrentState = State.TelegraphCharge;
            _stateLeft = TelegraphTime;
            _telegraphTint = new Color(1.7f, 0.35f, 0.3f);
            Fx.Instance.AimLine(GlobalPosition, _player.GlobalPosition, new Color(1.0f, 0.2f, 0.15f, 0.78f), TelegraphTime);
        }
        else
        {
            CurrentState = State.TelegraphBurst;
            _stateLeft = TelegraphTime + 0.25f;
            _telegraphTint = new Color(1.7f, 1.25f, 0.3f);
            Fx.Instance.Ring(GlobalPosition, new Color(1.0f, 0.72f, 0.18f, 0.75f), 210.0f, 3.0f, _stateLeft);
        }
        _sprite.Scale = new Vector2(1.28f, 1.28f);
        UpdateVisuals();
    }

    private void StartCharge()
    {
        CurrentState = State.Charge;
        _stateLeft = ChargeTime;
        _chargeDir = (_player.GlobalPosition - GlobalPosition).Normalized();
        if (_chargeDir == Vector2.Zero)
            _chargeDir = Vector2.Right;
        _telegraphTint = Colors.White;
        _sprite.Scale = Vector2.One;
        _sprite.Rotation = 0.0f;
        UpdateVisuals();
        Fx.Instance.Burst(GlobalPosition, new Color(1.0f, 0.4f, 0.25f), 12, 220, 0.4f, 0.8f);
    }

    private void FireBurst()
    {
        FinishAttack();
        float baseAngle = (_player.GlobalPosition - GlobalPosition).Angle();
        for (int i = 0; i < BurstCount; i++)
        {
            var bolt = BoltScene.Instantiate<BossBolt>();
            float ang = baseAngle + i * Mathf.Tau / BurstCount;
            bolt.GlobalPosition = GlobalPosition;
            GetParent().AddChild(bolt);
            bolt.Launch(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * BoltSpeed);
        }
        Fx.Instance.Burst(GlobalPosition, new Color(1.0f, 0.85f, 0.35f), 16, 260, 0.4f, 0.9f);
        Sfx.Instance.Play("powerup", 0.8f);
    }

    private void FinishAttack()
    {
        CurrentState = State.Chase;
        _attackCd = (float)GD.RandRange(1.5f, 2.5f);
        _sprite.Scale = Vector2.One;
        _telegraphTint = Colors.White;
        _sprite.Rotation = 0.0f;
        UpdateVisuals();
    }

    private void TickDashDamage(float delta)
    {
        _dashHitCd = Mathf.Max(_dashHitCd - delta, 0.0f);
        if (_dashHitCd > 0.0f || _player == null || !_player.IsDashing) return;
        if (GlobalPosition.DistanceTo(_player.GlobalPosition) < 78.0f)
        {
            TakeDamage(1, _player.SourceId());
            _dashHitCd = 0.35f;
            Fx.Instance.Burst(GlobalPosition, new Color(1.0f, 0.6f, 0.3f), 10, 240, 0.35f, 0.9f);
            Fx.Instance.Flash(GlobalPosition, new Color(1.0f, 0.55f, 0.2f), 0.9f, 0.11f);
            Fx.Instance.Hitstop(0.08f);
            Fx.Instance.Slowmo(0.55f, 0.2f);
            Fx.Instance.ZoomPunch(0.035f, 0.16f);
            Fx.Instance.Shake(5.0f, 0.18f);
        }
    }

    private void TickContactDamage()
    {
        if (_player == null || !IsInstanceValid(_player)) return;
        if (GlobalPosition.DistanceTo(_player.GlobalPosition) < 48.0f && !_player.IsInvulnerable())
        {
            _player.ApplyBossDamage();
        }
    }

    public void TakeDamage(int amount, int sourceId)
    {
        if (_dead) return;
        _damageSources[sourceId] = _damageSources.GetValueOrDefault(sourceId, 0) + amount;
        Hp -= amount;
        _flash = 0.16f;
        EmitSignal(SignalName.HealthChanged, Mathf.Max(Hp, 0), MaxHp);
        if (Hp <= 0)
        {
            Die(true);
        }
    }

    public override void Die(bool scored)
    {
        if (_dead) return;
        _dead = true;
        Velocity = Vector2.Zero;
        SetPhysicsProcess(false);
        Fx.Instance.Burst(GlobalPosition, new Color(1.0f, 0.5f, 0.2f), 48, 540, 1.1f, 1.7f);
        Fx.Instance.Debris(GlobalPosition, new Color(1.0f, 0.46f, 0.2f), 20, 420, 0.75f);
        Fx.Instance.ScreenFlash(new Color(1.0f, 0.46f, 0.16f), 0.26f, 0.42f);
        Fx.Instance.ZoomPunch(0.08f, 0.38f);
        Fx.Instance.Shake(14.0f, 0.5f);
        Fx.Instance.Hitstop(0.3f);
        Sfx.Instance.Play("explode", 0.7f, -2.0f);
        EmitSignal(SignalName.BossDied, this);
        QueueFree();
    }

    public int SoloAttackerId()
    {
        if (_damageSources.Count == 1)
        {
            foreach (var key in _damageSources.Keys)
                return key;
        }
        return -1;
    }

    private void UpdateVisuals()
    {
        var tint = _telegraphTint;
        if (_flash > 0.0f)
        {
            tint = new Color(
                Mathf.Min(tint.R + 0.8f, 2.5f),
                Mathf.Min(tint.G + 0.3f, 2.5f),
                Mathf.Min(tint.B + 0.3f, 2.5f));
        }
        _sprite.Modulate = tint;
    }
}