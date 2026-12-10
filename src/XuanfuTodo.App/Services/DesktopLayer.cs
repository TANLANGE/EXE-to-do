using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace XuanfuTodo;

/// <summary>
/// 把面板留在壁纸上面、普通窗口下面。
///
/// 没有把窗口 SetParent 到 WorkerW。Avalonia 的透明窗口走分层/合成表面，
/// 挂进桌面 WorkerW 后，在不少 Windows 10 和 Windows 11 上会变成黑底、收不到点击，
/// 或者在 24H2 上被壁纸盖住。24H2 起 SHELLDLL_DefView 和壁纸 WorkerW 都是 Progman 的子窗口，
/// 不再有一个稳定的顶层 WorkerW 可以挂。
///
/// 这里改成：窗口仍是顶层窗口，这样透明和输入都正常；加上 WS_EX_TOOLWINDOW，
/// 不进任务栏、不进 Alt+Tab；在 WM_WINDOWPOSCHANGING 里把 Z 序钉死在 HWND_BOTTOM。
/// 点在文字和按钮上时返回 MA_NOACTIVATE，避免点击把窗口抬到别的程序上面。
/// 点在输入框上才允许激活，方便打字，但 Z 序仍然钉在最底。
/// 保护打开后吞掉 SC_MINIMIZE，并拒绝 SWP_HIDEWINDOW，让 Win+D / Win+M 留下面板。
/// 托盘里的「隐藏」会暂时放开。
/// </summary>
static class DesktopLayer
{
    const int GwlExStyle = -20;
    const int GwlpWndProc = -4;
    const uint WmWindowPosChanging = 0x0046;
    const uint WmMouseActivate = 0x0021;
    const uint WmSysCommand = 0x0112;
    const uint WmActivate = 0x0006;
    const int MaNoActivate = 3;
    const int ScMinimize = 0xF020;
    const long WsExToolWindow = 0x00000080;
    const long WsExAppWindow = 0x00040000;
    const uint SwpNoSize = 0x0001;
    const uint SwpNoMove = 0x0002;
    const uint SwpNoZOrder = 0x0004;
    const uint SwpNoActivate = 0x0010;
    const uint SwpHideWindow = 0x0080;

    static readonly IntPtr HwndBottom = new(1);
    static IntPtr _hwnd;
    static IntPtr _previous;
    static WndProc? _proc;
    static bool _guard;
    static bool _allowActivate;
    static PixelRect[] _inputs = Array.Empty<PixelRect>();
    static DispatcherTimer? _keepAlive;

    public static volatile bool AllowHide;

    public static string Describe { get; private set; } =
        "尚未挂接。非 Windows 上不会改 Z 序。";

    public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom);

    public static void SetInputRects(PixelRect[] rects) => _inputs = rects;

    public static void Attach(IntPtr hwnd)
    {
        if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero || _hwnd == hwnd)
            return;
        _hwnd = hwnd;
        ApplyExStyle();
        _proc = Hook;
        _previous = SetWindowLongPtr(hwnd, GwlpWndProc, Marshal.GetFunctionPointerForDelegate(_proc));
        KeepBottom();
        _keepAlive ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _keepAlive.Tick -= OnKeepAlive;
        _keepAlive.Tick += OnKeepAlive;
        if (!_keepAlive.IsEnabled)
            _keepAlive.Start();
        Describe = "顶层透明窗口，Z 序钉在 HWND_BOTTOM（壁纸之上、普通窗口之下），不进任务栏。点击不抬升；Win+D 拒绝最小化。";
    }

    public static void EnableGuard() => _guard = true;

    public static void KeepBottom()
    {
        if (!OperatingSystem.IsWindows() || _hwnd == IntPtr.Zero || AllowHide)
            return;
        SetWindowPos(_hwnd, HwndBottom, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    public static void FocusForTyping()
    {
        _allowActivate = true;
        if (!OperatingSystem.IsWindows() || _hwnd == IntPtr.Zero)
            return;
        SetForegroundWindow(_hwnd);
        KeepBottom();
    }

    public static bool TryGetCursor(out int x, out int y)
    {
        x = 0;
        y = 0;
        if (!OperatingSystem.IsWindows() || !GetCursorPos(out var point))
            return false;
        x = point.X;
        y = point.Y;
        return true;
    }

    static void OnKeepAlive(object? sender, EventArgs e) => KeepBottom();

    static void ApplyExStyle()
    {
        var ex = GetWindowLongPtr(_hwnd, GwlExStyle).ToInt64();
        ex |= WsExToolWindow;
        ex &= ~WsExAppWindow;
        SetWindowLongPtr(_hwnd, GwlExStyle, new IntPtr(ex));
    }

    static bool CursorOverInput()
    {
        if (!GetCursorPos(out var point))
            return false;
        var rects = _inputs;
        foreach (var rect in rects)
        {
            if (point.X >= rect.Left && point.X < rect.Right && point.Y >= rect.Top && point.Y < rect.Bottom)
                return true;
        }

        return false;
    }

    static IntPtr Hook(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmWindowPosChanging && lParam != IntPtr.Zero)
        {
            var pos = Marshal.PtrToStructure<WindowPos>(lParam);
            var touch = false;
            if (_guard && !AllowHide && (pos.Flags & SwpHideWindow) != 0)
            {
                pos.Flags &= ~SwpHideWindow;
                touch = true;
            }

            if ((pos.Flags & SwpNoZOrder) == 0)
            {
                pos.HwndInsertAfter = HwndBottom;
                if (!_allowActivate && !CursorOverInput())
                    pos.Flags |= SwpNoActivate;
                touch = true;
            }

            if (touch)
                Marshal.StructureToPtr(pos, lParam, false);
        }
        else if (msg == WmActivate && (wParam.ToInt64() & 0xFFFF) == 0)
        {
            _allowActivate = false;
        }
        else if (msg == WmMouseActivate && !AllowHide)
        {
            if (!_allowActivate && !CursorOverInput())
                return new IntPtr(MaNoActivate);
        }
        else if (msg == WmSysCommand && _guard && !AllowHide && (wParam.ToInt64() & 0xFFF0) == ScMinimize)
        {
            return IntPtr.Zero;
        }

        return CallWindowProc(_previous, hWnd, msg, wParam, lParam);
    }

    delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct WindowPos
    {
        public IntPtr Hwnd;
        public IntPtr HwndInsertAfter;
        public int X;
        public int Y;
        public int Cx;
        public int Cy;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WinPoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr newValue);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    static extern IntPtr CallWindowProc(IntPtr previous, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SetWindowPos")]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", EntryPoint = "SetForegroundWindow")]
    static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", EntryPoint = "GetCursorPos")]
    static extern bool GetCursorPos(out WinPoint point);
}
