using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using N = HZMDongWallpaper.Native;

namespace HZMDongWallpaper
{
    /// <summary>
    /// The single WebView2 surface. In wallpaper mode it is parented into the
    /// desktop's WorkerW; in interactive mode it becomes a normal topmost
    /// full-screen window with real keyboard and pointer input.
    /// </summary>
    internal sealed class WallpaperForm : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WindowPosMessage
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const uint SWP_NOZORDER = 0x0004;
        private const string VirtualHost = "hzm.local";
        private const string WallpaperHint = "已回到互动壁纸 · 鼠标可直接互动；Ctrl+Alt+D 完整互动";
        private readonly WebView2 web = new WebView2();
        private readonly DesktopHost desktop;
        private readonly string webDir;
        private readonly string userDataDir;
        private readonly bool layeredOnNewLayout;
        private CoreWebView2Environment environment;
        private bool ready;
        private bool loaded;
        private bool interactive;
        private bool suspended;

        public WallpaperForm(string webDir, string userDataDir, DesktopHost desktop, bool layeredOnNewLayout)
        {
            this.webDir = webDir;
            this.userDataDir = userDataDir;
            this.desktop = desktop;
            this.layeredOnNewLayout = layeredOnNewLayout;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(195, 233, 234);
            Bounds = Screen.PrimaryScreen.Bounds;
            Text = "一颗小冻";
            ClientSize = Screen.PrimaryScreen.Bounds.Size;

            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = Color.FromArgb(195, 233, 234);
            Controls.Add(web);
        }

        public bool Ready { get { return ready && loaded; } }
        public bool IsInteractive { get { return interactive; } }
        public bool IsSuspended { get { return suspended; } }
        public CoreWebView2 Core { get { return ready ? web.CoreWebView2 : null; } }

