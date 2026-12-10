namespace XuanfuTodo.Core;

public sealed class SettingsStore : JsonStore<AppSettings>
{
    public SettingsStore(string path, bool readOnly = false, TimeSpan? debounce = null, TimeSpan? poll = null)
        : base(path, readOnly, debounce, poll)
    {
        LoadInitial();
    }

    protected override AppSettings CreateDefault() => new();

    protected override bool TryParse(string json, out AppSettings? document, out string? error) =>
        TodoJson.TryReadSettings(json, out document, out error);

    protected override string Serialize(AppSettings document) => TodoJson.Serialize(document);

    protected override void Normalize(AppSettings document)
    {
        if (document.Version <= 0)
            document.Version = 1;
        if (double.IsNaN(document.Width) || document.Width < 280 || document.Width > 1600)
            document.Width = 360;
        if (double.IsNaN(document.Height) || document.Height < 320 || document.Height > 2000)
            document.Height = 640;
        document.CustomCategories ??= new List<CustomCategory>();
        var kept = new List<CustomCategory>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in document.CustomCategories)
        {
            if (category == null)
                continue;
            category.Name = (category.Name ?? "").Trim();
            category.Id = (category.Id ?? "").Trim();
            if (category.Name.Length == 0)
                continue;
            if (category.Id.Length == 0)
                category.Id = Guid.NewGuid().ToString("N");
            if (!seen.Add(category.Id))
                continue;
            kept.Add(category);
        }

        document.CustomCategories = kept;
    }

    protected override void Bump(AppSettings document) => document.Revision++;

    protected override void Unbump(AppSettings document)
    {
        if (document.Revision > 0)
            document.Revision--;
    }

    protected override void NoteVersion(AppSettings document)
    {
        Warning = document.Version > 1
            ? "settings.json 的 version 是 " + document.Version + "，这个程序按 version 1 读写。不认识的字段会原样保留。"
            : null;
    }
}
