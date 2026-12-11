using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using XuanfuTodo.ViewModels;

namespace XuanfuTodo.Views;

public partial class TodoCard : UserControl
{
    TodoItemViewModel? _watched;

    public TodoCard()
    {
        InitializeComponent();
        SetActions(false);
        DataContextChanged += (_, _) => Watch(DataContext as TodoItemViewModel);
        EditContentBox.KeyDown += OnEditKey;
        EditDueBox.KeyDown += OnEditKey;
    }

    public bool ActionsOpen => ActionButtons.Opacity > 0.9 && ActionButtons.IsHitTestVisible;

    public StackPanel TextContent => ContentHost;

    void OnCardEntered(object? sender, PointerEventArgs e) => SetActions(true);

    void OnCardExited(object? sender, PointerEventArgs e)
    {
        var point = e.GetPosition(HitSurface);
        if (point.X >= 0 && point.Y >= 0 && point.X < HitSurface.Bounds.Width && point.Y < HitSurface.Bounds.Height)
            return;
        SetActions(false);
    }

    void SetActions(bool open)
    {
        ActionButtons.Opacity = open ? 1 : 0;
        ActionButtons.IsHitTestVisible = open;
    }

    void Watch(TodoItemViewModel? vm)
    {
        if (_watched != null)
            _watched.PropertyChanged -= OnItemChanged;
        _watched = vm;
        if (_watched != null)
        {
            _watched.PropertyChanged += OnItemChanged;
            // Refresh 复用正在编辑的 VM 时，DataContext 会再绑一次，但 IsEditing 不会再跳变；
            // 这里补一次聚焦，避免输入框丢焦点后看起来像“编辑被关掉了”。
            if (_watched.IsEditing)
                FocusEdit();
        }
    }

    void FocusEdit()
    {
        DesktopLayer.FocusForTyping();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => EditContentBox.Focus());
    }

    void OnItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TodoItemViewModel.IsEditing) && _watched?.IsEditing == true)
            FocusEdit();
    }

    void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is TodoItemViewModel vm)
            vm.BeginEdit();
    }

    void OnEditKey(object? sender, KeyEventArgs e)
    {
        if (DataContext is not TodoItemViewModel vm)
            return;
        if (e.Key == Key.Enter)
        {
            vm.SaveEdit();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            vm.CancelEditCommand.Execute(null);
            e.Handled = true;
        }
    }
}
