using Godot;

public static class GameUILayout
{
    private const float CompactWidth = 1024.0f;
    private const float CompactHeight = 600.0f;
    private const float MaxBossBarWidth = 520.0f;
    private const float MinInlineBossBarWidth = 180.0f;
    private const float BossBarHeight = 56.0f;
    private const float TinyWidth = 600.0f;

    public static void Apply(CanvasLayer hudCanvas, Vector2 viewportSize)
    {
        if (hudCanvas == null || viewportSize.X <= 0.0f || viewportSize.Y <= 0.0f)
        {
            return;
        }

        bool compact = viewportSize.X <= CompactWidth || viewportSize.Y <= CompactHeight;
        bool tiny = viewportSize.X <= TinyWidth;
        float edgeMargin = tiny ? 8.0f : (compact ? 12.0f : 16.0f);
        float healthHeight = 76.0f;
        float scorePanelHeight = 68.0f;
        float menuWidth = Mathf.Min(tiny ? 80.0f : (compact ? 104.0f : 134.0f), Mathf.Max(viewportSize.X - edgeMargin * 2.0f, 1.0f));
        float menuLeft = viewportSize.X - edgeMargin - menuWidth;
        if (tiny)
        {
            menuLeft = Mathf.Max(viewportSize.X * 0.5f + 12.0f, menuLeft);
        }

        float healthWidth = Mathf.Min(compact ? 230.0f : 278.0f, Mathf.Max(viewportSize.X - edgeMargin * 2.0f, 1.0f));
        float desiredReadoutWidth = Mathf.Min(compact ? 228.0f : 284.0f, viewportSize.X * (tiny ? 0.48f : 0.30f));

        Control panel = hudCanvas.GetNode<Control>("HUDPanel");
        Control healthPanel = hudCanvas.GetNode<Control>("HeartsBacking");
        HBoxContainer hearts = hudCanvas.GetNode<HBoxContainer>("Hearts");
        Control shieldIcon = hudCanvas.GetNode<Control>("ShieldIcon");
        Control magnetIcon = hudCanvas.GetNode<Control>("MagnetIcon");
        Control scoreLabel = hudCanvas.GetNode<Control>("ScoreLabel");
        Control waveLabel = hudCanvas.GetNode<Control>("WaveLabel");
        Control menuButton = hudCanvas.GetNode<Control>("MenuButton");
        Control bossBar = hudCanvas.GetNode<Control>("BossBar");

        healthPanel.Position = new Vector2(edgeMargin, edgeMargin);
        healthPanel.Size = new Vector2(healthWidth, healthHeight);
        float iconSize = tiny ? 24.0f : (compact ? 26.0f : 36.0f);
        float indicatorLane = iconSize * 2.0f + 16.0f;
        int heartCount = hearts.GetChildCount();
        float heartContentWidth = Mathf.Max(healthWidth - indicatorLane - 24.0f, 1.0f);
        float heartIconSize = Mathf.Min(compact ? 22.0f : 26.0f, heartContentWidth / Mathf.Max(heartCount, 1));
        float heartGap = Mathf.Min(compact ? 5.0f : 8.0f, Mathf.Max((heartContentWidth - heartCount * heartIconSize) / Mathf.Max(heartCount - 1, 1), 0.0f));
        float heartTotalWidth = heartCount * heartIconSize + Mathf.Max(heartCount - 1, 0) * heartGap;
        hearts.Position = new Vector2(edgeMargin + 10.0f, edgeMargin + (compact ? 16.0f : 20.0f));
        hearts.Size = new Vector2(Mathf.Min(heartTotalWidth, heartContentWidth), 30.0f);
        hearts.AddThemeConstantOverride("separation", Mathf.RoundToInt(heartGap));
        foreach (Node heartNode in hearts.GetChildren())
        {
            if (heartNode is Control heart)
            {
                heart.CustomMinimumSize = new Vector2(heartIconSize, heartIconSize);
                heart.Size = heart.CustomMinimumSize;
            }
        }

        shieldIcon.Position = new Vector2(edgeMargin + healthWidth - iconSize * 2.0f - 16.0f, edgeMargin + 10.0f);
        magnetIcon.Position = new Vector2(edgeMargin + healthWidth - iconSize - 8.0f, edgeMargin + 10.0f);
        shieldIcon.Size = new Vector2(iconSize, iconSize);
        magnetIcon.Size = new Vector2(iconSize, iconSize);

        menuButton.AnchorLeft = 1.0f;
        menuButton.AnchorRight = 1.0f;
        menuButton.AnchorTop = 0.0f;
        menuButton.AnchorBottom = 0.0f;
        menuButton.OffsetLeft = -edgeMargin - menuWidth;
        menuButton.OffsetRight = -edgeMargin;
        menuButton.OffsetTop = edgeMargin;
        menuButton.OffsetBottom = edgeMargin + (compact ? 34.0f : 38.0f);
        if (tiny)
        {
            float menuLeftFromCenter = menuLeft - viewportSize.X;
            menuButton.OffsetLeft = menuLeftFromCenter;
            menuButton.OffsetRight = menuLeftFromCenter + menuWidth;
        }

        if (tiny)
        {
            float readoutTop = edgeMargin + healthHeight + 4.0f;
            float compactScoreLeft = edgeMargin + 8.0f;
            float compactScoreRight = viewportSize.X - edgeMargin - 8.0f;
            panel.Position = new Vector2(edgeMargin, readoutTop);
            panel.Size = new Vector2(viewportSize.X - edgeMargin * 2.0f, scorePanelHeight);
            scoreLabel.AnchorLeft = 0.0f;
            scoreLabel.AnchorRight = 0.0f;
            waveLabel.AnchorLeft = 0.0f;
            waveLabel.AnchorRight = 0.0f;
            scoreLabel.OffsetLeft = compactScoreLeft;
            scoreLabel.OffsetRight = compactScoreRight;
            scoreLabel.OffsetTop = readoutTop + 2.0f;
            scoreLabel.OffsetBottom = scoreLabel.OffsetTop + 30.0f;
            waveLabel.OffsetLeft = compactScoreLeft;
            waveLabel.OffsetRight = compactScoreRight;
            waveLabel.OffsetTop = scoreLabel.OffsetBottom + 2.0f;
            waveLabel.OffsetBottom = waveLabel.OffsetTop + 22.0f;

            float tinyBossWidth = Mathf.Min(MaxBossBarWidth, Mathf.Max(viewportSize.X - edgeMargin * 2.0f, 1.0f));
            float tinyBossLeft = (viewportSize.X - tinyBossWidth) * 0.5f;
            bossBar.AnchorLeft = 0.0f;
            bossBar.AnchorRight = 0.0f;
            bossBar.AnchorTop = 0.0f;
            bossBar.AnchorBottom = 0.0f;
            bossBar.OffsetLeft = tinyBossLeft;
            bossBar.OffsetRight = tinyBossLeft + tinyBossWidth;
            bossBar.OffsetTop = readoutTop + scorePanelHeight + 8.0f;
            bossBar.OffsetBottom = bossBar.OffsetTop + BossBarHeight;
            return;
        }

        float leftGutter = edgeMargin + healthWidth + 12.0f;
        float standardMenuLeft = viewportSize.X - edgeMargin - menuWidth;
        float scoreRight = standardMenuLeft - 12.0f;
        float availableReadoutWidth = Mathf.Max(scoreRight - leftGutter - 12.0f, 0.0f);
        float readoutWidth = Mathf.Min(desiredReadoutWidth, availableReadoutWidth);
        float scoreLeft = scoreRight - readoutWidth;
        panel.Position = new Vector2(scoreLeft - 8.0f, edgeMargin - 4.0f);
        panel.Size = new Vector2(readoutWidth + 16.0f, scorePanelHeight);
        float scoreAnchorLeft = scoreLeft - viewportSize.X;
        float scoreAnchorRight = scoreRight - viewportSize.X;
        scoreLabel.AnchorLeft = 1.0f;
        scoreLabel.AnchorRight = 1.0f;
        scoreLabel.AnchorTop = 0.0f;
        scoreLabel.AnchorBottom = 0.0f;
        scoreLabel.OffsetLeft = scoreAnchorLeft;
        scoreLabel.OffsetRight = scoreAnchorRight;
        scoreLabel.OffsetTop = edgeMargin + (compact ? 2.0f : 4.0f);
        scoreLabel.OffsetBottom = scoreLabel.OffsetTop + (compact ? 32.0f : 38.0f);
        waveLabel.AnchorLeft = 1.0f;
        waveLabel.AnchorRight = 1.0f;
        waveLabel.AnchorTop = 0.0f;
        waveLabel.AnchorBottom = 0.0f;
        waveLabel.OffsetLeft = scoreAnchorLeft;
        waveLabel.OffsetRight = scoreAnchorRight;
        waveLabel.OffsetTop = scoreLabel.OffsetBottom + 2.0f;
        waveLabel.OffsetBottom = waveLabel.OffsetTop + 24.0f;

        float bossLeft = edgeMargin + healthWidth + 24.0f;
        float bossRight = scoreLeft - 12.0f;
        float inlineBossSpace = Mathf.Max(bossRight - bossLeft, 0.0f);
        bossBar.AnchorLeft = 0.0f;
        bossBar.AnchorRight = 0.0f;
        bossBar.AnchorTop = 0.0f;
        bossBar.AnchorBottom = 0.0f;
        if (inlineBossSpace >= MinInlineBossBarWidth)
        {
            float bossWidth = Mathf.Min(inlineBossSpace, MaxBossBarWidth);
            float bossPosition = bossLeft + (inlineBossSpace - bossWidth) * 0.5f;
            bossBar.OffsetLeft = bossPosition;
            bossBar.OffsetRight = bossPosition + bossWidth;
            bossBar.OffsetTop = 10.0f;
        }
        else
        {
            float fallbackWidth = Mathf.Min(MaxBossBarWidth, Mathf.Max(viewportSize.X - edgeMargin * 2.0f, 1.0f));
            float fallbackLeft = (viewportSize.X - fallbackWidth) * 0.5f;
            bossBar.OffsetLeft = fallbackLeft;
            bossBar.OffsetRight = fallbackLeft + fallbackWidth;
            bossBar.OffsetTop = edgeMargin + healthHeight + 12.0f;
        }
        bossBar.OffsetBottom = bossBar.OffsetTop + BossBarHeight;
    }
}
