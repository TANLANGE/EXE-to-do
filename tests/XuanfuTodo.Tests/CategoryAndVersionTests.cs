using System.Net;
using System.Reflection;
using XuanfuTodo.Core;
using Xunit;

namespace XuanfuTodo.Tests;

public class CategoryAndVersionTests
{
    static DateTimeOffset LocalNoon(int year, int month, int day)
    {
        var date = new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(date, TimeZoneInfo.Local.GetUtcOffset(date));
    }

    [Fact]
    public void Time_buckets_follow_the_local_calendar()
    {
        var now = LocalNoon(2026, 12, 10);
        Assert.Equal(DayOfWeek.Thursday, now.DayOfWeek);
        Assert.Equal(TimeBucket.Overdue, CategoryClassifier.Classify(LocalNoon(2026, 12, 9), now));
        Assert.Equal(TimeBucket.Today, CategoryClassifier.Classify(LocalNoon(2026, 12, 10), now));
        Assert.Equal(TimeBucket.ThisWeek, CategoryClassifier.Classify(LocalNoon(2026, 12, 11), now));
        Assert.Equal(TimeBucket.ThisWeek, CategoryClassifier.Classify(LocalNoon(2026, 12, 13), now));
        Assert.Equal(TimeBucket.Later, CategoryClassifier.Classify(LocalNoon(2026, 12, 14), now));
        Assert.Equal(TimeBucket.Later, CategoryClassifier.Classify(null, now));
    }

    [Fact]
    public void Sunday_has_no_rest_of_week()
    {
        var now = LocalNoon(2026, 12, 13);
        Assert.Equal(DayOfWeek.Sunday, now.DayOfWeek);
        Assert.Equal(TimeBucket.Today, CategoryClassifier.Classify(LocalNoon(2026, 12, 13), now));
        Assert.Equal(TimeBucket.Later, CategoryClassifier.Classify(LocalNoon(2026, 12, 14), now));
    }

    [Fact]
    public void Custom_category_overrides_the_time_bucket()
    {
        var now = LocalNoon(2026, 12, 10);
        var settings = new AppSettings
        {
            CategoriesVisible = true,
            CompletedMode = CompletedDisplayMode.GrayStrike,
            CustomCategories = [new CustomCategory { Id = "work", Name = "工作" }]
        };
        var items = new List<TodoItem>
        {
            Item("late", "交电费", LocalNoon(2026, 12, 9), "work", false),
            Item("job", "写周报", LocalNoon(2026, 12, 12), "work", false),
            Item("done", "建仓库", LocalNoon(2026, 12, 10), null, true),
            Item("later", "以后再说", null, null, false)
        };

        var groups = TodoGrouping.Build(items, settings, now);
        Assert.Equal(new[] { "已过期", "今天", "以后", "工作" }, groups.Select(group => group.Title).ToArray());
        Assert.Equal("交电费", groups[0].Items[0].Content);
        Assert.Equal("建仓库", groups[1].Items[0].Content);
        Assert.True(groups[1].Items[0].Completed);
        Assert.Equal("写周报", groups[3].Items[0].Content);
    }

    [Fact]
    public void Completed_items_can_move_or_hide()
    {
        var now = LocalNoon(2026, 12, 10);
        var items = new List<TodoItem>
        {
            Item("a", "未完成", LocalNoon(2026, 12, 10), null, false),
            Item("b", "做完了", LocalNoon(2026, 12, 10), null, true)
        };
        var hide = new AppSettings { CategoriesVisible = true, CompletedMode = CompletedDisplayMode.Hide };
        var hidden = TodoGrouping.Build(items, hide, now);
        Assert.Equal("未完成", Assert.Single(Assert.Single(hidden).Items).Content);

        var bottom = new AppSettings { CategoriesVisible = true, CompletedMode = CompletedDisplayMode.MoveToBottom };
        var moved = TodoGrouping.Build(items, bottom, now);
        Assert.Equal(new[] { "今天", "已完成" }, moved.Select(group => group.Title).ToArray());
        Assert.Equal("做完了", moved[1].Items[0].Content);

        var flat = new AppSettings { CategoriesVisible = false, CompletedMode = CompletedDisplayMode.MoveToBottom };
        var one = Assert.Single(TodoGrouping.Build(items, flat, now));
        Assert.False(one.ShowHeader);
        Assert.Equal(new[] { "未完成", "做完了" }, one.Items.Select(item => item.Content).ToArray());
    }

    [Fact]
    public void Unknown_category_falls_back_to_time()
    {
        var now = LocalNoon(2026, 12, 10);
        var settings = new AppSettings { CategoriesVisible = true };
        var groups = TodoGrouping.Build(
            [Item("a", "散落", LocalNoon(2026, 12, 12), "missing", false)],
            settings,
            now);
        Assert.Equal("本周", Assert.Single(groups).Title);
    }

