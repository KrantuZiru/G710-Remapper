using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace G710Remap
{
    internal sealed class MainForm : Form
    {
        private static readonly ActionType[] TypeOrder =
        {
            ActionType.None, ActionType.Keys, ActionType.Macro, ActionType.Text, ActionType.Run,
            ActionType.Bank1, ActionType.Bank2, ActionType.Bank3
        };

        private static readonly string[] TypeNames =
        {
            "Do nothing",
            "Key / combo (held while pressed)",
            "Macro sequence",
            "Type text",
            "Run program / open file or URL",
            "Switch to bank 1",
            "Switch to bank 2",
            "Switch to bank 3"
        };

        private readonly TrayApp app;
        private Config work;
        private readonly List<KeyRow> rows = new List<KeyRow>();
        private readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000 };
        private Label lblStatus, lblLast, lblBank, lblDirty, help;
        private ThemedButton btnSave, btnRevert, btnReinit;
        private ThemedCheckBox chkStartup, chkFont, chkOld;
        private ThemedTabControl tabs;
        private TitleStrip strip;
        private TableLayoutPanel header;
        private readonly List<Label> notes = new List<Label>();
        private bool connectedNow, lastIsError, anyKeyYet;
        private bool loading;
        private bool dirty;
        private bool shownTrayHint;

        public MainForm(TrayApp app)
        {
            this.app = app;
            work = app.Config.Clone();
            Theme.Old = work.OldLook;

            SuspendLayout();
            Font = UiFont.Make(work.SegoeFont, work.SegoeFont ? 9F : 8.25F, FontStyle.Regular);
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Text = "G710+ Remapper";
            Icon = AppIcon.Get();
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(820, 525);
            MinimumSize = new Size(700, 480);

            BuildUi();
            ResumeLayout(true);

            ApplyLook();
            chkStartup.Checked = Startup.IsEnabled();
            SetBank(app.Engine.Bank);
        }

        // ------------------------------------------------------------ UI construction

        private void BuildUi()
        {
            strip = new TitleStrip { Dock = DockStyle.Top, Height = 40, Padding = new Padding(0, 6, 12, 7), Text = "G710+ Remapper", Note = "Bank 1" };

            // --- Header: status + last key
            header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                Padding = new Padding(12, 8, 12, 6)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            lblStatus = new Label { AutoSize = true, Font = new Font(Font, FontStyle.Bold), Text = "Starting…", Margin = new Padding(0, 4, 0, 2) };
            lblBank = new Label { AutoSize = true, Text = "Active bank: 1", Margin = new Padding(0, 2, 0, 2) };
            lblLast = new Label { AutoSize = true, Text = "Press a G or M key to test it here.", Margin = new Padding(0, 2, 0, 2) };

            var left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = Padding.Empty };
            left.Controls.Add(lblStatus);
            left.Controls.Add(lblBank);
            left.Controls.Add(lblLast);

            btnReinit = new ThemedButton { Text = "Re-initialize keyboard", AutoSize = true, Margin = new Padding(6, 2, 0, 2) };
            btnReinit.Click += (s, e) => app.Device.Reinitialize();
            tips.SetToolTip(btnReinit, "Re-sends the setup command. Use it if the G-keys start typing 1–6 again (e.g. after sleep).");

            chkStartup = new ThemedCheckBox { Text = "Start with Windows", AutoSize = true, Margin = new Padding(0, 2, 14, 2) };
            chkStartup.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                try { Startup.Set(chkStartup.Checked); }
                catch (Exception ex) { MessageBox.Show(this, "Couldn't change the startup setting:\n" + ex.Message, Text); }
            };

            chkFont = new ThemedCheckBox { Text = "Newer font (Segoe UI)", AutoSize = true, Checked = work.SegoeFont, Margin = new Padding(0, 2, 14, 2) };
            chkFont.CheckedChanged += (s, e) => SetFont(chkFont.Checked);

            chkOld = new ThemedCheckBox { Text = "Old look", AutoSize = true, Checked = work.OldLook, Margin = new Padding(0, 2, 14, 2) };
            chkOld.CheckedChanged += (s, e) => SetLook(chkOld.Checked);

            var toggles = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
            toggles.Controls.Add(chkStartup);
            toggles.Controls.Add(chkFont);
            toggles.Controls.Add(chkOld);

            header.Controls.Add(left, 0, 0);       // the button goes here or on the strip: see ApplyLook

            // --- Tabs
            tabs = new ThemedTabControl { Dock = DockStyle.Fill, Padding = new Point(12, 4) };
            for (int b = 0; b < Config.BankCount; b++)
            {
                var page = new TabPage("Bank " + (b + 1) + "  (M" + (b + 1) + ")");
                page.Controls.Add(BuildGrid(b,
                    "G1–G6 in bank " + (b + 1) + ". By default M" + (b + 1) + " switches to this bank (its LED lights up)."));
                tabs.TabPages.Add(page);
            }
            var mPage = new TabPage("M1 / M2 / M3 / MR");
            mPage.Controls.Add(BuildGrid(-1,
                "The M keys work the same in every bank. M1–M3 switch banks by default — change them to anything. " +
                "The MR LED lights while MR is held."));
            tabs.TabPages.Add(mPage);

            // --- Footer: help, then the toggles and save in one row
            var footer = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                ColumnCount = 4,
                Padding = new Padding(12, 6, 12, 10)
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            help = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(790, 0),
                Margin = new Padding(0, 0, 0, 6),
                Text = "Key names: Ctrl+Shift+F13, Alt+Tab, Win+D, F13–F24, Num5, VolumeUp, Mute, MediaPlayPause, " +
                       "MediaNext, PrintScreen, Plus, Minus, Comma.\r\n" +
                       "Macro: steps separated by commas — Ctrl+C, wait 100, Alt+Tab, Ctrl+V.   Type text: \\n = Enter, \\t = Tab.\r\n" +
                       "Tip: for games, bind G-keys to F13–F24 — no real key uses them, so nothing clashes."
            };
            lblDirty = new Label { AutoSize = true, Text = "", Anchor = AnchorStyles.Right, Margin = new Padding(0, 0, 8, 0) };
            btnRevert = new ThemedButton { Text = "Revert", AutoSize = true, Enabled = false, Anchor = AnchorStyles.Right };
            btnSave = new ThemedButton { Text = "Save", Primary = true, AutoSize = true, Enabled = false, Anchor = AnchorStyles.Right, MinimumSize = new Size(90, 0) };
            btnRevert.Click += (s, e) => { work = app.Config.Clone(); LoadRows(); SetDirty(false); };
            btnSave.Click += (s, e) => Save();

            footer.Controls.Add(help, 0, 0);
            footer.SetColumnSpan(help, 4);
            footer.Controls.Add(toggles, 0, 1);
            footer.Controls.Add(lblDirty, 1, 1);
            footer.Controls.Add(btnRevert, 2, 1);
            footer.Controls.Add(btnSave, 3, 1);

            Controls.Add(tabs);
            Controls.Add(footer);
            Controls.Add(header);
            Controls.Add(strip);
            AcceptButton = null;
        }

        /// <summary>Switches the font and remembers it, leaving unsaved key changes unsaved.</summary>
        private void SetFont(bool segoe)
        {
            work.SegoeFont = app.Config.SegoeFont = segoe;
            SuspendLayout();
            Font = UiFont.Make(segoe, segoe ? 9F : 8.25F, FontStyle.Regular);
            var bold = new Font(Font, FontStyle.Bold);
            lblStatus.Font = bold;
            foreach (KeyRow r in rows) r.Label.Font = bold;
            foreach (KeyRow r in rows) r.Type.ApplyTheme();     // its rows are as tall as the font
            ResumeLayout(true);
            FitScrolling();
            SaveLooks();
        }

        /// <summary>In a small window the key rows scroll instead of being cut off.</summary>
        private void FitScrolling()
        {
            foreach (TabPage p in tabs.TabPages)
            {
                var grid = (TableLayoutPanel)p.Controls[0];
                grid.AutoScrollMinSize = Size.Empty;
                grid.AutoScrollMinSize = new Size(0, grid.GetPreferredSize(new Size(Math.Max(1, tabs.Width), 0)).Height);
            }
        }

        /// <summary>Switches between the Windows ME look and plain Windows, and remembers it.</summary>
        private void SetLook(bool old)
        {
            Theme.Old = work.OldLook = app.Config.OldLook = old;
            ApplyLook();
            SaveLooks();
        }

        private void SaveLooks()
        {
            try { app.Config.Save(); }
            catch (Exception ex) { MessageBox.Show(this, "Couldn't save settings:\n" + ex.Message, Text); }
        }

        private void ApplyLook()
        {
            SuspendLayout();
            Theme.Window(this);
            strip.Visible = !Theme.Old;
            if (Theme.Old)
            {
                btnReinit.Dock = DockStyle.None;
                header.Controls.Add(btnReinit, 1, 0);
            }
            else
            {
                strip.Controls.Add(btnReinit);
                btnReinit.Dock = DockStyle.Right;
            }
            lblBank.Visible = Theme.Old;        // the strip shows it
            help.ForeColor = Theme.Dim;
            lblDirty.ForeColor = Theme.Dirty;
            foreach (Label n in notes) n.ForeColor = Theme.Dim;
            lblStatus.ForeColor = connectedNow ? Theme.Good : Theme.Bad;
            lblLast.ForeColor = lastIsError ? Theme.Bad : anyKeyYet ? Theme.Text : Theme.Dim;
            tabs.ApplyTheme();
            foreach (TabPage p in tabs.TabPages) Theme.Scrollbars(p.Controls[0]);
            loading = true;                     // changing a list's drawing style recreates it
            try { foreach (KeyRow r in rows) { r.Type.ApplyTheme(); r.Value.ApplyTheme(); } }
            finally { loading = false; }
            LoadRows();
            ResumeLayout(true);
            FitScrolling();
            Invalidate(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.Caption(this);
        }

        private Control BuildGrid(int bank, string note)
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                ColumnCount = 4,
                Padding = new Padding(10, 8, 10, 8)
            };
            // AutoSize columns follow the controls' widths, which WinForms DPI-scales (absolute column widths are not).
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var noteLabel = new Label { Text = note, AutoSize = true, MaximumSize = new Size(720, 0), Margin = new Padding(3, 0, 3, 10) };
            notes.Add(noteLabel);
            grid.HandleCreated += (s, e) => Theme.Scrollbars(grid);
            grid.Controls.Add(noteLabel, 0, 0);
            grid.SetColumnSpan(noteLabel, 4);

            string[] names = bank >= 0 ? Config.GKeys : Config.MKeys;
            for (int i = 0; i < names.Length; i++)
            {
                var row = new KeyRow(this, bank, i, names[i]);
                rows.Add(row);
                grid.Controls.Add(row.Label, 0, i + 1);
                grid.Controls.Add(row.Type, 1, i + 1);
                grid.Controls.Add(row.Value, 2, i + 1);
                grid.Controls.Add(row.Button, 3, i + 1);
            }
            // filler row so rows stay at the top
            grid.RowCount = names.Length + 2;
            for (int i = 0; i < grid.RowCount - 1; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            return grid;
        }

        // ------------------------------------------------------------ rows

        private sealed class KeyRow
        {
            public readonly Label Label;
            public readonly ThemedComboBox Type;
            public readonly ThemedTextBox Value;
            public readonly ThemedButton Button;
            private readonly MainForm form;
            private readonly int bank;
            private readonly int index;

            public KeyRow(MainForm form, int bank, int index, string name)
            {
                this.form = form;
                this.bank = bank;
                this.index = index;

                Label = new Label
                {
                    Text = name,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Font = new Font(form.Font, FontStyle.Bold),
                    MinimumSize = new Size(36, 0),
                    Margin = new Padding(3, 8, 6, 8)
                };
                Type = new ThemedComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Width = 250,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(3, 5, 6, 5)
                };
                Type.Items.AddRange(TypeNames);
                Value = new ThemedTextBox { Dock = DockStyle.Fill, Margin = new Padding(3, 5, 6, 5) };
                Button = new ThemedButton { Text = "Record…", Width = 96, Anchor = AnchorStyles.Left, Margin = new Padding(3, 4, 3, 4) };

                Type.SelectedIndexChanged += (s, e) =>
                {
                    if (form.loading) return;
                    Action.Type = TypeOrder[Math.Max(0, Type.SelectedIndex)];
                    Refresh();
                    form.SetDirty(true);
                };
                Value.TextChanged += (s, e) =>
                {
                    if (form.loading) return;
                    Action.Value = Value.Text;
                    Validate();
                    form.SetDirty(true);
                };
                Button.Click += (s, e) => OnButton();
            }

            public KeyAction Action
            {
                get { return bank >= 0 ? form.work.G[bank, index] : form.work.M[index]; }
            }

            public void Load()
            {
                KeyAction a = Action;
                Type.SelectedIndex = Array.IndexOf(TypeOrder, a.Type);
                Value.Text = a.Value ?? "";
                Refresh();
            }

            public void Refresh()
            {
                ActionType t = Action.Type;
                bool hasValue = t == ActionType.Keys || t == ActionType.Macro || t == ActionType.Text || t == ActionType.Run;
                Value.Enabled = hasValue;
                Button.Visible = t == ActionType.Keys || t == ActionType.Macro || t == ActionType.Run;
                Button.Text = t == ActionType.Run ? "Browse…" : t == ActionType.Macro ? "Add key…" : "Record…";

                string cue = "";
                if (t == ActionType.Keys) cue = "e.g. Ctrl+Shift+F13  — or click Record";
                else if (t == ActionType.Macro) cue = "e.g. Ctrl+C, wait 100, Ctrl+V";
                else if (t == ActionType.Text) cue = "Text to type (\\n = Enter)";
                else if (t == ActionType.Run) cue = "Program, file, folder or URL (\"C:\\path\\app.exe\" args)";
                Value.Cue = cue;
                Validate();
            }

            public string Validate()
            {
                string err = Value.Enabled ? KeyNames.Validate(Action) : null;
                Value.BackColor = err == null ? Theme.Box : Theme.BoxBad;
                form.tips.SetToolTip(Value, err ?? "");
                return err;
            }

            public string Where
            {
                get { return (bank >= 0 ? "Bank " + (bank + 1) + " " : "") + Label.Text; }
            }

            public int TabIndexOfPage { get { return bank >= 0 ? bank : Config.BankCount; } }

            private void OnButton()
            {
                ActionType t = Action.Type;
                if (t == ActionType.Run)
                {
                    using (var dlg = new OpenFileDialog { Title = "Choose a program or file for " + Label.Text, Filter = "Programs|*.exe;*.bat;*.cmd;*.lnk|All files|*.*" })
                    {
                        if (dlg.ShowDialog(form) == DialogResult.OK) Value.Text = "\"" + dlg.FileName + "\"";
                    }
                    return;
                }
                using (var rec = new RecordForm(form.work.SegoeFont))
                {
                    if (rec.ShowDialog(form) != DialogResult.OK || rec.Result == null) return;
                    if (t == ActionType.Macro && Value.Text.Trim().Length > 0)
                        Value.Text = Value.Text.TrimEnd().TrimEnd(',') + ", " + rec.Result;
                    else
                        Value.Text = rec.Result;
                }
            }
        }

        private void LoadRows()
        {
            loading = true;
            try { foreach (KeyRow r in rows) r.Load(); }
            finally { loading = false; }
        }

        private void SetDirty(bool value)
        {
            dirty = value;
            btnSave.Enabled = value;
            btnRevert.Enabled = value;
            lblDirty.Text = value ? "Unsaved changes" : "";
        }

        private bool Save()
        {
            foreach (KeyRow r in rows)
            {
                string err = r.Validate();
                if (err != null)
                {
                    tabs.SelectedIndex = r.TabIndexOfPage;
                    r.Value.Focus();
                    MessageBox.Show(this, r.Where + ": " + err, "Can't save yet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            try
            {
                app.ApplyConfig(work.Clone());
                SetDirty(false);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't save settings:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        // ------------------------------------------------------------ called by TrayApp (UI thread)

        public void SetStatus(string text, bool connected)
        {
            lblStatus.Text = (connected ? "● " : "○ ") + text;
            connectedNow = connected;
            lblStatus.ForeColor = connected ? Theme.Good : Theme.Bad;
        }

        public void SetLast(string text, bool isError)
        {
            lblLast.Text = (isError ? "⚠ " : "Last key: ") + text;
            lastIsError = isError;
            anyKeyYet = true;
            lblLast.ForeColor = isError ? Theme.Bad : Theme.Text;
        }

        public void SetBank(int bank)
        {
            lblBank.Text = "Active bank: " + (bank + 1);
            strip.Note = "Bank " + (bank + 1);
        }

        public void ShowSettings()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!app.Exiting && e.CloseReason == CloseReason.UserClosing)
            {
                if (dirty)
                {
                    DialogResult r = MessageBox.Show(this, "Save your changes?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                    if (r == DialogResult.Yes && !Save()) { e.Cancel = true; return; }
                    if (r == DialogResult.No) { work = app.Config.Clone(); LoadRows(); SetDirty(false); }
                }
                e.Cancel = true;
                Hide();
                if (!shownTrayHint)
                {
                    shownTrayHint = true;
                    app.Balloon("Still running in the tray — your G-keys keep working. Right-click the icon to exit.");
                }
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
