using Microsoft.Maui.Controls.Shapes;
using System.Text;

namespace PocketDesk;

public static class Ui
{
    public static readonly Color Blue = Color.FromArgb("#2563EB");
    public static readonly Color Ink = Color.FromArgb("#172033");
    public static readonly Color Muted = Color.FromArgb("#64748B");
    public static readonly Color Red = Color.FromArgb("#D92D47");
    public static readonly Color Green = Color.FromArgb("#138A58");
    public static Label Text(string value, double size = 14, bool bold = false, Color? color = null) => new()
    {
        Text = value, FontSize = size, TextColor = color ?? Ink, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None, LineBreakMode = LineBreakMode.WordWrap
    };
    public static Border Card(params View[] views)
    {
        var stack = new VerticalStackLayout { Spacing = 10 };
        foreach (var v in views) stack.Children.Add(v);
        return new Border { Content = stack, Padding = 16, StrokeThickness = 1, Stroke = new SolidColorBrush(Color.FromArgb("#E2E8F0")), StrokeShape = new RoundRectangle { CornerRadius = 18 }, BackgroundColor = Colors.White };
    }
    public static FlexLayout Row(params View[] views)
    {
        var row = new FlexLayout { Direction = FlexDirection.Row, Wrap = FlexWrap.Wrap, AlignItems = FlexAlignItems.Center };
        foreach (var v in views) { v.Margin = new Thickness(0, 0, 8, 6); row.Children.Add(v); }
        return row;
    }
    public static Entry Input(string placeholder, Keyboard? keyboard = null) => new() { Placeholder = placeholder, TextColor = Ink, PlaceholderColor = Muted, Keyboard = keyboard ?? Keyboard.Default, BackgroundColor = Color.FromArgb("#F1F5F9"), MinimumHeightRequest = 44 };
    public static Label Hint(string text) => Text(text, 12, false, Muted);
}
public abstract class ToolPage : ContentPage
{
    protected readonly LocalStore Store;
    protected readonly VerticalStackLayout Root = new() { Spacing = 14, Padding = 16, MaximumWidthRequest = 960, HorizontalOptions = LayoutOptions.Fill };
    private bool busy;
    private bool warned;
    protected ToolPage(LocalStore store, string title, string subtitle)
    {
        Store = store; Title = title; BackgroundColor = Color.FromArgb("#F5F7FC");
        Content = new ScrollView { Content = Root };
        Root.Children.Add(Ui.Text(title, 27, true)); Root.Children.Add(Ui.Hint(subtitle));
    }
    protected Button ActionButton(string text, Func<Task> work, bool primary = false)
    {
        var button = new Button { Text = text, FontSize = 13, CornerRadius = 10, Padding = new Thickness(14, 10), BackgroundColor = primary ? Ui.Blue : Color.FromArgb("#EAF0FF"), TextColor = primary ? Colors.White : Ui.Blue };
        button.Clicked += async (_, _) => { button.IsEnabled = false; try { await Run(work); } finally { button.IsEnabled = true; } };
        return button;
    }
    protected async Task Run(Func<Task> work)
    {
        if (busy) return;
        busy = true;
        try { await work(); }
        catch (Exception ex) { await DisplayAlertAsync("操作未完成", ex.Message, "知道了"); }
        finally { busy = false; }
    }
    protected abstract void Refresh();
    protected void AddBackupTools()
    {
        Root.Children.Add(Ui.Card(Ui.Text("备份与迁移", 17, true), Ui.Row(ActionButton("导出 JSON 备份", Export), ActionButton("导入 JSON 备份", Import)), Ui.Hint("数据只在本机。导入将替换当前数据，并在应用目录保留旧文件备份。不同 APP 的备份不能混用。")));
        Root.Children.Add(Ui.Hint("PocketDesk · C# / .NET MAUI · 无账号、无广告、无云同步\n数据未加密；不建议记录密码或敏感金融信息。"));
    }
    private async Task Export()
    {
        if (Store.ReadError != null && File.Exists(Store.PathName))
        {
            await Share.Default.RequestAsync(new ShareFileRequest { Title = "导出原始数据文件", File = new ShareFile(Store.PathName) }); return;
        }
        await ShareFile(Store.AppKey + "-backup", ".json", Store.Export());
    }
    private async Task Import()
    {
        var picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "选择本应用导出的 JSON 备份" });
        if (picked == null) return;
        using var stream = await picked.OpenReadAsync(); using var reader = new StreamReader(stream, Encoding.UTF8, true);
        var buffer = new char[2_000_001]; int length = await reader.ReadBlockAsync(buffer, 0, buffer.Length);
        if (length > 2_000_000) throw new ArgumentException("备份文件不得超过 200 万字符。");
        string json = new(buffer, 0, length);
        var candidate = System.Text.Json.JsonSerializer.Deserialize<Snapshot>(json) ?? throw new ArgumentException("备份为空。");
        Logic.Validate(candidate, Store.AppKey);
        if (!await DisplayAlertAsync("替换当前数据？", "将导入所选备份，替换当前记录。旧数据会保留在应用目录的 data.json.bak；损坏的原文件会单独保留。", "确认导入", "取消")) return;
        Store.Restore(json); Refresh(); await DisplayAlertAsync("导入成功", "备份已恢复。", "完成");
    }
    protected async Task ShareFile(string name, string extension, string text)
    {
        string path = Path.Combine(FileSystem.Current.CacheDirectory, name + "-" + Guid.NewGuid().ToString("N")[..8] + extension);
        await File.WriteAllTextAsync(path, text, extension == ".csv" ? new UTF8Encoding(true) : new UTF8Encoding(false));
        await Share.Default.RequestAsync(new ShareFileRequest { Title = name, File = new ShareFile(path) });
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!warned && Store.ReadError != null)
        {
            warned = true;
            await DisplayAlertAsync("原数据读取失败", "为避免损坏数据，已禁止写入。你可以导出原文件，或导入有效备份。\n" + Store.ReadError, "知道了");
        }
    }
}