    [Theory]
    [InlineData("v0.1.1", "v0.1.0", true)]
    [InlineData("v0.1.0", "v0.1.0", false)]
    [InlineData("0.1.0", "v0.1.0", false)]
    [InlineData("v0.2.0", "v0.1.9", true)]
    [InlineData("v0.1.10", "v0.1.9", true)]
    [InlineData("v1.0.0", "v0.9.9", true)]
    [InlineData("v0.1.0", "v0.1.1", false)]
    [InlineData("v0.1.0-beta", "v0.1.0", false)]
    [InlineData("v0.1.0", "v0.1.0-beta", true)]
    [InlineData("v0.1.0-beta.2", "v0.1.0-beta.1", true)]
    [InlineData("v0.1.0-beta.10", "v0.1.0-beta.2", true)]
    [InlineData("not-a-version", "v0.1.0", false)]
    [InlineData(null, "v0.1.0", false)]
    [InlineData("v0.1.0", null, false)]
    [InlineData("v0.1", "v0.1.0", false)]
    public void IsNewer_compares_release_tags(string? latest, string? current, bool expected) =>
        Assert.Equal(expected, VersionComparator.IsNewer(latest, current));

    [Fact]
    public async Task Release_parser_prefers_the_x64_setup_and_checker_sends_no_token()
    {
        const string json = """
        {
          "tag_name": "v0.2.0",
          "html_url": "https://github.com/TANLANGE/EXE-to-do/releases/tag/v0.2.0",
          "assets": [
            { "name": "notes.txt", "browser_download_url": "https://github.com/TANLANGE/EXE-to-do/releases/download/v0.2.0/notes.txt" },
            { "name": "XuanfuTodo.exe", "browser_download_url": "https://github.com/TANLANGE/EXE-to-do/releases/download/v0.2.0/XuanfuTodo.exe" },
            { "name": "XuanfuTodo-v0.2.0-x64.zip", "browser_download_url": "https://github.com/TANLANGE/EXE-to-do/releases/download/v0.2.0/XuanfuTodo-v0.2.0-x64.zip" },
            { "name": "XuanfuTodo-v0.2.0-x64-setup.exe", "browser_download_url": "https://github.com/TANLANGE/EXE-to-do/releases/download/v0.2.0/XuanfuTodo-v0.2.0-x64-setup.exe" }
          ]
        }
        """;
        Assert.True(GitHubReleaseParser.TryParse(json, out var release));
        Assert.Equal("v0.2.0", release.Tag);
        Assert.EndsWith("XuanfuTodo-v0.2.0-x64-setup.exe", release.DownloadUrl);
        Assert.False(GitHubReleaseParser.IsInstallerName("XuanfuTodo.exe"));
        Assert.False(GitHubReleaseParser.IsInstallerName("XuanfuTodo-v0.2.0-x64.zip"));
        Assert.True(GitHubReleaseParser.IsInstallerName("XuanfuTodo-v0.2.0-x64-setup.exe"));
        Assert.Null(UpdateChecker.SanitizeUrl("http://github.com/TANLANGE/EXE-to-do/releases/latest"));
        Assert.Null(UpdateChecker.SanitizeUrl("https://example.com/app.zip"));

        var handler = new StubHandler
        {
            Responder = request =>
            {
                Assert.Null(request.Headers.Authorization);
                Assert.Contains("XuanfuTodo", request.Headers.UserAgent.ToString());
                Assert.Equal(UpdateChecker.LatestReleaseUrl, request.RequestUri!.ToString());
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json)
                };
            }
        };
        var info = await UpdateChecker.CheckAsync(new HttpClient(handler), "0.1.0", CancellationToken.None);
        Assert.True(info.Reached);
        Assert.True(info.HasUpdate);
        Assert.Equal("v0.2.0", info.LatestVersion);
        Assert.EndsWith("x64-setup.exe", info.DownloadUrl);

        handler.Responder = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        var missing = await UpdateChecker.CheckAsync(new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) }, "0.1.0", CancellationToken.None);
        Assert.False(missing.Reached);
        Assert.False(missing.HasUpdate);

        handler.Responder = _ => throw new TaskCanceledException();
        var timedOut = await UpdateChecker.CheckAsync(new HttpClient(handler), "0.1.0", CancellationToken.None);
        Assert.False(timedOut.Reached);

        var same = await UpdateChecker.CheckAsync(new HttpClient(new StubHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json.Replace("v0.2.0", "v0.1.0")) }
        }), "v0.1.0", CancellationToken.None);
        Assert.True(same.Reached);
        Assert.False(same.HasUpdate);
    }

    [Fact]
    public void Parser_rejects_garbage()
    {
        Assert.False(GitHubReleaseParser.TryParse("{}", out _));
        Assert.False(GitHubReleaseParser.TryParse("not-json", out _));
    }

    [Fact]
    public void App_version_is_0_1_0()
    {
        var info = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        Assert.StartsWith("0.1.6", info);
    }

    [Fact]
    public void Due_text_accepts_a_date_or_blank()
    {
        Assert.True(DueDateText.TryParse("  ", out var empty, out var error));
        Assert.Null(empty);
        Assert.Null(error);
        Assert.True(DueDateText.TryParse("2026-12-31", out var due, out _));
        Assert.Equal(new DateTime(2026, 12, 31), due!.Value.Date);
        Assert.False(DueDateText.TryParse("下周五", out _, out var bad));
        Assert.False(string.IsNullOrWhiteSpace(bad));
    }

    static TodoItem Item(string id, string content, DateTimeOffset? due, string? category, bool completed) => new()
    {
        Id = id,
        Content = content,
        DueAt = due,
        CategoryId = category,
        Completed = completed,
        CreatedAt = LocalNoon(2026, 12, 1)
    };

    sealed class StubHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } =
            _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Responder(request));
    }
}
