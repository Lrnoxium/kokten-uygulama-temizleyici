using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Kökten")]
[assembly: AssemblyProduct("Kökten")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Kokten
{
    static class Entrance
    {
        [STAThread]
        static void Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => Ask.Tell(null, "Beklenmeyen bir hata oldu", e.Exception.Message + "\n\nİşlem durdu. Programı kapatıp yeniden açabilirsin.");
            Ui.Init();
            Application.Run(new MainForm(args));
        }
    }

    class MainForm : Form
    {
        readonly SideNav nav; readonly Panel stage, status; readonly Label statusText; readonly ProgressBar bar; readonly Btn stop;
        readonly ProgramsPage programs; readonly FilesPage files; readonly HistoryPage history;
        Job job; readonly System.Collections.Generic.Queue<Action> waiting = new System.Collections.Generic.Queue<Action>();
        public bool Busy { get { return job != null; } }

        public MainForm(string[] args)
        {
            Text = "Kökten"; Font = Ui.Body; BackColor = Ui.Paper; ForeColor = Ui.Ink;
            ClientSize = new Size(Ui.S(1060), Ui.S(680)); MinimumSize = new Size(Ui.S(900), Ui.S(560)); StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            stage = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(26), Ui.S(20), Ui.S(26), Ui.S(18)) };
            status = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(46), BackColor = Ui.Mist, Visible = false };
            statusText = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Font = Ui.Small, UseMnemonic = false };
            bar = new ProgressBar { Maximum = 1000 };
            stop = new Btn("Durdur", Look.Plain, (s, e) => { if (job != null) { job.Cancel(); stop.Enabled = false; } });
            status.Controls.Add(statusText); status.Controls.Add(bar); status.Controls.Add(stop);
            status.Resize += (s, e) => LayoutStatus();

            nav = new SideNav("Programlar", "Dosya ve klasör", "Geçmiş");
            Controls.Add(stage); Controls.Add(status); Controls.Add(nav);

            programs = new ProgramsPage(this); files = new FilesPage(this); history = new HistoryPage(this);
            foreach (Control c in new Control[] { programs, files, history }) { c.Dock = DockStyle.Fill; c.Visible = false; stage.Controls.Add(c); }
            nav.Chosen += i => { programs.Visible = i == 0; files.Visible = i == 1; history.Visible = i == 2; if (i == 2) history.Reload(); };
            nav.Selected = args.Length > 0 ? 1 : 0;
            Shown += (s, e) => { if (args.Length > 0) files.AddPaths(args); programs.Reload(); };
            FormClosing += (s, e) => { if (Busy) { e.Cancel = true; Ask.Tell(this, "Bir işlem sürüyor", "Önce alttaki Durdur düğmesine bas ya da bitmesini bekle."); } };
        }

        void LayoutStatus()
        {
            int h = status.Height; stop.Location = new Point(status.Width - stop.Width - Ui.S(16), (h - stop.Height) / 2);
            bar.SetBounds(stop.Left - Ui.S(232), (h - Ui.S(8)) / 2, Ui.S(216), Ui.S(8)); statusText.SetBounds(Ui.S(26), 0, Math.Max(10, bar.Left - Ui.S(40)), h);
        }

        // İşi arka planda çalıştırır; bitince done arayüz iş parçacığında çağrılır
        public void Start(string text, bool canStop, Action<Job> work, Action done)
        {
            if (Busy) { waiting.Enqueue(() => Start(text, canStop, work, done)); return; }
            var j = job = new Job();
            statusText.Text = text; bar.Style = ProgressBarStyle.Marquee; stop.Visible = canStop; stop.Enabled = true; status.Visible = true; LayoutStatus();
            programs.Lock(true); files.Lock(true); history.Lock(true); UseWaitCursor = true;
            j.OnReport = (t, f) => { try { BeginInvoke((Action)(() => { if (job != j) return; statusText.Text = text + "  " + t; if (f >= 0) { bar.Style = ProgressBarStyle.Continuous; bar.Value = Math.Max(0, Math.Min(1000, (int)(f * 1000))); } })); } catch { } };
            var th = new Thread(() =>
            {
                Exception err = null;
                try { work(j); } catch (Exception x) { err = x; }
                BeginInvoke((Action)(() =>
                {
                    job = null; status.Visible = false; UseWaitCursor = false; programs.Lock(false); files.Lock(false); history.Lock(false);
                    if (err != null) Ask.Tell(this, "İşlem tamamlanamadı", err.Message); else done();
                    if (!Busy && waiting.Count > 0) waiting.Dequeue()();
                }));
            }) { IsBackground = true };
            th.SetApartmentState(ApartmentState.STA); th.Start();
        }

        // Yönetici penceresine Gezgin'den sürükle-bırak
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { foreach (uint m in new uint[] { 0x233, 0x4A, 0x49 }) Native.ChangeWindowMessageFilterEx(Handle, m, 1, IntPtr.Zero); Native.DragAcceptFiles(Handle, true); } catch { }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x233)
            {
                var l = new List<string>(); uint n = Native.DragQueryFileW(m.WParam, 0xFFFFFFFF, null, 0);
                for (uint i = 0; i < n; i++) { var sb = new StringBuilder(33000); Native.DragQueryFileW(m.WParam, i, sb, (uint)sb.Capacity); l.Add(sb.ToString()); }
                Native.DragFinish(m.WParam);
                if (!Busy) { nav.Selected = 1; files.AddPaths(l); }
                return;
            }
            base.WndProc(ref m);
        }

        public static string Report(Outcome o, bool scheduled)
        {
            var sb = new StringBuilder();
            foreach (var n in o.Notes) sb.AppendLine(n);
            if (o.Failures.Count > 0)
            {
                if (sb.Length > 0) sb.AppendLine();
                int c = 0; foreach (var f in o.Failures) { if (c++ == 6) { sb.AppendLine("… ve " + (o.Failures.Count - 6) + " öğe daha (Geçmiş sayfasında)"); break; } sb.AppendLine(Trim(f.Path)); sb.AppendLine("    " + f.Why); }
            }
            return sb.ToString().TrimEnd();
        }
        public static string Trim(string p) { return p.Length <= 64 ? p : p.Substring(0, 20) + "…" + p.Substring(p.Length - 42); }

        // Sonucu gösterir; kilitli kalanlar için yeniden başlatınca silmeyi önerir
        public void Finish(Outcome o, IEnumerable<string> roots, Mode mode, string doneTitle)
        {
            string body = Report(o, false);
            if (o.Failures.Count == 0) { Ask.Tell(this, o.Cancelled ? "Durduruldu" : doneTitle, (o.Cancelled ? "O ana kadar silinenler: " : "Silinen: ") + o.Files + " dosya, " + Fmt.Size(o.Bytes) + (o.Settings > 0 ? ", " + o.Settings + " kayıt ve ayar" : "") + (body == "" ? "" : "\n\n" + body)); return; }
            bool can = false; foreach (var f in o.Failures) can |= f.CanSchedule;
            string t = o.Failures.Count + " öğe silinemedi";
            if (!can || o.Cancelled) { Ask.Tell(this, t, body); return; }
            if (!Ask.Show(this, t, body + "\n\nBilgisayarı yeniden başlatınca Windows bunları açılışta silebilir. Bu silme kalıcıdır, Çöp Kutusu'na uğramaz" + (mode == Mode.Wipe ? " ve üzerine yazma yapılmaz." : "."), "Yeniden başlatınca sil")) return;
            int ok = 0, bad = 0;
            foreach (var r in roots) if (!o.Removed.Contains(r) && Fs.Get(r) != null) { if (Eraser.ScheduleAtRestart(r)) ok++; else bad++; }
            Ask.Tell(this, ok > 0 ? "Yeniden başlatınca silinecek" : "Sıraya alınamadı", ok + " öğe sıraya alındı" + (bad > 0 ? ", " + bad + " öğe alınamadı." : ".") + (ok > 0 ? " Yeniden başlatana kadar yerlerinde görünürler." : ""));
        }
    }

    abstract class Page : Panel
    {
        protected readonly MainForm main; protected readonly TableLayoutPanel grid;
        protected Page(MainForm m) { main = m; BackColor = Ui.Paper; grid = Grid(); Controls.Add(grid); }
        protected static TableLayoutPanel Grid()
        {
            var g = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Ui.Paper, Margin = new Padding(0) };
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); g.RowStyles.Add(new RowStyle(SizeType.AutoSize)); g.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); g.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return g;
        }
        protected static Panel Header(out Label title, out Label sub, Control right)
        {
            title = Ui.Text("", Ui.Title, Ui.Ink); sub = Ui.Text("", Ui.Body, Ui.Faded);
            title.AutoSize = false; title.AutoEllipsis = true; sub.AutoSize = false; sub.AutoEllipsis = true;
            var p = new Panel { Dock = DockStyle.Fill, Height = Ui.S(76), Margin = new Padding(0) };
            p.Controls.Add(title); p.Controls.Add(sub); if (right != null) p.Controls.Add(right);
            var t = title; var u = sub;
            p.Layout += (s, e) =>
            {
                int w = p.Width - (right == null ? 0 : right.Width + Ui.S(16));
                t.SetBounds(-Ui.S(4), 0, w, Ui.S(38)); u.SetBounds(0, Ui.S(40), p.Width, Ui.S(24)); if (right != null) right.Location = new Point(p.Width - right.Width, Ui.S(4));
            };
            return p;
        }
        protected static FlowLayoutPanel Row(params Control[] c)
        {
            var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), Dock = DockStyle.Fill, BackColor = Ui.Paper }; f.Controls.AddRange(c); return f;
        }
        protected static Panel Framed(Control c) { var p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(1), BackColor = Ui.Line, Margin = new Padding(0, 0, 0, Ui.S(14)) }; p.Controls.Add(c); return p; }
        public abstract void Lock(bool on);
    }

    class ProgramsPage : Page
    {
        readonly Rows list; readonly TextBox find; readonly Label title, sub; readonly Btn remove, force; readonly CheckBox restore;
        readonly TableLayoutPanel left; readonly Rows found; readonly Label ltitle, lsub; readonly ModePicker mode; readonly Btn clean, again, back; readonly System.Windows.Forms.Timer watch;
        List<Program> all = new List<Program>(); int sort = 0; bool desc;
        Program cur; string curFolder; bool loadedStore; int gone; Process proc; bool forced;

        public ProgramsPage(MainForm m) : base(m)
        {
            find = new TextBox { Width = Ui.S(230), Font = Ui.Body, Margin = new Padding(0, Ui.S(4), 0, 0), AccessibleName = "Program ara" };
            find.HandleCreated += (s, e) => Native.SendMessageW(find.Handle, 0x1501, (IntPtr)1, "Program ara"); find.TextChanged += (s, e) => Fill();
            grid.Controls.Add(Header(out title, out sub, find), 0, 0); title.Text = "Programlar";
            list = (Rows)Ui.List(false, "Program", 300, "Yayıncı", 200, "Sürüm", 120, "Boyut", -84, "Kurulum", 96);
            list.SelectedIndexChanged += (s, e) => Buttons(); list.DoubleClick += (s, e) => { if (remove.Enabled) Uninstall(); };
            list.ColumnClick += (s, e) => { if (sort == e.Column) desc = !desc; else { sort = e.Column; desc = e.Column >= 3; } Fill(); };
            grid.Controls.Add(Framed(list), 0, 1);
            remove = new Btn("Kaldır", Look.Accent, (s, e) => Uninstall()); force = new Btn("Zorla temizle", Look.Plain, (s, e) => Force());
            restore = new CheckBox { Text = "Önce Windows geri yükleme noktası oluştur", AutoSize = true, Margin = new Padding(Ui.S(10), Ui.S(7), 0, 0) };
            grid.Controls.Add(Row(remove, force, restore), 0, 2);

            left = Grid(); left.RowCount = 4; left.RowStyles.Add(new RowStyle(SizeType.AutoSize)); left.Visible = false; Controls.Add(left);
            left.Controls.Add(Header(out ltitle, out lsub, null), 0, 0);
            found = (Rows)Ui.List(true, "Artık", 420, "Neden listede", 330, "Boyut", -84); found.ItemChecked += (s, e) => CountChecked();
            left.Controls.Add(Framed(found), 0, 1);
            mode = new ModePicker(); mode.Margin = new Padding(0, 0, 0, Ui.S(10)); left.Controls.Add(mode, 0, 2);
            clean = new Btn("Seçilenleri temizle", Look.Accent, (s, e) => Clean()); again = new Btn("Artıkları tara", Look.Plain, (s, e) => Scan()); back = new Btn("Programlara dön", Look.Plain, (s, e) => CloseLeft());
            left.Controls.Add(Row(clean, again, back), 0, 3);
            watch = new System.Windows.Forms.Timer { Interval = 1000 }; watch.Tick += (s, e) => Watch();
            Buttons();
        }

        Program Sel { get { return list.SelectedItems.Count == 0 ? null : (Program)list.SelectedItems[0].Tag; } }
        void Buttons() { var p = Sel; remove.Enabled = p != null && !main.Busy; force.Enabled = p != null && !p.IsStore && !main.Busy; }
        public override void Lock(bool on) { Buttons(); again.Enabled = back.Enabled = mode.Enabled = !on; if (on) clean.Enabled = false; else CountChecked(); restore.Enabled = !on; }

        public void Reload()
        {
            List<Program> l = null; sub.Text = "Kurulu programlar okunuyor…";
            main.Start("Kurulu programlar okunuyor", false, j => l = Programs.Installed(), () =>
            {
                var store = all.FindAll(p => p.IsStore); all = l; all.AddRange(store); Fill(); LoadIcons();
                if (!loadedStore) { loadedStore = true; LoadStore(); }
            });
        }
        void LoadStore() // Mağaza listesi yavaş gelir, beklemeden arkadan eklenir
        {
            var t = new Thread(() => { var s = Programs.StoreApps(); try { BeginInvoke((Action)(() => { all.RemoveAll(p => p.IsStore); all.AddRange(s); Fill(); })); } catch { } }) { IsBackground = true }; t.Start();
        }
        readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        void LoadIcons()
        {
            var l = new List<Program>(all);
            var t = new Thread(() =>
            {
                foreach (var p in l)
                {
                    int i; string f = p.IconFile(out i); if (string.IsNullOrEmpty(p.Icon) || !File.Exists(f)) continue;
                    lock (icons) if (icons.ContainsKey(p.Icon)) continue;
                    Bitmap b = null; var h = new IntPtr[1];
                    try { if (Native.ExtractIconExW(f, i, h, null, 1) > 0 && h[0] != IntPtr.Zero) using (var ic = Icon.FromHandle(h[0])) b = ic.ToBitmap(); } catch { } finally { if (h[0] != IntPtr.Zero) Native.DestroyIcon(h[0]); }
                    if (b != null) lock (icons) icons[p.Icon] = b;
                }
                try { BeginInvoke((Action)Fill); } catch { }
            }) { IsBackground = true }; t.Start();
        }
        void Fill()
        {
            var keep = Sel; string q = find.Text.Trim(); var ci = new CultureInfo("tr-TR").CompareInfo;
            var show = all.FindAll(p => q == "" || ci.IndexOf(p.Name + " " + p.Publisher, q, CompareOptions.IgnoreCase) >= 0 || (p.Name + " " + p.Publisher).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            show.Sort((a, b) => { int r = sort == 3 ? a.Bytes.CompareTo(b.Bytes) : sort == 4 ? string.CompareOrdinal(a.Date, b.Date) : sort == 1 ? ci.Compare(a.Publisher, b.Publisher, CompareOptions.IgnoreCase) : sort == 2 ? string.CompareOrdinal(a.Version, b.Version) : 0; if (r == 0) r = ci.Compare(a.Name, b.Name, CompareOptions.IgnoreCase); else if (desc) r = -r; if (sort == 0 && desc) r = -r; return r; });
            list.BeginUpdate(); list.Items.Clear(); var im = list.SmallImageList; im.Images.Clear();
            foreach (var p in show)
            {
                Bitmap b = null; if (p.Icon != null) lock (icons) icons.TryGetValue(p.Icon, out b);
                im.Images.Add(Pad(b, p));
                string d = p.Date; if (d.Length == 10) d = d.Substring(8) + "." + d.Substring(5, 2) + "." + d.Substring(0, 4);
                var it = new ListViewItem(new[] { p.Name, p.Publisher, p.Version, p.Bytes > 0 ? Fmt.Size(p.Bytes) : "", p.IsStore ? "Mağaza" : d }, im.Images.Count - 1) { Tag = p };
                list.Items.Add(it); if (p == keep) { it.Selected = true; it.EnsureVisible(); }
            }
            list.EndUpdate(); list.Fit(); int st = all.FindAll(p => p.IsStore).Count;
            sub.Text = q != "" ? show.Count + " sonuç" : (all.Count - st) + " program" + (st > 0 ? " ve " + st + " Mağaza uygulaması kurulu" : " kurulu");
            Buttons();
        }
        static Bitmap Pad(Bitmap b, Program p)
        {
            int w = Ui.S(20), h = Ui.S(30); var r = new Bitmap(w, h);
            using (var g = Graphics.FromImage(r))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; var box = new Rectangle(0, (h - w) / 2, w, w);
                if (b != null) lock (b) g.DrawImage(b, box);
                else { box.Width--; box.Height--; using (var path = Shape.Round(box, Ui.S(4))) using (var br = new SolidBrush(p.IsStore ? Ui.Accent : Ui.Root)) g.FillPath(br, path); using (var f = new Font("Segoe UI Semibold", 8f)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(p.Name.Substring(0, 1).ToUpperInvariant(), f, Brushes.White, new RectangleF(0, (h - w) / 2, w, w), sf); }
            }
            return r;
        }

        void Uninstall()
        {
            var p = Sel; if (p == null || main.Busy) return;
            string body = p.IsStore ? "Windows bu Mağaza uygulamasını verileriyle birlikte kaldırır." : "Önce programın kendi kaldırıcısı açılır. O bitince kalan klasör, kısayol ve kayıtlar aranır; neyin silineceğini sen seçersin.";
            if (p.IsShared) body += "\n\nDikkat: Bu bir paylaşılan bileşen veya sürücü olabilir. Başka programlar ona ihtiyaç duyuyorsa çalışmaz hale gelir.";
            if (!Ask.Show(this, p.Name + " kaldırılsın mı?", body, "Kaldır", p.IsShared)) return;
            if (!restore.Checked) { Go(p); return; }
            bool ok = false;
            main.Start("Geri yükleme noktası oluşturuluyor", false, j => ok = Programs.RestorePoint("Kökten: " + p.Name + " kaldırılmadan önce"), () =>
            {
                if (ok || Ask.Show(this, "Geri yükleme noktası oluşturulamadı", "Sistem Koruması kapalı olabilir ya da son 24 saatte zaten bir nokta oluşturulmuş olabilir.", "Yine de kaldır")) Go(p);
            });
        }
        void Go(Program p)
        {
            if (p.IsStore)
            {
                bool ok = false;
                main.Start(p.Name + " kaldırılıyor", false, j => ok = Programs.RemoveStoreApp(p), () =>
                {
                    if (ok) { all.Remove(p); Fill(); var s = Session.Begin(p.Name + " kaldırıldı (Mağaza)"); s.Save(); Ask.Tell(this, p.Name + " kaldırıldı", "Uygulamanın verileri de silindi."); }
                    else Ask.Tell(this, "Kaldırılamadı", "Windows bu uygulamayı kaldırmayı reddetti. Uygulama açıksa kapatıp yeniden dene.");
                });
                return;
            }
            OpenLeft(p, false);
            try { proc = Programs.StartUninstaller(p); }
            catch (Exception x)
            {
                watch.Stop(); lsub.Text = "Kaldırıcı açılamadı."; bool missing = x is FileNotFoundException;
                if (Ask.Show(this, missing ? "Programın kaldırıcısı yok" : "Kaldırıcı açılamadı", (missing ? "Kaldırma dosyası silinmiş. Program büyük olasılıkla yarım kalmış. " : x.Message + "\n\n") + "İstersen programın klasörünü ve kayıtlarını Kökten doğrudan bulsun.", "Kalanları bul")) { forced = true; Scan(); } else CloseLeft();
                return;
            }
            lsub.Text = "Programın kendi kaldırıcısı açıldı. Bitirdiğinde artıklar kendiliğinden aranacak."; gone = 0; watch.Start();
        }
        void Force()
        {
            var p = Sel; if (p == null) return;
            if (!Ask.Show(this, p.Name + " zorla temizlensin mi?", "Programın kendi kaldırıcısı çalıştırılmaz; klasörü ve kayıtları doğrudan silinir. Bunu yalnızca normal kaldırma işe yaramadığında kullan.\n\nSonraki adımda neyin silineceğini göreceksin.", "Kalanları bul", true)) return;
            OpenLeft(p, true); Scan();
        }
        void OpenLeft(Program p, bool f)
        {
            cur = p; forced = f; curFolder = p.Folder(); ltitle.Text = p.Name; found.Items.Clear(); clean.Text = "Seçilenleri temizle"; clean.Enabled = false; again.Text = "Artıkları tara"; again.Fit(); left.Visible = true; grid.Visible = false; left.BringToFront();
        }
        void CloseLeft() { watch.Stop(); left.Visible = false; grid.Visible = true; cur = null; Reload(); }

        void Watch()
        {
            if (main.Busy || cur == null) return;
            if (!cur.StillRegistered()) { if (++gone >= 4) { watch.Stop(); Scan(); } return; }
            bool exited = true; try { exited = proc == null || proc.HasExited; } catch { }
            if (exited) lsub.Text = "Program hâlâ kurulu görünüyor. Kaldırıcı açıksa bitmesini bekle; iptal ettiysen programlara dönebilirsin.";
        }

        void Scan()
        {
            if (cur == null || main.Busy) return;
            if (!forced && cur.StillRegistered())
            {
                if (!Ask.Show(this, "Program hâlâ kurulu", "Windows'a göre " + cur.Name + " kaldırılmamış. Devam edersen programın kendisi de listeye girer.", "Yine de tara", true)) return;
                forced = true;
            }
            watch.Stop(); List<Leftover> r = null; bool cut = false;
            main.Start("Artıklar aranıyor:", true, j => { r = new LeftoverScanner(cur, curFolder, Programs.Installed()).Scan(j); cut = j.Cancelled; }, () => Show(r, cut));
        }

        static readonly string[] groups = { "Klasörler", "Kısayollar", "Kayıt defteri anahtarları", "Açılışta başlayanlar", "Hizmetler", "Zamanlanmış görevler" };
        void Show(List<Leftover> r, bool cut)
        {
            found.BeginUpdate(); found.Items.Clear(); found.Groups.Clear();
            foreach (var g in groups) found.Groups.Add(new ListViewGroup(g));
            long b = 0;
            foreach (var l in r) { b += l.Bytes; found.Items.Add(new ListViewItem(new[] { l.Text, l.Why, l.Bytes > 0 ? Fmt.Size(l.Bytes) : "" }) { Tag = l, Checked = l.Sure, Group = found.Groups[(int)l.Kind], ToolTipText = l.Text, ForeColor = l.Sure ? Ui.Ink : Ui.Faded }); }
            found.EndUpdate(); found.Fit(); again.Text = "Yeniden tara"; again.Fit();
            int unsure = r.FindAll(x => !x.Sure).Count;
            lsub.Text = r.Count == 0 ? (cut ? "Tarama durduruldu." : "Artık bulunamadı, program temiz kaldırılmış.") : (cut ? "Tarama yarıda kesildi. " : "") + r.Count + " artık bulundu, " + Fmt.Size(b) + "." + (unsure > 0 ? " Emin olunamayan " + unsure + " tanesi işaretsiz." : "");
            CountChecked();
        }
        void CountChecked() { int n = found.CheckedItems.Count; clean.Text = n > 0 ? n + " öğeyi temizle" : "Seçilenleri temizle"; clean.Enabled = n > 0 && !main.Busy; }

        void Clean()
        {
            var pick = new List<Leftover>(); int un = 0, regs = 0; long b = 0;
            foreach (ListViewItem i in found.CheckedItems) { var l = (Leftover)i.Tag; pick.Add(l); if (!l.Sure) un++; if (l.Kind > Kind.Shortcut) regs++; b += l.Bytes; }
            var m = mode.Mode;
            string body = (pick.Count - regs > 0 ? (pick.Count - regs) + " klasör ve kısayol (" + Fmt.Size(b) + ") " + (m == Mode.Recycle ? "Çöp Kutusu'na taşınır." : m == Mode.Delete ? "kalıcı olarak silinir." : "üzerine yazılarak silinir.") : "")
                + (regs > 0 ? "\n" + regs + " kayıt ve ayar silinir; önce yedekleri alınır." : "") + (un > 0 ? "\n\nEmin olunamayan " + un + " öğeyi de seçtin. Başka programlara ait olmadığını kontrol et." : "");
            if (!Ask.Show(this, pick.Count + " öğe temizlensin mi?", body.Trim(), "Temizle", m != Mode.Recycle || un > 0, m == Mode.Recycle || pick.Count == regs ? null : "Dosyaların geri alınamayacağını anladım")) return;
            Outcome o = null; var roots = new List<string>(); var h = main.Handle; string name = cur.Name;
            foreach (var l in pick) if (l.Kind <= Kind.Shortcut) roots.Add(l.Path);
            main.Start("Temizleniyor:", true, j =>
            {
                var s = Session.Begin(name + " artıkları temizlendi");
                try
                {
                    // Hizmet ve görevler önce: dosyaları kilitli tutabilirler
                    var ro = new Outcome();
                    foreach (var l in pick) if (l.Kind == Kind.Service || l.Kind == Kind.Task) { if (j.Cancelled) break; RegCleaner.Remove(l, s, ro); }
                    o = new Eraser(m, j, h).Run(roots);
                    foreach (var l in pick) if (l.Kind == Kind.RegKey || l.Kind == Kind.RegValue) { if (j.Cancelled) break; j.Report(l.Path, -1); RegCleaner.Remove(l, s, ro); }
                    o.Done += ro.Done; o.Settings = ro.Done; o.Failures.AddRange(ro.Failures); o.Cancelled |= j.Cancelled;
                }
                finally { if (o != null) FilesPage.WriteLog(s, o, m); s.Save(); }
            }, () =>
            {
                main.Finish(o, roots, m, "Temizlendi");
                if (cur == null) return;
                List<Leftover> r = null; bool cut = false;
                main.Start("Son durum denetleniyor:", true, j => { r = new LeftoverScanner(cur, curFolder, Programs.Installed()).Scan(j); cut = j.Cancelled; }, () => { Show(r, cut); if (r.Count == 0 && !cut) lsub.Text = "Tertemiz. Bu programdan iz kalmadı."; });
            });
        }
    }

    class FilesPage : Page
    {
        class Item { public string Path; public long Files, Bytes; public bool Dir, Counted; public string Note = ""; }
        readonly Rows list; readonly Label title, sub, empty; readonly ModePicker mode; readonly Btn erase, addf, addd, drop; readonly List<Item> items = new List<Item>(); readonly Label ssd;

        public FilesPage(MainForm m) : base(m)
        {
            addf = new Btn("Dosya ekle", Look.Plain, (s, e) => { using (var d = new OpenFileDialog { Multiselect = true, Title = "Silinecek dosyaları seç", DereferenceLinks = false, CheckFileExists = true }) if (d.ShowDialog(this) == DialogResult.OK) AddPaths(d.FileNames); });
            addd = new Btn("Klasör ekle", Look.Plain, (s, e) => { using (var d = new FolderBrowserDialog { Description = "Silinecek klasörü seç", ShowNewFolderButton = false }) if (d.ShowDialog(this) == DialogResult.OK) AddPaths(new[] { d.SelectedPath }); });
            var r = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) }; r.Controls.Add(addf); r.Controls.Add(addd);
            grid.RowCount = 5; grid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(Header(out title, out sub, r), 0, 0); title.Text = "Dosya ve klasör";
            list = (Rows)Ui.List(false, "Silinecek", 420, "Dosya", -76, "Boyut", -84, "Not", 270); list.MultiSelect = true; list.SelectedIndexChanged += (s, e) => Buttons();
            list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) TakeOut(); };
            empty = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Ui.Faded, BackColor = Ui.Paper, Text = "Silmek istediğin dosya ve klasörleri buraya sürükle\nya da yukarıdaki düğmelerle ekle." };
            var f = Framed(list); f.Controls.Add(empty); empty.BringToFront(); grid.Controls.Add(f, 0, 1);
            mode = new ModePicker(); mode.Margin = new Padding(0, 0, 0, Ui.S(4)); mode.Changed += Buttons; grid.Controls.Add(mode, 0, 2);
            ssd = Ui.Text("", Ui.Small, Ui.Danger); ssd.Margin = new Padding(0, Ui.S(4), 0, Ui.S(4)); ssd.MaximumSize = new Size(Ui.S(780), 0); grid.Controls.Add(ssd, 0, 3);
            erase = new Btn("Sil", Look.Danger, (s, e) => Erase()); drop = new Btn("Listeden çıkar", Look.Plain, (s, e) => TakeOut());
            var br = Row(erase, drop); br.Margin = new Padding(0, Ui.S(6), 0, 0); grid.Controls.Add(br, 0, 4); Buttons();
        }
        public override void Lock(bool on) { addf.Enabled = addd.Enabled = mode.Enabled = !on; Buttons(); }

        void Buttons()
        {
            if (erase == null) return;
            long f = 0, b = 0; foreach (var i in items) { f += i.Files; b += i.Bytes; }
            erase.Text = items.Count > 0 ? items.Count + " öğeyi sil" : "Sil"; erase.Enabled = items.Count > 0 && !main.Busy; drop.Enabled = list.SelectedItems.Count > 0 && !main.Busy;
            empty.Visible = items.Count == 0; sub.Text = items.Count == 0 ? "Eklemek silmez; silmeden önce sana sorulur." : f + " dosya, " + Fmt.Size(b);
            string t = "";
            if (mode.Mode == Mode.Wipe) foreach (var i in items) if (Native.IsSsd(i.Path) != false) { t = "SSD ve USB belleklerde üzerine yazmak eski verinin yok olduğunu garanti etmez. Kesin gizlilik için diskin BitLocker ile şifreli olması gerekir."; break; }
            ssd.Text = t;
        }

        public void AddPaths(IEnumerable<string> paths)
        {
            var bad = new List<string>(); var fresh = new List<Item>();
            foreach (var raw in paths)
            {
                string why, p = Guard.Normalize(raw, out why); if (p != null) why = Guard.Check(p);
                if (why == null && Fs.Get(p) == null) why = "Bulunamadı.";
                if (why != null) { bad.Add(MainForm.Trim(raw) + "\n    " + why); continue; }
                if (items.Exists(x => Guard.Under(p, x.Path))) continue;
                items.RemoveAll(x => Guard.Under(x.Path, p));
                var e = Fs.Get(p); var it = new Item { Path = p, Dir = e.IsDir }; if (e.IsLink) it.Note = "Bağlantı: yalnızca kendisi silinir"; items.Add(it); fresh.Add(it);
            }
            Fill();
            Action after = () => { if (bad.Count > 0) { int n = bad.Count; if (n > 6) { bad.RemoveRange(6, n - 6); bad.Add("… ve " + (n - 6) + " öğe daha"); } Ask.Tell(this, n == 1 ? "Bu öğe silinemez" : n + " öğe silinemez", string.Join("\n", bad.ToArray())); } };
            if (fresh.Count == 0) { after(); return; }
            main.Start("Boyut hesaplanıyor", true, j =>
            {
                var progs = Programs.Installed(); string od = Environment.GetEnvironmentVariable("OneDrive");
                foreach (var i in fresh)
                {
                    Fs.Measure(i.Path, ref i.Files, ref i.Bytes, () => j.Cancelled); i.Counted = !j.Cancelled; if (i.Note != "") continue;
                    foreach (var p in progs) { string f = p.Folder(); if (f != null && (Guard.Under(f, i.Path) || Guard.Under(i.Path, f))) { i.Note = p.Name + " kurulu: önce Programlar'dan kaldır"; break; } }
                    if (i.Note == "" && !string.IsNullOrEmpty(od) && Guard.Under(i.Path, od)) i.Note = "OneDrive: buluttan ve diğer cihazlardan da silinir";
                }
            }, () => { Fill(); after(); });
        }
        void Fill()
        {
            list.BeginUpdate(); list.Items.Clear();
            foreach (var i in items) list.Items.Add(new ListViewItem(new[] { i.Path, i.Dir ? i.Files.ToString() : "", Fmt.Size(i.Bytes) + (i.Counted ? "" : "+"), i.Note }) { Tag = i, ToolTipText = i.Path });
            list.EndUpdate(); list.Fit(); Buttons();
        }
        void TakeOut() { if (main.Busy) return; foreach (ListViewItem i in list.SelectedItems) items.Remove((Item)i.Tag); Fill(); }

        void Erase()
        {
            var m = mode.Mode; long f = 0, b = 0; var paths = new List<string>(); var warn = new List<string>();
            foreach (var i in items) { f += i.Files; b += i.Bytes; paths.Add(i.Path); if (i.Note != "" && !warn.Contains(i.Note)) warn.Add(i.Note); }
            var names = new List<string>(); foreach (var p in paths) { if (names.Count == 5) { names.Add("… ve " + (paths.Count - 5) + " öğe daha"); break; } names.Add(MainForm.Trim(p)); }
            string body = string.Join("\n", names.ToArray()) + "\n\nToplam " + f + " dosya, " + Fmt.Size(b) + "." + (warn.Count > 0 ? "\n\n" + string.Join("\n", warn.ToArray()) : "");
            string t = m == Mode.Recycle ? " öğe Çöp Kutusu'na taşınsın mı?" : m == Mode.Delete ? " öğe kalıcı olarak silinsin mi?" : " öğe üzerine yazılarak silinsin mi?";
            if (!Ask.Show(this, paths.Count + t, body, m == Mode.Recycle ? "Taşı" : "Sil", m != Mode.Recycle, m == Mode.Recycle ? null : "Geri alınamayacağını anladım")) return;
            Outcome o = null; var h = main.Handle;
            main.Start("Siliniyor:", true, j =>
            {
                var s = Session.Begin(paths.Count + " öğe " + (m == Mode.Recycle ? "Çöp Kutusu'na taşındı" : m == Mode.Delete ? "kalıcı silindi" : "üzerine yazılarak silindi"));
                try { o = new Eraser(m, j, h).Run(paths); } finally { if (o != null) WriteLog(s, o, m); s.Save(); }
            }, () =>
            {
                items.RemoveAll(x => o.Removed.Contains(x.Path) || Fs.Get(x.Path) == null); Fill();
                main.Finish(o, paths, m, m == Mode.Recycle ? "Çöp Kutusu'na taşındı" : "Silindi");
            });
        }

        public static void WriteLog(Session s, Outcome o, Mode m)
        {
            // Üzerine yazarak silmede dosya adları da iz sayılır, geçmişe yazılmaz
            if (m == Mode.Wipe) s.Log(o.Removed.Count + " öğe silindi (adları gizlilik için yazılmadı)"); else foreach (var p in o.Removed) s.Log("Silindi: " + p);
            foreach (var f in o.Failures) s.Log("Silinemedi: " + (m == Mode.Wipe ? "(ad gizli)" : f.Path) + "  " + f.Why);
            foreach (var n in o.Notes) s.Log(n);
            s.Log("Toplam: " + o.Files + " dosya, " + Fmt.Size(o.Bytes) + (o.Cancelled ? " (durduruldu)" : ""));
        }
    }

    class HistoryPage : Page
    {
        readonly Rows list; readonly TextBox detail; readonly Label title, sub; readonly Btn undo, open, clear;
        public HistoryPage(MainForm m) : base(m)
        {
            grid.Controls.Add(Header(out title, out sub, null), 0, 0); title.Text = "Geçmiş";
            list = (Rows)Ui.List(false, "İşlem", 380, "Tarih", 140, "Kayıt yedeği", -110); list.SelectedIndexChanged += (s, e) => Pick();
            detail = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Ui.Mist, ForeColor = Ui.Ink, Font = Ui.Small, WordWrap = true, AccessibleName = "Ayrıntı" };
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) }; t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 58)); t.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            var dp = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Mist, Padding = new Padding(Ui.S(12)), Margin = new Padding(0, 0, 0, Ui.S(14)) }; dp.Controls.Add(detail);
            t.Controls.Add(Framed(list), 0, 0); t.Controls.Add(dp, 0, 1); grid.Controls.Add(t, 0, 1);
            undo = new Btn("Kayıt yedeğini geri yükle", Look.Accent, (s, e) => Undo()); open = new Btn("Yedek klasörünü aç", Look.Plain, (s, e) => { if (Sel != null) Process.Start("explorer.exe", "\"" + Sel.Dir + "\""); });
            clear = new Btn("Geçmişi temizle", Look.Plain, (s, e) => { if (Ask.Show(this, "Geçmiş temizlensin mi?", "Kayıt defteri yedekleri de silinir; eski temizlikleri geri alamazsın.", "Temizle", true)) { try { Store.Clear(); } catch (Exception x) { Ask.Tell(this, "Temizlenemedi", x.Message); } Reload(); } });
            grid.Controls.Add(Row(undo, open, clear), 0, 2);
        }
        Session Sel { get { return list.SelectedItems.Count == 0 ? null : (Session)list.SelectedItems[0].Tag; } }
        public override void Lock(bool on) { list.Enabled = !on; Pick(); }
        public void Reload()
        {
            list.Items.Clear(); foreach (var s in Store.All()) { int n = s.RegFiles().Length; list.Items.Add(new ListViewItem(new[] { s.Title, s.When.ToString("dd.MM.yyyy HH:mm"), n > 0 ? n.ToString() : "" }) { Tag = s }); }
            list.Fit(); sub.Text = list.Items.Count == 0 ? "Henüz bir şey silmedin. Silinenler ve kayıt yedekleri burada listelenir." : "Çöp Kutusu'na taşınanları Windows'un Çöp Kutusu'ndan geri alabilirsin.";
            if (list.Items.Count > 0) list.Items[0].Selected = true; Pick();
        }
        void Pick()
        {
            var s = Sel; bool b = main.Busy; undo.Enabled = s != null && s.RegFiles().Length > 0 && !b; open.Enabled = s != null; clear.Enabled = list.Items.Count > 0 && !b;
            try { detail.Text = s == null ? "" : File.ReadAllText(Path.Combine(s.Dir, "kayit.txt")); } catch { detail.Text = ""; }
        }
        void Undo()
        {
            var s = Sel; if (s == null || !Ask.Show(this, "Kayıt yedeği geri yüklensin mi?", "Bu temizlikte silinen kayıt defteri anahtarları eski yerine döner. Dosyalar geri gelmez.", "Geri yükle")) return;
            int ok = 0, n = 0;
            main.Start("Geri yükleniyor", false, j => { foreach (var f in s.RegFiles()) { n++; if (Run.Hidden(Run.Sys("reg.exe"), "import \"" + f + "\"", 30000) == 0) ok++; } }, () => Ask.Tell(this, ok == n ? "Geri yüklendi" : "Bir kısmı geri yüklenemedi", ok + " / " + n + " yedek geri yüklendi."));
        }
    }
}
