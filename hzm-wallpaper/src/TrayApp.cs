using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using N = HZMDongWallpaper.Native;

namespace HZMDongWallpaper
{
    internal sealed class TrayApp : ApplicationContext
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "HZMDongWallpaper";
        private const string ShowMessageName = "HZMDongWallpaper.ShowInteractive";
        private const int HotkeyIdInteract = 0x4844; // D
        private const int HotkeyIdIcons = 0x4849;    // I

        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly DesktopHost desktop = new DesktopHost();
        private readonly Timer pointerTimer = new Timer();
        private readonly Timer watchTimer = new Timer();
        private readonly MessageWindow msgWindow;
        private readonly string appDir;
        private readonly string webDir;
        private readonly string dataDir;
        private readonly string webDataDir;
        private readonly bool startupFromLogin;
        private readonly Icon appIcon;

        private WallpaperForm wall;
        private bool interactive;
        private bool pendingInteractive;
        private bool paused;
        private bool rebuilding;
        private bool quitting;
        private bool iconsHidden;
        private int interactiveSince;
        private bool interactiveWasForeground;
        private int placementTick;

        private int lastX = int.MinValue;
        private int lastY = int.MinValue;
        private int lastButtons;
        private int suppressedButtons;
        private bool lastOnDesktop;

