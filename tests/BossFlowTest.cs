using Godot;

public partial class BossFlowTest : Node
{
    private int _failures;

    public override void _Ready()
    {
        Run();
    }

    private async void Run()
    {
        await ToSignal(GetTree().CreateTimer(0.2f), SceneTreeTimer.SignalName.Timeout);
        var game = (Game)GD.Load<PackedScene>("res://scenes/game.tscn").Instantiate();
        AddChild(game);
        await ToSignal(GetTree().CreateTimer(0.2f), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(GetTree().CreateTimer(0.2f), SceneTreeTimer.SignalName.Timeout);

        Check(game.Player != null, "game boots, player present");

        int coinChildrenBefore = Sfx.Instance.GetChildCount();
        Sfx.Instance.Play("coin", 0.9f);
        Sfx.Instance.Play("coin", 1.0f);
        Sfx.Instance.Play("coin", 1.12f);
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        int coinChildrenAfter = Sfx.Instance.GetChildCount();
        Check(Sfx.Instance.GetChildCount() == coinChildrenBefore, "coin sfx uses shared polyphonic player, no per-pickup nodes");

        var puHeart = (PowerUp)GD.Load<PackedScene>("res://scenes/power_up.tscn").Instantiate();
        puHeart.TypeValue = PowerUp.Type.Heart;
        game.GetNode("Enemies").AddChild(puHeart);
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        int heartsBefore = GetTree().GetNodesInGroup("heart_pickup").Count;
        game.ClearLeftoverHearts();
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        int heartsAfter = GetTree().GetNodesInGroup("heart_pickup").Count;
        Check(heartsBefore == 1 && heartsAfter == 0, "heart pickups despawn between waves");

        var mp = (PowerUp)GD.Load<PackedScene>("res://scenes/power_up.tscn").Instantiate();
        mp.TypeValue = PowerUp.Type.Magnet;
        game.GetNode("Enemies").AddChild(mp);
        var sp = (PowerUp)GD.Load<PackedScene>("res://scenes/power_up.tscn").Instantiate();
        sp.TypeValue = PowerUp.Type.Shield;
        game.GetNode("Enemies").AddChild(sp);
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        int puBefore = GetTree().GetNodesInGroup("powerups").Count;
        game.ClearLeftoverPowerups();
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        int puAfter = GetTree().GetNodesInGroup("powerups").Count;
        Check(puBefore >= 2 && puAfter == 0, "magnet/shield powerups cleared at wave boundary");

        int pBefore = CountParticles(game);
        Fx.Instance.Burst(new Vector2(100, 100), new Color(1, 0, 0), 2, 60.0f, 0.05f, 0.5f);
        await ToSignal(GetTree().CreateTimer(0.25f), SceneTreeTimer.SignalName.Timeout);
        int pOne = CountParticles(game);
        Check(pOne == pBefore + 1, "first burst creates one particle node");
        Fx.Instance.Burst(new Vector2(140, 100), new Color(1, 0, 0), 2, 60.0f, 0.05f, 0.5f);
        await ToSignal(GetTree().CreateTimer(0.25f), SceneTreeTimer.SignalName.Timeout);
        Check(CountParticles(game) == pOne, "a later burst reuses the pooled node (no churn)");

        int scBefore = Sfx.Instance.GetChildCount();
        Sfx.Instance.Play("explode");
        Sfx.Instance.Play("powerup");
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        Check(Sfx.Instance.GetChildCount() == scBefore, "explode/powerup sfx use polyphonic players (no per-play nodes)");

        game.StartBossWave();
        await ToSignal(GetTree().CreateTimer(0.2f), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(GetTree().CreateTimer(0.2f), SceneTreeTimer.SignalName.Timeout);
        Boss boss = null;
        var enemies = game.GetNode("Enemies");
        var kids = enemies.GetChildren();
        for (int i = kids.Count - 1; i >= 0; i--)
        {
            if (kids[i] is Boss b) { boss = b; break; }
        }
        Check(boss != null, "boss spawned at wave 50");
        if (boss == null) { Summary(); return; }
        Check(boss.Hp == boss.MaxHp, "boss hp initialized");
        Check(game.BossBar.Visible, "boss healthbar visible");
        Check(game.BossHealth.MaxValue == boss.MaxHp, "boss healthbar max_value set");
        Check(game.BossCam.Get("priority").As<int>() == 40, "boss cam priority raised to 40");

        int hp0 = game.Player.Hp;
        game.Player.InvulnLeft = 0.0f;
        game.Player.IsDashing = false;
        boss.GlobalPosition = new Vector2(640, 360);
        game.Player.GlobalPosition = new Vector2(672, 360);
        for (int i = 0; i < 12; i++)
            await ToSignal(GetTree().CreateTimer(0.02f), SceneTreeTimer.SignalName.Timeout);
        Check(game.Player.Hp < hp0, "standing inside the boss damages the player");

        game.Player.Hp = game.Player.MaxHp;
        game.Player.InvulnLeft = 0.0f;
        game.Player.IsDashing = false;

        game.Player.Facing = (boss.GlobalPosition - game.Player.GlobalPosition).Normalized();
        game.Player.TryDash();
        boss.GlobalPosition = game.Player.GlobalPosition + new Vector2((float)(game.Player.Facing.X * 30.0), (float)(game.Player.Facing.Y * 30.0));
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        Check(boss.Hp == boss.MaxHp - 1, "dash-through damages boss");

        int attacker = boss.SoloAttackerId();
        Check(attacker == 1, "sole attacker tracked");

        int scoreBefore = GameState.Instance.Score;
        boss.TakeDamage(boss.Hp, attacker);
        Check(GameState.Instance.Score - scoreBefore == 500, "boss kill grants +500 score");
        for (int i = 0; i < 20; i++)
            await ToSignal(GetTree().CreateTimer(0.05f), SceneTreeTimer.SignalName.Timeout);
        Check(Achievements.Instance.IsUnlocked("let_me_solo_her"), "achievement 'let_me_solo_her' unlocked");
        Check(!game.BossBar.Visible, "boss healthbar hidden after death");
        Check(game.BossCam.Get("priority").As<int>() == 0, "boss cam priority reset to 0");

        Summary();
    }

    private int CountParticles(Node2D root)
    {
        int n = 0;
        var kids = root.GetChildren();
        for (int i = 0; i < kids.Count; i++)
        {
            if (kids[i] is CpuParticles2D) n++;
        }
        return n;
    }

    private void Check(bool ok, string msg)
    {
        if (ok) GD.Print("PASS: ", msg);
        else { _failures++; GD.Print("FAIL: ", msg); }
    }

    private void Summary()
    {
        GD.Print("==== TEST SUMMARY: failures=", _failures);
        GetTree().Quit();
    }
}
