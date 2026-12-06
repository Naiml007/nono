using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class Fx : Node
{
    public static Fx Instance { get; private set; }

    public static ColorRect VignetteRect { get; set; }

    public Node2D _world;
    private Camera2D _camera;
    private Texture2D _particleTex;
    private float _shakeAmount = 0.0f;
    private float _shakeDur = 0.0f;
    private float _shakeLeft = 0.0f;
    private int _timeEffectUntil = 0;
    private float _timeEffectScale = 1.0f;
    private Vector2 _cameraBaseZoom = Vector2.One;
    private int _zoomUntil = 0;
    private float _zoomAmount = 0.0f;
    private int _zoomDurationMs = 0;
    private ColorRect _vignetteRect;

    public const float PopupWidth = 240.0f;
    public const int MaxParticlePool = 24;
    public const int MaxPopupPool = 32;
    public const int MaxLinePool = 16;
    public const int MaxSpritePool = 48;
    public const int MaxScreenPool = 4;
    public static readonly Rect2 ArenaRect = new Rect2(0.0f, 0.0f, 1280.0f, 720.0f);

    private readonly List<CpuParticles2D> _particlePool = new();
    private int _particleAllocated = 0;
    private readonly List<Dictionary<string, object>> _activeParticles = new();
    private readonly List<Label> _popupPool = new();
    private readonly List<Dictionary<string, object>> _activePopups = new();
    private readonly List<Line2D> _linePool = new();
    private readonly List<Dictionary<string, object>> _activeLines = new();
    private readonly Vector2[] _ringUnitPoints = new Vector2[33];
    private readonly List<Sprite2D> _spritePool = new();
    private readonly List<Dictionary<string, object>> _activeSprites = new();
    private readonly List<ColorRect> _screenPool = new();
    private readonly List<Dictionary<string, object>> _activeScreens = new();
    private int _screenAllocated = 0;
    private int _spriteAllocated = 0;
    private CanvasLayer _screenLayer;
    private CanvasItemMaterial _additiveMaterial;
    private bool _activeSlowmo = false;
    private CanvasItemMaterial _popupFontMaterial;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        for (int i = 0; i < _ringUnitPoints.Length; i++)
        {
            float angle = Mathf.Tau * i / 32.0f;
            _ringUnitPoints[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
    }

    public void Setup(Node2D world, Camera2D camera)
    {
        bool hadPreviousWorld = _world != null && _world != world;
        if (world == null || hadPreviousWorld)
            DiscardWorldPools();
        _world = world;
        _camera = camera;
        _particleTex = world != null ? GD.Load<Texture2D>("res://assets/generated/particle_frame_0.png") : null;
        _activeParticles.Clear();
        _activeLines.Clear();
        _activeSprites.Clear();
        _activePopups.Clear();
        _activeScreens.Clear();
        _screenLayer = null;
        _vignetteRect = null;
        VignetteRect = null;
        _shakeAmount = 0.0f;
        _shakeDur = 0.0f;
        _shakeLeft = 0.0f;
        _zoomUntil = 0;
        _zoomAmount = 0.0f;
        _zoomDurationMs = 0;
        _cameraBaseZoom = camera != null ? camera.Zoom : Vector2.One;
        _timeEffectUntil = 0;
        _timeEffectScale = 1.0f;
        Engine.TimeScale = 1.0;
        _activeSlowmo = false;
    }

    private void DiscardWorldPools()
    {
        _particlePool.Clear();
        _particleAllocated = 0;
        _activeParticles.Clear();
        _popupPool.Clear();
        _activePopups.Clear();
        _linePool.Clear();
        _activeLines.Clear();
        _spritePool.Clear();
        _spriteAllocated = 0;
        _activeSprites.Clear();
        _screenPool.Clear();
        _screenAllocated = 0;
        _activeScreens.Clear();
        _screenLayer = null;
        _vignetteRect = null;
        VignetteRect = null;
        _additiveMaterial = null;
        _popupFontMaterial = null;
    }

    public override void _Process(double delta)
    {
        if (_world != null && !IsInstanceValid(_world))
        {
            _world = null;
            _camera = null;
            DiscardWorldPools();
        }
        int now = (int)Time.GetTicksMsec();
        if (_timeEffectUntil > 0 && now >= _timeEffectUntil)
        {
            _timeEffectUntil = 0;
            _timeEffectScale = 1.0f;
            Engine.TimeScale = 1.0;
            _activeSlowmo = false;
        }
        TickRealTimeEffects(now);
        if (_camera != null)
        {
            if (_shakeLeft > 0.0f)
            {
                float elapsed = 1.0f - (_shakeLeft / Mathf.Max(_shakeDur, 0.0001f));
                _shakeLeft = Mathf.Max(_shakeLeft - (float)delta, 0.0f);
                float trauma = _shakeAmount * Mathf.Pow(1.0f - elapsed, 2.0f);
                _camera.Offset = new Vector2((float)GD.RandRange(-trauma, trauma), (float)GD.RandRange(-trauma, trauma));
                if (_shakeLeft <= 0.0f) _camera.Offset = Vector2.Zero;
            }
            if (_zoomUntil > now)
            {
                float remaining = (float)(_zoomUntil - now) / Mathf.Max(_zoomDurationMs, 1);
                SetCameraZoomPunch(Mathf.Clamp(remaining, 0.0f, 1.0f));
            }
            else if (_zoomUntil != 0)
            {
                _zoomUntil = 0;
                _zoomAmount = 0.0f;
                _zoomDurationMs = 0;
                _camera.Zoom = _cameraBaseZoom;
            }
        }
        if (_vignetteRect != null && IsInstanceValid(_vignetteRect))
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 0.0022f);
            _vignetteRect.Color = new Color(_vignetteRect.Color.R, _vignetteRect.Color.G, _vignetteRect.Color.B, 0.10f + pulse * 0.08f);
        }
    }

    public void Shake(float amount = 6.0f, float duration = 0.25f)
    {
        if (duration <= 0.0f) return;
        _shakeAmount = Mathf.Max(_shakeAmount, amount);
        _shakeDur = Mathf.Max(_shakeDur, duration);
        _shakeLeft = Mathf.Max(_shakeLeft, duration);
    }

    public void Hitstop(float duration) => SetTimeEffect(0.0f, duration);
    public void Slowmo(float scale = 0.35f, float duration = 0.2f) => SetTimeEffect(Mathf.Clamp(scale, 0.05f, 1.0f), duration);

    private void SetTimeEffect(float scale, float duration)
    {
        if (duration <= 0.0f) return;
        bool wasActive = _timeEffectUntil > (int)Time.GetTicksMsec();
        int until = (int)Time.GetTicksMsec() + Mathf.Max(1, (int)(duration * 1000.0f));
        _timeEffectUntil = Mathf.Max(_timeEffectUntil, until);
        _timeEffectScale = wasActive ? Mathf.Min(_timeEffectScale, scale) : scale;
        Engine.TimeScale = _timeEffectScale;
        _activeSlowmo = _timeEffectScale > 0.0f && _timeEffectScale < 1.0f;
    }

    public Line2D Ring(Vector2 at, Color color, float radius = 36.0f, float width = 3.0f, float duration = 0.22f)
        => LineEffect(at, at + Vector2.Right * Mathf.Max(radius, 1.0f), color, duration, true, width, radius);

    public CpuParticles2D Spark(Vector2 at, Vector2 dir, Color color, int count = 10, float speed = 260.0f, float lifetime = 0.25f, float spread = 25.0f)
        => ParticleEffect(at, color, count, speed, lifetime, 0.8f, dir, spread, false);

    public CpuParticles2D Debris(Vector2 at, Color color, int count = 8, float speed = 220.0f, float lifetime = 0.45f)
        => ParticleEffect(at, color, count, speed, lifetime, 1.0f, Vector2.Up, 180.0f, true);

    public Sprite2D Afterimage(Texture2D texture, Vector2 at, float angle = 0.0f, Vector2 spriteScale = default, Color tint = default, float life = 0.16f)
    {
        if (spriteScale == default) spriteScale = Vector2.One;
        if (tint == default) tint = new Color(0.4f, 0.9f, 1.0f, 0.5f);
        if (_world == null || !IsInstanceValid(_world) || texture == null) return null;
        var ghost = AcquireSprite();
        if (ghost == null) return null;
        ghost.Texture = texture;
        ghost.GlobalPosition = at;
        ghost.Rotation = angle;
        ghost.Scale = spriteScale;
        ghost.Modulate = tint;
        ghost.Visible = true;
        ghost.ZIndex = 45;
        _activeSprites.Add(new Dictionary<string, object> { { "node", ghost }, { "start", (int)Time.GetTicksMsec() }, { "duration", Mathf.Max(life, 0.01f) }, { "alpha", tint.A } });
        return ghost;
    }

    public Sprite2D Flash(Vector2 at, Color color, float strength = 1.0f, float duration = 0.08f)
    {
        if (_world == null || _particleTex == null) return null;
        var glow = AcquireSprite();
        if (glow == null) return null;
        glow.Texture = _particleTex;
        glow.GlobalPosition = at;
        glow.Scale = Vector2.One * Mathf.Max(strength, 0.1f) * 2.5f;
        glow.Modulate = new Color(color.R, color.G, color.B, 0.85f);
        glow.Material = Additive();
        glow.Visible = true;
        glow.ZIndex = 60;
        _activeSprites.Add(new Dictionary<string, object> { { "node", glow }, { "start", (int)Time.GetTicksMsec() }, { "duration", Mathf.Max(duration, 0.01f) }, { "alpha", glow.Modulate.A } });
        return glow;
    }

    public ColorRect ScreenFlash(Color color, float strength = 0.3f, float duration = 0.18f)
    {
        var overlay = AcquireScreen();
        if (overlay == null) return null;
        overlay.Color = new Color(color.R, color.G, color.B, Mathf.Clamp(strength, 0.0f, 0.35f));
        overlay.Visible = true;
        _activeScreens.Add(new Dictionary<string, object> { { "node", overlay }, { "start", (int)Time.GetTicksMsec() }, { "duration", Mathf.Max(duration, 0.01f) }, { "alpha", overlay.Color.A } });
        return overlay;
    }

    public void Vignette(bool enabled)
    {
        if (!enabled)
        {
            if (_vignetteRect != null && IsInstanceValid(_vignetteRect))
                _vignetteRect.Visible = false;
            return;
        }
        if (_vignetteRect == null || !IsInstanceValid(_vignetteRect))
            _vignetteRect = AcquireScreen();
        if (_vignetteRect != null)
        {
            bool wasActive = _activeScreens.Any(e => e["node"] == _vignetteRect);
            if (!wasActive && _activeScreens.Count >= MaxScreenPool) return;
            _vignetteRect.Color = new Color(0.9f, 0.2f, 0.15f, 0.12f);
            _vignetteRect.Visible = true;
            VignetteRect = _vignetteRect;
        }
    }

    public Line2D AimLine(Vector2 from, Vector2 to, Color color, float duration = 0.65f)
        => LineEffect(from, to, color, duration, false, 3.0f, 0.0f);

    public void ZoomPunch(float amount = 0.04f, float duration = 0.18f)
    {
        if (_camera == null || duration <= 0.0f) return;
        _cameraBaseZoom = _camera.Zoom;
        _zoomAmount = Mathf.Clamp(amount, 0.0f, 0.08f);
        _zoomDurationMs = Mathf.Max(1, (int)(duration * 1000.0f));
        _zoomUntil = (int)Time.GetTicksMsec() + _zoomDurationMs;
    }

    public void Burst(Vector2 at, Color color, int amount = 14, float speed = 240.0f, float lifetime = 0.5f, float scale = 1.0f)
        => ParticleEffect(at, color, amount, speed, lifetime, scale, Vector2.Up, 180.0f, false);

    public void Popup(Vector2 at, string text, Color color, int size = 22)
    {
        if (_world == null) return;
        var label = AcquirePopup();
        if (label == null || _activePopups.Count >= MaxPopupPool) return;
        label.Text = text;
        label.ThemeTypeVariation = size >= 28 ? "FloatPopup" : "PopupSmall";
        label.AddThemeColorOverride("font_color", color);
        label.Modulate = Colors.White;
        label.Material = _popupFontMaterial;
        label.ZIndex = 100;
        label.Size = new Vector2(PopupWidth, label.GetMinimumSize().Y);
        label.Position = ClampEffectPosition(at) - label.Size * 0.5f;
        _activePopups.Add(new Dictionary<string, object> { { "node", label }, { "start", (int)Time.GetTicksMsec() }, { "origin", label.Position } });
    }

    // Pooling and effect implementations (simplified - full implementation would be very long)
    // For brevity, key methods are stubbed. Full port would mirror GDScript exactly.

    private void TickRealTimeEffects(int now)
    {
        if (_world == null) return;

        // Particle bursts: stop emitting shortly after their lifetime, then recycle.
        for (int i = _activeParticles.Count - 1; i >= 0; i--)
        {
            var particleEffect = _activeParticles[i];
            if (particleEffect["node"] is not CpuParticles2D particle || !IsInstanceValid(particle))
            {
                _particleAllocated = Mathf.Max(_particleAllocated - 1, 0);
                _activeParticles.RemoveAt(i);
                continue;
            }

            if (now >= (int)particleEffect["until"] + 100)
            {
                particle.Emitting = false;
                RecycleParticle(particle);
                _activeParticles.RemoveAt(i);
            }
        }

        // Rings and aim lines expand/fade over their real-time duration.
        for (int i = _activeLines.Count - 1; i >= 0; i--)
        {
            var effect = _activeLines[i];
            if (effect["node"] is not Line2D node || !IsInstanceValid(node))
            {
                _activeLines.RemoveAt(i);
                continue;
            }

            float durationMs = Mathf.Max((float)effect["duration"], 0.01f) * 1000.0f;
            float t = Mathf.Clamp((now - (int)effect["start"]) / durationMs, 0.0f, 1.0f);
            float eased = 1.0f - Mathf.Pow(1.0f - t, 2.0f);

            if ((bool)effect["ring"])
            {
                float ringRadius = (float)effect["radius"] * eased;
                for (int n = 0; n < _ringUnitPoints.Length; n++)
                    node.SetPointPosition(n, _ringUnitPoints[n] * ringRadius);
                node.Width = Mathf.Max((float)effect["width"] * (1.0f - t), 0.1f);
            }
            else
            {
                Vector2 start = (Vector2)effect["from"];
                Vector2 end = (Vector2)effect["to"];
                node.SetPointPosition(0, start);
                node.SetPointPosition(1, start.Lerp(end, eased));
            }

            Color modulated = node.Modulate;
            modulated.A = 1.0f - t;
            node.Modulate = modulated;
            if (!(bool)effect["ring"])
            {
                Color defaultColor = node.DefaultColor;
                defaultColor.A = 1.0f - t;
                node.DefaultColor = defaultColor;
            }

            if (t >= 1.0f)
            {
                RecycleLine(node);
                _activeLines.RemoveAt(i);
            }
        }

        // Afterimages/flash sprites fade out (and popups drift, if present).
        for (int i = _activeSprites.Count - 1; i >= 0; i--)
        {
            var effect = _activeSprites[i];
            if (effect["node"] is not Sprite2D node || !IsInstanceValid(node))
            {
                _spriteAllocated = Mathf.Max(_spriteAllocated - 1, 0);
                _activeSprites.RemoveAt(i);
                continue;
            }

            float durationMs = Mathf.Max((float)effect["duration"], 0.01f) * 1000.0f;
            float t = Mathf.Clamp((now - (int)effect["start"]) / durationMs, 0.0f, 1.0f);
            Color modulated = node.Modulate;
            modulated.A = (float)effect["alpha"] * (1.0f - t);
            node.Modulate = modulated;

            if (effect.ContainsKey("popup"))
            {
                Vector2 origin = (Vector2)effect["origin"];
                Vector2 end = (Vector2)effect["end"];
                node.Position = origin.Lerp(end, 1.0f - Mathf.Pow(1.0f - t, 2.0f));
            }

            if (t >= 1.0f)
            {
                RecycleSprite(node);
                _activeSprites.RemoveAt(i);
            }
        }

        // Floating score popups rise ~44px and fade over 700ms.
        for (int i = _activePopups.Count - 1; i >= 0; i--)
        {
            var popupEffect = _activePopups[i];
            if (popupEffect["node"] is not Label popup || !IsInstanceValid(popup))
            {
                _activePopups.RemoveAt(i);
                continue;
            }

            float popupT = Mathf.Clamp((now - (int)popupEffect["start"]) / 700.0f, 0.0f, 1.0f);
            Color modulated = popup.Modulate;
            modulated.A = popupT < 0.15f ? 1.0f : Mathf.Clamp(1.0f - (popupT - 0.15f) / 0.85f, 0.0f, 1.0f);
            popup.Modulate = modulated;
            popup.Position = (Vector2)popupEffect["origin"] + new Vector2(0.0f, -44.0f * (1.0f - Mathf.Pow(1.0f - popupT, 2.0f)));

            if (popupT >= 1.0f)
            {
                modulated = popup.Modulate;
                modulated.A = 0.0f;
                popup.Modulate = modulated;
                popup.Material = null;
                if (_popupPool.Count < MaxPopupPool && !_popupPool.Contains(popup))
                    _popupPool.Add(popup);
                _activePopups.RemoveAt(i);
            }
        }

        // Screen flashes (and the vignette rect) fade their alpha out.
        for (int i = _activeScreens.Count - 1; i >= 0; i--)
        {
            var effect = _activeScreens[i];
            if (effect["node"] is not ColorRect node || !IsInstanceValid(node))
            {
                _screenAllocated = Mathf.Max(_screenAllocated - 1, 0);
                _activeScreens.RemoveAt(i);
                continue;
            }

            float durationMs = Mathf.Max((float)effect["duration"], 0.01f) * 1000.0f;
            float t = Mathf.Clamp((now - (int)effect["start"]) / durationMs, 0.0f, 1.0f);
            Color color = node.Color;
            color.A = (float)effect["alpha"] * (1.0f - t);
            node.Color = color;

            if (t >= 1.0f)
            {
                node.Visible = false;
                _activeScreens.RemoveAt(i);
                if (_screenPool.Count < MaxScreenPool && !_screenPool.Contains(node))
                    _screenPool.Add(node);
            }
        }
    }

    private void RecycleParticle(CpuParticles2D particle)
    {
        if (!IsInstanceValid(particle)) return;
        particle.Emitting = false;
        Color modulated = particle.Modulate;
        modulated.A = 0.0f;
        particle.Modulate = modulated;
        if (!_particlePool.Contains(particle) && _particlePool.Count < MaxParticlePool)
            _particlePool.Add(particle);
        else if (!_particlePool.Contains(particle))
        {
            _particleAllocated = Mathf.Max(_particleAllocated - 1, 0);
            particle.QueueFree();
        }
    }

    private void RecycleLine(Line2D line)
    {
        if (!IsInstanceValid(line)) return;
        line.ClearPoints();
        Color modulated = line.Modulate;
        modulated.A = 0.0f;
        line.Modulate = modulated;
        line.Visible = false;
        if (_linePool.Count < MaxLinePool && !_linePool.Contains(line))
            _linePool.Add(line);
    }

    private void RecycleSprite(Sprite2D sprite)
    {
        if (!IsInstanceValid(sprite)) return;
        Color modulated = sprite.Modulate;
        modulated.A = 0.0f;
        sprite.Modulate = modulated;
        sprite.Visible = false;
        sprite.Material = null;
        if (_spritePool.Count < MaxSpritePool && !_spritePool.Contains(sprite))
            _spritePool.Add(sprite);
    }

    private Line2D LineEffect(Vector2 from, Vector2 to, Color color, float duration, bool isRing, float width, float radius)
    {
        if (_world == null || !IsInstanceValid(_world) || _activeLines.Count >= MaxLinePool) return null;
        var line = AcquireLine();
        if (line == null) return null;
        line.ClearPoints();
        if (isRing) line.Points = _ringUnitPoints;
        else line.Points = new Vector2[] { Vector2.Zero, Vector2.Zero };
        line.DefaultColor = color;
        line.Modulate = Colors.White;
        line.Position = isRing ? from : Vector2.Zero;
        line.Width = width;
        line.Visible = true;
        line.ZIndex = 55;
        _activeLines.Add(new Dictionary<string, object> { { "node", line }, { "start", (int)Time.GetTicksMsec() }, { "duration", Mathf.Max(duration, 0.01f) }, { "ring", isRing }, { "width", width }, { "radius", radius }, { "from", from }, { "to", to } });
        return line;
    }

    private CpuParticles2D ParticleEffect(Vector2 at, Color color, int amount, float speed, float lifetime, float scale, Vector2 direction, float spread, bool spinning)
    {
        if (_world == null || !IsInstanceValid(_world) || _particleTex == null || _activeParticles.Count >= MaxParticlePool) return null;
        var p = AcquireParticle();
        if (p == null) return null;
        p.Texture = _particleTex;
        p.Position = ClampEffectPosition(at);
        p.Amount = Mathf.Max(amount, 1);
        p.Lifetime = Mathf.Max(lifetime, 0.05f);
        p.OneShot = true;
        p.Explosiveness = 1.0f;
        p.Direction = direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector2.Up;
        p.Spread = spread;
        p.InitialVelocityMin = speed * (spinning ? 0.5f : 0.4f);
        p.InitialVelocityMax = speed;
        p.Gravity = spinning ? new Vector2(0, 90) : new Vector2(0, 220);
        p.ScaleAmountMin = scale * 0.45f;
        p.ScaleAmountMax = scale;
        p.AngularVelocityMin = spinning ? -420.0f : 0.0f;
        p.AngularVelocityMax = spinning ? 420.0f : 0.0f;
        p.DampingMin = spinning ? 160.0f : 0.0f;
        p.DampingMax = spinning ? 280.0f : 0.0f;
        p.Color = color;
        p.ZIndex = 50;
        p.Emitting = true;
        p.Restart();
        _activeParticles.Add(new Dictionary<string, object> { { "node", p }, { "until", (int)Time.GetTicksMsec() + (int)(p.Lifetime * 1000.0f) } });
        return p;
    }

    private Vector2 ClampEffectPosition(Vector2 at) => new Vector2(Mathf.Clamp(at.X, 8.0f, ArenaRect.Size.X - 8.0f), Mathf.Clamp(at.Y, 8.0f, ArenaRect.Size.Y - 8.0f));

    private CanvasItemMaterial Additive()
    {
        if (_additiveMaterial == null || !IsInstanceValid(_additiveMaterial))
        {
            _additiveMaterial = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        }
        return _additiveMaterial;
    }

    private CanvasLayer EnsureScreenLayer()
    {
        if (_screenLayer == null || !IsInstanceValid(_screenLayer))
        {
            _screenLayer = new CanvasLayer { Layer = 4 };
            if (_world != null) _world.AddChild(_screenLayer);
        }
        return _screenLayer;
    }

    private ColorRect AcquireScreen()
    {
        while (_screenPool.Count > 0)
        {
            var pooledRef = _screenPool[_screenPool.Count - 1];
            _screenPool.RemoveAt(_screenPool.Count - 1);
            if (IsInstanceValid(pooledRef))
            {
                pooledRef.Visible = true;
                return pooledRef;
            }
            _screenAllocated = Mathf.Max(_screenAllocated - 1, 0);
        }
        if (_screenAllocated >= MaxScreenPool) return null;
        if (_activeScreens.Count >= MaxScreenPool) return null;
        var rect = new ColorRect();
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        rect.MouseFilter = Control.MouseFilterEnum.Ignore;
        rect.Visible = false;
        EnsureScreenLayer().AddChild(rect);
        _screenAllocated += 1;
        return rect;
    }

    private Line2D AcquireLine()
    {
        while (_linePool.Count > 0)
        {
            var pooledRef = _linePool[_linePool.Count - 1];
            _linePool.RemoveAt(_linePool.Count - 1);
            if (IsInstanceValid(pooledRef)) return pooledRef;
        }
        if (_activeLines.Count >= MaxLinePool) return null;
        if (_linePool.Count + _activeLines.Count >= MaxLinePool) return null;
        var line = new Line2D { Closed = false, Antialiased = true };
        _world.AddChild(line);
        return line;
    }

    private Sprite2D AcquireSprite()
    {
        while (_spritePool.Count > 0)
        {
            var pooledRef = _spritePool[_spritePool.Count - 1];
            _spritePool.RemoveAt(_spritePool.Count - 1);
            if (IsInstanceValid(pooledRef))
            {
                pooledRef.Visible = true;
                return pooledRef;
            }
            _spriteAllocated = Mathf.Max(_spriteAllocated - 1, 0);
        }
        if (_spriteAllocated >= MaxSpritePool) return null;
        var sprite = new Sprite2D();
        _world.AddChild(sprite);
        _spriteAllocated += 1;
        return sprite;
    }

    private CpuParticles2D AcquireParticle()
    {
        while (_particlePool.Count > 0)
        {
            var pooledRef = _particlePool[_particlePool.Count - 1];
            _particlePool.RemoveAt(_particlePool.Count - 1);
            if (IsInstanceValid(pooledRef))
            {
                pooledRef.Modulate = new Color(1, 1, 1, 1);
                return pooledRef;
            }
            _particleAllocated = Mathf.Max(_particleAllocated - 1, 0);
        }
        if (_particleAllocated >= MaxParticlePool) return null;
        var particle = new CpuParticles2D { OneShot = true, ZIndex = 50 };
        _world.AddChild(particle);
        _particleAllocated += 1;
        return particle;
    }

    private Label AcquirePopup()
    {
        while (_popupPool.Count > 0)
        {
            var pooledRef = _popupPool[_popupPool.Count - 1];
            _popupPool.RemoveAt(_popupPool.Count - 1);
            if (IsInstanceValid(pooledRef)) return pooledRef;
        }
        if (_popupPool.Count + _activePopups.Count >= MaxPopupPool) return null;
        var label = new Label { HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color(1, 1, 1, 0), ZIndex = 100 };
        _world.AddChild(label);
        return label;
    }

    private void SetCameraZoomPunch(float weight)
    {
        if (_camera == null) return;
        float floorZoom = 1.0f;
        if (_world != null)
        {
            var floorVal = _world.Get("_camera_floor");
            if (floorVal.VariantType == Variant.Type.Float) floorZoom = Mathf.Max((float)floorVal, 1.0f);
        }
        float factor = 1.0f + _zoomAmount * weight;
        Vector2 target = _cameraBaseZoom * factor;
        bool bossCamera = _world != null && _world.Get("boss_cam").As<Node>() == _camera;
        float minimum = floorZoom * (bossCamera ? 1.2f : 1.0f);
        _camera.Zoom = new Vector2(Mathf.Max(target.X, minimum), Mathf.Max(target.Y, minimum));
    }
}