using Godot;

public partial class SpaceBackdrop : CanvasLayer
{
    public static readonly Texture2D BackdropTexture = GD.Load<Texture2D>("res://assets/generated/menu_nebula_backdrop.png");
    public static readonly ShaderMaterial StarMaterial = GD.Load<ShaderMaterial>("res://shaders/menu_bg_material.tres");

    public static readonly Vector2 ArenaCenter = new Vector2(640.0f, 360.0f);
    public static readonly Vector2 ArenaHalfSize = new Vector2(640.0f, 360.0f);
    public const float PlateOverscan = 1.12f;
    public static readonly Vector2 PlateParallaxPixels = new Vector2(24.0f, 18.0f);
    public static readonly Vector2 DistantStarParallaxUv = new Vector2(0.025f, 0.018f);
    public static readonly Vector2 NearStarParallaxUv = new Vector2(0.065f, 0.048f);
    public const float ParallaxResponse = 8.0f;

    [Export] public float PlateOpacity { get; set; } = 1.0f;
    [Export] public float StarOpacityScale { get; set; } = 1.0f;
    [Export] public NodePath ParallaxTargetPath { get; set; } = new NodePath("../Player");

    private ShaderMaterial _distantMaterial;
    private ShaderMaterial _nearMaterial;
    private Vector2 _distantFieldOrigin = Vector2.Zero;
    private Vector2 _nearFieldOrigin = new Vector2(29.0f, 17.0f);
    private Vector2 _plateRestPosition = Vector2.Zero;
    private Vector2 _plateParallaxLimit = PlateParallaxPixels;
    private Vector2 _parallaxAmount = Vector2.Zero;
    private Node2D _parallaxTarget;
    private bool _motionEnabled = true;

    private TextureRect _basePlate;
    private ColorRect _distantStars;
    private ColorRect _nearStars;

    public override void _Ready()
    {
        _basePlate = GetNode<TextureRect>("Background/BasePlate");
        _distantStars = GetNode<ColorRect>("Background/DistantStars");
        _nearStars = GetNode<ColorRect>("Background/NearStars");

        _basePlate.Texture = BackdropTexture;
        _basePlate.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _basePlate.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        _basePlate.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        _basePlate.Material = null;
        _basePlate.Modulate = new Color(1, 1, 1, PlateOpacity);

        _parallaxTarget = GetNodeOrNull(ParallaxTargetPath) as Node2D;

        ConfigureStarLayers();
        GetViewport().SizeChanged += FitPlate;
        FitPlate();
        if (!IsInstanceValid(_parallaxTarget) && GetParent() is Game)
            GD.PushWarning("SpaceBackdrop: configured parallax target is missing; camera parallax is disabled");
        GameState.Instance.SettingsChanged += ApplyMotionPreference;
        ApplyMotionPreference();
    }

    public override void _Process(double delta)
    {
        Vector2 targetAmount = Vector2.Zero;
        if (_motionEnabled && IsInstanceValid(_parallaxTarget))
        {
            Vector2 targetOffset = _parallaxTarget.GlobalPosition - ArenaCenter;
            targetAmount = new Vector2(
                Mathf.Clamp(targetOffset.X / ArenaHalfSize.X, -1.0f, 1.0f),
                Mathf.Clamp(targetOffset.Y / ArenaHalfSize.Y, -1.0f, 1.0f));
        }
        if (_motionEnabled)
        {
            float followWeight = 1.0f - Mathf.Exp(-ParallaxResponse * (float)delta);
            _parallaxAmount = _parallaxAmount.Lerp(targetAmount, followWeight);
        }
        else
        {
            _parallaxAmount = Vector2.Zero;
        }
        ApplyParallax(_parallaxAmount);
    }

