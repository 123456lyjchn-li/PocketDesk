using System.Globalization;

namespace PocketDesk;

public sealed class LedgerPage : ToolPage
{
    private readonly DatePicker month = new() { Date = DateTime.Today, Format = "yyyy 年 MM 月", TextColor = Ui.Ink };
    private readonly DatePicker date = new() { Date = DateTime.Today, Format = "yyyy-MM-dd", TextColor = Ui.Ink };
    private readonly Picker type = new() { Title = "收支类型", TextColor = Ui.Ink };
    private readonly Picker category = new() { Title = "选择分类", TextColor = Ui.Ink };
    private readonly Entry custom = Ui.Input("自定义分类（可留空，最多 40 字）");
    private readonly Entry amount = Ui.Input("金额 ¥，例如 12.50", Keyboard.Numeric);
    private readonly Entry memo = Ui.Input("备注（可留空，最多 500 字）");
    private readonly Entry budget = Ui.Input("该月预算 ¥，0 表示不设置", Keyboard.Numeric);
    private readonly CheckBox history = new();
    private readonly Label summary = Ui.Text("", 18, true);
    private readonly Label income = Ui.Text("", 16, true, Ui.Red);
    private readonly Label expense = Ui.Text("", 16, true, Ui.Green);
    private readonly Label budgetText = Ui.Text("", 14);
    private readonly ProgressBar budgetBar = new() { ProgressColor = Ui.Blue };
    private readonly VerticalStackLayout categories = new() { Spacing = 8 };
    private readonly VerticalStackLayout records = new() { Spacing = 9 };
    private DateTime SelectedMonth => month.Date ?? DateTime.Today;
    public LedgerPage(LocalStore store) : base(store, "口袋账本 PocketLedger", "看清每一笔 · 月度预算 · 分类统计 · CSV 导出")
    {
        type.ItemsSource = new[] { "支出", "收入" }; type.SelectedIndex = 0;
        type.SelectedIndexChanged += (_, _) => SetCategories(); SetCategories(); custom.MaxLength = 40; memo.MaxLength = 500;
        Root.Children.Add(Ui.Card(Ui.Text("月度总览", 18, true), month, summary, income, expense, budgetText, budgetBar));
        Root.Children.Add(Ui.Card(Ui.Text("记一笔", 18, true), type, amount, category, custom, date, memo, ActionButton("保存记录", Add, true), Ui.Hint("收入用红色、支出用绿色区分。只记账，不连接银行或支付平台。")));
        Root.Children.Add(Ui.Card(Ui.Text("设置该月预算", 17, true), budget, ActionButton("保存月预算", SaveBudget), Ui.Hint("预算只对应上方选中的月份。不会自动结转。")));
        Root.Children.Add(Ui.Card(Ui.Text("支出分类", 18, true), categories));
        Root.Children.Add(Ui.Card(Ui.Text("本月流水", 18, true), Ui.Row(history, Ui.Text("包含已归档记录")), ActionButton("导出本月 CSV", () => ShareFile("PocketLedger-" + Logic.MonthKey(SelectedMonth), ".csv", Logic.Csv(Store.Data, SelectedMonth))), records));
        month.DateSelected += (_, _) => Refresh(); history.CheckedChanged += (_, _) => Refresh();
        AddBackupTools(); Refresh();
    }
    private void SetCategories()
    {
        category.ItemsSource = type.SelectedIndex == 1 ? new[] { "工资", "奖金", "兼职", "退款", "其他收入" } : new[] { "餐饮", "交通", "购物", "住房", "娱乐", "学习", "医疗", "其他支出" }; category.SelectedIndex = 0;
    }
    private Task Add()
    {
        decimal value = Logic.ParseMoney(amount.Text); string group = (custom.Text ?? "").Trim();
        if (group.Length == 0) group = category.SelectedItem?.ToString() ?? "其他";
        Store.Update(d => d.Transactions.Add(new Transaction { Amount = value, Income = type.SelectedIndex == 1, Category = group, Memo = (memo.Text ?? "").Trim(), Date = (date.Date ?? DateTime.Today).Date }));
        amount.Text = ""; memo.Text = ""; custom.Text = ""; Refresh(); return Task.CompletedTask;
    }
    private Task SaveBudget()
    {
        decimal value = Logic.ParseMoney(budget.Text, true); Store.Update(d => d.Budgets[Logic.MonthKey(SelectedMonth)] = value); Refresh(); return Task.CompletedTask;
    }
    protected override void Refresh()
    {
        var data = Store.Data; var current = SelectedMonth; var totals = Logic.Summary(data, current);
        summary.Text = "净收支  ¥" + totals.Balance.ToString("N2"); summary.TextColor = totals.Balance >= 0 ? Ui.Red : Ui.Green;
        income.Text = "收入  ¥" + totals.Income.ToString("N2"); expense.Text = "支出  ¥" + totals.Expense.ToString("N2");
        budgetText.Text = totals.Budget > 0 ? "预算 ¥" + totals.Budget.ToString("N2") + " · " + (totals.BudgetLeft >= 0 ? "剩余 ¥" + totals.BudgetLeft.ToString("N2") : "超出 ¥" + (-totals.BudgetLeft).ToString("N2")) : "本月尚未设置预算";
        budgetText.TextColor = totals.Budget > 0 && totals.BudgetLeft < 0 ? Ui.Red : Ui.Muted;
        budgetBar.Progress = totals.Budget > 0 ? Math.Min(1, (double)(totals.Expense / totals.Budget)) : 0;
        budgetBar.ProgressColor = totals.Budget > 0 && totals.Expense > totals.Budget ? Ui.Red : Ui.Blue;
        if (!budget.IsFocused) budget.Text = totals.Budget.ToString("0.00", CultureInfo.InvariantCulture);
        var items = data.Transactions.Where(t => t.Date.Year == current.Year && t.Date.Month == current.Month).OrderByDescending(t => t.Date).ToList();
        categories.Children.Clear();
        foreach (var group in items.Where(t => !t.Income && !t.Archived).GroupBy(t => t.Category).OrderByDescending(g => g.Sum(t => t.Amount)).Take(8))
        {
            decimal total = group.Sum(t => t.Amount); double share = totals.Expense == 0 ? 0 : (double)(total / totals.Expense);
            categories.Children.Add(Ui.Text(group.Key + "  ¥" + total.ToString("N2") + "  ·  " + share.ToString("P0"), 14));
            categories.Children.Add(new ProgressBar { Progress = share, ProgressColor = Ui.Blue });
        }
        if (totals.Expense == 0) categories.Children.Add(Ui.Hint("本月还没有支出记录。"));
        records.Children.Clear(); var visible = items.Where(t => history.IsChecked || !t.Archived).ToList();
        foreach (var item in visible.Take(150))
        {
            Guid id = item.Id;
            records.Children.Add(Ui.Card(Ui.Text((item.Income ? "+ ¥" : "− ¥") + item.Amount.ToString("N2") + " · " + item.Category, 16, true, item.Income ? Ui.Red : Ui.Green), Ui.Hint(item.Date.ToString("yyyy-MM-dd") + (item.Archived ? " · 已归档，不计入统计" : "")), Ui.Text(item.Memo), ActionButton(item.Archived ? "恢复记录" : "归档记录", async () =>
            {
                if (!item.Archived && !await DisplayAlertAsync("归档这笔记录？", "归档后不计入统计，但不会删除；可显示已归档记录并恢复。", "归档", "返回")) return;
                Store.Update(d => { var t = d.Transactions.First(x => x.Id == id); t.Archived = !t.Archived; }); Refresh();
            })));
        }
        if (visible.Count == 0) records.Children.Add(Ui.Hint("这个月还没有流水。"));
        if (visible.Count > 150) records.Children.Add(Ui.Hint("页面显示最近 150 条；CSV 包含本月全部未归档记录，JSON 备份包含所有记录。"));
    }
}
