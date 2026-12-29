# 一颗小冻 · 互动桌面壁纸（原生版）

把 https://k84t5rfb6r-ux.github.io/hzmdong/ 做成桌面上的互动壁纸：**壁纸和桌面图标同时显示**，鼠标可直接和房间互动；`Ctrl+Alt+I` 只隐藏/显示桌面图标，壁纸和互动不受影响；`Ctrl+Alt+D` 进入完整键鼠模式（打字、滚轮、独立小窗）。

## 目录结构

| 路径 | 说明 |
| --- | --- |
| `web/index.html` | 原网页的**原样副本**（单文件、离线、不联网） |
| `src/Program.cs` | 入口、单实例、`--wallpaper` 启动参数 |
| `src/TrayApp.cs` | 托盘、热键 `Ctrl+Alt+D` / `Ctrl+Alt+I`、图标显隐、完整互动切换、壁纸层鼠标转发、开机自启 |
| `src/DesktopHost.cs` | 桌面层查找与嵌入；`SHELLDLL_DefView` 层级维护；桌面图标查找与显示/隐藏 |
| `src/WallpaperForm.cs` | WebView2 承载、虚拟域名、模式切换、z-order 钳制、子窗口 |
| `src/PopupForm.cs` | 页面“带小冻出门”打开的独立陪伴小窗 |
| `src/bridge.js` | 注入页面的小桥：完整互动模式“回到互动壁纸”浮标 / 互动壁纸鼠标事件转发 |
| `assets/` | 图标、预览图 |
| `build.ps1` | 用系统自带 .NET Framework 4.8 `csc.exe` 编译 x64 `winexe` |
| `package.py` | 组装原生包、Lively 包和压缩包（输出到 `output/`） |

## 实现要点

- **原网页不修改**：`web/index.html` 与线上原文件逐字节一致；没有删减功能。
- **离线与存档**：通过 WebView2 虚拟域名 `https://hzm.local/` 加载，`localStorage` 保存在本机用户数据目录，重启后继续。
- **默认“互动壁纸”**：窗口嵌入桌面层，位于桌面图标下方、图标层上方（即 `SHELLDLL_DefView` 的紧邻居），所以图标和壁纸同时可见。鼠标光标在桌面时由 16 ms 轮询转发为 `PointerEvent`，房间保持可点击、可拖动；点在桌面图标上时通过 `AccessibleObjectFromPoint` 识别并跳过转发，图标照常工作。`bridge.js` 在壁纸模式下临时屏蔽 `setPointerCapture`，真实完整互动模式下恢复浏览器原生行为。
- **完整互动模式**（`Ctrl+Alt+D`）：同一个窗口脱离桌面层，变成满屏顶层窗口，使用真实键鼠、滚轮、Document Picture-in-Picture 小窗；失去焦点时自动回到互动壁纸。
- **桌面图标快捷键**（`Ctrl+Alt+I`）：先发 Explorer 的 `WM_COMMAND 0x7402`（“显示桌面图标”同款命令），无效时直接 `ShowWindow` 图标宿主 `SysListView32` 作为兜底。只改变图标显示状态，不切换模式、不暂停 WebView、不触碰转发；退出程序时如图标是我们隐藏的会自动恢复。
- **桌面布局双路径**：
  - 经典：`Progman → (0x052C) → top-level WorkerW`，`SetParent` 到 `WorkerW`。
  - Windows 11 24H2+ “raised desktop”：`Progman` 带 `WS_EX_NOREDIRECTIONBITMAP`，窗口改为 `WS_CHILD + WS_EX_LAYERED` 后 `SetParent` 到 `Progman`，并用 `SetWindowPos(hwnd, SHELLDLL_DefView, ...)` 插在图标层正下方，同时把系统 WorkerW 压到最底。
- **图标始终在壁纸上方**：
  - `WallpaperForm.WndProc` 在 `WM_WINDOWPOSCHANGING` 中把所有 `SetWindowPos` 请求的 `hwndInsertAfter` 强制改成 `SHELLDLL_DefView` 并清除 `SWP_NOZORDER`，防止 WinForms/焦点变化把房间重新抬到图标上面；
  - `DesktopHost.EnsurePlacement` 每约 1.5 秒检查一次 `Progman` 直接子窗口的 z-order（图标索引 < 本窗口索引 < WorkerW 索引），不对就压回并重插；
  - `DesktopHost.Attach` 记录原始顶层样式，`Detach` 时恢复，失败则回滚样式，避免残留 `WS_CHILD` / 置顶状态。
- **DPI**：manifest 声明 `PerMonitorV2`，全部尺寸/坐标用物理像素；小窗按 `GetDpiForWindow` 换算，避免高 DPI 过小。
- **稳定性**：隐藏消息窗口接收两个全局热键；`TaskbarCreated` 自动重建（并恢复图标隐藏状态）；WebView2 进程失败自动重载；退出时恢复系统静态壁纸。

## 构建

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\hzm-wallpaper\build.ps1
python .\hzm-wallpaper\package.py
python .\hzm-wallpaper\make_share_pack.py
```

要求：Windows 10/11 x64、.NET Framework 4.8、Microsoft Edge WebView2 Runtime；`lib/` 里已带 WebView2 .NET 包装库与 x64 Loader，无需联网还原 NuGet。

## 已验证与已知边界

- 页面加载、原 HTML 哈希一致、进度跨重启保留。
- 真实窗口输入（DevTools 协议注入，等价硬件事件路径）：冰箱打开/关闭、起名输入与确认、滚轮缩放及 `Esc` 复位、`D` 键小窗（Document Picture-in-Picture → `NewWindowRequested` → 独立 `PopupForm`，`window.close()` 触发 `WindowCloseRequested` 后正确关闭并回房）、浮标切换、热键消息、壁纸模式合成指针点击。
- 正常权限实例日志（`%LOCALAPPDATA%\HZMDongWallpaper\startup.log`）证明了 raised desktop 上的 `Attach SetParent ... childStyle=True layered=True` 成功；该旧构建的 `Progman` 子窗口顺序实测为 `[本窗口, SHELLDLL_DefView]`，即窗口被后续操作抬到了图标上方，这正是用户反馈图标消失的原因。本版本增加 `WM_WINDOWPOSCHANGING` 钳制、周期 z-order 自检和默认进入互动壁纸。
- 当前自动化环境为低完整性令牌，无法完成对新版“嵌入桌面层 / 直接 ShowWindow 切图标”的实际调用验证；相关代码已按公开 Win32 行为和实际桌面结构实现。图标切换有 Explorer 命令 + 直接 `ShowWindow` 两级兜底。
