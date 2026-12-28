using System;
using System.Collections.Generic;
using System.IO;

namespace Kokten
{
    // Silinmesine asla izin verilmeyen yerler. Her silme işlemi, arayüzden bağımsız olarak buradan geçer.
    static class Guard
    {
        static readonly StringComparison IC = StringComparison.OrdinalIgnoreCase;
        static HashSet<string> exact;      // kendisi (ve onu içeren üst klasörler) silinemez, içindekiler silinebilir
        static List<string> sealedDirs;    // kendisi de içindekiler de silinemez
        static List<string> own;           // Kökten'in exe'si ve yedekleri
        static List<string> startMenus;    // mühürlü alan içindeki istisnalar
        static string users;

        static string Env(string n) { return Environment.GetEnvironmentVariable(n); }
        static string Clean(string p) { return string.IsNullOrEmpty(p) ? null : p.TrimEnd('\\'); }

        static void Init()
        {
            if (exact != null) return;
            var ex = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var se = new List<string>(); var sm = new List<string>();
            Action<string> E = p => { p = Clean(p); if (p != null && p.Length > 2) ex.Add(p); };
            Action<string> S = p => { p = Clean(p); if (p != null && p.Length > 2) { ex.Add(p); se.Add(p); } };

            string win = Env("SystemRoot") ?? @"C:\Windows";
            string sys = win.Substring(0, 2);
            S(win);
            foreach (var n in new[] { "Recovery", "Boot", "EFI", "bootmgr", "BOOTNXT", "BOOTSECT.BAK", "$WinREAgent", "Config.Msi", "Documents and Settings", "DumpStack.log.tmp" })
                S(sys + "\\" + n);

            var pfs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var v in new[] { Env("ProgramFiles"), Env("ProgramW6432"), Env("ProgramFiles(x86)"), sys + @"\Program Files", sys + @"\Program Files (x86)" })
                if (v != null) pfs.Add(Clean(v));
            foreach (var pf in pfs)
            {
                E(pf); E(pf + @"\Common Files"); E(pf + @"\Microsoft");
                foreach (var n in new[] { "WindowsApps", "ModifiableWindowsApps", "Windows Defender", "Windows Defender Advanced Threat Protection",
                    "Windows NT", "Windows Security", "WindowsPowerShell", "Internet Explorer", "Windows Mail", "Windows Media Player", "Windows Photo Viewer",
                    "Windows Sidebar", @"Common Files\microsoft shared", @"Common Files\System", @"Common Files\Services" }) S(pf + "\\" + n);
            }

            string pd = Clean(Env("ProgramData") ?? sys + @"\ProgramData");
            E(pd); S(pd + @"\Microsoft"); S(pd + @"\Package Cache"); S(pd + @"\USOPrivate"); S(pd + @"\USOShared"); S(pd + @"\Packages"); S(pd + @"\ssh");
            sm.Add(pd + @"\Microsoft\Windows\Start Menu\Programs");

            string prof = Clean(Env("USERPROFILE") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            users = Clean(Path.GetDirectoryName(prof));
            E(users); E(prof);
            foreach (var f in new[] { Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyPictures,
                Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory,
                Environment.SpecialFolder.CommonDocuments, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData })
                E(Environment.GetFolderPath(f));
            E(Native.KnownFolder("374DE290-123F-4565-9164-39C4925E467B")); // İndirilenler
            E(Env("OneDrive")); E(Env("OneDriveConsumer")); E(Env("OneDriveCommercial"));
            own = new List<string> { Store.Root };
            try { own.Add(System.Reflection.Assembly.GetEntryAssembly().Location); } catch { }

            foreach (var x in new List<string>(ex)) if (x.Length <= 3) ex.Remove(x);
            exact = ex; sealedDirs = se; startMenus = sm;
        }

