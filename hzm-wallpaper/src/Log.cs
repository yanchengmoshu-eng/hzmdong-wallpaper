using System;
using System.IO;

namespace HZMDongWallpaper
{
    internal static class Log
    {
        private static readonly object Gate = new object();

        public static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HZMDongWallpaper");
                return Path.Combine(dir, "startup.log");
            }
        }

        public static void Write(string message)
        {
            string[] candidates = new string[]
            {
                FilePath,
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup.log")
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    lock (Gate)
                    {
                        string path = candidates[i];
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        try
                        {
                            FileInfo fi = new FileInfo(path);
                            if (fi.Exists && fi.Length > 256 * 1024) fi.Delete();
                        }
                        catch { }
                        File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + "\r\n");
                    }
                    return;
                }
                catch { }
            }
        }
    }
}
