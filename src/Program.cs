using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("G710+ Remapper")]
[assembly: AssemblyDescription("Remaps the G1-G6 and M1/M2/M3/MR keys of the Logitech G710+ without Logitech software")]
[assembly: AssemblyProduct("G710+ Remapper")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace G710Remap
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, @"Local\G710Remap.Instance", out created))
            {
                if (!created)
                {
                    // Already running: ask that copy to show its window, then quit.
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(TrayApp.ShowEventName)) ev.Set();
                    }
                    catch { }
                    return;
                }

                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => ShowCrash(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowCrash(e.ExceptionObject as Exception);

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, TrayApp.ShowEventName))
                {
                    bool hidden = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
                    Startup.RefreshPath();
                    Application.Run(new TrayApp(hidden, showEvent));
                }
                GC.KeepAlive(mutex);
            }
        }

        private static void ShowCrash(Exception ex)
        {
            try
            {
                MessageBox.Show("G710+ Remapper hit an unexpected error:\n\n" + (ex != null ? ex.ToString() : "unknown"),
                    "G710+ Remapper", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