        public static bool Same(string a, string b) { return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), IC); }
        // child, parent'ın kendisi mi ya da içinde mi
        public static bool Under(string child, string parent)
        {
            child = child.TrimEnd('\\'); parent = parent.TrimEnd('\\');
            return child.Equals(parent, IC) || child.StartsWith(parent + "\\", IC);
        }

        public static string Normalize(string p, out string why)
        {
            why = null;
            if (string.IsNullOrWhiteSpace(p)) { why = "Yol boş."; return null; }
            p = p.Trim('"').Replace('/', '\\');
            if (p.StartsWith(@"\\?\")) p = Native.Short(p);
            if (p.StartsWith(@"\\.\") || p.StartsWith(@"\\?")) { why = "Bu bir aygıt yolu, dosya değil."; return null; }
            bool drive = p.Length >= 3 && char.IsLetter(p[0]) && p[1] == ':' && p[2] == '\\';
            if (!drive && !p.StartsWith(@"\\")) { why = "Tam yol gerekli."; return null; }
            if (p.IndexOf(':', 2) >= 0 || p.IndexOfAny(new[] { '*', '?', '<', '>', '|' }) >= 0) { why = "Yol geçersiz karakter içeriyor."; return null; }
            string t = p.TrimEnd('\\');
            // Windows sondaki nokta/boşluğu atar; bu yüzden yanlış dosyayı silme ihtimali doğar
            foreach (var seg in t.Substring(2).Split('\\'))
                if (seg != "." && seg != ".." && seg.Length > 0 && (seg.EndsWith(".") || seg.EndsWith(" "))) { why = "Adı nokta veya boşlukla bitiyor, güvenle ayırt edilemiyor."; return null; }
            try { p = Path.GetFullPath(p); } catch { why = "Yol okunamadı."; return null; }
            p = Native.LongName(p.TrimEnd('\\'));
            return p.TrimEnd('\\');
        }

        // null = silinebilir; aksi halde neden silinemeyeceği
        public static string Check(string path)
        {
            string why; string p = Normalize(path, out why);
            if (p == null) return why;
            why = CheckOne(p);
            if (why != null) return why;
            string real = Native.ResolveParent(p);
            if (!Same(real, p)) { why = CheckOne(real.TrimEnd('\\')); if (why != null) return why; }
            var e = Fs.Get(p);
            if (e != null && e.IsLink && (e.Attr & Native.AttrSystem) != 0 && (e.Attr & Native.AttrHidden) != 0) return "Windows'un uyumluluk bağlantısı.";
            return null;
        }

        static string CheckOne(string p)
        {
            Init();
            if (p.Length <= 3) return "Bir sürücünün tamamı silinemez.";
            if (p.StartsWith(@"\\")) { if (p.Substring(2).Split('\\').Length < 3) return "Ağ paylaşımının tamamı silinemez."; }
            else
            {
                string rel = p.Substring(3); string first = rel.Split('\\')[0].ToLowerInvariant();
                if (first == "$recycle.bin" || first == "system volume information") return "Windows'un sistem klasörü.";
                if (rel.IndexOf('\\') < 0 && (first == "pagefile.sys" || first == "hiberfil.sys" || first == "swapfile.sys")) return "Windows'un sistem dosyası.";
            }

            foreach (var m in startMenus) if (Under(p, m) && !Same(p, m)) return null;
            foreach (var s in own) if (Under(p, s) || Under(s, p)) return "Kökten'in kendi dosyaları burada.";
            foreach (var s in sealedDirs) if (Under(p, s)) return "Windows'un parçası.";
            foreach (var e in exact) if (Under(e, p)) return Same(e, p) ? "Windows'un veya hesabının ana klasörü." : "İçinde korunan bir klasör var: " + e;

            // Tüm kullanıcı profilleri için aynı kural
            if (Under(p, users) && !Same(p, users))
            {
                var parts = p.Substring(users.Length + 1).Split('\\');
                if (parts.Length == 1) return "Kullanıcı hesabının klasörü.";
                string r = string.Join("\\", parts, 1, parts.Length - 1).ToLowerInvariant();
                if (parts.Length == 2 && r.StartsWith("ntuser")) return "Hesap ayarlarının dosyası.";
                switch (r)
                {
                    case "appdata": case @"appdata\local": case @"appdata\roaming": case @"appdata\locallow":
                    case @"appdata\local\temp": case @"appdata\local\programs": case @"appdata\local\packages":
                    case @"appdata\local\microsoft": case @"appdata\roaming\microsoft": case @"appdata\locallow\microsoft":
                    case "desktop": case "documents": case "downloads": case "pictures": case "music": case "videos":
                    case "contacts": case "favorites": case "links": case "saved games": case "searches":
                        return "Windows'un veya hesabının ana klasörü.";
                }
                foreach (var b in new[] { @"appdata\local\microsoft\windows", @"appdata\roaming\microsoft\windows", @"appdata\local\microsoft\windowsapps",
                    @"appdata\roaming\microsoft\protect", @"appdata\roaming\microsoft\crypto", @"appdata\roaming\microsoft\credentials", @"appdata\local\microsoft\credentials", @"appdata\local\microsoft\vault" })
                    if (Under(r, b) && !r.StartsWith(@"appdata\roaming\microsoft\windows\start menu\programs\")) return "Windows'un parçası.";
            }
            return null;
        }

        static readonly HashSet<string> regBlock = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Microsoft", "Classes", "Policies", "WOW6432Node", "RegisteredApplications", "Clients", "ODBC", "OpenSSH", "Partner", "Windows",
            "DefaultUserEnvironment", "Khronos", "Intel", "AppDataLow", "Netscape", "SyncEngines", "Setup", "dotnet", "Wine" };

        // Kayıt defterinde yalnızca program anahtarları silinebilir
        public static string CheckReg(string hive, string sub)
        {
            if (hive != "HKLM" && hive != "HKCU") return "Bu kayıt alanına dokunulmaz.";
            if (string.IsNullOrEmpty(sub) || sub.IndexOf('"') >= 0) return "Geçersiz anahtar.";
            var s = new List<string>(sub.Split('\\'));
            if (s.Contains("")) return "Geçersiz anahtar.";
            if (!s[0].Equals("Software", IC)) return "Bu kayıt alanına dokunulmaz.";
            s.RemoveAt(0);
            if (s.Count > 0 && s[0].Equals("WOW6432Node", IC)) s.RemoveAt(0);
            if (s.Count == 0) return "Ana anahtar silinemez.";
            string j = string.Join("\\", s.ToArray());
            foreach (var ok in new[] { @"Microsoft\Windows\CurrentVersion\Uninstall\", @"Microsoft\Windows\CurrentVersion\App Paths\" })
                if (j.StartsWith(ok, IC) && j.Length > ok.Length && j.IndexOf('\\', ok.Length) < 0) return null;
            return regBlock.Contains(s[0]) ? "Windows'un kayıt anahtarı." : null;
        }
    }
}