        public TrayApp(bool startInWallpaper)
        {
            Log.Write("TrayApp ctor");
            startupFromLogin = startInWallpaper;
            appDir = AppDomain.CurrentDomain.BaseDirectory;
            webDir = Path.Combine(appDir, "web");
            dataDir = ChooseDataDir(appDir);
            webDataDir = Path.Combine(dataDir, "WebView2");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(webDataDir);

            try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { appIcon = SystemIcons.Application; }

            tray.Icon = appIcon;
            tray.Text = "一颗小冻 · 互动壁纸";
            tray.Visible = true;
            tray.ContextMenuStrip = menu;
            menu.Opening += OnMenuOpening;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) RequestToggle();
            };

            msgWindow = new MessageWindow(this);
            bool hotkeyD = N.RegisterHotKey(msgWindow.Handle, HotkeyIdInteract,
                N.MOD_CONTROL | N.MOD_ALT | N.MOD_NOREPEAT, 0x44);
            bool hotkeyI = N.RegisterHotKey(msgWindow.Handle, HotkeyIdIcons,
                N.MOD_CONTROL | N.MOD_ALT | N.MOD_NOREPEAT, 0x49);
            Log.Write("Hotkeys registered: D=" + hotkeyD + " I=" + hotkeyI);
            if (!hotkeyD || !hotkeyI)
                ShowBalloon("Ctrl+Alt+D 或 Ctrl+Alt+I 热键被其他程序占用；仍可用托盘菜单操作", 6000);

            pointerTimer.Interval = 16;
            pointerTimer.Tick += delegate { FeedMouse(); };
            watchTimer.Interval = 180;
            watchTimer.Tick += delegate { Watch(); };
            pointerTimer.Start();
            watchTimer.Start();
            SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

            UpdateTrayState();
            // Always begin as a real desktop wallpaper (behind the icons).
            // Interactive mode is entered on demand via Ctrl+Alt+D or the tray.
            StartRebuild(false);
        }

        private static string ChooseDataDir(string appDir)
        {
            string primary = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HZMDongWallpaper");
            string[] candidates = new string[] { primary, Path.Combine(appDir, "data") };
            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    Directory.CreateDirectory(candidates[i]);
                    string probe = Path.Combine(candidates[i], ".write-test");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return candidates[i];
                }
                catch { }
            }
            return candidates[1];
        }

        private void OnMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            menu.Items.Clear();

            ToolStripMenuItem head = new ToolStripMenuItem("一颗小冻 · 互动壁纸");
            head.Enabled = false;
            menu.Items.Add(head);
            menu.Items.Add(new ToolStripSeparator());

            bool iconsVisible = DesktopHost.AreDesktopIconsVisible();
            menu.Items.Add(new ToolStripMenuItem(
                iconsVisible ? "隐藏桌面图标  (Ctrl+Alt+I)" : "显示桌面图标  (Ctrl+Alt+I)",
                null, delegate { ToggleDesktopIcons(); }));
            menu.Items.Add(new ToolStripMenuItem(
                interactive ? "回到互动壁纸  (Ctrl+Alt+D)" : "进入完整互动模式  (Ctrl+Alt+D)",
                null, delegate { RequestToggle(); }));
            menu.Items.Add(new ToolStripMenuItem(
                paused ? "继续动态效果" : "暂停动态效果",
                null, delegate { TogglePause(); }));
            menu.Items.Add(new ToolStripMenuItem(
                "刷新页面", null, delegate { if (wall != null) wall.Reload(); }));
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem startup = new ToolStripMenuItem(
                "开机自动启动", null, delegate { SetStartup(!IsStartup()); });
            startup.Checked = IsStartup();
            menu.Items.Add(startup);
            menu.Items.Add(new ToolStripMenuItem(
                "重新放回桌面", null, delegate { ReattachToDesktop(); }));
            menu.Items.Add(new ToolStripMenuItem(
                "打开进度数据目录", null, delegate { OpenFolder(dataDir); }));
            menu.Items.Add(new ToolStripMenuItem(
                "打开使用说明", null, delegate { OpenUsage(); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(
                "退出", null, delegate { Quit(); }));
        }

        private async void StartRebuild(bool wantInteractive)
        {
            if (rebuilding || quitting) return;
            Log.Write("StartRebuild wantInteractive=" + wantInteractive);
            rebuilding = true;
            pendingInteractive = false;
            interactive = false;
            paused = false;
            DisposeWallpaper();
            ResetFeed();

            bool found = false;
            for (int i = 0; i < 24 && !found; i++)
            {
                found = desktop.Find();
                if (!found) await Task.Delay(250);
            }

            if (quitting) { rebuilding = false; return; }
            Log.Write("Desktop layer found=" + found + " newLayout=" + desktop.IsNewLayout);

            try
            {
                WallpaperForm form = new WallpaperForm(webDir, webDataDir, desktop, true);
                form.BackRequested += OnBackRequested;
                // Show off-screen once so WinForms and the WebView2 control are
                // fully realized. The window is moved to the desktop or to the
                // interactive foreground position after WebView2 starts loading.
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-32000, -32000);
                form.Show();
                wall = form;
                await form.InitAsync();
                Log.Write("WebView2 initialized");
                rebuilding = false;

                if (!found)
                {
                    ShowBalloon("未找到桌面图层，已改为互动窗口模式", 5000);
                    wantInteractive = true;
                }

                if (wantInteractive)
                {
                    pendingInteractive = true;
                    if (form.Ready) EnterInteractive();
                }
                else
                {
                    bool attached = form.EnterWallpaperNow(null);
                    if (!attached)
                    {
                        wantInteractive = true;
                        pendingInteractive = true;
                        ShowBalloon("无法放到桌面上，已切换到完整互动模式；可在托盘点“重新放回桌面”", 6500);
                        if (form.Ready) EnterInteractive();
                    }
                }
                UpdateTrayState();
                // If Explorer was restarted while the icons were hidden, put the
                // icon layer back into the user's chosen state.
                if (iconsHidden) await SetDesktopIconsVisible(false, true);
                if (!startupFromLogin && !wantInteractive && wall != null && !interactive)
                    ShowBalloon("小冻已在桌面：鼠标可直接互动；Ctrl+Alt+I 隐藏/显示桌面图标，Ctrl+Alt+D 键盘互动", 6000);
            }
            catch (Exception ex)
            {
                Log.Write("StartRebuild exception: " + ex);
                rebuilding = false;
                ShowBalloon("启动失败：" + ex.Message, 8000);
            }
        }

        private void DisposeWallpaper()
        {
            if (wall != null)
            {
                try { wall.BackRequested -= OnBackRequested; } catch { }
                try { wall.Dispose(); } catch { }
                wall = null;
            }
        }

        private void OnBackRequested(object sender, EventArgs e)
        {
            if (interactive) EnterWallpaper();
        }

        private void RequestToggle()
        {
            if (rebuilding || quitting) return;
            if (interactive) EnterWallpaper();
            else EnterInteractive();
        }

        /// <summary>
        /// Ctrl+Alt+I: hide or show only the Windows desktop icons. The room keeps
        /// running in the same layer, so hiding the icons never pauses, closes or
        /// changes the interaction mode of the wallpaper.
        /// </summary>
        private async void ToggleDesktopIcons()
        {
            if (quitting) return;
            bool visible = DesktopHost.AreDesktopIconsVisible();
            Log.Write("ToggleDesktopIcons currentVisible=" + visible);
            await SetDesktopIconsVisible(!visible, false);
        }

        private async Task SetDesktopIconsVisible(bool visible, bool silent)
        {
            IntPtr defView, listView;
            DesktopHost.FindIconWindows(out defView, out listView);
            if (defView == IntPtr.Zero)
            {
                if (!silent) ShowBalloon("找不到桌面图标层，无法切换图标显示", 3500);
                return;
            }
            bool current = DesktopHost.AreDesktopIconsVisible();
            if (current != visible)
            {
                // Use Explorer's own "Show desktop icons" command first so its
                // View menu and the actual state stay in sync.
                N.PostMessage(defView, 0x0111, new IntPtr(0x7402), IntPtr.Zero);
                await Task.Delay(130);
                current = DesktopHost.AreDesktopIconsVisible();

                if (current != visible)
                {
                    // Some Explorer builds ignore the command; toggle the icon
                    // view directly as a fallback.
                    if (visible)
                    {
                        if (!N.IsWindowVisible(defView)) N.ShowWindow(defView, N.SW_SHOW);
                        if (listView != IntPtr.Zero) N.ShowWindow(listView, N.SW_SHOW);
                    }
                    else if (listView != IntPtr.Zero)
                    {
                        N.ShowWindow(listView, N.SW_HIDE);
                    }
                    else
                    {
                        N.ShowWindow(defView, N.SW_HIDE);
                    }
                    await Task.Delay(80);
                    current = DesktopHost.AreDesktopIconsVisible();
                }
            }
            iconsHidden = !current;
            Log.Write("Desktop icons now visible=" + current + " target=" + visible + " iconsHidden=" + iconsHidden);
            if (!silent && current != visible)
                ShowBalloon("桌面图标切换未生效，请检查系统是否禁止控制桌面图标", 4000);
            UpdateTrayState();
        }

        private void EnterInteractive()
        {
            if (wall == null || !wall.Ready || rebuilding) return;
            ReleaseForwardedButtons();
            pendingInteractive = false;
            interactive = true;
            interactiveWasForeground = false;
            interactiveSince = Environment.TickCount;
            wall.EnterInteractive();
            UpdateTrayState();
        }

        private void EnterWallpaper()
        {
            pendingInteractive = false;
            if (wall == null) return;
            if (interactive)
            {
                interactive = false;
                wall.EnterWallpaperFromInteractive();
            }
            else
            {
                wall.EnterWallpaperNow(null);
            }
            ResetFeed();
            UpdateTrayState();
        }

        private void ReattachToDesktop()
        {
            StartRebuild(false);
        }

        private void UpdateTrayState()
        {
            try
            {
                string state = interactive ? "完整互动模式" : (paused ? "已暂停" : "互动壁纸");
                tray.Text = "一颗小冻 · " + state + "（Ctrl+Alt+D 切换 / Ctrl+Alt+I 图标）";
            }
            catch { }
        }

        private async void TogglePause()
        {
            if (wall == null || rebuilding) return;
            if (!paused)
            {
                if (interactive) EnterWallpaper();
                paused = true;
                ResetFeed();
                await wall.SetSuspendedAsync(true);
            }
            else
            {
                paused = false;
                ResetFeed();
                await wall.SetSuspendedAsync(false);
            }
            UpdateTrayState();
        }

        private void Watch()
        {
            if (quitting || rebuilding) return;

            if (pendingInteractive && wall != null && wall.Ready && !interactive)
                EnterInteractive();

            if (interactive && wall != null && Environment.TickCount - interactiveSince > 650)
            {
                IntPtr fg = N.GetForegroundWindow();
                bool ours = fg == wall.Handle || PopupForm.IsPopupWindow(fg);
                if (ours)
                {
                    interactiveWasForeground = true;
                }
                else if ((interactiveWasForeground && Environment.TickCount - interactiveSince > 650) ||
                         (!interactiveWasForeground && Environment.TickCount - interactiveSince > 8000))
                {
                    EnterWallpaper();
                }
            }

            // The icons live in SHELLDLL_DefView above our child window. Keep
            // checking that order (WinForms/Explorer can occasionally shuffle
            // children) so the desktop icons never end up underneath the room.
            if (!interactive && wall != null && wall.Ready)
            {
                placementTick++;
                if (placementTick % 8 == 0)
                    desktop.EnsurePlacement(wall.Handle);
            }
        }

        // ---------------- mouse bridge (wallpaper layer) ----------------

        private void ResetFeed()
        {
            lastX = int.MinValue;
            lastY = int.MinValue;
            lastButtons = 0;
            suppressedButtons = 0;
            lastOnDesktop = false;
        }

        private void ReleaseForwardedButtons()
        {
            if (wall == null) return;
            for (int bit = 0; bit < 2; bit++)
            {
                int mask = 1 << bit;
                if ((lastButtons & mask) != 0 && (suppressedButtons & mask) == 0)
                    SendMouse("up", lastX, lastY, bit == 0 ? 0 : 2, lastButtons & ~mask);
            }
            if (lastOnDesktop)
                SendMouse("leave", lastX, lastY, 0, 0);
            lastButtons = 0;
            suppressedButtons = 0;
            lastOnDesktop = false;
        }

        private void SendMouse(string kind, int x, int y, int button, int buttons)
        {
            if (wall == null) return;
            wall.PostJson("{\"type\":\"mouse\",\"kind\":\"" + kind + "\",\"x\":" + x +
                          ",\"y\":" + y + ",\"button\":" + button + ",\"buttons\":" + buttons + "}");
        }

        private void FeedMouse()
        {
            if (wall == null || interactive || paused || rebuilding || !wall.Ready)
                return;

            N.POINT p;
            if (!N.GetCursorPos(out p)) return;
            Rectangle scr = Screen.PrimaryScreen.Bounds;
            int x = p.X - scr.Left, y = p.Y - scr.Top;
            bool inside = x >= 0 && y >= 0 && x < scr.Width && y < scr.Height;
            bool onDesktop = inside && DesktopHost.IsDesktopWindow(N.WindowFromPoint(p), wall.Handle);

            int buttons = 0;
            if (onDesktop)
            {
                if ((N.GetAsyncKeyState(N.VK_LBUTTON) & 0x8000) != 0) buttons |= 1;
                if ((N.GetAsyncKeyState(N.VK_RBUTTON) & 0x8000) != 0) buttons |= 2;
            }

            if (onDesktop)
            {
                if (x != lastX || y != lastY || !lastOnDesktop)
                    SendMouse("move", x, y, 0, buttons);

                for (int bit = 0; bit < 2; bit++)
                {
                    int mask = 1 << bit;
                    bool now = (buttons & mask) != 0;
                    bool before = (lastButtons & mask) != 0;
                    if (now && !before)
                    {
                        if (DesktopHost.IsOverDesktopIcon(p))
                        {
                            suppressedButtons |= mask;
                        }
                        else
                        {
                            suppressedButtons &= ~mask;
                            SendMouse("down", x, y, bit == 0 ? 0 : 2, buttons);
                        }
                    }
                    else if (!now && before)
                    {
                        if ((suppressedButtons & mask) != 0)
                        {
                            suppressedButtons &= ~mask;
                        }
                        else
                        {
                            SendMouse("up", x, y, bit == 0 ? 0 : 2, buttons);
                        }
                    }
                }
            }
            else
            {
                // Release anything that was pressed on the wallpaper, then leave.
                if (lastOnDesktop)
                {
                    for (int bit = 0; bit < 2; bit++)
                    {
                        int mask = 1 << bit;
                        if ((lastButtons & mask) != 0 && (suppressedButtons & mask) == 0)
                            SendMouse("up", lastX, lastY, bit == 0 ? 0 : 2, 0);
                    }
                    SendMouse("leave", lastX, lastY, 0, 0);
                }
                suppressedButtons = 0;
            }

            lastX = x;
            lastY = y;
            lastButtons = buttons;
            lastOnDesktop = onDesktop;
        }

        // ---------------- lifecycle ----------------

        private void OnDisplayChanged(object sender, EventArgs e)
        {
            if (wall == null || quitting) return;
            try
            {
                if (wall.IsHandleCreated && !wall.IsDisposed && !interactive)
                    wall.BeginInvoke((Action)delegate { if (wall != null && !interactive) desktop.Fit(wall.Handle); });
            }
            catch { }
        }

        private void OnExplorerRestarted()
        {
            if (quitting) return;
            // The old WorkerW vanished with Explorer; rebuild the host window.
            bool wasInteractive = interactive;
            try { StartRebuild(wasInteractive); } catch { }
        }

        private void OnSecondInstance()
        {
            if (quitting) return;
            try
            {
                if (wall != null && wall.Ready && !interactive)
                {
                    pendingInteractive = true;
                    EnterInteractive();
                }
            }
            catch { }
        }

        private void ShowBalloon(string text, int ms)
        {
            try { tray.BalloonTipTitle = "一颗小冻"; tray.BalloonTipText = text; tray.ShowBalloonTip(ms); }
            catch { }
        }

        private static void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch { }
        }

        private void OpenUsage()
        {
            string[] names = { "使用说明.txt", "README.txt", "README.md" };
            for (int i = 0; i < names.Length; i++)
            {
                string p = Path.Combine(appDir, names[i]);
                if (File.Exists(p))
                {
                    try { System.Diagnostics.Process.Start("notepad.exe", "\"" + p + "\""); } catch { }
                    return;
                }
            }
        }

        private static bool IsStartup()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(RunName) != null;
            }
            catch { return false; }
        }

        private static void SetStartup(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k == null) return;
                    if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --wallpaper");
                    else k.DeleteValue(RunName, false);
                }
            }
            catch { }
        }

        private async void Quit()
        {
            if (quitting) return;
            quitting = true;
            // Never leave the desktop without icons after the wallpaper exits.
            if (iconsHidden)
            {
                try { await SetDesktopIconsVisible(true, true); } catch { }
            }
            pointerTimer.Stop();
            watchTimer.Stop();
            try { N.UnregisterHotKey(msgWindow.Handle, HotkeyIdInteract); } catch { }
            try { N.UnregisterHotKey(msgWindow.Handle, HotkeyIdIcons); } catch { }
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            DisposeWallpaper();
            try { tray.Visible = false; tray.Dispose(); } catch { }
            try { menu.Dispose(); } catch { }
            try { msgWindow.DestroyHandle(); } catch { }
            DesktopHost.RefreshStaticWallpaper();
            try { if (appIcon != null) appIcon.Dispose(); } catch { }
            ExitThread();
        }

        private sealed class MessageWindow : NativeWindow
        {
            private readonly TrayApp app;
            private readonly uint taskbarCreated;
            private readonly uint showMessage;

            public MessageWindow(TrayApp app)
            {
                this.app = app;
                taskbarCreated = N.RegisterWindowMessage("TaskbarCreated");
                showMessage = N.RegisterWindowMessage(ShowMessageName);
                CreateHandle(new CreateParams());
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == N.WM_HOTKEY)
                {
                    int id = m.WParam.ToInt32();
                    if (id == HotkeyIdInteract)
                    {
                        app.RequestToggle();
                        return;
                    }
                    if (id == HotkeyIdIcons)
                    {
                        app.ToggleDesktopIcons();
                        return;
                    }
                }
                if (taskbarCreated != 0 && (uint)m.Msg == taskbarCreated)
                {
                    app.OnExplorerRestarted();
                    return;
                }
                if (showMessage != 0 && (uint)m.Msg == showMessage)
                {
                    app.OnSecondInstance();
                    return;
                }
                base.WndProc(ref m);
            }
        }
    }
}
