using System;
using System.Threading;
using System.Windows.Forms;
using N = HZMDongWallpaper.Native;

namespace HZMDongWallpaper
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Log.Write("Main enter, args=" + (args == null ? "" : string.Join(" ", args)));
            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\HZMDongWallpaper.SingleInstance", out created))
            {
                if (!created)
                {
                    // A copy is already running: ask it to surface the interactive room.
                    N.AllowSetForegroundWindow(N.ASFW_ANY);
                    uint msg = N.RegisterWindowMessage("HZMDongWallpaper.ShowInteractive");
                    if (msg != 0) N.SendNotifyMessage(N.HWND_BROADCAST, msg, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    try
                    {
                        MessageBox.Show("一颗小冻桌面壁纸遇到问题：\n\n" + e.Exception.Message,
                            "一颗小冻", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    catch { }
                };

                bool startInWallpaper = false;
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (string.Equals(args[i], "--wallpaper", StringComparison.OrdinalIgnoreCase))
                            startInWallpaper = true;
                    }
                }

                try
                {
                    Application.Run(new TrayApp(startInWallpaper));
                }
                catch (Exception ex)
                {
                    Log.Write("Fatal: " + ex);
                    try
                    {
                        MessageBox.Show("一颗小冻桌面壁纸启动失败：\n\n" + ex.Message,
                            "一颗小冻", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch { }
                }
                GC.KeepAlive(mutex);
            }
        }
    }
}
