using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace XuanfuTodo.Core;

public static class TodoJson
{
    public static readonly JsonSerializerOptions Options = Create();

    static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        options.Converters.Add(new CompletedModeConverter());
        options.Converters.Add(new FlexibleDateConverter());
        options.Converters.Add(new FlexibleNullableDateConverter());
        return options;
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static bool TryReadTodos(string json, out TodoDocument? doc, out string? error)
    {
        doc = null;
        error = null;
        try
        {
            using var parsed = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
            if (parsed.RootElement.ValueKind == JsonValueKind.Array)
            {
                var items = JsonSerializer.Deserialize<List<TodoItem>>(json, Options) ?? new List<TodoItem>();
                doc = new TodoDocument { Version = 1, Revision = 0, Items = items };
                return true;
            }

            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "根必须是对象或数组。";
                return false;
            }

            doc = JsonSerializer.Deserialize<TodoDocument>(json, Options);
            if (doc == null)
            {
                error = "文件是空的。";
                return false;
            }

            doc.Items ??= new List<TodoItem>();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            doc = null;
            return false;
        }
    }

    public static bool TryReadSettings(string json, out AppSettings? settings, out string? error)
    {
        settings = null;
        error = null;
        try
        {
            settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
            if (settings == null)
            {
                error = "文件是空的。";
                return false;
            }

            settings.CustomCategories ??= new List<CustomCategory>();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            settings = null;
            return false;
        }
    }
}

public sealed class CompletedModeConverter : JsonConverter<CompletedDisplayMode>
{
    public override CompletedDisplayMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return CompletedDisplayMode.GrayStrike;
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("completedMode 必须是字符串。");

        var raw = reader.GetString()?.Trim() ?? "";
        var key = raw.ToLowerInvariant();
        return key switch
        {
            "graystrike" or "dimstrike" or "gray" or "变灰删除线" or "变灰并加删除线" => CompletedDisplayMode.GrayStrike,
            "movetobottom" or "bottom" or "移到底部" or "移到列表底部" => CompletedDisplayMode.MoveToBottom,
            "hide" or "hidden" or "隐藏" or "直接隐藏" => CompletedDisplayMode.Hide,
            _ => throw new JsonException("无法识别的 completedMode：" + raw)
        };
    }

    public override void Write(Utf8JsonWriter writer, CompletedDisplayMode value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value switch
        {
            CompletedDisplayMode.MoveToBottom => "moveToBottom",
            CompletedDisplayMode.Hide => "hide",
            _ => "grayStrike"
        });
    }
}

public sealed class FlexibleDateConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return default;
        return FlexibleDate.Parse(reader.GetString()) ?? default;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("O", CultureInfo.InvariantCulture));
}

public sealed class FlexibleNullableDateConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;
        return FlexibleDate.Parse(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value == null)
            writer.WriteNullValue();
        else
            writer.WriteStringValue(value.Value.ToString("O", CultureInfo.InvariantCulture));
    }
}

public static class FlexibleDate
{
    static readonly string[] DateOnlyFormats = ["yyyy-MM-dd", "yyyy/M/d", "yyyy/MM/dd", "yyyy.M.d"];

    public static DateTimeOffset? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var s = text.Trim();
        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
            return dto;
        if (DateTime.TryParseExact(s, DateOnlyFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            var unspecified = DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
            return new DateTimeOffset(unspecified, TimeZoneInfo.Local.GetUtcOffset(unspecified));
        }

        throw new JsonException("无法识别的时间：" + s);
    }
}

public static class DueDateText
{
    static readonly string[] Formats = ["yyyy-MM-dd", "yyyy/M/d", "yyyy/MM/dd", "yyyy.M.d"];

    public static bool TryParse(string? text, out DateTimeOffset? due, out string? error)
    {
        due = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (DateTime.TryParseExact(text.Trim(), Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            var unspecified = DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
            due = new DateTimeOffset(unspecified, TimeZoneInfo.Local.GetUtcOffset(unspecified));
            return true;
        }

        error = "截止日期请写成 2026-12-31，或留空。";
        return false;
    }

    public static string Format(DateTimeOffset? due) =>
        due == null ? "" : due.Value.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
