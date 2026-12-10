namespace XuanfuTodo.Core;

public abstract class JsonStore<T> : IDisposable where T : class
{
    readonly object _gate = new();
    readonly ExternalChangeDebouncer _debouncer;
    string? _lastText;
    bool _blocked;
    bool _disposed;
    int _generation;

    protected JsonStore(string path, bool readOnly, TimeSpan? debounce = null, TimeSpan? poll = null)
    {
        FilePath = path;
        IsReadOnly = readOnly;
        Document = null!;
        _debouncer = new ExternalChangeDebouncer(
            path,
            debounce ?? TimeSpan.FromMilliseconds(200),
            poll ?? TimeSpan.FromSeconds(2),
            OnExternal);
    }

    public string FilePath { get; }
    public bool IsReadOnly { get; }
    public T Document { get; private set; }
    public string? LastError { get; private set; }
    public string? Warning { get; protected set; }

    public event Action? Reloaded;
    public event Action? StatusChanged;

    public void LoadInitial()
    {
        string? status = null;
        lock (_gate)
        {
            if (!File.Exists(FilePath))
            {
                Document = CreateDefault();
                Normalize(Document);
                _blocked = false;
                if (!IsReadOnly)
                    WriteUnlocked(bump: false);
                else
                    LastError = WritableDirectory.ReadOnlyMessage;
            }
            else if (!ReadUnlocked(initial: true, out _))
            {
                Document ??= CreateDefault();
            }

            if (IsReadOnly && string.IsNullOrWhiteSpace(LastError))
                LastError = WritableDirectory.ReadOnlyMessage;
            status = LastError;
        }

        if (!string.IsNullOrWhiteSpace(status))
            StatusChanged?.Invoke();
    }

    public bool TryUpdate(Action<T> edit)
    {
        var raise = false;
        var ok = false;
        lock (_gate)
        {
            if (_disposed)
                return false;
            if (IsReadOnly)
            {
                raise = SetError(WritableDirectory.ReadOnlyMessage);
            }
            else if (_blocked)
            {
                raise = SetError(Path.GetFileName(FilePath) + " 还没有成功读入，已暂停写入，避免覆盖磁盘上的文件。");
            }
            else
            {
                edit(Document);
                ok = WriteUnlocked(bump: true);
                raise = true;
            }
        }

        if (raise)
            StatusChanged?.Invoke();
        return ok;
    }

    void OnExternal()
    {
        if (_disposed)
            return;
        var generation = Interlocked.Increment(ref _generation);
        if (TryOnce(out var changed))
        {
            if (changed)
                Reloaded?.Invoke();
            return;
        }

        _ = RetryLater(generation);
    }

    async Task RetryLater(int generation)
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await Task.Delay(250).ConfigureAwait(false);
            if (_disposed || generation != Volatile.Read(ref _generation))
                return;
            if (TryOnce(out var changed))
            {
                if (changed)
                    Reloaded?.Invoke();
                return;
            }
        }

        StatusChanged?.Invoke();
    }

    bool TryOnce(out bool changed)
    {
        changed = false;
        string? before;
        string? after;
        lock (_gate)
        {
            if (_disposed)
                return true;
            before = LastError;
            var done = ReadUnlocked(initial: false, out changed);
            after = LastError;
            if (!done)
                return false;
        }

        if (!changed && !string.Equals(before, after, StringComparison.Ordinal))
            StatusChanged?.Invoke();
        return true;
    }

    bool ReadUnlocked(bool initial, out bool changed)
    {
        changed = false;
        if (!File.Exists(FilePath))
        {
            if (initial)
            {
                Document = CreateDefault();
                Normalize(Document);
                _blocked = false;
                return true;
            }

            SetError(Path.GetFileName(FilePath) + " 不存在。内存里的数据还在，下次成功保存时会重新写文件。");
            return true;
        }

        string text;
        try
        {
            text = File.ReadAllText(FilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetError("读取失败：" + ex.Message);
            return false;
        }

        if (!initial && string.Equals(text, _lastText, StringComparison.Ordinal))
            return true;

        if (!TryParse(text, out var parsed, out var error) || parsed == null)
        {
            _blocked = true;
            SetError(Path.GetFileName(FilePath) + " 无法解析，已保留磁盘原文件，没有用空数据覆盖。"
                     + (string.IsNullOrWhiteSpace(error) ? "" : " " + error));
            return false;
        }

        Normalize(parsed);
        Document = parsed;
        _lastText = text;
        _blocked = false;
        SetError(IsReadOnly ? WritableDirectory.ReadOnlyMessage : null);
        NoteVersion(parsed);
        changed = !initial;
        return true;
    }

    bool WriteUnlocked(bool bump)
    {
        if (IsReadOnly)
        {
            SetError(WritableDirectory.ReadOnlyMessage);
            return false;
        }

        if (_blocked)
        {
            SetError(Path.GetFileName(FilePath) + " 还没有成功读入，已暂停写入，避免覆盖磁盘上的文件。");
            return false;
        }

        if (bump)
            Bump(Document);
        var text = Serialize(Document);
        try
        {
            AtomicFile.WriteUtf8(FilePath, text);
            _lastText = text;
            SetError(null);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (bump)
                Unbump(Document);
            SetError("写入失败：" + ex.Message);
            return false;
        }
    }

    bool SetError(string? error)
    {
        if (LastError == error)
            return false;
        LastError = error;
        return true;
    }

    protected abstract T CreateDefault();
    protected abstract bool TryParse(string json, out T? document, out string? error);
    protected abstract string Serialize(T document);
    protected abstract void Normalize(T document);
    protected abstract void Bump(T document);
    protected abstract void Unbump(T document);
    protected abstract void NoteVersion(T document);

    public void Dispose()
    {
        _disposed = true;
        _debouncer.Dispose();
    }
}

sealed class ExternalChangeDebouncer : IDisposable
{
    readonly FileSystemWatcher? _watcher;
    readonly Timer _debounce;
    readonly Timer _poll;
    readonly Action _callback;
    int _pending;
    bool _disposed;

    public ExternalChangeDebouncer(string filePath, TimeSpan debounce, TimeSpan poll, Action callback)
    {
        _callback = callback;
        _debounce = new Timer(Fire, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _poll = new Timer(_ =>
        {
            if (!_disposed)
                _callback();
        }, null, poll, poll);

        var dir = Path.GetDirectoryName(filePath);
        var name = Path.GetFileName(filePath);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(name))
            return;

        try
        {
            Directory.CreateDirectory(dir);
            _watcher = new FileSystemWatcher(dir, name)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                IncludeSubdirectories = false,
                EnableRaisingEvents = true
            };
            FileSystemEventHandler on = (_, _) => Arm(debounce);
            RenamedEventHandler renamed = (_, args) =>
            {
                if (string.Equals(args.Name, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(args.OldName, name, StringComparison.OrdinalIgnoreCase))
                    Arm(debounce);
            };
            _watcher.Changed += on;
            _watcher.Created += on;
            _watcher.Deleted += on;
            _watcher.Renamed += renamed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _watcher = null;
        }
    }

    void Arm(TimeSpan debounce)
    {
        if (_disposed)
            return;
        Interlocked.Exchange(ref _pending, 1);
        _debounce.Change(debounce, Timeout.InfiniteTimeSpan);
    }

    void Fire(object? state)
    {
        if (_disposed)
            return;
        if (Interlocked.Exchange(ref _pending, 0) == 0)
            return;
        _callback();
    }

    public void Dispose()
    {
        _disposed = true;
        _watcher?.Dispose();
        _debounce.Dispose();
        _poll.Dispose();
    }
}
