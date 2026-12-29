using System;
using System.Drawing;
using System.Windows.Forms;
using N = HZMDongWallpaper.Native;

namespace HZMDongWallpaper
{
    /// <summary>
    /// Places the WebView behind the desktop icons.
    ///
    /// Windows 10 / early Windows 11 use a top-level WorkerW right behind the
    /// window that hosts SHELLDLL_DefView. Windows 11 24H2+ (and 26H2 builds)
    /// use the "raised desktop": Progman has WS_EX_NOREDIRECTIONBITMAP, the
    /// icon layer is a child of Progman, and a wallpaper layer belongs inside
    /// Progman. On the raised desktop our window must be a WS_CHILD +
    /// WS_EX_LAYERED child of Progman, directly behind SHELLDLL_DefView.
    /// </summary>
    internal sealed class DesktopHost
    {
        private const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const int WS_SYSMENU = 0x00080000;
        private const int WS_MINIMIZEBOX = 0x00020000;
        private const int WS_MAXIMIZEBOX = 0x00010000;

        public IntPtr Parent { get; private set; }
        public IntPtr InsertAfter { get; private set; }
        public IntPtr SystemWorkerW { get; private set; }
        public bool IsNewLayout { get; private set; }

        private IntPtr styledHandle;
        private int topStyle;
        private int topExStyle;

        /// <summary>True while the window is embedded on a raised desktop.</summary>
        public bool IsRaisedAttached(IntPtr window)
        {
            return IsNewLayout && styledHandle == window && Parent != IntPtr.Zero &&
                   InsertAfter != IntPtr.Zero;
        }

        public bool Find()
        {
            Parent = IntPtr.Zero;
            InsertAfter = IntPtr.Zero;
            SystemWorkerW = IntPtr.Zero;
            IsNewLayout = false;
            styledHandle = IntPtr.Zero;

            IntPtr progman = N.FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;

            // On a raised desktop we must not ask Explorer to split the
            // desktop again; doing so can undo the very layer we want.
            if (TryUseRaised(progman)) return true;

            // Classic desktop: one 0x052C message creates the WorkerW layer.
            SpawnWorker(progman, 0xD, 0x1);
            if (TryUseRaised(progman)) return true;
            if (TryUseClassic()) return true;

            // Older Explorer builds used the 0,0 variant.
            SpawnWorker(progman, 0, 0);
            if (TryUseRaised(progman)) return true;
            if (TryUseClassic()) return true;

            // Last resort on newer builds: Progman owns SHELLDLL_DefView but
            // no full desktop WorkerW appeared yet. A layered child placed
            // directly under the icon layer still works on those builds.
            IntPtr defView = N.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                long area;
                IntPtr worker = LargestWorkerChild(progman, out area);
                IsNewLayout = true;
                Parent = progman;
                InsertAfter = defView;
                SystemWorkerW = worker;
                return true;
            }
            return false;
        }

        private static void SpawnWorker(IntPtr progman, int wParam, int lParam)
        {
            IntPtr result;
            N.SendMessageTimeout(progman, 0x052C, new IntPtr(wParam), new IntPtr(lParam),
                N.SMTO_NORMAL, 1000, out result);
        }

        private IntPtr LargestWorkerChild(IntPtr progman, out long area)
        {
            area = 0;
            IntPtr best = IntPtr.Zero;
            IntPtr child = IntPtr.Zero;
            while (true)
            {
                child = N.FindWindowEx(progman, child, "WorkerW", null);
                if (child == IntPtr.Zero) break;
                N.RECT r;
                if (!N.GetWindowRect(child, out r)) continue;
                long a = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                if (a > area) { area = a; best = child; }
            }
            return best;
        }

        private bool TryUseRaised(IntPtr progman)
        {
            IntPtr defView = N.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView == IntPtr.Zero) return false;

            int progEx = N.GetWindowLong(progman, N.GWL_EXSTYLE);
            bool noRedirectionBitmap = (progEx & WS_EX_NOREDIRECTIONBITMAP) != 0;
            long workerArea;
            IntPtr worker = LargestWorkerChild(progman, out workerArea);
            N.RECT pr;
            long progArea = 0;
            if (N.GetWindowRect(progman, out pr))
                progArea = (long)(pr.Right - pr.Left) * (pr.Bottom - pr.Top);
            bool hasFullWorker = worker != IntPtr.Zero && progArea > 0 && workerArea * 2 >= progArea;

