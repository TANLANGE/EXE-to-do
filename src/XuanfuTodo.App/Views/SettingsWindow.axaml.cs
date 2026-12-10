using Avalonia.Controls;
using XuanfuTodo.Core;
using XuanfuTodo.ViewModels;

namespace XuanfuTodo.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
        : this(AppServices.Settings, () => { })
    {
    }

    public SettingsWindow(SettingsStore store, Action onChanged)
    {
        InitializeComponent();
        DataContext = new SettingsViewModel(store, onChanged);
    }
}
