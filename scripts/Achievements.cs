using Godot;
using System.Collections.Generic;

public partial class Achievements : Node
{
    public static Achievements Instance { get; private set; }

    [Signal] public delegate void AchievementUnlockedEventHandler(string id);

    private const string SavePath = "user://nono_achievements.cfg";

    private static readonly Dictionary<string, Dictionary<string, string>> AchievementsData = new()
    {
        { "let_me_solo_her", new Dictionary<string, string> { { "name", "Let Me Solo Her" }, { "desc", "Defeat the Wave 50 boss without help." } } },
        { "wave_10", new Dictionary<string, string> { { "name", "Marathoner" }, { "desc", "Reach wave 10 in a single run." } } },
        { "wave_25", new Dictionary<string, string> { { "name", "Veteran" }, { "desc", "Reach wave 25 in a single run." } } },
        { "combo_x5", new Dictionary<string, string> { { "name", "Combo Machine" }, { "desc", "Hit a x5 score multiplier." } } },
        { "coins_100", new Dictionary<string, string> { { "name", "Coin Hoarder" }, { "desc", "Collect 100 energy cores in one run." } } },
        { "untouchable", new Dictionary<string, string> { { "name", "Untouchable" }, { "desc", "Clear a wave without taking a hit." } } }
    };

    private readonly Dictionary<string, bool> _unlocked = new();
    private const float ToastTop = 24.0f;
    private const float ToastGap = 12.0f;
    private readonly List<float> _toastSlots = new();

    public override void _Ready()
    {
        Instance = this;
        LoadUnlocked();
    }

    public bool Unlock(string id)
    {
        if (_unlocked.ContainsKey(id)) return false;
        _unlocked[id] = true;
        SaveUnlocked();
        EmitSignal(SignalName.AchievementUnlocked, id);
        ShowToast(id);
        return true;
    }

    public bool IsUnlocked(string id) => _unlocked.ContainsKey(id);

    public List<Dictionary<string, object>> GetAll()
    {
        var list = new List<Dictionary<string, object>>();
        foreach (var id in AchievementsData.Keys)
        {
            var meta = AchievementsData[id];
            list.Add(new Dictionary<string, object>
            {
                { "id", id },
                { "name", meta.GetValueOrDefault("name", id) },
                { "desc", meta.GetValueOrDefault("desc", "") },
                { "unlocked", IsUnlocked(id) }
            });
        }
        return list;
    }

    public int UnlockedCount() => _unlocked.Count;
    public int TotalCount() => AchievementsData.Count;

    public void SaveUnlocked()
    {
        var cfg = new ConfigFile();
        var keys = new List<string>(_unlocked.Keys);
        var godotArray = new Godot.Collections.Array();
        foreach (var k in keys) godotArray.Add(k);
        cfg.SetValue("achievements", "unlocked", godotArray);
        cfg.Save(SavePath);
    }

    public void LoadUnlocked()
    {
        _unlocked.Clear();
        var cfg = new ConfigFile();
        if (cfg.Load(SavePath) == Error.Ok)
        {
            var ids = cfg.GetValue("achievements", "unlocked", new Godot.Collections.Array());
            if (ids.VariantType == Variant.Type.Array)
            {
                foreach (var id in (Godot.Collections.Array)ids)
                {
                    string sid = id.ToString();
                    if (AchievementsData.ContainsKey(sid))
                        _unlocked[sid] = true;
                }
            }
        }
    }

    public void Reset()
    {
        _unlocked.Clear();
        SaveUnlocked();
    }

    private async void ShowToast(string id)
    {
        var meta = AchievementsData.GetValueOrDefault(id, new Dictionary<string, string> { { "name", id }, { "desc", "" } });
        var layer = new CanvasLayer { Layer = 200 };
        GetTree().Root.AddChild(layer);

        var panel = new PanelContainer { ThemeTypeVariation = "FloatPanel" };
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        panel.AddChild(box);

        var title = new Label { Text = "ACHIEVEMENT UNLOCKED", HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "ToastTitle" };
        box.AddChild(title);
        var nameLabel = new Label { Text = meta.GetValueOrDefault("name", id), HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "ToastName" };
        box.AddChild(nameLabel);
        var descLabel = new Label { Text = meta.GetValueOrDefault("desc", ""), HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "ToastDesc" };
        box.AddChild(descLabel);

        layer.AddChild(panel);
        panel.Modulate = new Color(1, 1, 1, 0);
        panel.ResetSize();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        panel.ResetSize();

        var vp = GetViewport().GetVisibleRect().Size;
        panel.Position = new Vector2((vp.X - panel.Size.X) * 0.5f, -panel.Size.Y - 8.0f);

        Sfx.Instance.Play("powerup");
        float restY = ClaimToastSlot(panel.Size.Y);

        var tw = panel.CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(panel, "modulate:a", 1.0f, 0.25f);
        tw.TweenProperty(panel, "position:y", restY, 0.45f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tw.Chain().TweenInterval(4.0);
        tw.TweenProperty(panel, "modulate:a", 0.0f, 0.6f);
        tw.TweenCallback(Callable.From(() =>
        {
            ReleaseToastSlot(restY);
            layer.QueueFree();
        }));
    }

    private float ClaimToastSlot(float height)
    {
        float y = ToastTop;
        foreach (var used in _toastSlots)
            y = Mathf.Max(y, used + height + ToastGap);
        _toastSlots.Add(y);
        return y;
    }

    private void ReleaseToastSlot(float y)
    {
        int index = _toastSlots.IndexOf(y);
        if (index >= 0)
            _toastSlots.RemoveAt(index);
    }
}