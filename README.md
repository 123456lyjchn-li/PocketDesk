# PocketDesk — 三个 C# 实用 APP

**[下载 Windows / Android 版本](https://github.com/123456lyjchn-li/PocketDesk/releases/latest)** · [构建状态](https://github.com/123456lyjchn-li/PocketDesk/actions)

三个独立 APP，使用 **C# + .NET 10 MAUI** 开发，同一份业务代码运行于 Windows 与 Android。没有账号、广告或服务器，数据只在本机。

| APP | 用途 | Windows 下载 | Android 下载 |
|---|---|---|---|
| 随手记 SideNotes | 搜索笔记、置顶、编辑、归档恢复、分享文字 | `SideNotes-Windows-x64.zip` | `SideNotes-Android.apk` |
| 专注清单 FocusFlow | 待办任务、重要标记、番茄计时、暂停恢复、每日专注统计 | `FocusFlow-Windows-x64.zip` | `FocusFlow-Android.apk` |
| 口袋账本 PocketLedger | 收支分类、月度预算、分类进度条、流水与 CSV 导出 | `PocketLedger-Windows-x64.zip` | `PocketLedger-Android.apk` |

## 安装与使用

### Windows

支持 Windows 10/11 **x64**。下载对应 ZIP，**解压整个文件夹**后运行 `SideNotes.exe`、`FocusFlow.exe` 或 `PocketLedger.exe`。不要只移动 EXE，旁边的 DLL 与资源也是应用的一部分。发布包包含 .NET 与 Windows App SDK 运行库，无需单独安装 .NET；无需管理员权限。应用未做商业代码签名，Windows 可能提示未知发布者，请核对来源与 `SHA256SUMS.txt`，不要关闭安全防护。

### Android

面向 Android **6.0 / API 23 及以上**，优先支持 ARM64 实机。下载对应 APK，用系统安装器打开；如系统要求，可只对当前下载/文件管理应用允许“安装未知应用”。这不是商店上架版本。

**APK 使用 CI 开发签名。** 不保证不同构建之间可直接覆盖升级。正式长期使用前应配置持久的私有发布签名，并把密码及密钥放入 GitHub Secrets，不能提交到公开仓库。升级前先导出 JSON 备份；不要为了安装新包盲目卸载旧版，以免丢失数据。iPhone/iOS、macOS 暂未构建。

## 数据、备份与安全

- 三个 APP 分开存储，默认无自动同步，Windows 与手机可通过 **导出 JSON → 传递文件 → 导入 JSON** 迁移同一 APP 的数据。
- 本地文件是应用数据目录中的 `data.json`。保存时先写完整临时文件，再替换目标，保留上一版 `data.json.bak`。
- 导入前验证应用类型、格式版本和记录内容，再要求明确确认；旧数据会保留为备份。
- 读取损坏文件时禁止自动覆盖，可导出原文件或导入有效备份，损坏原件会单独保留。
- 归档不删除记录；账本的归档流水不计入统计，恢复后重新计入。
- **数据未加密**，不适合记录密码、私钥或敏感金融资料。导出的 JSON/CSV/分享文字也需要自行保管。
- 每类记录最多 5000 条；笔记列表显示前 100 条，可搜索全部笔记；任务列表显示前 100 项；流水显示前 150 条，导出仍包含全部符合条件的记录。

## 各 APP 说明

### 随手记

标题可留空，正文第一行会作为标题。保存笔记后可搜索标题或正文；支持置顶、归档及恢复。新建或切换笔记前会提醒未保存的草稿。分享当前文字不会自动保存草稿。

### 专注清单

默认 25 分钟专注 / 5 分钟休息，可改为专注 1～120 分钟、休息 1～60 分钟。计时可暂停、恢复；结束一段后不会自动启动下一段。计时状态和截止时间保存在本地，重开时校准并避免重复记入专注记录。

**不是系统闹钟：后台、锁屏或进程被系统回收时，不保证响铃或弹窗。** 回到应用后会校准计时。可勾选本页屏幕常亮。设备时间变化可能影响以截止时间计算的剩余时间。

### 口袋账本

金额默认人民币，支持两位小数。收入红色、支出绿色。上方日期选择器用于选择统计月份（日期中的“日”不参与筛选）。预算对应该月，不自动结转；仅收支记录，不连接银行、不执行支付，不提供投资建议。CSV 为带 BOM 的 UTF-8，文本字段会转义引号并防护常见表格公式注入。

## 构建

安装 .NET 10 SDK。核心逻辑测试不需要 MAUI 工作负载：

```sh
dotnet run --project Tests/PocketDesk.Tests.csproj -c Release
```

Android：需要 .NET `maui-android` 工作负载、JDK 21、Android SDK 36。

```sh
dotnet workload install maui-android
dotnet publish SideNotes/SideNotes.csproj -f net10.0-android -c Release -p:AndroidPackageFormats=apk -p:AndroidKeyStore=false
```

Windows：在 Windows 主机安装 `maui-windows` 工作负载。

```powershell
dotnet workload install maui-windows
dotnet publish SideNotes/SideNotes.csproj -f net10.0-windows10.0.19041.0 -p:TargetFrameworks=net10.0-windows10.0.19041.0 -c Release -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -p:WindowsPackageType=None
```

将项目名替换为 `FocusFlow` 或 `PocketLedger` 可构建对应 APP。推送 `main` 或手动触发 GitHub Actions，会测试、构建两端并发布 6 个安装包、源码 ZIP 和 SHA-256 校验文件。

## 验证范围

包含金额校验、笔记筛选、预算统计、CSV 转义、计时状态、单次完成、原子落盘、重载、备份及损坏文件保护测试。构建成功不等于手机实机或 Windows 桌面交互测试；安装器、分享面板、日期选择器、屏幕常亮与长时间后台场景仍需在你的设备上验证。

## 许可

MIT，见 [LICENSE](LICENSE)。