            // Raised desktop: Progman has no redirection surface, or both the
            // icon layer and a full wallpaper WorkerW are Progman children.
            if (!noRedirectionBitmap && !hasFullWorker) return false;

            IsNewLayout = true;
            Parent = progman;
            InsertAfter = defView;
            SystemWorkerW = worker;
            return true;
        }

        private bool TryUseClassic()
        {
            IntPtr worker = IntPtr.Zero;
            N.EnumWindows(delegate(IntPtr top, IntPtr lParam)
            {
                IntPtr defView = N.FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView != IntPtr.Zero)
                    worker = N.FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
                return true;
            }, IntPtr.Zero);
            if (worker == IntPtr.Zero) return false;

            IsNewLayout = false;
            Parent = worker;
            InsertAfter = IntPtr.Zero;
            SystemWorkerW = worker;
            return true;
        }

        /// <summary>
        /// Parents the window into the desktop and sizes it to the primary
        /// display. The caller must hide the window first.
        /// </summary>
        public bool Attach(IntPtr window, bool layeredOnRaised)
        {
            if (Parent == IntPtr.Zero) return false;
            if (styledHandle == window && N.GetParent(window) == Parent)
            {
                Fit(window);
                return true;
            }

            // Remember the normal top-level style so interactive mode can be
            // restored exactly when the window leaves the desktop layer.
            topStyle = N.GetWindowLong(window, N.GWL_STYLE);
            topExStyle = N.GetWindowLong(window, N.GWL_EXSTYLE);

            int style = topStyle & ~(N.WS_POPUP | WS_CAPTION | WS_THICKFRAME |
                                     WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | N.WS_VISIBLE);
            style |= N.WS_CHILD;
            N.SetWindowLong(window, N.GWL_STYLE, style);

            int ex = (topExStyle | N.WS_EX_TOOLWINDOW | N.WS_EX_NOACTIVATE) &
                     ~(N.WS_EX_APPWINDOW | N.WS_EX_TOPMOST);
            if (IsNewLayout && layeredOnRaised)
            {
                ex |= N.WS_EX_LAYERED;
                N.SetWindowLong(window, N.GWL_EXSTYLE, ex);
                N.SetLayeredWindowAttributes(window, 0, 255, N.LWA_ALPHA);
            }
            else
            {
                ex &= ~N.WS_EX_LAYERED;
                N.SetWindowLong(window, N.GWL_EXSTYLE, ex);
            }
            // Apply style changes before handing the window to Explorer.
            N.SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOZORDER | N.SWP_NOACTIVATE | N.SWP_FRAMECHANGED);

            IntPtr prior = N.SetParent(window, Parent);
            int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
            IntPtr actualParent = N.GetParent(window);
            bool parented = actualParent == Parent;
            Log.Write("Attach SetParent ret=0x" + prior.ToInt64().ToString("X") + " err=" + err +
                      " parent=0x" + actualParent.ToInt64().ToString("X") +
                      " target=0x" + Parent.ToInt64().ToString("X") + " raised=" + IsNewLayout +
                      " childStyle=" + ((N.GetWindowLong(window, N.GWL_STYLE) & N.WS_CHILD) != 0) +
                      " layered=" + ((N.GetWindowLong(window, N.GWL_EXSTYLE) & N.WS_EX_LAYERED) != 0));

            if (!parented)
            {
                // Roll back so the window is still usable in interactive mode.
                N.SetWindowLong(window, N.GWL_STYLE, topStyle & ~N.WS_VISIBLE);
                N.SetWindowLong(window, N.GWL_EXSTYLE, topExStyle);
                N.SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                    N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOZORDER | N.SWP_NOACTIVATE | N.SWP_FRAMECHANGED);
                styledHandle = IntPtr.Zero;
                return false;
            }

            styledHandle = window;

            // Explorer can put its wallpaper WorkerW above our child after a
            // wallpaper change. Push that system layer to the bottom, then
            // insert ourselves directly behind the icon layer.
            if (IsNewLayout && SystemWorkerW != IntPtr.Zero && N.IsWindow(SystemWorkerW))
            {
                N.SetWindowPos(SystemWorkerW, N.HWND_BOTTOM, 0, 0, 0, 0,
                    N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
            }
            Fit(window);
            bool visible = N.IsWindowVisible(window);
            Log.Write("Attach placed visible=" + visible + " parent=0x" + N.GetParent(window).ToInt64().ToString("X") +
                      " insertion=0x" + InsertAfter.ToInt64().ToString("X"));
            bool placed = visible && EnsurePlacement(window);
            return placed;
        }

        /// <summary>
        /// Cheap periodic sanity check: on the raised desktop the window must
        /// remain a direct child of Progman, below SHELLDLL_DefView (so the
        /// desktop icons stay above it) and above Explorer's wallpaper WorkerW.
        /// Repairs z-order if Explorer or WinForms shuffled the children.
        /// </summary>
        public bool EnsurePlacement(IntPtr window)
        {
            if (Parent == IntPtr.Zero || styledHandle != window) return false;
            if (!N.IsWindow(window) || N.GetParent(window) != Parent) return false;

            bool ok = true;
            if (IsNewLayout)
            {
                ok = RaisedOrderIsCorrect(window);
                for (int attempt = 0; !ok && attempt < 3; attempt++)
                {
                    // Explorer's wallpaper WorkerW must stay underneath us,
                    // and we must stay directly below the icon layer.
                    if (SystemWorkerW != IntPtr.Zero && N.IsWindow(SystemWorkerW))
                    {
                        N.SetWindowPos(SystemWorkerW, N.HWND_BOTTOM, 0, 0, 0, 0,
                            N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
                    }
                    if (InsertAfter != IntPtr.Zero && N.IsWindow(InsertAfter))
                    {
                        N.SetWindowPos(window, InsertAfter, 0, 0, 0, 0,
                            N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
                    }
                    else
                    {
                        N.SetWindowPos(window, N.HWND_BOTTOM, 0, 0, 0, 0,
                            N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOACTIVATE);
                    }
                    ok = RaisedOrderIsCorrect(window);
                }
                if (!ok)
                    Log.Write("EnsurePlacement: could not restore icon-above z-order");
            }

            if (!N.IsWindowVisible(window))
            {
                Fit(window);
                ok = N.IsWindowVisible(window);
            }
            return ok;
        }

        /// <summary>Direct children are walked from top to bottom.</summary>
        private bool RaisedOrderIsCorrect(IntPtr window)
        {
            int index = 0, iconIndex = -1, ourIndex = -1, workerIndex = -1;
            IntPtr child = N.GetWindow(Parent, N.GW_CHILD);
            while (child != IntPtr.Zero)
            {
                if (child == InsertAfter) iconIndex = index;
                if (child == window) ourIndex = index;
                if (SystemWorkerW != IntPtr.Zero && child == SystemWorkerW) workerIndex = index;
                child = N.GetWindow(child, N.GW_HWNDNEXT);
                index++;
                if (index > 512) break;
            }
            if (ourIndex < 0) return false;
            // Smaller index = higher in z-order. Icons, then us, then WorkerW.
            if (InsertAfter != IntPtr.Zero && (iconIndex < 0 || ourIndex < iconIndex)) return false;
            if (SystemWorkerW != IntPtr.Zero && workerIndex >= 0 && ourIndex > workerIndex) return false;
            return true;
        }

        /// <summary>Detaches the window so it can be shown as a normal foreground window.</summary>
        public void Detach(IntPtr window)
        {
            // Stop redirecting z-order before removing the window from Progman.
            bool wasStyled = styledHandle == window;
            styledHandle = IntPtr.Zero;
            N.ShowWindow(window, N.SW_HIDE);
            N.SetParent(window, IntPtr.Zero);
            int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
            if (wasStyled)
            {
                int style = topStyle & ~N.WS_CHILD & ~N.WS_VISIBLE;
                int ex = (topExStyle & ~(N.WS_EX_LAYERED | N.WS_EX_NOACTIVATE | N.WS_EX_TOPMOST)) |
                         N.WS_EX_TOOLWINDOW;
                N.SetWindowLong(window, N.GWL_STYLE, style);
                N.SetWindowLong(window, N.GWL_EXSTYLE, ex);
                N.SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                    N.SWP_NOMOVE | N.SWP_NOSIZE | N.SWP_NOZORDER | N.SWP_NOACTIVATE | N.SWP_FRAMECHANGED);
            }
            Log.Write("Detach SetParent err=" + err + " parent=0x" + N.GetParent(window).ToInt64().ToString("X"));
        }

        /// <summary>Re-sizes the window to cover the primary display and restores its z-order.</summary>
        public void Fit(IntPtr window)
        {
            if (Parent == IntPtr.Zero) return;
            Rectangle b = Screen.PrimaryScreen.Bounds;
            N.RECT r = new N.RECT { Left = b.Left, Top = b.Top, Right = b.Right, Bottom = b.Bottom };
            N.MapWindowPoints(IntPtr.Zero, Parent, ref r, 2);
            uint flags = N.SWP_NOACTIVATE | N.SWP_SHOWWINDOW;
            if (IsNewLayout && InsertAfter != IntPtr.Zero)
            {
                // Immediately behind SHELLDLL_DefView, above the wallpaper.
                N.SetWindowPos(window, InsertAfter, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, flags);
            }
            else
            {
                // Top of the classic WorkerW child stack.
                N.SetWindowPos(window, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, flags);
            }
        }

        public static void RefreshStaticWallpaper()
        {
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder(1024);
                if (N.SystemParametersInfo(N.SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0))
                    N.SystemParametersInfo(N.SPI_SETDESKWALLPAPER, 0, sb, N.SPIF_UPDATEINIFILE);
            }
            catch { }
        }

        public static bool IsDesktopWindow(IntPtr hwnd, IntPtr ours)
        {
            if (hwnd == IntPtr.Zero) return false;
            IntPtr root = N.GetAncestor(hwnd, N.GA_ROOT);
            if (ours != IntPtr.Zero && (root == ours || hwnd == ours)) return true;
            string cls = N.ClassOf(root);
            return cls == "Progman" || cls == "WorkerW";
        }

        /// <summary>
        /// Finds the shell's icon host. SHELLDLL_DefView lives under Progman on
        /// current Windows 11 builds and under a top-level WorkerW on older ones.
        /// </summary>
        public static void FindIconWindows(out IntPtr defView, out IntPtr listView)
        {
            IntPtr foundDefView = IntPtr.Zero;
            IntPtr foundListView = IntPtr.Zero;
            try
            {
                IntPtr progman = N.FindWindow("Progman", null);
                if (progman != IntPtr.Zero)
                    foundDefView = N.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (foundDefView == IntPtr.Zero)
                {
                    N.EnumWindows(delegate(IntPtr top, IntPtr lParam)
                    {
                        IntPtr d = N.FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
                        if (d != IntPtr.Zero) { foundDefView = d; return false; }
                        return true;
                    }, IntPtr.Zero);
                }
                if (foundDefView != IntPtr.Zero)
                    foundListView = N.FindWindowEx(foundDefView, IntPtr.Zero, "SysListView32", null);
            }
            catch { }
            defView = foundDefView;
            listView = foundListView;
        }

        /// <summary>
        /// True while the desktop icon host and its icon list are both visible.
        /// Explorer's "Show desktop icons" command and our direct fallback can
        /// hide either window, so both count as the icon layer's state.
        /// </summary>
        public static bool AreDesktopIconsVisible()
        {
            IntPtr defView, listView;
            FindIconWindows(out defView, out listView);
            if (defView == IntPtr.Zero) return false;
            if (!N.IsWindowVisible(defView)) return false;
            if (listView != IntPtr.Zero && !N.IsWindowVisible(listView)) return false;
            return true;
        }

        /// <summary>True when the desktop icon layer is under the cursor at this screen point.</summary>
        public static bool IsOverDesktopIcon(N.POINT pt)
        {
            object accObj = null, child = null;
            try
            {
                if (N.AccessibleObjectFromPoint(pt, out accObj, out child) != 0 || accObj == null) return false;
                Accessibility.IAccessible acc = accObj as Accessibility.IAccessible;
                if (acc == null) return false;
                object role = acc.get_accRole(child);
                // ROLE_SYSTEM_LISTITEM = 0x22
                if (role is int && (int)role == 0x22) return true;
                return false;
            }
            catch { return false; }
            finally
            {
                if (accObj != null) { try { System.Runtime.InteropServices.Marshal.ReleaseComObject(accObj); } catch { } }
                if (child != null) { try { System.Runtime.InteropServices.Marshal.ReleaseComObject(child); } catch { } }
            }
        }
    }
}
