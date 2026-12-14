using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace G710Remap
{
    /// <summary>The Windows ME look (orange on dark grey, the same in all of Krantu's apps), or plain Windows when Old is set.</summary>
    internal static class Theme
    {
        public static bool Old;

        public static readonly Color Bg = Color.FromArgb(0x3f, 0x3f, 0x3f);
        public static readonly Color Field = Color.FromArgb(0x26, 0x26, 0x26);
        public static readonly Color Fg = Color.FromArgb(0xf2, 0xf2, 0xf2);
        public static readonly Color Btn = Color.FromArgb(0x4d, 0x4d, 0x4d);
        public static readonly Color BtnHot = Color.FromArgb(0x5e, 0x5e, 0x5e);
        public static readonly Color BtnDown = Color.FromArgb(0x38, 0x38, 0x38);
        public static readonly Color Light = Color.FromArgb(0x7a, 0x7a, 0x7a);   // bevel highlight
        public static readonly Color Shadow = Color.FromArgb(0x24, 0x24, 0x24);  // bevel shadow
        public static readonly Color Edge = Color.FromArgb(0x15, 0x15, 0x15);
        public static readonly Color Off = Color.FromArgb(0x8c, 0x8c, 0x8c);
        public static readonly Color Orange = Color.FromArgb(0xff, 0x9a, 0x1a);
        public static readonly Color Select = Color.FromArgb(0xc8, 0x5a, 0x00);
        public static readonly Color Tab = Color.FromArgb(0x33, 0x33, 0x33);
        public static readonly Color GradFrom = Color.FromArgb(0x9a, 0x36, 0x00);
        public static readonly Color GradTo = Color.FromArgb(0xff, 0xa3, 0x1a);
        public static readonly Color OnOrange = Color.FromArgb(0x1c, 0x1c, 0x1c);

        // ---- colours that differ between the two looks
        private static readonly Color dim = Color.FromArgb(0xb9, 0xb9, 0xb9);
        public static Color Dim { get { return Old ? SystemColors.GrayText : dim; } }
        public static Color Text { get { return Old ? SystemColors.ControlText : Fg; } }
        public static Color Good { get { return Old ? Color.ForestGreen : Color.FromArgb(0x7f, 0xd6, 0x84); } }
        public static Color Bad { get { return Old ? Color.Firebrick : Color.FromArgb(0xff, 0x7a, 0x6b); } }
        public static Color Dirty { get { return Old ? Color.DarkOrange : Orange; } }
        public static Color Box { get { return Old ? SystemColors.Window : Field; } }
        public static Color BoxBad { get { return Old ? Color.MistyRose : Color.FromArgb(0x6b, 0x24, 0x1a); } }

        /// <summary>Window colours, title bar included. Labels and panels inherit these.</summary>
        public static void Window(Form f)
        {
            f.BackColor = Old ? Color.Empty : Bg;
            f.ForeColor = Old ? Color.Empty : Fg;
            Caption(f);
        }

        /// <summary>Colours the real Windows title bar (Windows 11; older versions ignore it).</summary>
        public static void Caption(Form f)
        {
            if (!f.IsHandleCreated) return;
            try
            {
                const int Default = -1;     // Windows' own colour
                SetAttribute(f.Handle, 35, Old ? Default : ColorTranslator.ToWin32(Color.FromArgb(0x2b, 0x2b, 0x2b)));
                SetAttribute(f.Handle, 36, Old ? Default : ColorTranslator.ToWin32(Color.White));
                SetAttribute(f.Handle, 34, Old ? Default : ColorTranslator.ToWin32(Edge));
            }
            catch { /* only looks */ }
        }

        /// <summary>Dark scrollbars for a panel that scrolls.</summary>
        public static void Scrollbars(Control c)
        {
            if (!c.IsHandleCreated) return;
            try { SetWindowTheme(c.Handle, Old ? null : "DarkMode_Explorer", null); } catch { }
        }

        /// <summary>A raised (or pressed-in) box: dark edge, light on two sides, shadow on the others.</summary>
        public static void Bevel(Graphics g, Rectangle r, Color face, Color light, Color shadow, bool sunken)
        {
            using (var b = new SolidBrush(face)) g.FillRectangle(b, r);
            using (var edge = new Pen(Edge)) g.DrawRectangle(edge, r.X, r.Y, r.Width - 1, r.Height - 1);
            var i = new Rectangle(r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3);
            using (var a = new Pen(sunken ? shadow : light))
            {
                g.DrawLine(a, i.Left, i.Top, i.Right, i.Top);
                g.DrawLine(a, i.Left, i.Top, i.Left, i.Bottom);
            }
            using (var z = new Pen(sunken ? light : shadow))
            {
                g.DrawLine(z, i.Left, i.Bottom, i.Right, i.Bottom);
                g.DrawLine(z, i.Right, i.Top, i.Right, i.Bottom);
            }
        }

        /// <summary>Takes over a native control's painting. Returns true when the message was dealt with.</summary>
        public static bool Paint(ref Message m, Control c, Action<Graphics> draw)
        {
            const int WM_PAINT = 0x0F, WM_ERASEBKGND = 0x14, WM_PRINTCLIENT = 0x318;
            if (m.Msg == WM_ERASEBKGND) { m.Result = (IntPtr)1; return true; }
            if (m.Msg != WM_PAINT && m.Msg != WM_PRINTCLIENT) return false;
            bool own = m.Msg == WM_PAINT && m.WParam == IntPtr.Zero;
            var ps = new PAINTSTRUCT();
            IntPtr dc = own ? BeginPaint(c.Handle, ref ps) : m.WParam;
            try
            {
                if (dc != IntPtr.Zero && c.ClientSize.Width > 0 && c.ClientSize.Height > 0)
                    using (Graphics to = Graphics.FromHdc(dc))
                    using (BufferedGraphics buffer = BufferedGraphicsManager.Current.Allocate(to, c.ClientRectangle))
                    {
                        draw(buffer.Graphics);
                        buffer.Render(to);
                    }
            }
            finally { if (own) EndPaint(c.Handle, ref ps); }
            m.Result = IntPtr.Zero;
            return true;
        }

        private static void SetAttribute(IntPtr hwnd, int attribute, int value)
        {
            DwmSetWindowAttribute(hwnd, attribute, ref value, 4);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PAINTSTRUCT
        {
            public IntPtr hdc;
            public int fErase, left, top, right, bottom, fRestore, fIncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] reserved;
        }

        [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, ref PAINTSTRUCT ps);
        [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT ps);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr hwnd, string app, string ids);
    }

    /// <summary>The orange gradient strip across the top of the Windows ME look.</summary>
    internal sealed class TitleStrip : Control
    {
        private string note = "";
        public string Note { get { return note; } set { note = value; Invalidate(); } }

        public TitleStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        /// <summary>Where docked buttons go: a plain Control ignores its Padding.</summary>
        public override Rectangle DisplayRectangle
        {
            get
            {
                return new Rectangle(Padding.Left, Padding.Top, Math.Max(0, Width - Padding.Horizontal), Math.Max(0, Height - Padding.Vertical));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle r = ClientRectangle;
            if (r.Width < 1 || r.Height < 1) return;
            using (var b = new LinearGradientBrush(new Rectangle(r.X - 1, r.Y, r.Width + 2, r.Height), Theme.GradFrom, Theme.GradTo, 0f))
                e.Graphics.FillRectangle(b, r);
            using (var p = new Pen(Theme.Edge)) e.Graphics.DrawLine(p, 0, r.Bottom - 1, r.Right, r.Bottom - 1);
            int pad = Font.Height * 4 / 5, right = r.Width;
            foreach (Control c in Controls) if (c.Visible) right = Math.Min(right, c.Left);     // buttons sit on the right
            var inner = new Rectangle(pad, 0, right - 2 * pad, r.Height - 1);
            const TextFormatFlags Flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            using (var big = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, Text, big, inner, Color.White, Flags);
            using (var bold = new Font(Font, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, note, bold, inner, Theme.OnOrange, Flags | TextFormatFlags.Right);
        }
    }

    internal sealed class ThemedButton : Button
    {
        /// <summary>The window's main button: orange in the Windows ME look.</summary>
        public bool Primary;
        private bool hot, down;

        protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { down = e.Button == MouseButtons.Left; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; base.OnMouseUp(e); Invalidate(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) down = true; base.OnKeyDown(e); Invalidate(); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) down = false; base.OnKeyUp(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { down = false; base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Theme.Old) { base.OnPaint(e); return; }
            bool pressed = down && Enabled, orange = Primary && Enabled;
            Color face = !Enabled ? Theme.Bg
                : orange ? (pressed ? Color.FromArgb(0xe0, 0x7f, 0) : hot ? Color.FromArgb(0xff, 0xad, 0x42) : Theme.Orange)
                : pressed ? Theme.BtnDown : hot ? Theme.BtnHot : Theme.Btn;
            Theme.Bevel(e.Graphics, ClientRectangle, face, orange ? Color.FromArgb(0xff, 0xc5, 0x6e) : Theme.Light,
                        orange ? Theme.Select : Theme.Shadow, pressed);
            Rectangle r = ClientRectangle;
            if (pressed) r.Offset(1, 1);
            TextRenderer.DrawText(e.Graphics, Text, Font, r, !Enabled ? Theme.Off : orange ? Theme.OnOrange : Theme.Fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                using (var p = new Pen(orange ? Theme.OnOrange : Theme.Orange) { DashStyle = DashStyle.Dot })
                    e.Graphics.DrawRectangle(p, 4, 4, Width - 9, Height - 9);
        }
    }

    internal sealed class ThemedCheckBox : CheckBox
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Theme.Old) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            using (var b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, ClientRectangle);
            int s = (int)Math.Round(14 * g.DpiX / 96);
            var box = new Rectangle(0, (Height - s) / 2, s, s);
            Theme.Bevel(g, box, Theme.Field, Theme.Light, Theme.Shadow, true);
            if (Checked)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int q = s * 2 / 7;
                using (var p = new Pen(Enabled ? Theme.Orange : Theme.Off, s / 7f))
                {
                    g.DrawLine(p, box.Left + q, box.Top + q, box.Right - q - 1, box.Bottom - q - 1);
                    g.DrawLine(p, box.Right - q - 1, box.Top + q, box.Left + q, box.Bottom - q - 1);
                }
                g.SmoothingMode = SmoothingMode.Default;
            }
            var text = new Rectangle(s + s / 4, 0, Width - s - s / 4, Height);
            TextRenderer.DrawText(g, Text, Font, text, Enabled ? Theme.Fg : Theme.Off,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues)
                using (var p = new Pen(Theme.Orange) { DashStyle = DashStyle.Dot })
                    g.DrawRectangle(p, text.X - 2, 1, text.Width, Height - 3);
        }
    }

    /// <summary>A drop-down list (only DropDownList is drawn here).</summary>
    internal sealed class ThemedComboBox : ComboBox
    {
        private bool hot;

        /// <summary>Call after Theme.Old or the font changed. Recreates the native control.</summary>
        public void ApplyTheme()
        {
            BackColor = Theme.Old ? Color.Empty : Theme.Field;
            ForeColor = Theme.Old ? Color.Empty : Theme.Fg;
            DrawMode = Theme.Old ? DrawMode.Normal : DrawMode.OwnerDrawFixed;
            if (!Theme.Old) ItemHeight = Font.Height + 2;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Repaint(); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; base.OnMouseLeave(e); Repaint(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Repaint(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Repaint(); }
        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Repaint(); }
        protected override void OnDropDownClosed(EventArgs e) { base.OnDropDownClosed(e); Repaint(); }
        private void Repaint() { if (!Theme.Old) Invalidate(); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || (e.State & DrawItemState.ComboBoxEdit) != 0) return;     // the closed box is drawn below
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sel ? Theme.Select : Theme.Field)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, sel ? Color.White : Theme.Fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        protected override void WndProc(ref Message m)
        {
            if (!Theme.Old && IsHandleCreated && Theme.Paint(ref m, this, Draw)) return;
            base.WndProc(ref m);
        }

        private void Draw(Graphics g)
        {
            Rectangle r = ClientRectangle;
            using (var b = new SolidBrush(Theme.Field)) g.FillRectangle(b, r);
            using (var p = new Pen(Focused ? Theme.Orange : Theme.Edge)) g.DrawRectangle(p, 0, 0, r.Width - 1, r.Height - 1);
            int w = Math.Min(r.Height, SystemInformation.VerticalScrollBarWidth);
            var btn = new Rectangle(r.Right - w - 1, 1, w, r.Height - 2);
            Theme.Bevel(g, btn, DroppedDown ? Theme.BtnDown : hot ? Theme.BtnHot : Theme.Btn, Theme.Light, Theme.Shadow, DroppedDown);
            int a = Math.Max(3, w / 5), cx = btn.Left + btn.Width / 2, cy = btn.Top + (btn.Height - a) / 2;
            using (var b = new SolidBrush(Theme.Fg))
                g.FillPolygon(b, new[] { new Point(cx - a, cy), new Point(cx + a, cy), new Point(cx, cy + a) });
            var text = new Rectangle(2, 0, btn.Left - 3, r.Height);
            TextRenderer.DrawText(g, Text, Font, text, Theme.Fg, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>A text box whose grey example text stays readable on the dark background.</summary>
    internal sealed class ThemedTextBox : TextBox
    {
        private string cue = "";
        public string Cue { get { return cue; } set { cue = value ?? ""; SendCue(); } }

        public void ApplyTheme()
        {
            ForeColor = Theme.Old ? Color.Empty : Theme.Fg;
            BorderStyle = Theme.Old ? BorderStyle.Fixed3D : BorderStyle.FixedSingle;
            SendCue();
            SendMargins();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SendCue(); SendMargins(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); SendMargins(); }

        private const int Margins = 4;

        /// <summary>The flat border leaves no room before the text.</summary>
        private void SendMargins()
        {
            const int EM_SETMARGINS = 0xD3, Both = 3;
            if (IsHandleCreated && !Theme.Old) SendMessage(Handle, EM_SETMARGINS, (IntPtr)Both, (IntPtr)(Margins | Margins << 16));
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        private void SendCue()
        {
            if (!IsHandleCreated) return;
            try { Native.SendMessage(Handle, Native.EM_SETCUEBANNER, IntPtr.Zero, Theme.Old ? cue : ""); }
            catch { /* only a hint */ }
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_PAINT = 0x0F, WM_PRINTCLIENT = 0x318;
            base.WndProc(ref m);
            if (m.Msg != WM_PAINT && m.Msg != WM_PRINTCLIENT) return;     // (asking for the text length comes through here too)
            if (Theme.Old || cue.Length == 0 || TextLength > 0 || Focused || !Enabled) return;
            if (m.Msg == WM_PAINT)
                using (Graphics g = CreateGraphics()) DrawCue(g);
            else if (m.Msg == WM_PRINTCLIENT)
                using (Graphics g = Graphics.FromHdc(m.WParam)) DrawCue(g);
        }

        private void DrawCue(Graphics g)
        {
            TextRenderer.DrawText(g, cue, Font, new Rectangle(Margins, 0, ClientSize.Width - Margins, ClientSize.Height), Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ThemedTabControl : TabControl
    {
        private int hotTab = -1;

        public void ApplyTheme()
        {
            foreach (TabPage p in TabPages)
            {
                p.BackColor = Theme.Old ? Color.Empty : Theme.Bg;
            }
            Invalidate(true);
        }

        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Repaint(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Repaint(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Repaint(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHot(-1); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int at = -1;
            for (int i = 0; i < TabCount; i++) if (GetTabRect(i).Contains(e.Location)) at = i;
            SetHot(at);
        }

        private void SetHot(int i) { if (i != hotTab) { hotTab = i; Repaint(); } }
        private void Repaint() { if (!Theme.Old) Invalidate(); }

        protected override void WndProc(ref Message m)
        {
            if (!Theme.Old && IsHandleCreated && Theme.Paint(ref m, this, Draw)) return;
            base.WndProc(ref m);
        }

        private void Draw(Graphics g)
        {
            using (var b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, ClientRectangle);
            if (TabCount == 0) return;
            int top = GetTabRect(0).Bottom;
            Theme.Bevel(g, new Rectangle(0, top, Width, Height - top), Theme.Bg, Theme.Light, Theme.Shadow, false);
            for (int i = 0; i < TabCount; i++)
            {
                bool sel = i == SelectedIndex;
                Rectangle r = GetTabRect(i);
                if (!sel) { r.Y += 2; r.Height -= 2; }
                r.Height += 1;
                using (var b = new SolidBrush(sel ? Theme.Select : i == hotTab ? Theme.BtnHot : Theme.Tab)) g.FillRectangle(b, r);
                using (var p = new Pen(Theme.Edge)) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
                using (var p = new Pen(sel ? Theme.Orange : Theme.Light)) g.DrawLine(p, r.X + 1, r.Y + 1, r.Right - 2, r.Y + 1);
                TextRenderer.DrawText(g, TabPages[i].Text, Font, r, sel ? Color.White : i == hotTab ? Theme.Fg : Theme.Dim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                if (sel && Focused && ShowFocusCues)
                    using (var p = new Pen(Color.White) { DashStyle = DashStyle.Dot })
                        g.DrawRectangle(p, r.X + 3, r.Y + 4, r.Width - 7, r.Height - 8);
            }
        }
    }
}
