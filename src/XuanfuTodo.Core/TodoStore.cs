namespace XuanfuTodo.Core;

public sealed class TodoStore : JsonStore<TodoDocument>
{
    public TodoStore(string path, bool readOnly = false, TimeSpan? debounce = null, TimeSpan? poll = null)
        : base(path, readOnly, debounce, poll)
    {
        LoadInitial();
    }

    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.Now;

    public TodoItem? Add(string content, DateTimeOffset? dueAt = null, string? categoryId = null)
    {
        var text = content.Trim();
        if (text.Length == 0)
            return null;
        TodoItem? created = null;
        TryUpdate(doc =>
        {
            created = new TodoItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Content = text,
                Completed = false,
                CreatedAt = Clock(),
                DueAt = dueAt,
                CategoryId = string.IsNullOrWhiteSpace(categoryId) ? null : categoryId
            };
            doc.Items.Add(created);
        });
        return created;
    }

    public bool SetCompleted(string id, bool completed) =>
        TryUpdate(doc =>
        {
            var item = doc.Items.FirstOrDefault(x => x.Id == id);
            if (item != null)
                TodoSchedule.SetCompleted(item, completed, Clock());
        });

    public bool Rollover(DateTimeOffset now)
    {
        if (!TodoSchedule.Rollover(Document.Items, now))
            return false;
        return TryUpdate(_ => { });
    }

    public bool Delete(string id) =>
        TryUpdate(doc => doc.Items.RemoveAll(x => x.Id == id));

    protected override TodoDocument CreateDefault() => new()
    {
        Version = 1,
        Revision = 0,
        Items = new List<TodoItem>()
    };

    protected override bool TryParse(string json, out TodoDocument? document, out string? error) =>
        TodoJson.TryReadTodos(json, out document, out error);

    protected override string Serialize(TodoDocument document) => TodoJson.Serialize(document);

    protected override void Normalize(TodoDocument document)
    {
        document.Items ??= new List<TodoItem>();
        if (document.Version <= 0)
            document.Version = 1;
        var kept = new List<TodoItem>(document.Items.Count);
        foreach (var item in document.Items)
        {
            if (item == null)
                continue;
            item.Content = (item.Content ?? "").Trim();
            if (item.Content.Length == 0)
                continue;
            if (string.IsNullOrWhiteSpace(item.Id))
                item.Id = Guid.NewGuid().ToString("N");
            if (string.IsNullOrWhiteSpace(item.CategoryId))
                item.CategoryId = null;
            if (item.CreatedAt.Year < 2000)
                item.CreatedAt = Clock();
            kept.Add(item);
        }

        document.Items = kept;
    }

    protected override void Bump(TodoDocument document) => document.Revision++;

    protected override void Unbump(TodoDocument document)
    {
        if (document.Revision > 0)
            document.Revision--;
    }

    protected override void NoteVersion(TodoDocument document)
    {
        Warning = document.Version > 1
            ? "todos.json 的 version 是 " + document.Version + "，这个程序按 version 1 读写。不认识的字段会原样保留。"
            : null;
    }
}
