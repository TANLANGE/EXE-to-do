# 悬浮待办

贴在 Windows 桌面上的待办面板。背景是透明的，未完成事项外面有一圈慢慢转动的霓虹边框。待办写在程序旁边的 `data` 目录里，人和 Agent 都可以直接改 JSON。

![面板效果（Linux 渲染，不是 Windows 实机截图）](docs/panel-preview.png)

## 安装

到 [Releases](https://github.com/TANLANGE/EXE-to-do/releases) 下载 `XuanfuTodo-v0.1.7-x64-setup.exe`，双击安装。默认装到当前用户的 `%LOCALAPPDATA%\悬浮待办`（不会装进 Program Files）。升级不会覆盖已经有的 `data`。悬浮待办正在运行时也可以直接运行安装包：安装程序会先让它正常退出（不行再结束它），装好后自动重新打开。卸载时也会先关闭它，卸载后不再打开。

不需要单独安装 .NET。需要 64 位 Windows 10（1809 或更新）或 Windows 11。

装好后的目录：

```
悬浮待办\
  XuanfuTodo.exe
  data\todos.json
  data\settings.json
  AGENT.md
  README.txt
```

使用方法和升级说明在安装目录里的 `README.txt`。给 Agent 看的字段说明在 [AGENT.md](AGENT.md)。

## 桌面层

面板在壁纸之上、普通程序窗口之下。按 Win+D 时它还在，可以点、可以输入。点面板不会把它抬到别的窗口上面。

窗口没有挂到桌面的 WorkerW 上。Avalonia 的透明窗口是分层合成表面，`SetParent` 到 WorkerW 之后，在不少 Windows 10 / Windows 11 上会变成黑底或点不到；Windows 11 24H2 起桌面结构也变了，`SHELLDLL_DefView` 和壁纸 WorkerW 都在 Progman 里面，不再有一个稳定的顶层 WorkerW。

现在的做法是让窗口继续做顶层窗口，从而保住透明和输入，同时：

- `WS_EX_TOOLWINDOW`：不出现在任务栏和 Alt+Tab
- `WM_WINDOWPOSCHANGING` 里把 Z 序钉在 `HWND_BOTTOM`
- 点在文字和按钮上时 `WM_MOUSEACTIVATE` 返回 `MA_NOACTIVATE`；点在输入框上才允许得到焦点
- 吞掉 `SC_MINIMIZE`，并拒绝被 `SWP_HIDEWINDOW` 藏起来，这样 Win+D / Win+M 不会把面板收掉。托盘里的「隐藏」会暂时放开这个限制

需要在实机上看的情况：Windows 10、Windows 11 23H2、Windows 11 24H2 上的 Z 序、透明背景、Win+D、点击不抬起、中文输入法。全屏独占的游戏会盖住它，这是预期的。

## 自动更新

启动后在后台请求 `https://api.github.com/repos/TANLANGE/EXE-to-do/releases/latest`，超时约 5 秒，不带 token。有新版本就在面板上写「发现新版本 vX」，并给出发行页和安装包下载链接，不会自己替换文件。托盘菜单有「检查更新」。没网或读不到就跳过。

## 从源码构建

需要 .NET 8 SDK。界面是 Avalonia，不是 WPF：WPF 只能在 Windows 上编译，而这套源码要能在当前环境打出 win-x64 的自包含程序。桌面行为仍然只针对 Windows。

```bash
dotnet test
./packaging/publish.sh
```

`packaging/publish.sh` 会生成 `artifacts/XuanfuTodo-v0.1.7-x64-setup.exe`。需要本机有 NSIS（`makensis`）。
