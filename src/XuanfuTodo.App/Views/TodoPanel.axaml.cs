using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace XuanfuTodo.Views;

public partial class TodoPanel : UserControl
{
    public event EventHandler<PointerPressedEventArgs>? HeaderPressed;
    public event EventHandler<PointerPressedEventArgs>? ResizePressed;
    public event EventHandler? SettingsRequested;

    public TodoPanel()
    {
        InitializeComponent();
    }

    void OnHeaderPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsInsideButton(e.Source))
            return;
        HeaderPressed?.Invoke(this, e);
    }

    void OnResizePressed(object? sender, PointerPressedEventArgs e)
    {
        ResizePressed?.Invoke(this, e);
        e.Handled = true;
    }

    void OnSettingsClick(object? sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);

    void OnAddKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        if (DataContext is ViewModels.MainViewModel vm)
            vm.AddNew();
        e.Handled = true;
    }

    void OnAddGotFocus(object? sender, RoutedEventArgs e) => DesktopLayer.FocusForTyping();

    static bool IsInsideButton(object? source)
    {
        var current = source as StyledElement;
        while (current != null)
        {
            if (current is Button)
                return true;
            current = current.Parent;
        }

        return false;
    }
}
