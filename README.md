# KikiEye for Windows 1.4.0

macOS 版的独立移植。无边框采集卡监视器。设备名写死：

- 视频 `Live Gamer ULTRA S GC553Pro`（USB `vid_07ca&pid_1553`）
- 音频 `HDMI (Live Gamer ULTRA S GC553Pro)`

窗口固定 **2560×1440 物理像素**（1:1）。不改系统音量；`m` 只静音本程序监听。无标题栏；焦点时用系统强调色描边。任务栏图标点击：最小化 / 还原。Win11 原生亮/暗色。图标为圆形粉虹膜（与 macOS 对齐）。

许可证：[GPL-3.0-or-later](LICENSE)  
更新日期：2026-09-03

macOS 仓库：https://github.com/kekeqwq/kikieye

## 构建

需要已安装 [.NET 11 SDK](https://dot.net)。

```bat
dotnet build -c Release
dotnet run -c Release
```

打安装包（在目标机器本机执行，原生 RID，不交叉编译）：

```powershell
powershell -ExecutionPolicy Bypass -File pack.ps1
```

`q` / `Esc` 退出，`m` 静音。主程序是 `WinExe`，从开始菜单启动没有控制台黑框。

## 安装包

当前用户安装：开始菜单 + 桌面快捷方式，设置 → 应用 里卸载。不需要管理员。

`pack.ps1` 按本机 CPU 选 RID：

| 打包机器 | RID | 产物 |
|---|---|---|
| ARM64（如 Surface） | `win-arm64` | `dist\KikiEye-1.4.0-win-arm64-Setup.exe` |
| x64 | `win-x64` | `dist\KikiEye-1.4.0-win-x64-Setup.exe` |

- 双击安装；`/S` 静默安装；`/uninstall` 卸载
- 安装目录：`%LOCALAPPDATA%\Programs\KikiEye`
- 自带 .NET 运行时（self-contained）

查设备名：`ffmpeg -hide_banner -list_devices true -f dshow -i dummy`，改 [`Config.cs`](Config.cs)。

| 常量 | 默认 | 位置 |
|---|---|---|
| `DeviceName` | `Live Gamer ULTRA S GC553Pro` | [`Config.cs`](Config.cs) |
| `DeviceId` | `vid_07ca&pid_1553` | 同上 |
| `AudioDeviceName` | `HDMI (Live Gamer ULTRA S GC553Pro)` | 同上 |
| `Width` / `Height` / `Fps` | `2560` / `1440` / `120` | 同上 |
| `CornerDip` | `12` | 同上 |
