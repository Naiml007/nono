using Godot;

public partial class UpgradePanel : Control
{
    [Signal] public delegate void ChoiceRequestedEventHandler(int index);

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            int idx = -1;
            switch (key.PhysicalKeycode)
            {
                case Key.Key1: idx = 0; break;
                case Key.Key2: idx = 1; break;
                case Key.Key3: idx = 2; break;
            }
            if (idx >= 0)
            {
                EmitSignal(SignalName.ChoiceRequested, idx);
                GetViewport().SetInputAsHandled();
            }
        }
    }
}