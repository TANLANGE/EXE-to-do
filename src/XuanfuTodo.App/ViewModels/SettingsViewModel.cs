using System.Collections.ObjectModel;
using XuanfuTodo.Core;

namespace XuanfuTodo.ViewModels;

public sealed class CategoryRow
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required RelayCommand DeleteCommand { get; init; }
}

public sealed class SettingsViewModel : Observable
{
    readonly SettingsStore _store;
    readonly Action _onChanged;
    bool _loading;
    bool _neon = true;
    bool _categories = true;
    bool _hideWindowBeforeStart = true;
    bool _startup;
    CompletedDisplayMode _mode = CompletedDisplayMode.GrayStrike;

    public SettingsViewModel(SettingsStore store, Action onChanged)
    {
        _store = store;
        _onChanged = onChanged;
        AddCategoryCommand = new RelayCommand(AddCategory);
        Reload();
        _store.Reloaded += () =>
        {
            if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
                Reload();
            else
                Avalonia.Threading.Dispatcher.UIThread.Post(Reload);
        };
    }

    public RelayCommand AddCategoryCommand { get; }
    public ObservableCollection<CategoryRow> Categories { get; } = new();
    public string DataDirectory => Path.GetDirectoryName(_store.FilePath) ?? "";
    public string VersionText => "版本 " + AppVersion.Current;
    public string? Error { get; private set; }
    public string NewCategoryName { get; set; } = "";

    public string StartupHint => StartupRegistration.CanRegister
        ? "开启后，登录 Windows 会启动这个文件夹里的 XuanfuTodo.exe。文件夹如果挪了位置，下次打开会改到新路径。"
        : "开机自启只会写给名为 XuanfuTodo.exe 的程序。现在这个进程不会改注册表，但开关会记在 settings.json 里。";

    public bool NeonEnabled
    {
        get => _neon;
        set => Set(ref _neon, value);
    }

    public bool CategoriesVisible
    {
        get => _categories;
        set => Set(ref _categories, value);
    }

    public bool HideWindowBeforeStart
    {
        get => _hideWindowBeforeStart;
        set => Set(ref _hideWindowBeforeStart, value);
    }

    public bool LaunchAtStartup
    {
        get => _startup;
        set => Set(ref _startup, value);
    }

    public bool IsGrayStrike
    {
        get => _mode == CompletedDisplayMode.GrayStrike;
        set { if (value) SetMode(CompletedDisplayMode.GrayStrike); }
    }

    public bool IsMoveToBottom
    {
        get => _mode == CompletedDisplayMode.MoveToBottom;
        set { if (value) SetMode(CompletedDisplayMode.MoveToBottom); }
    }

    public bool IsHide
    {
        get => _mode == CompletedDisplayMode.Hide;
        set { if (value) SetMode(CompletedDisplayMode.Hide); }
    }

    public void Reload()
    {
        _loading = true;
        var doc = _store.Document;
        _neon = doc.NeonEnabled;
        _categories = doc.CategoriesVisible;
        _hideWindowBeforeStart = doc.HideWindowBeforeStart;
        _startup = doc.LaunchAtStartup;
        _mode = doc.CompletedMode;
        Notify(nameof(NeonEnabled));
        Notify(nameof(CategoriesVisible));
        Notify(nameof(HideWindowBeforeStart));
        Notify(nameof(LaunchAtStartup));
        NotifyModes();
        Categories.Clear();
        foreach (var category in doc.CustomCategories)
        {
            var id = category.Id;
            Categories.Add(new CategoryRow
            {
                Id = id,
                Name = category.Name,
                DeleteCommand = new RelayCommand(() => DeleteCategory(id))
            });
        }

        Error = _store.LastError;
        Notify(nameof(Error));
        _loading = false;
    }

    void Set(ref bool field, bool value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (field == value)
            return;
        field = value;
        Notify(name);
        if (!_loading)
            Commit();
    }

    void SetMode(CompletedDisplayMode mode)
    {
        if (_mode == mode)
            return;
        _mode = mode;
        NotifyModes();
        if (!_loading)
            Commit();
    }

    void NotifyModes()
    {
        Notify(nameof(IsGrayStrike));
        Notify(nameof(IsMoveToBottom));
        Notify(nameof(IsHide));
    }

    void Commit()
    {
        var previous = _store.Document.LaunchAtStartup;
        if (LaunchAtStartup != previous)
        {
            try
            {
                StartupRegistration.Apply(LaunchAtStartup);
            }
            catch (Exception ex)
            {
                _loading = true;
                _startup = previous;
                Notify(nameof(LaunchAtStartup));
                _loading = false;
                Error = "开机自启没有写进系统：" + ex.Message;
                Notify(nameof(Error));
            }
        }

        _store.TryUpdate(doc =>
        {
            doc.NeonEnabled = NeonEnabled;
            doc.CategoriesVisible = CategoriesVisible;
            doc.HideWindowBeforeStart = HideWindowBeforeStart;
            doc.CompletedMode = _mode;
            doc.LaunchAtStartup = LaunchAtStartup;
        });
        Error = _store.LastError;
        Notify(nameof(Error));
        _onChanged();
    }

    void AddCategory()
    {
        var name = (NewCategoryName ?? "").Trim();
        if (name.Length == 0)
        {
            Error = "分类名称不能是空的。";
            Notify(nameof(Error));
            return;
        }

        if (name.Length > 40)
        {
            Error = "分类名称最多 40 个字。";
            Notify(nameof(Error));
            return;
        }

        if (_store.Document.CustomCategories.Any(category => string.Equals(category.Name, name, StringComparison.Ordinal)))
        {
            Error = "已经有同名分类。";
            Notify(nameof(Error));
            return;
        }

        _store.TryUpdate(doc => doc.CustomCategories.Add(new CustomCategory
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name
        }));
        NewCategoryName = "";
        Notify(nameof(NewCategoryName));
        Reload();
        _onChanged();
    }

    void DeleteCategory(string id)
    {
        _store.TryUpdate(doc =>
        {
            doc.CustomCategories.RemoveAll(category => category.Id == id);
        });
        _todosClear(id);
        Reload();
        _onChanged();
    }

    void _todosClear(string id)
    {
        if (AppServices.Todos == null)
            return;
        AppServices.Todos.TryUpdate(doc =>
        {
            foreach (var item in doc.Items)
            {
                if (item.CategoryId == id)
                    item.CategoryId = null;
            }
        });
    }
}
