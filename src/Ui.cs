using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace Kokten
{
    static class Ui
    {
        public static float K = 1f;
        public static int S(int v) { return (int)Math.Round(v * K); }
        public static readonly Color Soil = Color.FromArgb(0x2A, 0x23, 0x3A), SoilLit = Color.FromArgb(0x41, 0x37, 0x57), Root = Color.FromArgb(0x5B, 0x4E, 0x78),
            Paper = Color.White, Mist = Color.FromArgb(0xF3, 0xF2, 0xF6), Line = Color.FromArgb(0xDD, 0xDA, 0xE4),
            Ink = Color.FromArgb(0x21, 0x1C, 0x2E), Faded = Color.FromArgb(0x62, 0x5B, 0x72), Accent = Color.FromArgb(0x5A, 0x3E, 0x9E), Danger = Color.FromArgb(0xB4, 0x23, 0x3A), Sprout = Color.FromArgb(0x8F, 0xD1, 0x7F);
        public static Font Body, Bold, Title, Small;

        public static void Init()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) K = g.DpiX / 96f;
            Body = new Font("Segoe UI", 9.75f); Bold = new Font("Segoe UI Semibold", 9.75f); Title = new Font("Segoe UI Semibold", 18f); Small = new Font("Segoe UI", 9f);
        }
        public static Label Text(string t, Font f, Color c) { return new Label { Text = t, Font = f, ForeColor = c, AutoSize = true, Margin = new Padding(0), UseMnemonic = false }; }

        public static ListView List(bool checks, params object[] cols)
        {
            var l = new Rows { View = View.Details, FullRowSelect = true, HideSelection = false, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = Body, ForeColor = Ink,
                BackColor = Paper, CheckBoxes = checks, MultiSelect = false, ShowItemToolTips = true };
            for (int i = 0; i < cols.Length; i += 2)
            {
                int w = (int)cols[i + 1];
                l.Columns.Add((string)cols[i], S(Math.Abs(w)), w < 0 ? HorizontalAlignment.Right : HorizontalAlignment.Left);
            }
            l.SmallImageList = new ImageList { ImageSize = new Size(S(20), S(30)), ColorDepth = ColorDepth.Depth32Bit };
            return l;
        }
    }

    class Rows : ListView
    {
        public Rows() { DoubleBuffered = true; }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); try { Native.SetWindowTheme(Handle, "explorer", null); } catch { } }
        // İlk sütun kalan genişliği doldurur
        public int Flex = 0;
        protected override void OnResize(EventArgs e) { base.OnResize(e); Fit(); }
        public void Fit()
        {
            if (Columns.Count <= Flex) return;
            int o = 0; for (int i = 0; i < Columns.Count; i++) if (i != Flex) o += Columns[i].Width;
            int w = Math.Max(Ui.S(180), ClientSize.Width - o - Ui.S(4));
            if (Columns[Flex].Width != w) Columns[Flex].Width = w;
        }
    }

    enum Look { Plain, Accent, Danger }

    class Btn : Button
    {
        Look look; bool over;
        public Btn(string text, Look l, EventHandler click)
        {
            look = l; Text = text; Font = l == Look.Plain ? Ui.Body : Ui.Bold; FlatStyle = FlatStyle.Flat; UseMnemonic = false; AutoSize = false;
            Margin = new Padding(0, 0, Ui.S(8), 0); Fit(); if (click != null) Click += click;
        }
        public void Fit() { Size = new Size(TextRenderer.MeasureText(Text, Font).Width + Ui.S(28), Ui.S(34)); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (Font != null) Fit(); }
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Color bg = look == Look.Plain ? (over ? Ui.Mist : Ui.Paper) : look == Look.Accent ? Ui.Accent : Ui.Danger, fg = look == Look.Plain ? Ui.Ink : Color.White, bd = look == Look.Plain ? Color.FromArgb(0xA9, 0xA3, 0xB8) : bg;
            if (look != Look.Plain && over) bg = bd = Color.FromArgb(bg.R * 86 / 100, bg.G * 86 / 100, bg.B * 86 / 100);
            if (!Enabled) { bg = Ui.Mist; fg = Color.FromArgb(0x8D, 0x87, 0x9B); bd = Ui.Line; }
            e.Graphics.Clear(Parent == null ? Ui.Paper : Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Shape.Round(r, Ui.S(5))) { using (var b = new SolidBrush(bg)) e.Graphics.FillPath(b, p); using (var n = new Pen(bd)) e.Graphics.DrawPath(n, p); }
            if (Focused && ShowFocusCues) { r.Inflate(-Ui.S(3), -Ui.S(3)); using (var p = Shape.Round(r, Ui.S(3))) using (var n = new Pen(fg)) { n.DashStyle = DashStyle.Dot; e.Graphics.DrawPath(n, p); } }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    static class Shape
    {
        public static GraphicsPath Round(Rectangle r, int rad)
        {
            int d = rad * 2; var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
    }

    // Sol menü. Açık sayfanın altından kökler iner: uygulamanın yaptığı işin resmi.
    class SideNav : Control
    {
        readonly string[] items; int sel, hot = -1; public event Action<int> Chosen;
        public SideNav(params string[] names)
        {
            items = names; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Ui.Soil; Dock = DockStyle.Left; Width = Ui.S(204); TabStop = true; AccessibleName = "Sayfalar"; AccessibleRole = AccessibleRole.PageTabList;
        }
        public int Selected { get { return sel; } set { sel = value; Invalidate(); if (Chosen != null) Chosen(sel); } }
        Rectangle Box(int i) { return new Rectangle(Ui.S(12), Ui.S(84) + i * Ui.S(42), Width - Ui.S(24), Ui.S(38)); }
        int At(Point p) { for (int i = 0; i < items.Length; i++) if (Box(i).Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); int h = At(e.Location); if (h >= 0) Selected = h; }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Down && sel < items.Length - 1) Selected = sel + 1; if (e.KeyCode == Keys.Up && sel > 0) Selected = sel - 1; }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); }

        static void Branch(Graphics g, float x, float y, float ang, float len, float w, int depth, int seed)
        {
            if (depth == 0 || len < 4) return;
            double wob = Math.Sin(seed * 12.9898) * 0.35;
            float mx = x + (float)Math.Cos(ang + wob) * len * 0.55f, my = y + (float)Math.Sin(ang + wob) * len * 0.55f;
            float ex = x + (float)Math.Cos(ang) * len, ey = y + (float)Math.Sin(ang) * len;
            using (var p = new Pen(Ui.Root, w) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawCurve(p, new[] { new PointF(x, y), new PointF(mx, my), new PointF(ex, ey) });
            Branch(g, ex, ey, ang - 0.42f - (float)wob * 0.5f, len * 0.74f, w * 0.68f, depth - 1, seed * 3 + 1);
            Branch(g, ex, ey, ang + 0.38f - (float)wob * 0.5f, len * 0.7f, w * 0.64f, depth - 1, seed * 3 + 2);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Ui.Soil); g.SmoothingMode = SmoothingMode.AntiAlias;
            TextRenderer.DrawText(g, "Kökten", Ui.Title, new Point(Ui.S(18), Ui.S(24)), Color.White, TextFormatFlags.NoPrefix);
            float top = Ui.S(84) + items.Length * Ui.S(42) + Ui.S(26), room = Height - top;
            if (room > Ui.S(150))
            {
                float cx = Width / 2f, u = Math.Min(room / 3.1f, Ui.S(88));
                Branch(g, cx, top, 1.57f, u, Ui.K * 5.5f, 6, 2);
                Branch(g, cx, top, 2.45f, u * 0.72f, Ui.K * 3.4f, 5, 5);
                Branch(g, cx, top, 0.68f, u * 0.7f, Ui.K * 3.4f, 5, 7);
            }
            for (int i = 0; i < items.Length; i++)
            {
                var r = Box(i);
                if (i == sel || i == hot) using (var p = Shape.Round(r, Ui.S(5))) using (var b = new SolidBrush(i == sel ? Ui.SoilLit : Color.FromArgb(0x34, 0x2C, 0x48))) g.FillPath(b, p);
                if (i == sel && Focused) using (var p = Shape.Round(r, Ui.S(5))) using (var n = new Pen(Ui.Sprout)) g.DrawPath(n, p);
                TextRenderer.DrawText(g, items[i], i == sel ? Ui.Bold : Ui.Body, new Rectangle(r.X + Ui.S(12), r.Y, r.Width - Ui.S(16), r.Height), i == sel ? Color.White : Color.FromArgb(0xD3, 0xCD, 0xE0), TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // Silme yöntemi seçimi ve açıklaması
    class ModePicker : FlowLayoutPanel
    {
        readonly ComboBox box; readonly Label hint;
        static readonly string[] hints = {
            "Geri alabilirsin. Yer, Çöp Kutusu boşaltılınca açılır.",
            "Çöp Kutusu'na uğramaz, geri alınamaz.",
            "İçeriğin üstüne rastgele veri yazar, sonra siler. Yavaştır, geri alınamaz." };
        public ModePicker()
        {
            AutoSize = true; WrapContents = false; Margin = new Padding(0); BackColor = Ui.Paper;
            box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Ui.Body, Width = Ui.S(200), Margin = new Padding(0, Ui.S(3), Ui.S(12), 0), AccessibleName = "Silme yöntemi" };
            box.Items.AddRange(new object[] { "Çöp Kutusu'na taşı", "Kalıcı sil", "Üzerine yazarak sil" });
            hint = Ui.Text("", Ui.Small, Ui.Faded); hint.Margin = new Padding(0, Ui.S(8), 0, 0);
            Controls.Add(box); Controls.Add(hint);
            box.SelectedIndexChanged += (s, e) => { hint.Text = hints[box.SelectedIndex]; if (Changed != null) Changed(); };
            box.SelectedIndex = 0;
        }
        public event Action Changed;
        public Mode Mode { get { return (Mode)box.SelectedIndex; } set { box.SelectedIndex = (int)value; } }
    }

    // Kısa soru penceresi. Geri alınamayan işlerde onay kutusu işaretlenmeden düğme açılmaz.
    class Ask : Form
    {
        Ask(string title, string body, string yes, bool danger, string mustTick, string no)
        {
            Text = "Kökten"; Font = Ui.Body; BackColor = Ui.Paper; ForeColor = Ui.Ink; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            int w = Ui.S(470), x = Ui.S(24), y = Ui.S(22);
            var t = Ui.Text(title, new Font("Segoe UI Semibold", 13f), Ui.Ink); t.MaximumSize = new Size(w, 0); t.Location = new Point(x, y); Controls.Add(t); y += t.PreferredSize.Height + Ui.S(10);
            var b = Ui.Text(body, Ui.Body, Ui.Ink); b.MaximumSize = new Size(w, 0); b.Location = new Point(x, y); Controls.Add(b); y += b.PreferredSize.Height + Ui.S(16);
            var ok = new Btn(yes, danger ? Look.Danger : Look.Accent, null) { DialogResult = DialogResult.OK };
            if (mustTick != null)
            {
                var c = new CheckBox { Text = mustTick, AutoSize = true, Location = new Point(x, y), UseMnemonic = false }; Controls.Add(c); y += c.PreferredSize.Height + Ui.S(16);
                ok.Enabled = false; c.CheckedChanged += (s, e) => ok.Enabled = c.Checked;
            }
            var cancel = no == null ? null : new Btn(no, Look.Plain, null) { DialogResult = DialogResult.Cancel };
            int right = x + w; ok.Location = new Point(right - ok.Width, y); Controls.Add(ok);
            if (cancel != null) { cancel.Location = new Point(ok.Left - Ui.S(8) - cancel.Width, y); Controls.Add(cancel); CancelButton = cancel; if (danger) ActiveControl = cancel; }
            else { AcceptButton = ok; CancelButton = ok; }
            ClientSize = new Size(right + x, y + ok.Height + Ui.S(20));
        }
        public static bool Show(IWin32Window o, string title, string body, string yes, bool danger = false, string mustTick = null)
        { using (var f = new Ask(title, body, yes, danger, mustTick, "Vazgeç")) return f.ShowDialog(o) == DialogResult.OK; }
        public static void Tell(IWin32Window o, string title, string body)
        { using (var f = new Ask(title, body, "Tamam", false, null, null)) f.ShowDialog(o); }
    }
}
