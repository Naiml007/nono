using Godot;

public partial class Enemy : CharacterBody2D
{
    [Signal] public delegate void DiedEventHandler(Enemy enemy);

    [Export] public float Speed { get; set; } = 100.0f;
    [Export] public float WobbleAmp { get; set; } = 34.0f;
    [Export] public float WobbleFreq { get; set; } = 2.4f;

    protected Player _player;
    protected float _t = 0.0f;
    protected bool _dead = false;

    private Sprite2D _sprite;
    private Area2D _hitbox;

    public override void _Ready()
    {
        MotionMode = MotionModeEnum.Floating;
        _t = GD.Randf() * Mathf.Tau;
        _player = GetTree().GetFirstNodeInGroup("player") as Player;
        _sprite = GetNode<Sprite2D>("Sprite2D");
        _hitbox = GetNode<Area2D>("HitBox");
        _hitbox.AreaEntered += OnHitboxAreaEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_dead) return;

        if (_player == null || !IsInstanceValid(_player))
        {
            Velocity = Vector2.Zero;
            MoveAndSlide();
            return;
        }

        _t += (float)delta * WobbleFreq;
        Vector2 toPlayer = _player.GlobalPosition - GlobalPosition;
        float dist = toPlayer.Length();
        if (dist > 0.01f)
        {
            Vector2 dir = toPlayer / dist;
            Vector2 perp = new Vector2(-dir.Y, dir.X);
            Velocity = dir * Speed + perp * Mathf.Sin(_t) * WobbleAmp;
        }
        MoveAndSlide();
        if (Velocity.Length() > 10.0f)
        {
            _sprite.Rotation = Velocity.Angle();
        }
    }

    private void OnHitboxAreaEntered(Area2D area)
    {
        if (_dead) return;
        if (area.IsInGroup("player_hurtbox"))
        {
            var p = area.GetParent();
            if (p is Player player)
            {
                player.OnEnemyContact(this);
            }
        }
    }

    public virtual void Die(bool scored)
    {
        if (_dead) return;
        _dead = true;
        if (scored)
        {
            GameState.Instance.AddScore(10);
            GameState.Instance.RegisterKill();
            Fx.Instance.Popup(GlobalPosition, "+10", new Color(1.0f, 0.62f, 0.24f), 20);
        }
        Fx.Instance.Burst(GlobalPosition, new Color(1.0f, 0.42f, 0.2f), 18, 320, 0.55f, 1.2f);
        Sfx.Instance.Play("explode", (float)GD.RandRange(0.85f, 1.15f));
        EmitSignal(SignalName.Died, this);
        QueueFree();
    }
}