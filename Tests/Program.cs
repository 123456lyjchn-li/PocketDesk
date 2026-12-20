using PocketDesk;
using System.Text.Json;

int passed = 0;
void Check(string name, bool condition) { if (!condition) throw new Exception("FAIL " + name); Console.WriteLine("PASS " + name); passed++; }
void Reject(string name, Action action) { bool rejected = false; try { action(); } catch (ArgumentException) { rejected = true; } Check(name, rejected); }
Check("金额两位小数", Logic.ParseMoney("12.50") == 12.50m);
Check("人民币符号", Logic.ParseMoney("¥20") == 20m);
Reject("拒绝负金额", () => Logic.ParseMoney("-1")); Reject("拒绝过多小数", () => Logic.ParseMoney("1.234")); Reject("拒绝千位分隔", () => Logic.ParseMoney("1,000")); Reject("拒绝零收支", () => Logic.ParseMoney("0"));
Check("允许零预算", Logic.ParseMoney("0", true) == 0);
var d = new Snapshot { AppKey = "SideNotes" }; d.Notes.Add(new Note { Title = "会议", Body = "Plan Alpha" }); d.Notes.Add(new Note { Title = "置顶", Pinned = true }); d.Notes.Add(new Note { Title = "归档", Archived = true });
Check("正文大小写搜索", Logic.SearchNotes(d, "ALPHA", false).Count() == 1); Check("置顶优先", Logic.SearchNotes(d, "", false).First().Pinned); Check("归档隔离", Logic.SearchNotes(d, "", true).Count() == 1);
Logic.Validate(d, "SideNotes"); Check("有效笔记", true); Reject("不同应用拒绝导入", () => Logic.Validate(d, "FocusFlow"));
var ledger = new Snapshot { AppKey = "PocketLedger" }; var month = new DateTime(2026, 12, 1);
ledger.Transactions.Add(new Transaction { Amount = 1000, Income = true, Date = month }); ledger.Transactions.Add(new Transaction { Amount = 100, Date = month, Category = "餐饮", Memo = "=SUM(A1)\n\"quoted\"" }); ledger.Transactions.Add(new Transaction { Amount = 50, Date = month, Archived = true }); ledger.Transactions.Add(new Transaction { Amount = 200, Date = month.AddMonths(-1) }); ledger.Budgets["2026-12"] = 80;
var summary = Logic.Summary(ledger, month); Check("月份筛选与归档排除", summary.Income == 1000 && summary.Expense == 100); Check("净收支", summary.Balance == 900); Check("超预算", summary.BudgetLeft == -20); Check("CSV 公式注入防护", Logic.Csv(ledger, month).Contains("'=SUM(A1)")); Check("CSV 引号转义", Logic.Csv(ledger, month).Contains("\"\"quoted\"\""));
var bad = new Snapshot { AppKey = "PocketLedger" }; bad.Transactions.Add(new Transaction { Amount = -10 }); Reject("拒绝无效收支备份", () => Logic.Validate(bad, "PocketLedger"));
var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero); var focus = new Snapshot { AppKey = "FocusFlow" }; focus.Clock.WorkMinutes = 1; focus.Clock.Start(now);
Check("计时开始", focus.Clock.SecondsLeft(now.AddSeconds(10)) == 50); focus.Clock.Pause(now.AddSeconds(20)); Check("暂停保持剩余", focus.Clock.SecondsLeft(now.AddMinutes(5)) == 40); focus.Clock.Start(now.AddMinutes(5)); Check("恢复截止时间", focus.Clock.SecondsLeft(now.AddMinutes(5).AddSeconds(10)) == 30);
Check("完成专注", Logic.FinishClock(focus, now.AddMinutes(6))); Check("只记录一次", !Logic.FinishClock(focus, now.AddMinutes(7)) && focus.Sessions.Count == 1); Check("切换休息但不自动运行", focus.Clock.Stage == "break" && focus.Clock.State == "idle"); focus.Clock.Start(now.AddMinutes(7)); Check("休息结束", Logic.FinishClock(focus, now.AddMinutes(20)) && focus.Sessions.Count == 1 && focus.Clock.Stage == "focus");
string folder = Path.Combine(Path.GetTempPath(), "PocketDesk-tests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
try
{
 var store = new LocalStore(folder, "SideNotes"); store.Update(x => x.Notes.Add(new Note { Title = "保存测试" })); Check("JSON 落盘", File.Exists(store.PathName)); var reload = new LocalStore(folder, "SideNotes"); Check("重启恢复", reload.Data.Notes.Count == 1); reload.Update(x => x.Notes[0].Body = "第二版"); Check("保留上一版备份", File.Exists(store.PathName + ".bak"));
 bool failed = false; try { reload.Update(x => x.AppKey = "错误"); } catch (ArgumentException) { failed = true; } Check("失败不修改内存", failed && reload.Data.AppKey == "SideNotes"); Check("失败不修改磁盘", new LocalStore(folder, "SideNotes").Data.AppKey == "SideNotes");
 File.WriteAllText(store.PathName, "broken-json"); var damaged = new LocalStore(folder, "SideNotes"); Check("损坏文件识别", damaged.ReadError != null); bool blocked = false; try { damaged.Update(x => { }); } catch (InvalidOperationException) { blocked = true; } Check("损坏文件禁止覆盖", blocked && File.ReadAllText(store.PathName) == "broken-json"); damaged.Restore(JsonSerializer.Serialize(d)); Check("有效备份恢复", damaged.ReadError == null && damaged.Data.Notes.Count == 3); Check("损坏原文件保留", Directory.GetFiles(folder, "data.json.damaged-*").Length == 1);
}
finally { foreach (var file in Directory.GetFiles(folder)) File.Delete(file); Directory.Delete(folder); }
Console.WriteLine($"ALL {passed} TESTS PASSED");
