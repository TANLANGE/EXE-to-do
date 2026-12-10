using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace XuanfuTodo.Controls;

public class NeonBorder : Decorator
{
    public static readonly StyledProperty<bool> ActiveProperty =
        AvaloniaProperty.Register<NeonBorder, bool>(nameof(Active));

    public static readonly StyledProperty<double> PhaseOffsetProperty =
        AvaloniaProperty.Register<NeonBorder, double>(nameof(PhaseOffset));

    public static readonly StyledProperty<double> CornerRadiusProperty =
        AvaloniaProperty.Register<NeonBorder, double>(nameof(CornerRadius), 16);

    public static readonly StyledProperty<bool> AlertProperty =
        AvaloniaProperty.Register<NeonBorder, bool>(nameof(Alert));

    static readonly Color[] Band =
    [
        Color.FromRgb(0, 229, 255),
        Color.FromRgb(168, 85, 247),
        Color.FromRgb(255, 79, 216),
        Color.FromRgb(250, 204, 21)
    ];

    static NeonBorder()
    {
        AffectsRender<NeonBorder>(ActiveProperty, PhaseOffsetProperty, CornerRadiusProperty, AlertProperty);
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

    public bool Alert
    {
        get => GetValue(AlertProperty);
        set => SetValue(AlertProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActiveProperty || change.Property == AlertProperty)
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
        if (Active || Alert)
            NeonClock.Register(this);
        else
            NeonClock.Unregister(this);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var rect = new Rect(10, 8, Math.Max(0, Bounds.Width - 20), Math.Max(0, Bounds.Height - 16));
        if (rect.Width < 4 || rect.Height < 4)
            return;
        var radius = Math.Min(CornerRadius, Math.Min(rect.Width, rect.Height) / 2);
        if (Alert)
        {
            if (!NeonClock.BlinkOn)
                return;
            context.DrawRectangle(
                null,
                new Pen(new SolidColorBrush(Color.FromRgb(255, 40, 40)), 2.6)
                {
                    LineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                },
                rect,
                radius,
                radius);
            return;
        }

        context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 1.2), rect, radius, radius);
        if (!Active)
            return;

        var perimeter = Perimeter(rect, radius);
        // 四段青、紫、粉、黄首尾相接，铺满整圈，不再留空白。
        var segment = perimeter / Band.Length;
        var gap = Math.Max(1, perimeter - segment);
        var shift = ((NeonClock.Phase + PhaseOffset) % 1.0) * perimeter;
        for (var pass = 0; pass < 2; pass++)
        {
            var thickness = pass == 0 ? 9.0 : 2.6;
            var alpha = pass == 0 ? (byte)150 : (byte)255;
            for (var i = 0; i < Band.Length; i++)
            {
                var color = Band[i];
                var pen = new Pen
                {
                    Brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)),
                    Thickness = thickness,
                    LineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round,
                    DashStyle = new DashStyle(new double[] { segment, gap }, shift + i * segment)
                };
                context.DrawRectangle(null, pen, rect, radius, radius);
            }
        }
    }

    static double Perimeter(Rect rect, double radius)
    {
        var straight = 2 * (rect.Width + rect.Height - 4 * radius);
        return Math.Max(1, straight + 2 * Math.PI * radius);
    }
}

public static class NeonClock
{
    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static readonly List<NeonBorder> Live = new();
    static DispatcherTimer? _timer;

    public static double? Frozen { get; set; }

    public static bool? FrozenBlink { get; set; }

    public static double Phase =>
        Frozen ?? (Clock.Elapsed.TotalSeconds / 3.0 % 1.0);

    public static bool BlinkOn =>
        FrozenBlink ?? (Clock.Elapsed.TotalSeconds % 1.0 < 0.5);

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
