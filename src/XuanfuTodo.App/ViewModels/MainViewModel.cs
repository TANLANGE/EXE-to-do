using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Threading;
using XuanfuTodo.Core;

namespace XuanfuTodo.ViewModels;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand : ICommand
{
    readonly Action _run;
    public RelayCommand(Action run) => _run = run;
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => _run();
}

public sealed record CategoryChoice(string? Id, string Name)
{
    public override string ToString() => Name;
}

public abstract class PanelRow;

public sealed class HeaderRow : PanelRow
{
    public required string Title { get; init; }
    public required IBrush Brush { get; init; }
}

public sealed class ItemRow : PanelRow
{
    public required TodoItemViewModel Item { get; init; }
}

public sealed class EmptyRow : PanelRow
{
    public string Text { get; init; } = "还没有待办。在下面输入，按回车添加。";
}

public sealed class MainViewModel : Observable
{
    readonly TodoStore _todos;
    readonly SettingsStore _settings;
    DateTimeOffset? _now;

    public MainViewModel(TodoStore todos, SettingsStore settings)
    {
        _todos = todos;
        _settings = settings;
        AddCommand = new RelayCommand(AddNew);
        DismissBannerCommand = new RelayCommand(DismissBanner);
        OpenReleaseCommand = new RelayCommand(() => NativeMessage.Open(ReleaseUrl));
        OpenDownloadCommand = new RelayCommand(() => NativeMessage.Open(DownloadUrl));
        _todos.Reloaded += OnExternal;
        _settings.Reloaded += OnExternal;
        _todos.StatusChanged += OnExternal;
        _settings.StatusChanged += OnExternal;
        Refresh();
        PullStatus();
    }

    public ObservableCollection<PanelRow> Rows { get; } = new();
    public RelayCommand AddCommand { get; }
    public RelayCommand DismissBannerCommand { get; }
    public RelayCommand OpenReleaseCommand { get; }
    public RelayCommand OpenDownloadCommand { get; }

    public DateTimeOffset Now
    {
        get => _now ?? DateTimeOffset.Now;
        set => _now = value;
    }

    string _newText = "";
    public string NewText
    {
        get => _newText;
        set { if (_newText == value) return; _newText = value; Notify(); }
    }

    public string? BannerText { get; private set; }
    public string? StatusText { get; private set; }
    public string? ReleaseUrl { get; private set; }
    public string? DownloadUrl { get; private set; }
    public bool HasBanner => !string.IsNullOrWhiteSpace(BannerText) || !string.IsNullOrWhiteSpace(StatusText);
    public bool HasUpdateText => !string.IsNullOrWhiteSpace(BannerText);
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusText);
    public bool HasReleaseLink => !string.IsNullOrWhiteSpace(ReleaseUrl);
    public bool HasDownloadLink => !string.IsNullOrWhiteSpace(DownloadUrl);

    public void Refresh()
    {
        var settings = _settings.Document;
        var choices = new List<CategoryChoice> { new(null, "按截止时间") };
        foreach (var category in settings.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || string.IsNullOrWhiteSpace(category.Name))
                continue;
            choices.Add(new CategoryChoice(category.Id, category.Name));
        }

        var groups = TodoGrouping.Build(_todos.Document.Items, settings, Now);
        Rows.Clear();
        if (groups.Count == 0 || groups.All(group => group.Items.Count == 0))
        {
            Rows.Add(new EmptyRow());
            return;
        }

        foreach (var group in groups)
        {
            if (group.ShowHeader)
                Rows.Add(new HeaderRow { Title = group.Title, Brush = BrushFor(group.Key) });
            foreach (var item in group.Items)
            {
                Rows.Add(new ItemRow
                {
                    Item = new TodoItemViewModel(item, this, Now, settings.NeonEnabled && !item.Completed, choices)
                });
            }
        }
    }

    public void AddNew()
    {
        var text = (NewText ?? "").Trim();
        if (text.Length == 0)
            return;
        var created = _todos.Add(text);
        if (created != null)
            NewText = "";
        Refresh();
        PullStatus();
    }

    public void Toggle(string id)
    {
        _todos.TryUpdate(doc =>
        {
            var item = doc.Items.FirstOrDefault(x => x.Id == id);
            if (item != null)
                item.Completed = !item.Completed;
        });
        Refresh();
        PullStatus();
    }

    public void Delete(string id)
    {
        _todos.Delete(id);
        Refresh();
        PullStatus();
    }

    public void CommitEdit(string id, string content, DateTimeOffset? due, string? categoryId)
    {
        _todos.TryUpdate(doc =>
        {
            var item = doc.Items.FirstOrDefault(x => x.Id == id);
            if (item == null)
                return;
            item.Content = content;
            item.DueAt = due;
            item.CategoryId = string.IsNullOrWhiteSpace(categoryId) ? null : categoryId;
        });
        Refresh();
        PullStatus();
    }

    public void ShowUpdate(UpdateInfo info, bool manual)
    {
        if (info.HasUpdate)
        {
            BannerText = "发现新版本 " + Pretty(info.LatestVersion);
            ReleaseUrl = info.ReleasePageUrl;
            DownloadUrl = info.DownloadUrl;
        }
        else if (manual && info.Reached)
        {
            BannerText = "当前已是最新版本 v" + AppVersion.Current.TrimStart('v', 'V');
            ReleaseUrl = null;
            DownloadUrl = null;
        }
        else if (manual)
        {
            BannerText = "没有检查到更新";
            ReleaseUrl = null;
            DownloadUrl = null;
        }

        NotifyBanner();
    }

    public void DismissBanner()
    {
        BannerText = null;
        ReleaseUrl = null;
        DownloadUrl = null;
        NotifyBanner();
    }

    public void PullStatus()
    {
        var parts = new[] { _todos.LastError, _settings.LastError, _todos.Warning, _settings.Warning }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Distinct()
            .ToArray();
        StatusText = parts.Length == 0 ? null : string.Join("\n", parts);
        Notify(nameof(StatusText));
        Notify(nameof(HasStatus));
        Notify(nameof(HasBanner));
    }

    void OnExternal()
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            Refresh();
            PullStatus();
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                Refresh();
                PullStatus();
            });
        }
    }

    void NotifyBanner()
    {
        Notify(nameof(BannerText));
        Notify(nameof(ReleaseUrl));
        Notify(nameof(DownloadUrl));
        Notify(nameof(HasBanner));
        Notify(nameof(HasUpdateText));
        Notify(nameof(HasReleaseLink));
        Notify(nameof(HasDownloadLink));
    }

    static string Pretty(string? tag)
    {
        var text = (tag ?? "").Trim();
        if (text.Length == 0)
            return "v?";
        if (text.StartsWith('v') || text.StartsWith('V'))
            return "v" + text[1..];
        return "v" + text;
    }

    static IBrush BrushFor(string key) => key switch
    {
        GroupKeys.Overdue => new SolidColorBrush(Color.Parse("#FF9BB0")),
        GroupKeys.Today => new SolidColorBrush(Color.Parse("#8EEDFF")),
        GroupKeys.ThisWeek => new SolidColorBrush(Color.Parse("#D7C4FF")),
        GroupKeys.Later => new SolidColorBrush(Color.Parse("#FFE3A3")),
        GroupKeys.Done => new SolidColorBrush(Color.Parse("#C5CDD8")),
        _ => new SolidColorBrush(Color.Parse("#F4F7FB"))
    };
}

