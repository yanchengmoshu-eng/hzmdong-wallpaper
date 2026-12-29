using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using N = HZMDongWallpaper.Native;

namespace HZMDongWallpaper
{
    /// <summary>
    /// Hosts the small window that the page opens when 小冻 is taken out of the
    /// room ("弹出小窗"/Document Picture-in-Picture fallback). It shares the
    /// same WebView2 profile, so the page and its popup still see each other.
    /// </summary>
    internal sealed class PopupForm : Form
    {
        private static readonly List<PopupForm> Open = new List<PopupForm>();
        private readonly WebView2 web = new WebView2();
        private readonly CoreWebView2Environment environment;
        private bool initialized;

        public PopupForm(CoreWebView2Environment environment)
        {
            this.environment = environment;
            Text = "一颗小冻";
            BackColor = Color.FromArgb(255, 248, 215);
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            AutoScaleMode = AutoScaleMode.None;

            // The page asks for a 252x218 CSS-pixel companion window. WinForms
            // sizes are physical pixels here, so grow it by the monitor DPI.
            float scale = 1f;
            try
            {
                uint dpi = N.GetDpiForWindow(Handle);
                if (dpi >= 96 && dpi <= 480) scale = dpi / 96f;
            }
            catch { }
            ClientSize = new Size((int)Math.Round(252 * scale), (int)Math.Round(218 * scale));
            MinimumSize = new Size((int)Math.Round(210 * scale), (int)Math.Round(190 * scale));

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Point p = Cursor.Position;
            int w = Width, h = Height;
            p.X = Math.Max(wa.Left, Math.Min(p.X - w / 2, wa.Right - w));
            p.Y = Math.Max(wa.Top, Math.Min(p.Y - 18, wa.Bottom - h));
            Location = p;

            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = Color.FromArgb(195, 233, 241);
            Controls.Add(web);
            Open.Add(this);
        }

        public CoreWebView2 Core
        {
            get { return initialized ? web.CoreWebView2 : null; }
        }

        public async Task InitAsync()
        {
            await web.EnsureCoreWebView2Async(environment);
            CoreWebView2Settings s = web.CoreWebView2.Settings;
            s.AreDefaultContextMenusEnabled = false;
            s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false;
            s.IsPinchZoomEnabled = true;
            s.IsSwipeNavigationEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false;
            s.AreDevToolsEnabled = false;
            web.CoreWebView2.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e)
            {
                e.Handled = true;
            };
            // The page's "回家" button calls window.close(); WebView2 raises
            // this event and the host is responsible for closing the window.
            web.CoreWebView2.WindowCloseRequested += delegate
            {
                try { Close(); } catch { }
            };
            initialized = true;
        }

        public static bool IsPopupWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            IntPtr root = N.GetAncestor(hwnd, N.GA_ROOT);
            for (int i = 0; i < Open.Count; i++)
            {
                PopupForm p = Open[i];
                try
                {
                    if (p.IsHandleCreated && (p.Handle == hwnd || p.Handle == root)) return true;
                }
                catch { }
            }
            return false;
        }

        public static void CloseAll()
        {
            PopupForm[] copy = Open.ToArray();
            for (int i = 0; i < copy.Length; i++)
            {
                try { copy[i].Close(); } catch { }
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Open.Remove(this);
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            Open.Remove(this);
            base.Dispose(disposing);
        }
    }
}
