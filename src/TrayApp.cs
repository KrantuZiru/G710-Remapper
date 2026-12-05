using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace G710Remap
{
    internal sealed class TrayApp : ApplicationContext
    {
        public const string ShowEventName = @"Local\G710Remap.Show";

        public Config Config { get; private set; }
        public ActionEngine Engine { get; private set; }
        public G710Device Device { get; private set; }
        public bool Exiting { get; private set; }

        private readonly MainForm form;
        private readonly NotifyIcon tray;
        private readonly ToolStripMenuItem[] bankItems = new ToolStripMenuItem[Config.BankCount];
        private readonly EventWaitHandle showEvent;
        private string lastStatus;
        private bool lastConnected;

        public TrayApp(bool startHidden, EventWaitHandle showEvent)
        {
            this.showEvent = showEvent;
            Config = Config.Load();
            Device = new G710Device();
            Engine = new ActionEngine(Config) { Device = Device };
            Engine.UpdateLeds();

            form = new MainForm(this);
            IntPtr forceHandle = form.Handle; // so BeginInvoke works before the window is ever shown
            GC.KeepAlive(forceHandle);

            tray = new NotifyIcon
            {
                Icon = AppIcon.Get(),
                Text = "G710+ Remapper",
                Visible = true,
                ContextMenuStrip = BuildMenu()
            };
            tray.DoubleClick += (s, e) => form.ShowSettings();
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) form.ShowSettings(); };

            Device.KeyStateChanged += Engine.OnState;
            Device.StatusChanged += (text, connected) => OnUi(() => OnStatus(text, connected));
            Engine.BankChanged += b => OnUi(() => OnBank(b));
            Engine.KeyEvent += s => OnUi(() => form.SetLast(s, false));
            Engine.Error += s => OnUi(() => { form.SetLast(s, true); Balloon(s, ToolTipIcon.Warning); });

            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            var listener = new Thread(ListenForShow) { IsBackground = true, Name = "Show listener" };
            listener.Start();

            Device.Start();
            if (!startHidden) form.ShowSettings();
        }

        private ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip();
            var open = new ToolStripMenuItem("Open settings", null, (s, e) => form.ShowSettings());
            open.Font = new System.Drawing.Font(open.Font, System.Drawing.FontStyle.Bold);
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());
            for (int b = 0; b < Config.BankCount; b++)
            {
                int bank = b;
                bankItems[b] = new ToolStripMenuItem("Bank " + (b + 1), null, (s, e) => Engine.SetBank(bank));
                menu.Items.Add(bankItems[b]);
            }
            bankItems[Engine.Bank].Checked = true;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Re-initialize keyboard", null, (s, e) => Device.Reinitialize()));
            menu.Items.Add(new ToolStripMenuItem("Open settings folder", null, (s, e) =>
            {
                try
                {
                    System.IO.Directory.CreateDirectory(Config.Folder);
                    Process.Start(new ProcessStartInfo(Config.Folder) { UseShellExecute = true });
                }
                catch (Exception ex) { Balloon(ex.Message, ToolTipIcon.Error); }
            }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, (s, e) => Exit()));
            return menu;
        }

        public void ApplyConfig(Config cfg)
        {
            cfg.Save();
            Config = cfg;
            Engine.SetConfig(cfg);
        }

        public void Balloon(string text) { Balloon(text, ToolTipIcon.Info); }

        public void Balloon(string text, ToolTipIcon icon)
        {
            try { tray.ShowBalloonTip(4000, "G710+ Remapper", text, icon); } catch { }
        }

        private void OnUi(Action a)
        {
            if (Exiting || form.IsDisposed || !form.IsHandleCreated) return;
            try { form.BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        private void OnStatus(string text, bool connected)
        {
            if (connected && IsLogitechSoftwareRunning())
                text += "  —  Logitech Gaming Software is running and may fight over the G-keys; close it.";
            form.SetStatus(text, connected);

            string tip = "G710+ Remapper — " + (connected ? "connected" : "keyboard not found");
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

            // Balloon only on real transitions, not every retry.
            if (lastStatus != null && connected != lastConnected)
                Balloon(connected ? "G710+ connected." : "G710+ disconnected.", connected ? ToolTipIcon.Info : ToolTipIcon.Warning);
            lastStatus = text;
            lastConnected = connected;
        }

        private static bool IsLogitechSoftwareRunning()
        {
            try { return Process.GetProcessesByName("LCore").Length > 0; }
            catch { return false; }
        }

        private void OnBank(int b)
        {
            for (int i = 0; i < bankItems.Length; i++) bankItems[i].Checked = i == b;
            form.SetBank(b);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            // The keyboard can reset its G-key mode across sleep; re-send the setup command.
            if (e.Mode == PowerModes.Resume) Device.ReinitializeAfter(2500);
        }

        private void ListenForShow()
        {
            while (true)
            {
                try { showEvent.WaitOne(); }
                catch (ObjectDisposedException) { return; }
                if (Exiting) return;
                OnUi(form.ShowSettings);
            }
        }

        public void Exit()
        {
            if (Exiting) return;
            Exiting = true;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            Engine.ReleaseAll();
            Device.Stop();
            tray.Visible = false;
            tray.Dispose();
            form.Close();
            form.Dispose();
            ExitThread();
        }
    }

    /// <summary>"Start with Windows" via the per-user Run key.</summary>
    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "G710Remap";

        private static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\" --tray"; }
        }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    return k != null && k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }

        public static void Set(bool enabled)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) k.SetValue(ValueName, Command);
                else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName);
            }
        }

        /// <summary>Keeps the Run entry pointing at this exe if the user moved it.</summary>
        public static void RefreshPath()
        {
            try { if (IsEnabled()) Set(true); } catch { }
        }
    }
}