        private static string BridgeText
        {
            get
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("BridgeScript.js"))
                {
                    if (s == null) throw new InvalidOperationException("脚本资源 BridgeScript.js 缺失");
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                        return r.ReadToEnd();
                }
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return !interactive; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            // While embedded in the raised desktop, never let WinForms or a
            // focus change place our window above the icon layer. Every
            // SetWindowPos request is redirected to "directly behind
            // SHELLDLL_DefView" before DefWindowProc applies it.
            if (m.Msg == WM_WINDOWPOSCHANGING && desktop != null &&
                desktop.IsRaisedAttached(Handle) && m.LParam != IntPtr.Zero &&
                N.IsWindow(desktop.InsertAfter))
            {
                WindowPosMessage wp = (WindowPosMessage)Marshal.PtrToStructure(m.LParam, typeof(WindowPosMessage));
                wp.hwndInsertAfter = desktop.InsertAfter;
                wp.flags &= ~SWP_NOZORDER;
                Marshal.StructureToPtr(wp, m.LParam, false);
            }
            base.WndProc(ref m);
        }

        public async Task InitAsync()
        {
            Log.Write("WallpaperForm.InitAsync start");
            Directory.CreateDirectory(userDataDir);
            string optionText =
                "--autoplay-policy=no-user-gesture-required " +
                "--disable-features=CalculateNativeWinOcclusion " +
                "--disable-background-timer-throttling " +
                "--disable-renderer-backgrounding " +
                "--disable-backgrounding-occluded-windows";
            CoreWebView2EnvironmentOptions options = new CoreWebView2EnvironmentOptions(optionText);
            environment = await CoreWebView2Environment.CreateAsync(null, userDataDir, options);
            Log.Write("Environment created");
            await web.EnsureCoreWebView2Async(environment);
            Log.Write("CoreWebView2 ready");

            CoreWebView2Settings s = web.CoreWebView2.Settings;
            s.AreDefaultContextMenusEnabled = false;
            s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false;
            s.IsPinchZoomEnabled = false;
            s.IsSwipeNavigationEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false;
            s.IsWebMessageEnabled = true;
            s.AreDevToolsEnabled = false;

            await web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(BridgeText);
            web.CoreWebView2.WebMessageReceived += OnWebMessage;
            web.CoreWebView2.NewWindowRequested += OnNewWindowRequested;
            web.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
            web.CoreWebView2.ProcessFailed += OnProcessFailed;
            web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                VirtualHost, webDir, CoreWebView2HostResourceAccessKind.Allow);

            ready = true;
            web.CoreWebView2.Navigate("https://" + VirtualHost + "/index.html");
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            Log.Write("NavigationCompleted success=" + e.IsSuccess + " error=" + e.WebErrorStatus);
            if (!e.IsSuccess)
            {
                loaded = false;
                return;
            }
            loaded = true;
            // Re-send the mode in case the page was (re)loaded while interactive.
            SendHostMode(interactive ? "interactive" : "wallpaper", null, 0);
        }

        private void OnProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            // Explorer/WebView2 can lose its renderer after sleep or a crash.
            // A reload restores the room from its localStorage save.
            loaded = false;
            try
            {
                System.Threading.Timer t = null;
                t = new System.Threading.Timer(delegate(object state)
                {
                    try { if (ready && !IsDisposed) BeginInvoke((Action)Reload); } catch { }
                    try { t.Dispose(); } catch { }
                }, null, 1200, System.Threading.Timeout.Infinite);
            }
            catch { }
        }

        private void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string json = e.WebMessageAsJson;
                if (json != null && json.IndexOf("\"host-action\"", StringComparison.Ordinal) >= 0 &&
                    json.IndexOf("\"wallpaper\"", StringComparison.Ordinal) >= 0)
                {
                    EventHandler h = BackRequested;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
            catch { }
        }

        private async void OnNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            CoreWebView2Deferral deferral = e.GetDeferral();
            PopupForm popup = null;
            try
            {
                popup = new PopupForm(environment);
                popup.Show();
                await popup.InitAsync();
                e.NewWindow = popup.Core;
            }
            catch (Exception ex)
            {
                e.Handled = true;
                try { if (popup != null) popup.Close(); } catch { }
                ShowToast("小窗开不出来：" + ex.Message, 4200);
            }
            finally
            {
                try { deferral.Complete(); } catch { }
            }
        }

        public event EventHandler BackRequested;

        public void PostJson(string json)
        {
            if (!ready || !loaded || suspended) return;
            try { web.CoreWebView2.PostWebMessageAsJson(json); } catch { }
        }

        private static string JsonEscape(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '\\') b.Append("\\\\");
                else if (c == '"') b.Append("\\\"");
                else if (c == '\n') b.Append("\\n");
                else if (c == '\r') b.Append("\\r");
                else if (c == '\t') b.Append("\\t");
                else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.ToString();
        }

        private void SendHostMode(string mode, string toast, int ms)
        {
            if (!ready || !loaded) return;
            StringBuilder b = new StringBuilder();
            b.Append("{\"type\":\"host-mode\",\"mode\":\"").Append(mode).Append("\"");
            if (!string.IsNullOrEmpty(toast))
                b.Append(",\"toast\":\"").Append(JsonEscape(toast)).Append("\",\"ms\":").Append(ms);
            b.Append("}");
            PostJson(b.ToString());
        }

        public void ShowToast(string text, int ms)
        {
            if (!ready || !loaded) return;
            PostJson("{\"type\":\"host-toast\",\"text\":\"" + JsonEscape(text) + "\",\"ms\":" + ms + "}");
        }

        /// <summary>Called after the window has been created and attached to the desktop.</summary>
        public bool EnterWallpaperNow(string toast)
        {
            Log.Write("EnterWallpaperNow");
            interactive = false;
            suspended = false;
            try
            {
                if (ready && web.CoreWebView2 != null) { }
            }
            catch { }
            if (toast == null) toast = WallpaperHint;
            // Send this before re-parenting so the pill disappears immediately.
            SendHostMode("wallpaper", toast, 3200);
            // Never hand a visible top-level window to Explorer's desktop tree.
            N.ShowWindow(Handle, N.SW_HIDE);
            bool ok = desktop.Attach(Handle, layeredOnNewLayout);
            if (!ok)
            {
                Log.Write("EnterWallpaperNow could not attach to the desktop layer");
                // Make sure the window is not left hidden if Explorer refused it.
                N.ShowWindow(Handle, N.SW_SHOW);
            }
            return ok;
        }

        public void EnterWallpaperFromInteractive()
        {
            Log.Write("EnterWallpaperFromInteractive");
            if (!ready) return;
            interactive = false;
            suspended = false;
            SendHostMode("wallpaper", WallpaperHint, 3200);
            // SetParent is unreliable on a visible/topmost window.
            N.ShowWindow(Handle, N.SW_HIDE);
            bool ok = desktop.Attach(Handle, layeredOnNewLayout);
            if (!ok)
            {
                Log.Write("EnterWallpaperFromInteractive could not attach to the desktop layer");
                N.ShowWindow(Handle, N.SW_SHOW);
            }
        }

        public void EnterInteractive()
        {
            Log.Write("EnterInteractive");
            if (!ready) return;
            bool wasSuspended = suspended;
            interactive = true;
            suspended = false;
            if (wasSuspended)
            {
                try { web.CoreWebView2.Resume(); } catch { }
                web.Visible = true;
            }
            // Detach while hidden so Explorer's child layer is left cleanly.
            desktop.Detach(Handle);
            Show();
            Rectangle b = Screen.PrimaryScreen.Bounds;
            N.SetWindowPos(Handle, N.HWND_TOPMOST, b.Left, b.Top, b.Width, b.Height,
                N.SWP_SHOWWINDOW | N.SWP_FRAMECHANGED);
            ForceForeground();
            SendHostMode("interactive", null, 0);
            Log.Write("EnterInteractive sent mode");
        }

        public bool ForceForeground()
        {
            try
            {
                IntPtr fg = N.GetForegroundWindow();
                uint pid;
                uint fgThread = N.GetWindowThreadProcessId(fg, out pid);
                uint cur = N.GetCurrentThreadId();
                bool attached = false;
                if (fgThread != 0 && fgThread != cur)
                    attached = N.AttachThreadInput(cur, fgThread, true);
                N.BringWindowToTop(Handle);
                bool fgOk = N.SetForegroundWindow(Handle);
                if (attached) N.AttachThreadInput(cur, fgThread, false);
                if (!fgOk)
                {
                    // Windows only lets the foreground process call
                    // SetForegroundWindow. A synthetic Alt unlock is the
                    // standard fallback for tray/hotkey-launched windows.
                    N.keybd_event(N.VK_MENU, 0, 0, UIntPtr.Zero);
                    N.keybd_event(N.VK_MENU, 0, N.KEYEVENTF_KEYUP, UIntPtr.Zero);
                    fgOk = N.SetForegroundWindow(Handle);
                }
                Activate();
                web.Focus();
                bool ours = N.GetForegroundWindow() == Handle;
                Log.Write("ForceForeground set=" + fgOk + " ours=" + ours + " foreground=0x" + N.GetForegroundWindow().ToInt64().ToString("X"));
                return ours || fgOk;
            }
            catch { return false; }
        }

        public void Reload()
        {
            if (!ready) return;
            try
            {
                loaded = false;
                if (suspended) { web.CoreWebView2.Resume(); suspended = false; web.Visible = true; }
                web.CoreWebView2.Reload();
            }
            catch { }
        }

        public async Task SetSuspendedAsync(bool value)
        {
            if (!ready || suspended == value) return;
            if (value)
            {
                if (interactive) return;
                Log.Write("Suspend WebView");
                suspended = true;
                try { await web.CoreWebView2.TrySuspendAsync(); } catch { }
                web.Visible = false;
            }
            else
            {
                Log.Write("Resume WebView");
                suspended = false;
                try { web.CoreWebView2.Resume(); } catch { }
                web.Visible = true;
                SendHostMode(interactive ? "interactive" : "wallpaper", null, 0);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { if (ready) web.CoreWebView2.NewWindowRequested -= OnNewWindowRequested; } catch { }
                try { if (ready) web.CoreWebView2.ProcessFailed -= OnProcessFailed; } catch { }
                try { PopupForm.CloseAll(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
