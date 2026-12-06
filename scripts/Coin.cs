using Godot;

public partial class Coin : Area2D
{
    [Signal] public delegate void CollectedEventHandler(Coin coin);

    private float _t = 0.0f;

    private Sprite2D _sprite;

    public override void _Ready()
    {
        AddToGroup("coins");
        _sprite = GetNode<Sprite2D>("Sprite2D");
        BodyEntered += OnBodyEntered;
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        float s = 1.0f + Mathf.Sin(_t * 6.0f) * 0.1f;
        _sprite.Scale = new Vector2(s, s);
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body.IsInGroup("player"))
        {
            EmitSignal(SignalName.Collected, this);
            QueueFree();
        }
    }
}