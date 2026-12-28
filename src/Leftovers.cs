using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Kokten
{
    enum Kind { Folder, Shortcut, RegKey, RegValue, Service, Task }

    class Leftover
    {
        public Kind Kind; public string Path; public string Value; public bool Sure; public string Why; public long Bytes;
        public string Text { get { return Kind == Kind.Service ? "Hizmet: " + Path : Kind == Kind.Task ? "Görev: " + Path : Value == null ? Path : Path + "  [" + Value + "]"; } }
    }

    // Kaldırılan programdan kalanları arar. Yalnızca tam ad eşleşmesi veya programın kendi klasörünü
    // gösteren kayıtlar "kesin" sayılır; şüpheli olanlar işaretsiz gelir.
    class LeftoverScanner
    {
        static readonly StringComparison IC = StringComparison.OrdinalIgnoreCase;
        static readonly HashSet<string> generic = new HashSet<string> { "", "microsoft", "windows", "google", "intel", "amd", "nvidia", "adobe", "oracle", "java", "common",
            "commonfiles", "temp", "update", "updater", "setup", "install", "installer", "uninstall", "tools", "data", "app", "apps", "application", "system", "programs", "program", "packages",
            "cache", "config", "launcher", "client", "server", "service", "desktop", "documents", "downloads", "local", "roaming", "user", "users", "default", "public", "software",
            "driver", "drivers", "runtime", "help", "helper", "game", "games", "player", "editor", "browser", "studio", "icon", "main", "bin", "lib", "logs", "crashdumps", "files", "home", "pro", "free" };

        readonly Program prog; readonly List<Program> others; readonly List<Leftover> found = new List<Leftover>();
        readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly string full, brief, exe, pub, pub1, folder; readonly bool shareName, sharePub, microsoft;
        readonly List<string> otherFolders = new List<string>(); bool trusted; // kurulum klasörünün bu programa ait olduğundan emin miyiz

        // folder kaldırmadan önce belirlenmelidir (kaldırıcı kayıtları sildikten sonra da bilinir)
        public LeftoverScanner(Program p, string folder, IEnumerable<Program> installed)
        {
            prog = p; this.folder = folder;
            others = new List<Program>();
            foreach (var o in installed) if (!o.IsStore && !(o.RegPath == p.RegPath && o.Hive == p.Hive)) others.Add(o);
            full = Norm(p.Name); pub = NormPub(p.Publisher); pub1 = Norm((Regex.Split(p.Publisher.Trim(), @"[\s,]+"))[0]);
            string pre = full.StartsWith(pub) && pub.Length > 1 ? pub : full.StartsWith(pub1) && pub1.Length > 2 ? pub1 : "";
            brief = full.Substring(pre.Length);
            string f = p.IconFile();
            exe = f != null && f.EndsWith(".exe", IC) ? Norm(Path.GetFileNameWithoutExtension(f)) : "";
            if (exe.StartsWith("unins")) exe = "";
            microsoft = pub1 == "microsoft";
            foreach (var o in others)
            {
                string of = o.Folder(); if (of != null) otherFolders.Add(of);
                if (Norm(o.Name) == full) shareName = true;
                if (pub.Length > 0 && NormPub(o.Publisher) == pub) sharePub = true;
            }
        }

        public static string Norm(string s)
        {
            if (s == null) return "";
            s = Regex.Replace(s, @"\([^)]*\)", " ");
            s = Regex.Replace(s, @"\b(x64|x86|amd64|arm64|64[- ]?bit|32[- ]?bit)\b", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            s = Regex.Replace(s, @"(?<![\w])v?\d+(\.\d+)+\S*", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            s = Regex.Replace(s, @"\s(version|sürüm)\s*$", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c) || c == '+' || c == '#') sb.Append(c);
            return sb.ToString();
        }
        static string NormPub(string s)
        {
            return Norm(Regex.Replace(s ?? "", @"\b(inc|incorporated|ltd|limited|llc|l\.l\.c|corp|corporation|company|co|gmbh|ag|bv|b\.v|sa|s\.a|srl|foundation|software|technologies|team|a\.ş|aş|şti|yazılım)\b\.?", " ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        }

        // 2 = kesin, 1 = olası, 0 = ilgisiz
        int Match(string name, bool inPublisher)
        {
            string n = Norm(name);
            if (n.Length < 2) return 0;
            int r = 0;
            if (n == full && (n.Length >= 3 || inPublisher)) r = generic.Contains(n) ? 0 : 2;
            else if (n == brief && brief.Length >= 2 && inPublisher) r = generic.Contains(n) ? 1 : 2;
            else if (generic.Contains(n)) return 0;
            else if (n == brief && brief.Length >= 4) r = 1;
            else if (n == exe && exe.Length >= 4) r = 1;
            if (r == 2 && (shareName || microsoft || (full == pub && sharePub))) r = 1;
            return r;
        }
        bool IsPublisher(string name)
        {
            string n = Norm(name);
            return n.Length > 1 && n != full && (n == pub || n == pub1);
        }

        void Add(Kind k, string path, string value, bool sure, string why)
        {
            if (seen.Add(k + "|" + path + "|" + value)) found.Add(new Leftover { Kind = k, Path = path, Value = value, Sure = sure, Why = why });
        }

        // Klasör kurulu başka bir programı barındırıyorsa listeye hiç girmez
        bool HoldsOther(string dir)
        {
            foreach (var f in otherFolders) if (Guard.Under(f, dir)) return true;
            return false;
        }
        bool InsideOther(string dir)
        {
            foreach (var f in otherFolders) if (Guard.Under(dir, f)) return true;
            return false;
        }

        void AddFolder(string dir, bool sure, string why)
        {
            string x; string p = Guard.Normalize(dir, out x);
            if (p == null || Guard.Check(p) != null || HoldsOther(p)) return;
            var e = Fs.Get(p); if (e == null || !e.IsDir) return;
            foreach (var f in found) if (f.Kind == Kind.Folder && Guard.Under(p, f.Path)) return;
            if (InsideOther(p)) { sure = false; why = "Kurulu başka bir programın klasöründe duruyor"; }
            Add(Kind.Folder, p, null, sure, why);
        }

        bool InFolder(string file)
        {
            if (!trusted || string.IsNullOrEmpty(file)) return false;
            string f = Environment.ExpandEnvironmentVariables(file).Trim().Trim('"');
            if (f.StartsWith(@"\??\")) f = f.Substring(4);
            return Guard.Under(f, folder) && f.Length > folder.Length && !InsideOther(f);
        }

        public List<Leftover> Scan(Job job)
        {
            job.Report("Program klasörü", 0, true);
            string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), rad = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var standard = new List<string>();
            foreach (var v in new[] { "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432" }) { string e = Environment.GetEnvironmentVariable(v); if (e != null && !standard.Contains(e)) standard.Add(e); }
            standard.Add(Path.Combine(lad, "Programs"));

            if (folder != null)
            {
                bool named = Match(Path.GetFileName(folder), true) > 0;
                bool home = false; foreach (var s in standard) if (Guard.Under(folder, s)) home = true;
                bool sure = (named || (home && !string.IsNullOrEmpty(prog.InstallLocation))) && !IsPublisher(Path.GetFileName(folder));
                trusted = sure;
                AddFolder(folder, sure, sure ? "Programın kurulu olduğu klasör" : "Kurulum klasörü gibi görünüyor, içinde başka dosyalar olabilir");
            }

            var roots = new List<string>(standard) { pd, rad, lad, Path.Combine(Path.GetDirectoryName(lad), "LocalLow") };
            int i = 0;
            foreach (var root in roots)
            {
                if (job.Cancelled) return found;
                job.Report(root, 0.1 + 0.4 * i++ / roots.Count, true);
                foreach (var e in Fs.TryList(root))
                {
                    if (!e.IsDir || e.IsLink) continue;
                    int m = Match(e.Name, false);
                    if (m > 0) { AddFolder(e.Path, m == 2, m == 2 ? "Klasör adı programla aynı" : "Adı benziyor, başka programın olabilir"); continue; }
                    if (!IsPublisher(e.Name)) continue;
                    var kids = Fs.TryList(e.Path); int hit = 0;
                    foreach (var k in kids)
                    {
                        int km = k.IsDir && !k.IsLink ? Match(k.Name, true) : 0;
                        if (km > 0) { hit++; AddFolder(k.Path, km == 2, km == 2 ? "Yayıncı klasöründe, adı programla aynı" : "Adı benziyor, başka programın olabilir"); }
                    }
                    if (kids.Count == 0) { AddFolder(e.Path, !microsoft && !generic.Contains(Norm(e.Name)), "Yayıncının klasörü, içi boş"); continue; }
                    if (hit == 0 && !sharePub && !microsoft && !generic.Contains(Norm(e.Name)))
                        AddFolder(e.Path, false, "Yayıncının klasörü, başka ürünlerin verisi de olabilir");
                }
            }

            job.Report("Kısayollar", 0.55, true); Shortcuts(pd, rad);
            if (job.Cancelled) return found;
            job.Report("Kayıt defteri", 0.65, true); RegistryKeys();
            if (job.Cancelled) return found;
            job.Report("Hizmetler ve görevler", 0.8, true); Services(); Tasks();

            int n = 0;
            foreach (var f in found)
            {
                if (job.Cancelled) return found;
                if (f.Kind != Kind.Folder && f.Kind != Kind.Shortcut) continue;
                job.Report("Boyutlar hesaplanıyor", 0.85 + 0.15 * n++ / found.Count, true);
                long c = 0; Fs.Measure(f.Path, ref c, ref f.Bytes, () => job.Cancelled);
            }
            found.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.Sure != b.Sure ? (a.Sure ? -1 : 1) : string.Compare(a.Path, b.Path, IC));
            return found;
        }

        void Shortcuts(string pd, string rad)
        {
            string common = Path.Combine(pd, @"Microsoft\Windows\Start Menu\Programs"), mine = Path.Combine(rad, @"Microsoft\Windows\Start Menu\Programs");
            foreach (var root in new[] { common, mine })
                foreach (var e in Fs.TryList(root))
                {
                    if (!e.IsDir || e.IsLink) { Link(e); continue; }
                    var kids = Fs.TryList(e.Path);
                    int alive = 0; foreach (var k in kids) if (!DeadLink(k)) alive++;
                    int m = Match(e.Name, false);
                    if (m == 2 && alive == 0) { AddFolder(e.Path, true, "Başlat menüsü klasörü, kısayolları artık çalışmıyor"); continue; }
                    foreach (var k in kids) if (!k.IsDir) Link(k);
                }
            foreach (var d in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Path.Combine(rad, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar") })
                if (!string.IsNullOrEmpty(d)) foreach (var e in Fs.TryList(d)) if (!e.IsDir) Link(e);
        }
        bool DeadLink(Entry e)
        {
            if (e.IsDir || !e.Name.EndsWith(".lnk", IC)) return e.Name.Equals("desktop.ini", IC) || e.Name.EndsWith(".url", IC);
            string t = Lnk.Target(e.Path);
            return !string.IsNullOrEmpty(t) && (InFolder(t) || !File.Exists(t) && !Directory.Exists(t));
        }
        void Link(Entry e)
        {
            if (!e.Name.EndsWith(".lnk", IC)) return;
            string t = Lnk.Target(e.Path); if (string.IsNullOrEmpty(t)) return;
            if (Guard.Check(e.Path) != null) return;
            if (InFolder(t)) Add(Kind.Shortcut, e.Path, null, true, "Programın klasörünü gösteriyor");
            else if (Match(Path.GetFileNameWithoutExtension(e.Name), false) == 2 && !File.Exists(t) && !Directory.Exists(t) && !t.StartsWith(@"\\"))
                Add(Kind.Shortcut, e.Path, null, true, "Hedefi artık yok");
        }

        void AddKey(string hive, string sub, bool sure, string why)
        {
            if (Guard.CheckReg(hive, sub) != null) return;
            Add(Kind.RegKey, hive + "\\" + sub, null, sure, why);
        }

        void RegistryKeys()
        {
            if (prog.RegPath != null && prog.StillRegistered()) AddKey(prog.Hive, prog.RegPath, true, "Programlar listesindeki kaydı");
            foreach (var hive in new[] { "HKCU", "HKLM" })
                foreach (var sw in new[] { "Software", @"Software\WOW6432Node" })
                {
                    foreach (var n in Subs(hive, sw))
                    {
                        int m = Match(n, false); string p = sw + "\\" + n;
                        if (m > 0) { AddKey(hive, p, m == 2, m == 2 ? "Anahtar adı programla aynı" : "Adı benziyor, başka programın olabilir"); continue; }
                        if (!IsPublisher(n) || Guard.CheckReg(hive, p) != null) continue;
                        foreach (var k in Subs(hive, p)) { int km = Match(k, true); if (km > 0) AddKey(hive, p + "\\" + k, km == 2, "Yayıncı anahtarında, adı " + (km == 2 ? "programla aynı" : "benziyor")); }
                    }
                    string cv = sw + @"\Microsoft\Windows\CurrentVersion\";
                    foreach (var n in Subs(hive, cv + "App Paths"))
                        using (var k = Open(hive, cv + "App Paths\\" + n)) if (k != null && InFolder(Reg.S(k, ""))) AddKey(hive, cv + "App Paths\\" + n, true, "Programın klasörünü gösteriyor");
                    foreach (var run in new[] { "Run", "RunOnce" })
                        using (var k = Open(hive, cv + run))
                            if (k != null) foreach (var v in k.GetValueNames())
                                    if (v != "" && InFolder(Programs.SplitExe(Reg.S(k, v)))) Add(Kind.RegValue, hive + "\\" + cv + run, v, true, "Windows açılışında programı başlatıyor");
                }
        }
        static RegistryKey Open(string hive, string p) { try { return Reg.Root(hive).OpenSubKey(p); } catch { return null; } }
        static string[] Subs(string hive, string p) { using (var k = Open(hive, p)) return k == null ? new string[0] : k.GetSubKeyNames(); }

        void Services()
        {
            const string b = @"SYSTEM\CurrentControlSet\Services";
            foreach (var n in Subs("HKLM", b))
                using (var k = Open("HKLM", b + "\\" + n))
                {
                    if (k == null) continue;
                    var t = k.GetValue("Type"); if (!(t is int) || ((int)t & 0x30) == 0) continue; // sürücülere dokunma
                    if (InFolder(Programs.SplitExe(Reg.S(k, "ImagePath")))) Add(Kind.Service, n, null, true, "Programın klasöründen çalışan hizmet");
                }
        }

        void Tasks()
        {
            string root = Path.Combine(Environment.SystemDirectory, "Tasks");
            var q = new Queue<string>(); q.Enqueue(root);
            while (q.Count > 0)
                foreach (var e in Fs.TryList(q.Dequeue()))
                {
                    if (e.IsLink) continue;
                    if (e.IsDir) { if (!e.Path.Equals(root + @"\Microsoft", IC)) q.Enqueue(e.Path); continue; }
                    try
                    {
                        var m = Regex.Match(File.ReadAllText(e.Path), @"<Command>\s*(.*?)\s*</Command>", RegexOptions.Singleline);
                        if (m.Success && InFolder(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value))) Add(Kind.Task, e.Path.Substring(root.Length), null, true, "Programı zamanlanmış olarak çalıştırıyor");
                    }
                    catch { }
                }
        }
    }

    // Kayıt defteri, hizmet ve görev artıklarını yedekleyip kaldırır
    static class RegCleaner
    {
        public static void Remove(Leftover l, Session s, Outcome o)
        {
            string why = null;
            try
            {
                if (l.Kind == Kind.RegKey || l.Kind == Kind.RegValue)
                {
                    int c = l.Path.IndexOf('\\'); string hive = l.Path.Substring(0, c), sub = l.Path.Substring(c + 1);
                    if (l.Kind == Kind.RegKey) why = Guard.CheckReg(hive, sub);
                    else if (!Regex.IsMatch(sub, @"^Software\\(WOW6432Node\\)?Microsoft\\Windows\\CurrentVersion\\(Run|RunOnce)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) why = "Bu kayıt alanına dokunulmaz.";
                    if (why == null)
                        using (var k = Reg.Root(hive).OpenSubKey(sub)) if (k == null) { o.Done++; return; }
                    if (why == null && !s.Backup(l.Path)) why = "Yedeği alınamadı, bu yüzden silinmedi.";
                    if (why == null)
                    {
                        if (l.Kind == Kind.RegKey) Reg.Root(hive).DeleteSubKeyTree(sub, false);
                        else using (var k = Reg.Root(hive).OpenSubKey(sub, true)) k.DeleteValue(l.Value, false);
                    }
                }
                else if (l.Kind == Kind.Service)
                {
                    if (l.Path.IndexOfAny(new[] { '"', '\\', '/' }) >= 0) why = "Geçersiz hizmet adı.";
                    else if (!s.Backup(@"HKLM\SYSTEM\CurrentControlSet\Services\" + l.Path)) why = "Yedeği alınamadı, bu yüzden silinmedi.";
                    else
                    {
                        Run.Hidden(Run.Sys("sc.exe"), "stop \"" + l.Path + "\"", 30000);
                        int r = Run.Hidden(Run.Sys("sc.exe"), "delete \"" + l.Path + "\"", 30000);
                        if (r != 0) why = "Hizmet silinemedi (" + r + ").";
                    }
                }
                else if (l.Kind == Kind.Task)
                {
                    string f = Path.Combine(Environment.SystemDirectory, "Tasks") + l.Path;
                    if (l.Path.IndexOf('"') >= 0 || l.Path.IndexOf("..") >= 0) why = "Geçersiz görev adı.";
                    else
                    {
                        File.Copy(f, Path.Combine(s.Dir, "gorev-" + Path.GetFileName(l.Path) + ".xml"), true);
                        int r = Run.Hidden(Run.Sys("schtasks.exe"), "/delete /tn \"" + l.Path + "\" /f", 30000);
                        if (r != 0) why = "Görev silinemedi (" + r + ").";
                    }
                }
            }
            catch (Exception x) { why = x.Message; }
            if (why != null) o.Failures.Add(new Failure { Path = l.Text, Why = why });
            else { o.Done++; s.Log("Kaldırıldı: " + l.Text); }
        }
    }

    static class Lnk
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int cch, IntPtr fd, uint flags);
            void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int cch); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int cch); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int cch); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int cch, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        public static string Target(string lnk)
        {
            object o = null;
            try
            {
                o = new ShellLink(); ((IPersistFile)o).Load(lnk, 0);
                var sb = new StringBuilder(1024); ((IShellLinkW)o).GetPath(sb, sb.Capacity, IntPtr.Zero, 4);
                return Environment.ExpandEnvironmentVariables(sb.ToString());
            }
            catch { return null; }
            finally { if (o != null) Marshal.ReleaseComObject(o); }
        }
        public static void Create(string lnk, string target)
        {
            object o = new ShellLink(); ((IShellLinkW)o).SetPath(target); ((IPersistFile)o).Save(lnk, true); Marshal.ReleaseComObject(o);
        }
    }
}