public sealed class TodoItemViewModel : Observable
{
    readonly MainViewModel _owner;

    public TodoItemViewModel(
        TodoItem item,
        MainViewModel owner,
        DateTimeOffset now,
        bool showNeon,
        IReadOnlyList<CategoryChoice> choices)
    {
        _owner = owner;
        Id = item.Id;
        Content = item.Content;
        Completed = item.Completed;
        CreatedAt = item.CreatedAt;
        DueAt = item.DueAt;
        CategoryId = item.CategoryId;
        ShowNeon = showNeon;
        PhaseOffset = OffsetFor(item.Id);
        Choices = choices;
        HasDue = item.DueAt != null;
        DueLabel = item.DueAt == null ? "" : item.DueAt.Value.ToLocalTime().ToString("M月d日", CultureInfo.InvariantCulture);
        var overdue = CategoryClassifier.Classify(item.DueAt, now) == TimeBucket.Overdue;
        DueBrush = overdue && !item.Completed
            ? new SolidColorBrush(Color.Parse("#FF9BB0"))
            : new SolidColorBrush(Color.Parse("#D5DBE6"));
        Tooltip = "创建于 " + item.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + "\n编号 " + item.Id;
        ToggleCommand = new RelayCommand(() => _owner.Toggle(Id));
        DeleteCommand = new RelayCommand(() => _owner.Delete(Id));
        BeginEditCommand = new RelayCommand(BeginEdit);
        SaveEditCommand = new RelayCommand(SaveEdit);
        CancelEditCommand = new RelayCommand(() => IsEditing = false);
    }

    public string Id { get; }
    public string Content { get; }
    public bool Completed { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset? DueAt { get; }
    public string? CategoryId { get; }
    public bool ShowNeon { get; }
    public double PhaseOffset { get; }
    public bool HasDue { get; }
    public string DueLabel { get; }
    public IBrush DueBrush { get; }
    public string Tooltip { get; }
    public IReadOnlyList<CategoryChoice> Choices { get; }
    public bool ShowDisplay => !IsEditing;
    public bool HasEditError => !string.IsNullOrEmpty(EditError);

    public RelayCommand ToggleCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand BeginEditCommand { get; }
    public RelayCommand SaveEditCommand { get; }
    public RelayCommand CancelEditCommand { get; }

    public bool IsEditing
    {
        get => _editing;
        set
        {
            if (_editing == value) return;
            _editing = value;
            Notify();
            Notify(nameof(ShowDisplay));
        }
    }

    public string EditContent { get; set; } = "";
    public string EditDue { get; set; } = "";
    public CategoryChoice? SelectedChoice { get; set; }
    public string EditError { get; private set; } = "";

    bool _editing;

    public void BeginEdit()
    {
        EditContent = Content;
        EditDue = DueDateText.Format(DueAt);
        SelectedChoice = Choices.FirstOrDefault(choice => choice.Id == CategoryId) ?? Choices[0];
        EditError = "";
        IsEditing = true;
        Notify(nameof(EditContent));
        Notify(nameof(EditDue));
        Notify(nameof(SelectedChoice));
        Notify(nameof(EditError));
        Notify(nameof(HasEditError));
    }

    public void SaveEdit()
    {
        var content = (EditContent ?? "").Trim();
        if (content.Length == 0)
        {
            Fail("内容不能是空的。");
            return;
        }

        if (!DueDateText.TryParse(EditDue, out var due, out var error))
        {
            Fail(error ?? "截止日期不对。");
            return;
        }

        _owner.CommitEdit(Id, content, due, SelectedChoice?.Id);
    }

    void Fail(string message)
    {
        EditError = message;
        Notify(nameof(EditError));
        Notify(nameof(HasEditError));
    }

    public static double OffsetFor(string id)
    {
        unchecked
        {
            var hash = 17;
            foreach (var ch in id)
                hash = hash * 31 + ch;
            return (hash & 0x7fffffff) / (double)int.MaxValue;
        }
    }
}
