using Godot;

public partial class JoystickVisual : Control
{
    public Vector2 Origin { get; set; } = Vector2.Zero;
    public Vector2 Vector { get; set; } = Vector2.Zero;
    public float Radius { get; set; } = 70.0f;
    public float KnobRadius { get; set; } = 30.0f;
    public Color BaseColor { get; set; } = new Color(0.45f, 0.85f, 1.0f, 0.30f);
    public Color RingColor { get; set; } = new Color(0.75f, 0.95f, 1.0f, 0.55f);
    public Color KnobColor { get; set; } = new Color(0.78f, 0.97f, 1.0f, 0.80f);
    public Color KnobRingColor { get; set; } = new Color(0.95f, 1.0f, 1.0f, 0.9f);

    public void SetStick(Vector2 o, Vector2 v)
    {
        Origin = o;
        Vector = v;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawCircle(Origin, Radius, BaseColor);
        DrawArc(Origin, Radius, 0.0f, Mathf.Tau, 48, RingColor, 3.0f);
        Vector2 knobPos = Origin + Vector * Radius;
        DrawCircle(knobPos, KnobRadius, KnobColor);
        DrawArc(knobPos, KnobRadius, 0.0f, Mathf.Tau, 32, KnobRingColor, 2.0f);
    }
}