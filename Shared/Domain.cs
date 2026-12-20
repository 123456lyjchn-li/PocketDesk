using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PocketDesk;

public sealed class Note
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public bool Pinned { get; set; }
    public bool Archived { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class Todo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public bool Done { get; set; }
    public bool Important { get; set; }
    public bool Archived { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public decimal Amount { get; set; }
    public bool Income { get; set; }
    public string Category { get; set; } = "餐饮";
    public string Memo { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public bool Archived { get; set; }
}
public sealed class FocusSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset FinishedUtc { get; set; } = DateTimeOffset.UtcNow;
    public int Minutes { get; set; }
}
public sealed class FocusClock
{
    public int WorkMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;
    public string Stage { get; set; } = "focus";
    public string State { get; set; } = "idle";
    public int Remaining { get; set; } = 1500;
    public DateTimeOffset? DeadlineUtc { get; set; }
    public int SecondsLeft(DateTimeOffset now) => State == "running" && DeadlineUtc is { } deadline
        ? Math.Max(0, (int)Math.Min(7200, Math.Ceiling((deadline - now).TotalSeconds))) : Remaining;
    public void Start(DateTimeOffset now)
    {
        if (State == "running") return;
        if (State == "idle") Remaining = (Stage == "focus" ? WorkMinutes : BreakMinutes) * 60;
        DeadlineUtc = now.AddSeconds(Remaining);
        State = "running";
    }
    public void Pause(DateTimeOffset now)
    {
        if (State != "running") return;
        Remaining = SecondsLeft(now); DeadlineUtc = null; State = "paused";
    }
    public void Reset()
    {
        State = "idle"; DeadlineUtc = null; Remaining = (Stage == "focus" ? WorkMinutes : BreakMinutes) * 60;
    }
}
public sealed class Snapshot
{
    public int Schema { get; set; } = 1;
    public string AppKey { get; set; } = "";
    public List<Note> Notes { get; set; } = [];
    public List<Todo> Tasks { get; set; } = [];
    public List<Transaction> Transactions { get; set; } = [];
    public List<FocusSession> Sessions { get; set; } = [];
    public Dictionary<string, decimal> Budgets { get; set; } = [];
    public FocusClock Clock { get; set; } = new();
}
public sealed record MonthSummary(decimal Income, decimal Expense, decimal Budget)
{
    public decimal Balance => Income - Expense;
    public decimal BudgetLeft => Budget - Expense;
}
public static class Logic
{
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public static string MonthKey(DateTime date) => date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static decimal ParseMoney(string? input, bool allowZero = false)
    {
        string text = (input ?? "").Trim().TrimStart('¥', '￥');
        if (!System.Text.RegularExpressions.Regex.IsMatch(text, @"^\d{1,9}(\.\d{1,2})?$"))
            throw new ArgumentException("请输入金额，最多两位小数，例如 12.50。不要输入负数或千位分隔符。");
        decimal amount = decimal.Parse(text, CultureInfo.InvariantCulture);
        if ((!allowZero && amount <= 0) || amount < 0 || amount > 999999999.99m) throw new ArgumentException("金额超出允许范围。");
        return amount;
    }
    public static IEnumerable<Note> SearchNotes(Snapshot data, string? query, bool archived)
    {
        string term = (query ?? "").Trim();
        return data.Notes.Where(n => n.Archived == archived && (term.Length == 0 || n.Title.Contains(term, StringComparison.OrdinalIgnoreCase) || n.Body.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(n => n.Pinned).ThenByDescending(n => n.UpdatedUtc);
    }
    public static MonthSummary Summary(Snapshot data, DateTime month)
    {
        var items = data.Transactions.Where(t => !t.Archived && t.Date.Year == month.Year && t.Date.Month == month.Month).ToList();
        return new(items.Where(t => t.Income).Sum(t => t.Amount), items.Where(t => !t.Income).Sum(t => t.Amount), data.Budgets.GetValueOrDefault(MonthKey(month)));
    }
    public static bool FinishClock(Snapshot data, DateTimeOffset now)
    {
        var clock = data.Clock;
        if (clock.State != "running" || clock.SecondsLeft(now) > 0) return false;
        if (clock.Stage == "focus") data.Sessions.Add(new FocusSession { FinishedUtc = clock.DeadlineUtc ?? now, Minutes = clock.WorkMinutes });
        clock.Stage = clock.Stage == "focus" ? "break" : "focus"; clock.Reset();
        return true;
    }
    public static string Csv(Snapshot data, DateTime month)
    {
        static string Cell(string text)
        {
            if (text.TrimStart().StartsWith('=') || text.TrimStart().StartsWith('+') || text.TrimStart().StartsWith('-') || text.TrimStart().StartsWith('@')) text = "'" + text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }
        var output = new StringBuilder("日期,类型,分类,金额,备注\r\n");
        foreach (var t in data.Transactions.Where(t => !t.Archived && t.Date.Year == month.Year && t.Date.Month == month.Month).OrderBy(t => t.Date))
            output.Append(t.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',').Append(t.Income ? "收入" : "支出").Append(',').Append(Cell(t.Category)).Append(',').Append(t.Amount.ToString("0.00", CultureInfo.InvariantCulture)).Append(',').Append(Cell(t.Memo)).Append("\r\n");
        return output.ToString();
    }
    public static void Validate(Snapshot data, string appKey)
    {
        if (data.Schema != 1 || data.AppKey != appKey) throw new ArgumentException("备份版本或应用类型不匹配。");
        if (data.Notes == null || data.Tasks == null || data.Transactions == null || data.Sessions == null || data.Budgets == null || data.Clock == null) throw new ArgumentException("数据结构不完整。");
        if (data.Notes.Count > 5000 || data.Tasks.Count > 5000 || data.Transactions.Count > 5000 || data.Sessions.Count > 5000 || data.Budgets.Count > 240) throw new ArgumentException("单类记录上限为 5000 条，预算月份上限为 240 个。");
        static void Unique(IEnumerable<Guid> ids) { var all = ids.ToList(); if (all.Any(x => x == Guid.Empty) || all.Distinct().Count() != all.Count) throw new ArgumentException("记录编号无效或重复。"); }
        Unique(data.Notes.Select(n => n.Id)); Unique(data.Tasks.Select(t => t.Id)); Unique(data.Transactions.Select(t => t.Id)); Unique(data.Sessions.Select(s => s.Id));
        if (data.Notes.Any(n => n.Title == null || n.Body == null || n.Title.Length > 200 || n.Body.Length > 100000)) throw new ArgumentException("笔记标题最多 200 字，正文最多 10 万字。");
        if (data.Tasks.Any(t => string.IsNullOrWhiteSpace(t.Title) || t.Title.Length > 200)) throw new ArgumentException("任务标题为 1～200 字。");
        if (data.Transactions.Any(t => t.Amount <= 0 || t.Amount > 999999999.99m || decimal.Round(t.Amount, 2) != t.Amount || string.IsNullOrWhiteSpace(t.Category) || t.Category.Length > 40 || t.Memo == null || t.Memo.Length > 500)) throw new ArgumentException("收支记录金额或文字不合法。");
        if (data.Sessions.Any(s => s.Minutes < 1 || s.Minutes > 120)) throw new ArgumentException("专注记录时长不合法。");
        if (data.Budgets.Any(b => !System.Text.RegularExpressions.Regex.IsMatch(b.Key, @"^\d{4}-(0[1-9]|1[0-2])$") || b.Value < 0 || b.Value > 999999999.99m || decimal.Round(b.Value, 2) != b.Value)) throw new ArgumentException("月度预算不合法。");
        var c = data.Clock;
        if (c.WorkMinutes < 1 || c.WorkMinutes > 120 || c.BreakMinutes < 1 || c.BreakMinutes > 60 || c.Stage is not ("focus" or "break") || c.State is not ("idle" or "running" or "paused") || c.Remaining < 0 || c.Remaining > 7200 || (c.State == "running") != c.DeadlineUtc.HasValue) throw new ArgumentException("计时器数据不合法。");
    }
}
