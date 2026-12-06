using Godot;

public partial class BossBolt : Area2D
{
    private Vector2 _dir = Vector2.Zero;
    private float _speed = 0.0f;
    private float _life = 3.0f;
    private float _spin = 0.0f;

    private Sprite2D _sprite;

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("Sprite2D");
        AreaEntered += OnAreaEntered;
    }

    public void Launch(Vector2 velocityVec)
    {
        _dir = velocityVec.Normalized();
        _speed = velocityVec.Length();
        Rotation = _dir.Angle();
    }

    public override void _PhysicsProcess(double delta)
    {
        _life -= (float)delta;
        if (_life <= 0.0f)
        {
            QueueFree();
            return;
        }
        GlobalPosition += _dir * _speed * (float)delta;
        _spin += (float)delta * 14.0f;
        _sprite.Rotation = _spin;
    }

    private void OnAreaEntered(Area2D area)
    {
        if (area.IsInGroup("player_hurtbox"))
        {
            var p = area.GetParent();
            if (p is Player player && player.ApplyBossDamage())
            {
                QueueFree();
            }
        }
    }
}