using System.Text.Json;

namespace PocketDesk;

public sealed class LocalStore
{
    public string PathName { get; }
    public string AppKey { get; }
    public Snapshot Data { get; private set; }
    public string? ReadError { get; private set; }
    public LocalStore(string folder, string appKey)
    {
        Directory.CreateDirectory(folder); PathName = Path.Combine(folder, "data.json"); AppKey = appKey;
        Data = new Snapshot { AppKey = appKey };
        if (!File.Exists(PathName)) return;
        try
        {
            var loaded = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(PathName), Logic.JsonOptions) ?? throw new JsonException("空数据文件。");
            Logic.Validate(loaded, appKey); Data = loaded;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            ReadError = ex.Message; // Never silently replace a damaged existing file.
        }
    }
    public void Update(Action<Snapshot> change)
    {
        if (ReadError != null) throw new InvalidOperationException("原数据读取失败，已禁止覆盖。请先导出原文件或导入有效备份。\n" + ReadError);
        var candidate = JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(Data, Logic.JsonOptions), Logic.JsonOptions)!;
        change(candidate); Commit(candidate);
    }
    public void Restore(string json)
    {
        var candidate = JsonSerializer.Deserialize<Snapshot>(json, Logic.JsonOptions) ?? throw new JsonException("备份为空。");
        Logic.Validate(candidate, AppKey); Commit(candidate); ReadError = null;
    }
    private void Commit(Snapshot candidate)
    {
        Logic.Validate(candidate, AppKey);
        string temp = PathName + ".new";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(candidate, Logic.JsonOptions));
            if (File.Exists(PathName))
            {
                if (ReadError != null) File.Copy(PathName, PathName + ".damaged-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N"), false);
                else File.Copy(PathName, PathName + ".bak", true);
            }
            File.Move(temp, PathName, true); Data = candidate;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public string Export() => JsonSerializer.Serialize(Data, Logic.JsonOptions);
}
