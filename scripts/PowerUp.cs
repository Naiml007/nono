using Godot;

public partial class PowerUp : Area2D
{
    public enum Type { Magnet, Shield, Heart }

    [Signal] public delegate void CollectedEventHandler(PowerUp power);

    [Export] public Type TypeValue { get; set; } = Type.Magnet;

    private float _t = 0.0f;

    private Sprite2D _sprite;

    private static readonly Texture2D TexMagnet = GD.Load<Texture2D>("res://assets/generated/powerup_magnet_frame_0.png");
    private static readonly Texture2D TexShield = GD.Load<Texture2D>("res://assets/generated/powerup_shield_frame_0.png");
    private static readonly Texture2D TexHeart = GD.Load<Texture2D>("res://assets/generated/powerup_heart_frame_0.png");

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("Sprite2D");
        switch (TypeValue)
        {
            case Type.Magnet:
                _sprite.Texture = TexMagnet;
                Modulate = new Color(0.5f, 0.9f, 1.0f);
                break;
            case Type.Shield:
                _sprite.Texture = TexShield;
                Modulate = new Color(0.5f, 1.0f, 0.85f);
                break;
            case Type.Heart:
                _sprite.Texture = TexHeart;
                Modulate = new Color(1.0f, 0.5f, 0.6f);
                AddToGroup("heart_pickup");
                break;
        }
        BodyEntered += OnBodyEntered;
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        float s = 1.0f + Mathf.Sin(_t * 5.0f) * 0.08f;
        _sprite.Scale = new Vector2(s, s);
        Rotation = Mathf.Sin(_t * 3.0f) * 0.12f;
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