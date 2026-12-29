# 一颗小冻 · 互动桌面壁纸

把 [一颗小冻 2.12.7](https://k84t5rfb6r-ux.github.io/hzmdong/) 做成 Windows 桌面上的互动壁纸：**桌面图标和壁纸同时显示，鼠标可以直接和房间互动**。原网页文件保持原样，起名、冰箱、喂食、洗澡、做饭、学习计时、画画、日历、小窗、自动存档等玩法全部保留。

![一颗小冻互动桌面壁纸预览](hzm-wallpaper/assets/preview.png)

## 下载使用

到本仓库的 **[Releases](../../releases/latest)** 页面下载压缩包：

```text
HZMDong-Interactive-Wallpaper-Share.zip
```

压缩包里有两套用法、三份中文说明书和预览图，按自己的情况选一套即可：

```text
00-先看这里-总说明.txt        两版对比、怎么选、快速开始
01-原生互动版/                解压后双击 HZMDongWallpaper.exe
02-Lively壁纸包/              把内层 一颗小冻-Lively壁纸.zip 导入 Lively
预览图.png
```

> 打开压缩包不会自动安装任何东西。原生版是本地生成的未签名 exe，首次运行如果出现 SmartScreen 提示，需要点“更多信息 → 仍要运行”。

> GitHub Release 的附件名只能使用英文，所以附件名是 `HZMDong-Interactive-Wallpaper-Share.zip`；它对应说明书里提到的“一颗小冻-互动壁纸-分享包.zip”，内容完全相同。另两个单独包分别是 `HZMDong-Native-Windows-x64.zip` 和 `HZMDong-Lively-Wallpaper.zip`。

## 两个版本

| | 原生互动版 | Lively 壁纸包 |
| --- | --- | --- |
| 适合谁 | 想解压即用、主要在主屏使用的人 | 已安装 Lively Wallpaper、需要多显示器逐屏设置的人 |
| 使用方式 | 双击 `HZMDongWallpaper.exe` | 把 `一颗小冻-Lively壁纸.zip` 拖进 Lively 导入 |
| 图标与壁纸 | 同时显示，图标在上方；鼠标可与房间互动 | 同时显示；鼠标可与房间互动（需开启 Mouse 输入） |
| 隐藏桌面图标 | `Ctrl+Alt+I` 只隐藏 / 显示图标，壁纸和互动不受影响 | 无内置快捷键；桌面右键 → 查看 → 取消“显示桌面图标” |
| 键盘 / 起名 | `Ctrl+Alt+D` 进入完整互动模式 | Lively 设置里把 `Wallpaper Input` 改为 `Mouse + Keyboard` |
| 滚轮、小窗、D 键出门 | 完整互动模式全部支持 | 取决于 Lively 版本；小窗可能退化为房间内小窗 |
| 多显示器逐屏 | 仅主显示器 | 支持 |
| 进度保存 | 本机 LocalAppData | Lively 自己的网页数据，与原生版不互通 |

两个版本的存档互不相通。

## 原生互动版：快速开始

1. 把下载的 `HZMDong-Interactive-Wallpaper-Share.zip` 完整解压到固定文件夹（不要在压缩包里直接运行）。
2. 打开 `01-原生互动版`，双击 `HZMDongWallpaper.exe`。启动后桌面图标和壁纸同时显示，鼠标移到房间上可直接点击、拖动。
3. 第一次起名：按 `Ctrl+Alt+D` 进入完整互动模式 → 点冰箱 → 点玻璃杯 → 点托盘倒水 → 等约 1 分钟 → 再点托盘 → 输入一个字、选性别、点对勾 → 点右上角“回到互动壁纸”或再按 `Ctrl+Alt+D`。
4. 按 `Ctrl+Alt+I` 只隐藏 / 显示桌面图标；壁纸和鼠标互动不受影响。再按一次恢复。
5. 右下角托盘里的小冻图标：右键可暂停、刷新、开机自动启动、重新放回桌面、退出。

快捷键：`Ctrl+Alt+I` 图标显隐 · `Ctrl+Alt+D` 完整互动 / 互动壁纸 · `D`（完整互动模式下带小冻出门）· `Esc`（关闭面板 / 复位缩放）。

## Lively 壁纸包：快速开始

1. 先安装并打开 [Lively Wallpaper](https://github.com/rocksdanister/lively/releases)。
2. 解压分享包，进入 `02-Lively壁纸包`。**不要解压**里面的 `一颗小冻-Lively壁纸.zip`。
3. 把这个 `.zip` 拖进 Lively 窗口，或点“添加壁纸”选择它。
4. 在“我的壁纸”里找到“一颗小冻”，点击应用。
5. 打开 Lively 的 `Settings → Wallpaper → Interaction → Wallpaper Input`，选择 **Mouse + Keyboard**（否则起名界面无法打字）。
6. 隐藏桌面图标：桌面空白处右键 → 查看 → 取消勾选“显示桌面图标”。

> 请使用 `.zip` 导入；部分 Lively 版本会拒绝 `.lively` 扩展名。

## 文档

- [两版总说明与版本对比](hzm-wallpaper/先看这里-两版本总说明.txt)
- [原生版完整使用说明](hzm-wallpaper/使用说明.txt)
- [Lively 版完整使用说明](hzm-wallpaper/lively_README.txt)
- [开发与构建说明](hzm-wallpaper/README.md)

## 从源码构建原生版

要求：Windows 10/11 x64、.NET Framework 4.8、Microsoft Edge WebView2 Runtime。`hzm-wallpaper/lib/` 已带 WebView2 .NET 包装库与 x64 Loader，无需还原 NuGet。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\hzm-wallpaper\build.ps1
python .\hzm-wallpaper\package.py
python .\hzm-wallpaper\make_share_pack.py
```

生成物在本仓库根目录的 `output/`（已 `.gitignore`，不提交到源码树）。

## 实现简述

- **原网页不修改**：`hzm-wallpaper/web/index.html` 是线上原文件的逐字节副本，离线单文件，全部交互保留。
- **WebView2 承载**：WinForms + WebView2，虚拟域名 `https://hzm.local/`，本地 `localStorage` 存档。
- **互动壁纸**：窗口嵌入桌面层；16 ms 轮询鼠标并通过 `PointerEvent` 转发给页面；点击桌面图标时跳过转发。
- **图标始终在壁纸上方**：`WM_WINDOWPOSCHANGING` 中钳制 z-order 到 `SHELLDLL_DefView` 正下方，并每约 1.5 秒校验一次；兼容 Windows 11 24H2+ 的 raised desktop 和经典 WorkerW 桌面结构。
- **桌面图标快捷键**：`Ctrl+Alt+I` 先发送 Explorer 的 `WM_COMMAND 0x7402`（与“显示桌面图标”菜单同款），失败时直接切换 `SysListView32` 可见性；不暂停或切换壁纸。
- **完整互动模式**：`Ctrl+Alt+D` 把同一窗口切到全屏前景，提供真实键盘、滚轮和独立小窗；失焦自动回到互动壁纸。

## 版权与第三方说明

- 原网页《一颗小冻 2.12.7》及其角色、美术、文字等权利归原作者/权利人所有；本仓库不主张对原网页内容拥有版权，仅供个人桌面使用。若权利人要求，请联系下架。
- WebView2 组件文件按 Microsoft 的许可随原生版分发。许可证和第三方声明见 [THIRD-PARTY-NOTICES.txt](hzm-wallpaper/THIRD-PARTY-NOTICES.txt) 以及 [licenses/WebView2](hzm-wallpaper/licenses/WebView2/)。
- 原生版宿主源码未声明单独的开源许可证；除 GitHub 服务条款允许的浏览、fork 等行为外，请先联系仓库所有者再用于再分发。
