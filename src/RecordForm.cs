using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace G710Remap
{
    /// <summary>"Press the key combination" dialog.</summary>
    internal sealed class RecordForm : Form
    {
        private readonly Label prompt;
        private readonly Label preview;
        private ushort lastModifierOnly;

        public string Result { get; private set; }

        public RecordForm(bool segoe)
        {
            Text = "Record key";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            SuspendLayout();
            Font = UiFont.Make(segoe, segoe ? 9F : 8.25F, FontStyle.Regular);
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(380, 150);
            Icon = AppIcon.Get();

            prompt = new Label
            {
                Text = "Press the key or combination you want (e.g. Ctrl+Shift+K).\r\nModifier on its own: press and release it.",
                Location = new Point(16, 14),
                Size = new Size(350, 40)
            };
            preview = new Label
            {
                Text = "…",
                Font = UiFont.Make(segoe, 14F, FontStyle.Bold),
                Location = new Point(16, 58),
                Size = new Size(350, 34),
                TextAlign = ContentAlignment.MiddleCenter
            };
            var cancel = new ThemedButton
            {
                Text = "Cancel",
                Location = new Point(286, 106),
                Size = new Size(80, 28),
                TabStop = false
            };
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(prompt);
            Controls.Add(preview);
            Controls.Add(cancel);
            ResumeLayout(true);
            Theme.Window(this);
            if (!Theme.Old) preview.ForeColor = Theme.Orange;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.Caption(this);
        }

        private static List<ushort> CurrentModifiers()
        {
            var mods = new List<ushort>();
            Keys m = Control.ModifierKeys;
            if ((m & Keys.Control) != 0) mods.Add(0xA2);
            if ((m & Keys.Shift) != 0) mods.Add(0xA0);
            if ((m & Keys.Alt) != 0) mods.Add(0xA4);
            try
            {
                if ((Native.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x5C) & 0x8000) != 0)
                    mods.Add(0x5B);
            }
            catch (DllNotFoundException) { }
            return mods;
        }

        private static ushort NormalizeModifier(Keys code)
        {
            switch (code)
            {
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: return 0xA2;
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: return 0xA0;
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu: return 0xA4;
                case Keys.LWin: case Keys.RWin: return 0x5B;
            }
            return 0;
        }

        // Catches everything, including Tab, Enter, Esc, arrows and Alt combos.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
            if (msg.Msg == WM_KEYDOWN || msg.Msg == WM_SYSKEYDOWN)
            {
                Keys code = keyData & Keys.KeyCode;
                ushort mod = NormalizeModifier(code);
                if (mod != 0)
                {
                    lastModifierOnly = mod;
                    var c = new KeyCombo();
                    foreach (ushort m in CurrentModifiers()) if (m != mod) c.Modifiers.Add(m);
                    c.Key = mod;
                    preview.Text = KeyNames.Format(c) + " …";
                    return true;
                }
                lastModifierOnly = 0;
                Finish((ushort)code);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (Result != null) return;
            Keys code = e.KeyCode;
            if (code == Keys.PrintScreen) { Finish((ushort)Keys.PrintScreen); return; } // no key-down is sent for it
            ushort mod = NormalizeModifier(code);
            if (mod != 0 && mod == lastModifierOnly)
            {
                // Modifier pressed and released on its own -> record just that modifier (plus any still held).
                var c = new KeyCombo();
                foreach (ushort m in CurrentModifiers()) if (m != mod) c.Modifiers.Add(m);
                c.Key = mod;
                Result = KeyNames.Format(c);
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private void Finish(ushort vk)
        {
            var c = new KeyCombo();
            c.Modifiers.AddRange(CurrentModifiers());
            c.Key = vk;
            Result = KeyNames.Format(c);
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