    private void ConfigureStarLayers()
    {
        _distantMaterial = StarMaterial.Duplicate() as ShaderMaterial;
        _distantMaterial.SetShaderParameter("star_density", 0.0015);
        _distantMaterial.SetShaderParameter("star_opacity", 0.14 * StarOpacityScale);
        _distantMaterial.SetShaderParameter("star_drift", 0.0025);
        _distantMaterial.SetShaderParameter("star_scale", 1.0);
        _distantMaterial.SetShaderParameter("field_offset", _distantFieldOrigin);
        _distantMaterial.SetShaderParameter("parallax_uv_offset", Vector2.Zero);
        _distantMaterial.SetShaderParameter("horizontal_expand", 1.0);
        _distantMaterial.SetShaderParameter("horizontal_offset", 0.0);
        _distantStars.Material = _distantMaterial;
        _distantStars.MouseFilter = Control.MouseFilterEnum.Ignore;
        _distantStars.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;

        _nearMaterial = StarMaterial.Duplicate() as ShaderMaterial;
        _nearMaterial.SetShaderParameter("star_density", 0.0008);
        _nearMaterial.SetShaderParameter("star_opacity", 0.22 * StarOpacityScale);
        _nearMaterial.SetShaderParameter("star_drift", 0.005);
        _nearMaterial.SetShaderParameter("star_scale", 1.55);
        _nearMaterial.SetShaderParameter("field_offset", _nearFieldOrigin);
        _nearMaterial.SetShaderParameter("parallax_uv_offset", Vector2.Zero);
        _nearMaterial.SetShaderParameter("horizontal_expand", 1.0);
        _nearMaterial.SetShaderParameter("horizontal_offset", 0.0);
        _nearStars.Material = _nearMaterial;
        _nearStars.MouseFilter = Control.MouseFilterEnum.Ignore;
        _nearStars.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
    }

    private void FitPlate()
    {
        Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
        Vector2 textureSize = BackdropTexture.GetSize();
        float scaleFactor = Mathf.Max(viewportSize.X / textureSize.X, viewportSize.Y / textureSize.Y);
        Vector2 renderedSize = textureSize * scaleFactor * PlateOverscan;
        _basePlate.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _plateRestPosition = (viewportSize - renderedSize) * 0.5f;
        _basePlate.Size = renderedSize;
        _basePlate.Scale = Vector2.One;
        float cropFraction = Mathf.Max(0.0f, (renderedSize.X - viewportSize.X) / renderedSize.X);
        _plateParallaxLimit = new Vector2(
            Mathf.Max((renderedSize.X - viewportSize.X) * 0.5f, 0.0f),
            Mathf.Max((renderedSize.Y - viewportSize.Y) * 0.5f, 0.0f));
        float horizontalExpand = viewportSize.X / renderedSize.X;
        float horizontalOffset = renderedSize.X <= viewportSize.X ? 0.0f : cropFraction * 0.5f;
        foreach (var starLayer in new[] { _distantStars, _nearStars })
        {
            var starMaterial = starLayer.Material as ShaderMaterial;
            starMaterial.SetShaderParameter("horizontal_crop", cropFraction);
            starMaterial.SetShaderParameter("horizontal_expand", horizontalExpand);
            starMaterial.SetShaderParameter("horizontal_offset", horizontalOffset);
            starLayer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft, Control.LayoutPresetMode.Minsize, 0);
            starLayer.Position = _plateRestPosition;
            starLayer.Size = renderedSize;
        }
        ApplyParallax(_parallaxAmount);
    }

    private void ApplyParallax(Vector2 amount)
    {
        Vector2 plateOffset = new Vector2(
            Mathf.Min(PlateParallaxPixels.X, _plateParallaxLimit.X),
            Mathf.Min(PlateParallaxPixels.Y, _plateParallaxLimit.Y));
        _basePlate.Position = _plateRestPosition - amount * plateOffset;
        _distantMaterial.SetShaderParameter("field_offset", _distantFieldOrigin);
        _distantMaterial.SetShaderParameter("parallax_uv_offset", amount * DistantStarParallaxUv);
        _distantStars.Position = _plateRestPosition - amount * new Vector2(8.0f, 6.0f);
        _nearMaterial.SetShaderParameter("field_offset", _nearFieldOrigin);
        _nearMaterial.SetShaderParameter("parallax_uv_offset", amount * NearStarParallaxUv);
        _nearStars.Position = _plateRestPosition - amount * new Vector2(20.0f, 14.0f);
    }

    private void ApplyMotionPreference()
    {
        _motionEnabled = !GameState.Instance.ReduceMotion;
        float motionScale = _motionEnabled ? 1.0f : 0.0f;
        foreach (var starLayer in new[] { _distantStars, _nearStars })
        {
            var starMaterial = starLayer.Material as ShaderMaterial;
            starMaterial.SetShaderParameter("motion_scale", motionScale);
        }
        if (!_motionEnabled)
        {
            _parallaxAmount = Vector2.Zero;
            ApplyParallax(_parallaxAmount);
        }
        SetProcess(_motionEnabled && IsInstanceValid(_parallaxTarget));
    }
}