namespace PocketDesk;

public sealed class NotesPage : ToolPage
{
    private readonly Entry search = Ui.Input("搜索标题或正文");
    private readonly Entry title = Ui.Input("标题（最多 200 字，可留空）");
    private readonly Editor body = new() { Placeholder = "记录灵感、工作要点、购物清单……", AutoSize = EditorAutoSizeOption.TextChanges, MinimumHeightRequest = 150, TextColor = Ui.Ink, BackgroundColor = Color.FromArgb("#F1F5F9") };
    private readonly CheckBox pinned = new();
    private readonly CheckBox history = new();
    private readonly Label count = Ui.Text("", 14, true);
    private readonly VerticalStackLayout list = new() { Spacing = 10 };
    private Guid? editing;
    public NotesPage(LocalStore store) : base(store, "随手记 SideNotes", "想到就记 · 搜索、置顶、归档 · JSON 备份可在电脑和手机间迁移")
    {
        title.MaxLength = 200;
        Root.Children.Add(Ui.Card(Ui.Text("写一条笔记", 18, true), title, body, Ui.Row(pinned, Ui.Text("置顶")), Ui.Row(ActionButton("保存笔记", Save, true), ActionButton("新建 / 清空草稿", NewNote), ActionButton("分享当前文字", ShareText))));
        Root.Children.Add(Ui.Card(search, Ui.Row(history, Ui.Text("查看已归档笔记")), count, list));
        search.TextChanged += (_, _) => Refresh(); history.CheckedChanged += (_, _) => Refresh();
        AddBackupTools(); Refresh();
    }
    private Task Save()
    {
        string text = body.Text ?? ""; string heading = (title.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text) && heading.Length == 0) throw new ArgumentException("请先输入标题或正文。");
        if (heading.Length == 0) heading = text.Split('\n')[0].Trim()[..Math.Min(30, text.Split('\n')[0].Trim().Length)];
        if (heading.Length == 0) heading = "未命名笔记";
        Guid id = editing ?? Guid.NewGuid();
        Store.Update(data =>
        {
            var note = data.Notes.FirstOrDefault(n => n.Id == id);
            if (note == null) { note = new Note { Id = id }; data.Notes.Add(note); }
            note.Title = heading; note.Body = text; note.Pinned = pinned.IsChecked; note.UpdatedUtc = DateTimeOffset.UtcNow;
        });
        editing = id; title.Text = heading; Refresh(); return Task.CompletedTask;
    }
    private bool Dirty()
    {
        var note = Store.Data.Notes.FirstOrDefault(n => n.Id == editing);
        return note == null ? !string.IsNullOrWhiteSpace(title.Text) || !string.IsNullOrWhiteSpace(body.Text)
            : (title.Text ?? "") != note.Title || (body.Text ?? "") != note.Body || pinned.IsChecked != note.Pinned;
    }
    private async Task NewNote()
    {
        if (Dirty() && !await DisplayAlertAsync("放弃未保存的草稿？", "当前修改还没有保存。", "放弃草稿", "返回")) return;
        editing = null; title.Text = ""; body.Text = ""; pinned.IsChecked = false;
    }
    private async Task Open(Guid id)
    {
        if (Dirty() && !await DisplayAlertAsync("切换笔记？", "未保存的修改将被放弃。", "切换", "返回")) return;
        var note = Store.Data.Notes.First(n => n.Id == id);
        editing = id; title.Text = note.Title; body.Text = note.Body; pinned.IsChecked = note.Pinned;
        await ((ScrollView)Content!).ScrollToAsync(0, 0, true);
    }
    private Task ShareText() => Share.Default.RequestAsync(new ShareTextRequest { Title = "分享笔记", Text = (title.Text ?? "") + "\n\n" + (body.Text ?? "") });
    protected override void Refresh()
    {
        list.Children.Clear(); var notes = Logic.SearchNotes(Store.Data, search.Text, history.IsChecked).ToList();
        count.Text = $"{notes.Count} 条笔记 · {(editing.HasValue ? "正在编辑" : "新笔记")}";
        foreach (var note in notes.Take(100))
        {
            Guid id = note.Id;
            string preview = note.Body.Length > 150 ? note.Body[..150] + "…" : note.Body;
            list.Children.Add(Ui.Card(Ui.Text((note.Pinned ? "★ " : "") + note.Title, 16, true), Ui.Hint(note.UpdatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm")), Ui.Text(preview), Ui.Row(
                ActionButton("编辑", () => Open(id)),
                ActionButton(note.Pinned ? "取消置顶" : "置顶", () => { Store.Update(d => { var n = d.Notes.First(x => x.Id == id); n.Pinned = !n.Pinned; }); if (editing == id) pinned.IsChecked = Store.Data.Notes.First(x => x.Id == id).Pinned; Refresh(); return Task.CompletedTask; }),
                ActionButton(note.Archived ? "恢复" : "归档", async () =>
                {
                    if (!note.Archived && !await DisplayAlertAsync("归档笔记？", "笔记不会被删除，可在归档列表恢复。", "归档", "取消")) return;
                    Store.Update(d => { var n = d.Notes.First(x => x.Id == id); n.Archived = !n.Archived; }); Refresh();
                }))));
        }
        if (notes.Count == 0) list.Children.Add(Ui.Hint("还没有匹配的笔记。写下第一条，或换个关键词。"));
        if (notes.Count > 100) list.Children.Add(Ui.Hint("当前显示前 100 条，请使用搜索。JSON 导出包含全部记录。"));
    }
}
