using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XuanfuTodo.Core;
using XuanfuTodo.ViewModels;

namespace XuanfuTodo.Views;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm;
    readonly HttpClient _http = UpdateChecker.CreateClient();
    SettingsWindow? _settings;
    bool _exit;
    bool _drag;
    bool _resize;
    PixelPoint _origin;
    int _cursorX;
    int _cursorY;
    double _startWidth;
    double _startHeight;

    public MainWindow()
    {
        InitializeComponent();
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        if (AppServices.Todos == null || AppServices.Settings == null)
            throw new InvalidOperationException("数据还没有准备好。");
        _vm = new MainViewModel(AppServices.Todos, AppServices.Settings);
        DataContext = _vm;
        Panel.HeaderPressed += OnHeaderPressed;
        Panel.ResizePressed += OnResizePressed;
        Panel.SettingsRequested += (_, _) => OpenSettings();
        PointerMoved += OnPointerMoved;
        PointerReleased += OnPointerReleased;
        LayoutUpdated += (_, _) => CacheInputs();
        if (!string.IsNullOrWhiteSpace(AppServices.WriteError))
            _vm.PullStatus();
    }

    public void ToggleVisible()
    {
        if (IsVisible)
            HideToTray();
        else
        {
            Show();
            DesktopLayer.KeepBottom();
        }
    }

    public void OpenSettings()
    {
        if (_settings != null)
        {
            _settings.Show();
            _settings.Activate();
            return;
        }

        _settings = new SettingsWindow(AppServices.Settings, () => _vm.Refresh());
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    public void CheckForUpdatesManual() => _ = CheckAsync(manual: true);

    public void ExitApp()
    {
        _exit = true;
        PrepareForExit();
        Close();
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }

    public void PrepareForExit()
    {
        _exit = true;
        DesktopLayer.AllowHide = true;
        SavePlacement();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        Place();
        var handle = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle != IntPtr.Zero && OperatingSystem.IsWindows())
        {
            DesktopLayer.Attach(handle);
            DesktopLayer.EnableGuard();
        }

        _ = CheckAsync(manual: false);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_exit)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        SavePlacement();
        DesktopLayer.AllowHide = true;
        base.OnClosing(e);
    }

    void HideToTray()
    {
        DesktopLayer.AllowHide = true;
        try
        {
            Hide();
        }
        finally
        {
            DesktopLayer.AllowHide = false;
        }
    }

    async Task CheckAsync(bool manual)
    {
        if (string.Equals(Environment.GetEnvironmentVariable("XUANFU_NO_UPDATE"), "1", StringComparison.Ordinal))
            return;
        var info = await UpdateChecker.CheckAsync(_http, AppVersion.Current, CancellationToken.None);
        await Dispatcher.UIThread.InvokeAsync(() => _vm.ShowUpdate(info, manual));
    }

    void Place()
    {
        var settings = AppServices.Settings.Document;
        Width = settings.Width;
        Height = settings.Height;
        if (Screens == null || Screens.ScreenCount == 0)
            return;
        if (settings.Left is double left && settings.Top is double top)
        {
            Position = new PixelPoint((int)left, (int)top);
            if (!IntersectsAny())
                MoveToDefault();
        }
        else
        {
            MoveToDefault();
        }
    }

    void MoveToDefault()
    {
        var screen = Screens?.Primary ?? Screens?.All.FirstOrDefault();
        if (screen == null)
            return;
        var area = screen.WorkingArea;
        var scale = RenderScaling <= 0 ? 1 : RenderScaling;
        var width = (int)(Width * scale);
        var x = area.X + area.Width - width - 24;
        var y = area.Y + 48;
        Position = new PixelPoint(x, y);
    }

    bool IntersectsAny()
    {
        if (Screens == null)
            return true;
        var scale = RenderScaling <= 0 ? 1 : RenderScaling;
        var width = (int)(Width * scale);
        var height = (int)(Height * scale);
        foreach (var screen in Screens.All)
        {
            var area = screen.Bounds;
            var separated = Position.X + width <= area.X
                            || Position.X >= area.X + area.Width
                            || Position.Y + height <= area.Y
                            || Position.Y >= area.Y + area.Height;
            if (!separated)
                return true;
        }

        return false;
    }

    void OnHeaderPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        if (OperatingSystem.IsWindows() && DesktopLayer.TryGetCursor(out var x, out var y))
        {
            _drag = true;
            _resize = false;
            _origin = Position;
            _cursorX = x;
            _cursorY = y;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        BeginMoveDrag(e);
    }

    void OnResizePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        if (!DesktopLayer.TryGetCursor(out var x, out var y))
            return;
        _resize = true;
        _drag = false;
        _cursorX = x;
        _cursorY = y;
        _startWidth = Width;
        _startHeight = Height;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if ((!_drag && !_resize) || !DesktopLayer.TryGetCursor(out var x, out var y))
            return;
        var dx = x - _cursorX;
        var dy = y - _cursorY;
        if (_drag)
        {
            Position = new PixelPoint(_origin.X + dx, _origin.Y + dy);
            return;
        }

        var scale = RenderScaling <= 0 ? 1 : RenderScaling;
        Width = Math.Clamp(_startWidth + dx / scale, 280, 900);
        Height = Math.Clamp(_startHeight + dy / scale, 360, 1200);
    }

    void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_drag && !_resize)
            return;
        _drag = false;
        _resize = false;
        e.Pointer.Capture(null);
        if (!IntersectsAny())
            MoveToDefault();
        SavePlacement();
    }

    void SavePlacement()
    {
        if (AppServices.Settings == null || Width < 100 || Height < 100)
            return;
        AppServices.Settings.TryUpdate(settings =>
        {
            settings.Left = Position.X;
            settings.Top = Position.Y;
            settings.Width = Width;
            settings.Height = Height;
        });
    }

    void CacheInputs()
    {
        if (!OperatingSystem.IsWindows())
            return;
        try
        {
            var list = new List<DesktopLayer.PixelRect>();
            foreach (var visual in Descendants(this))
            {
                if (visual is not (TextBox or ComboBox) || !visual.IsVisible)
                    continue;
                var topLeft = visual.PointToScreen(default);
                var bottomRight = visual.PointToScreen(new Point(visual.Bounds.Width, visual.Bounds.Height));
                list.Add(new DesktopLayer.PixelRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y));
            }

            DesktopLayer.SetInputRects(list.ToArray());
        }
        catch
        {
            // 窗口还没排好版时跳过。
        }
    }

    static IEnumerable<Control> Descendants(Control root)
    {
        foreach (var child in root.GetVisualChildren())
        {
            if (child is not Control control)
                continue;
            yield return control;
            foreach (var nested in Descendants(control))
                yield return nested;
        }
    }
}
