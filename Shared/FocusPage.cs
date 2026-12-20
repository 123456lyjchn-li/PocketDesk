namespace PocketDesk;

public sealed class FocusPage : ToolPage
{
    private readonly Label countdown = Ui.Text("25:00", 52, true, Ui.Blue);
    private readonly Label phase = Ui.Text("准备专注", 17, true);
    private readonly Label stats = Ui.Text("", 14);
    private readonly Entry work = Ui.Input("专注分钟 1～120", Keyboard.Numeric);
    private readonly Entry rest = Ui.Input("休息分钟 1～60", Keyboard.Numeric);
    private readonly Entry task = Ui.Input("下一件要做的事（最多 200 字）");
    private readonly CheckBox important = new();
    private readonly CheckBox history = new();
    private readonly CheckBox awake = new();
    private readonly VerticalStackLayout list = new() { Spacing = 9 };
    private readonly Button toggle;
    private readonly Microsoft.Maui.Dispatching.IDispatcherTimer timer;
    public FocusPage(LocalStore store) : base(store, "专注清单 FocusFlow", "把计划变成行动 · 可暂停的番茄计时 · 完成任务与专注记录")
    {
        work.Text = Store.Data.Clock.WorkMinutes.ToString(); rest.Text = Store.Data.Clock.BreakMinutes.ToString(); task.MaxLength = 200;
        toggle = ActionButton("开始专注", Toggle, true);
        Root.Children.Add(Ui.Card(phase, countdown, stats, Ui.Row(toggle, ActionButton("重置本段", Reset)), Ui.Row(awake, Ui.Text("此页面保持屏幕常亮")), Ui.Hint("后台与锁屏不保证响铃或弹窗；返回应用后按保存的截止时间校准。不会自动开始下一段。")));
        Root.Children.Add(Ui.Card(Ui.Text("自定义节奏", 17, true), Ui.Text("专注时长（分钟）"), work, Ui.Text("休息时长（分钟）"), rest, ActionButton("保存时长", SaveDurations)));
        Root.Children.Add(Ui.Card(Ui.Text("任务清单", 18, true), task, Ui.Row(important, Ui.Text("重要任务"), ActionButton("添加任务", AddTask, true)), Ui.Row(history, Ui.Text("显示已完成 / 已归档")), list));
        history.CheckedChanged += (_, _) => Refresh();
        awake.CheckedChanged += (_, e) => { try { DeviceDisplay.Current.KeepScreenOn = e.Value; } catch { } };
        timer = Dispatcher.CreateTimer(); timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += async (_, _) => await Run(Tick);
        AddBackupTools(); Refresh();
    }
    private async Task<bool> CompleteExpired()
    {
        if (Store.Data.Clock.State != "running" || Store.Data.Clock.SecondsLeft(DateTimeOffset.UtcNow) > 0) return false;
        bool wasFocus = Store.Data.Clock.Stage == "focus";
        Store.Update(d => Logic.FinishClock(d, DateTimeOffset.UtcNow)); Refresh();
        await DisplayAlertAsync(wasFocus ? "专注完成" : "休息结束", wasFocus ? "已记录本次专注。准备好了再开始休息。" : "下一段专注已准备好。", "知道了");
        return true;
    }
    private async Task Tick()
    {
        if (!await CompleteExpired()) RenderClock();
    }
    private async Task Toggle()
    {
        if (await CompleteExpired()) return;
        Store.Update(d => { if (d.Clock.State == "running") d.Clock.Pause(DateTimeOffset.UtcNow); else d.Clock.Start(DateTimeOffset.UtcNow); }); Refresh();
    }
    private async Task Reset()
    {
        if (Store.Data.Clock.State != "idle" && !await DisplayAlertAsync("重置本段？", "当前未完成的计时将清零，不会计入专注记录。", "重置", "返回")) return;
        Store.Update(d => d.Clock.Reset()); Refresh();
    }
    private async Task SaveDurations()
    {
        if (!int.TryParse(work.Text, out int w) || w < 1 || w > 120 || !int.TryParse(rest.Text, out int r) || r < 1 || r > 60) throw new ArgumentException("专注时长为 1～120 分钟，休息时长为 1～60 分钟。");
        if (Store.Data.Clock.State != "idle" && !await DisplayAlertAsync("更改时长并重置？", "当前未完成的计时会重置。", "确认", "返回")) return;
        Store.Update(d => { d.Clock.WorkMinutes = w; d.Clock.BreakMinutes = r; d.Clock.Reset(); }); Refresh();
    }
    private Task AddTask()
    {
        string text = (task.Text ?? "").Trim(); if (text.Length == 0) throw new ArgumentException("先写下要做的事。");
        Store.Update(d => d.Tasks.Add(new Todo { Title = text, Important = important.IsChecked })); task.Text = ""; important.IsChecked = false; Refresh(); return Task.CompletedTask;
    }
    private void RenderClock()
    {
        var clock = Store.Data.Clock; int seconds = clock.SecondsLeft(DateTimeOffset.UtcNow);
        countdown.Text = $"{seconds / 60:00}:{seconds % 60:00}";
        phase.Text = (clock.Stage == "focus" ? "专注" : "休息") + (clock.State == "running" ? "进行中" : clock.State == "paused" ? "已暂停" : "准备就绪");
        toggle.Text = clock.State == "running" ? "暂停" : clock.State == "paused" ? "继续" : clock.Stage == "focus" ? "开始专注" : "开始休息";
    }
    protected override void Refresh()
    {
        RenderClock();
        var today = Store.Data.Sessions.Where(s => s.FinishedUtc.ToLocalTime().Date == DateTime.Today).ToList();
        stats.Text = $"今日完成 {today.Count} 段 · 专注 {today.Sum(s => s.Minutes)} 分钟 · 待办 {Store.Data.Tasks.Count(t => !t.Done && !t.Archived)} 项";
        list.Children.Clear();
        var tasks = Store.Data.Tasks.Where(t => history.IsChecked || (!t.Done && !t.Archived)).OrderBy(t => t.Archived).ThenBy(t => t.Done).ThenByDescending(t => t.Important).ThenByDescending(t => t.CreatedUtc).ToList();
        foreach (var item in tasks.Take(100))
        {
            Guid id = item.Id;
            list.Children.Add(Ui.Card(Ui.Text((item.Done ? "✓ " : "○ ") + (item.Important ? "★ " : "") + item.Title, 16, true), Ui.Hint(item.Archived ? "已归档" : item.Done ? "已完成" : "待办"), Ui.Row(
                ActionButton(item.Done ? "撤回完成" : "标记完成", () => { Store.Update(d => { var t = d.Tasks.First(x => x.Id == id); t.Done = !t.Done; }); Refresh(); return Task.CompletedTask; }),
                ActionButton(item.Archived ? "恢复任务" : "归档", async () =>
                {
                    if (!item.Archived && !await DisplayAlertAsync("归档任务？", "任务不会删除，可在历史列表恢复。", "归档", "返回")) return;
                    Store.Update(d => { var t = d.Tasks.First(x => x.Id == id); t.Archived = !t.Archived; }); Refresh();
                }))));
        }
        if (tasks.Count == 0) list.Children.Add(Ui.Hint("清单很清爽。添加一个小目标，开始一段专注。"));
        if (tasks.Count > 100) list.Children.Add(Ui.Hint("页面显示前 100 项，备份包含全部任务。"));
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing(); timer.Start(); await Run(Tick);
    }
    protected override void OnDisappearing()
    {
        timer.Stop(); try { DeviceDisplay.Current.KeepScreenOn = false; } catch { } base.OnDisappearing();
    }
}
