using Godot;

public partial class PauseMenu : Control
{
    [Signal] public delegate void ResumeRequestedEventHandler();

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event.IsActionPressed("pause"))
        {
            GetViewport().SetInputAsHandled();
            EmitSignal(SignalName.ResumeRequested);
        }
    }
}