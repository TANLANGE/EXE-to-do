using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;

namespace XuanfuTodo.Controls;

public class NeonBorder : Decorator
{
    public static readonly StyledProperty<bool> ActiveProperty =
        AvaloniaProperty.Register<NeonBorder, bool>(nameof(Active));

    public static readonly StyledProperty<double> PhaseOffsetProperty =
        AvaloniaProperty.Register<NeonBorder, double>(nameof(PhaseOffset));

    public static readonly StyledProperty<double> CornerRadiusProperty =
        AvaloniaProperty.Register<NeonBorder, double>(nameof(CornerRadius), 16);

    static NeonBorder()
    {
        AffectsRender<NeonBorder>(ActiveProperty, PhaseOffsetProperty, CornerRadiusProperty);
    }

    public bool Active
    {
        get => GetValue(ActiveProperty);
        set => SetValue(ActiveProperty, value);
    }

    public double PhaseOffset
    {
        get => GetValue(PhaseOffsetProperty);
        set => SetValue(PhaseOffsetProperty, value);
    }

    public double CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActiveProperty)
            SyncClock();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        SyncClock();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        NeonClock.Unregister(this);
        base.OnDetachedFromVisualTree(e);
    }

    void SyncClock()
    {
        if (Active)
            NeonClock.Register(this);
        else
            NeonClock.Unregister(this);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var phase = (NeonClock.Phase + PhaseOffset) % 1.0;
        if (phase < 0)
            phase += 1;
        context.Custom(new RainbowRing(new Rect(Bounds.Size), phase, CornerRadius, Active));
    }
}

sealed class RainbowRing : ICustomDrawOperation
{
    readonly double _phase;
    readonly double _radius;
    readonly bool _active;

    public RainbowRing(Rect bounds, double phase, double radius, bool active)
    {
        Bounds = bounds;
        _phase = phase;
        _radius = radius;
        _active = active;
    }

    public Rect Bounds { get; }

    public void Dispose()
    {
    }

    public bool Equals(ICustomDrawOperation? other) => false;

    public bool HitTest(Point p) => false;

    public void Render(ImmediateDrawingContext context)
    {
        var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
        if (feature == null)
            return;
        using var lease = feature.Lease();
        var canvas = lease.SkCanvas;
        canvas.Save();
        try
        {
            Draw(canvas);
        }
        finally
        {
            canvas.Restore();
        }
    }

    void Draw(SKCanvas canvas)
    {
        const float inset = 18f;
        var rect = new SKRect(
            inset,
            inset,
            Math.Max(inset + 8, (float)Bounds.Width - inset),
            Math.Max(inset + 8, (float)Bounds.Height - inset));
        var radius = (float)Math.Min(_radius, Math.Min(rect.Width, rect.Height) / 2f);
        using var path = new SKPath();
        path.AddRoundRect(rect, radius, radius);

        if (!_active)
        {
            using var idle = new SKPaint
            {
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.5f,
                Color = new SKColor(255, 255, 255, 70),
                IsAntialias = true
            };
            canvas.DrawPath(path, idle);
            return;
        }

        var turn = (float)(_phase * 360.0);
        using var shader = SKShader.CreateSweepGradient(
            new SKPoint(rect.MidX, rect.MidY),
            NeonBorderColors.Rainbow,
            NeonBorderColors.Positions,
            SKShaderTileMode.Clamp,
            turn,
            turn + 360f);
        DrawGlow(canvas, path, shader, 12f, 6f);
        DrawGlow(canvas, path, shader, 7f, 2.4f);
        using var core = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 3.6f,
            Shader = shader,
            IsAntialias = true,
            StrokeJoin = SKStrokeJoin.Round
        };
        canvas.DrawPath(path, core);
    }

    static void DrawGlow(SKCanvas canvas, SKPath path, SKShader shader, float stroke, float blur)
    {
        using var paint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeWidth = stroke,
            Shader = shader,
            IsAntialias = true,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur),
            StrokeJoin = SKStrokeJoin.Round
        };
        canvas.DrawPath(path, paint);
    }
}

static class NeonBorderColors
{
    public static SKColor[] Rainbow { get; } =
    [
        new(196, 0, 42),
        new(255, 138, 0),
        new(255, 42, 42),
        new(46, 229, 96),
        new(0, 240, 255),
        new(47, 107, 255),
        new(196, 61, 255),
        new(196, 0, 42)
    ];

    public static float[] Positions { get; } = [0f, 1f / 7f, 2f / 7f, 3f / 7f, 4f / 7f, 5f / 7f, 6f / 7f, 1f];
}

public static class NeonClock
{
    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static readonly List<NeonBorder> Live = new();
    static DispatcherTimer? _timer;

    public static double? Frozen { get; set; }

    public static double Phase =>
        Frozen ?? (Clock.Elapsed.TotalSeconds / 3.0 % 1.0);

    public static void Register(NeonBorder border)
    {
        if (!Live.Contains(border))
            Live.Add(border);
        if (Frozen != null)
            return;
        _timer ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(32) };
        _timer.Tick -= Tick;
        _timer.Tick += Tick;
        if (!_timer.IsEnabled)
            _timer.Start();
    }

    public static void Unregister(NeonBorder border) => Live.Remove(border);

    static void Tick(object? sender, EventArgs e)
    {
        foreach (var border in Live.ToArray())
            border.InvalidateVisual();
    }
}
