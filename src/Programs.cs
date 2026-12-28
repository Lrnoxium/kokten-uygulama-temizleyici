using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Kokten
{
    class Program
    {
        public string Name = "", Publisher = "", Version = "", Date = "";
        public long Bytes;
        public string InstallLocation, Icon, Uninstall;
        public string Hive, RegPath;      // kayıt defterindeki kaldırma anahtarı
        public string Package;            // Mağaza uygulamasıysa paket adı
        public bool IsStore { get { return Package != null; } }

        public bool StillRegistered()
        {
            if (RegPath == null) return false;
            using (var k = Reg.Root(Hive).OpenSubKey(RegPath)) return k != null && k.GetValue("DisplayName") != null;
        }

        // Başka programların da ihtiyaç duyduğu bileşenler
        public bool IsShared { get { return Regex.IsMatch(Name, @"Visual C\+\+|\.NET|Redistributable|WebView2|DirectX|Vulkan|Driver|Sürücü|Windows SDK|Runtime", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); } }

        public string Folder() // programın kendi klasörü; güvenle bilinemiyorsa null
        {
            foreach (var c in new[] { Unquote(InstallLocation), DirOf(IconFile()), DirOf(Programs.SplitExe(Uninstall)) })
            {
                if (string.IsNullOrEmpty(c)) continue;
                string d = c.TrimEnd('\\'), why;
                string last = Path.GetFileName(d).ToLowerInvariant();
                if (last == "bin" || last == "uninstall" || last == "uninst" || last == "_uninst") d = Path.GetDirectoryName(d) ?? d;
                d = Guard.Normalize(d, out why);
                if (d == null || Guard.Check(d) != null) continue;
                return d;
            }
            return null;
        }
        static string DirOf(string f) { try { return string.IsNullOrEmpty(f) || !Path.IsPathRooted(f) ? null : Path.GetDirectoryName(f); } catch { return null; } }
        static string Unquote(string s) { return s == null ? null : Environment.ExpandEnvironmentVariables(s.Trim().Trim('"')); }
        public string IconFile() { int i; return IconFile(out i); }
        public string IconFile(out int index)
        {
            index = 0; if (string.IsNullOrEmpty(Icon)) return null;
            string s = Unquote(Icon); int c = s.LastIndexOf(',');
            if (c > 2) { if (int.TryParse(s.Substring(c + 1).Trim(), out index)) s = s.Substring(0, c).Trim().Trim('"'); }
            return s;
        }
    }

    static class Reg
    {
        public static RegistryKey Root(string hive) { return hive == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser; }
        public static string S(RegistryKey k, string n) { var v = k.GetValue(n); return v == null ? null : v.ToString().Trim('\0', ' '); }
    }

    static class Programs
    {
        const string U = @"Microsoft\Windows\CurrentVersion\Uninstall";

        public static List<Program> Installed()
        {
            var r = new List<Program>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var src in new[] { "HKLM|Software\\" + U, @"HKLM|Software\WOW6432Node\" + U, "HKCU|Software\\" + U, @"HKCU|Software\WOW6432Node\" + U })
            {
                var a = src.Split('|');
                using (var root = Reg.Root(a[0]).OpenSubKey(a[1]))
                {
                    if (root == null) continue;
                    foreach (var name in root.GetSubKeyNames())
                    {
                        try
                        {
                            using (var k = root.OpenSubKey(name))
                            {
                                if (k == null) continue;
                                string dn = Reg.S(k, "DisplayName"), un = Reg.S(k, "UninstallString");
                                if (string.IsNullOrEmpty(dn) || Reg.S(k, "SystemComponent") == "1" || !string.IsNullOrEmpty(Reg.S(k, "ParentKeyName"))) continue;
                                string rt = Reg.S(k, "ReleaseType") ?? "";
                                if (rt.IndexOf("Update", StringComparison.OrdinalIgnoreCase) >= 0 || rt.IndexOf("Hotfix", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                bool msi = Reg.S(k, "WindowsInstaller") == "1" && Regex.IsMatch(name, @"^\{[0-9A-Fa-f\-]{36}\}$");
                                if (msi) un = "MsiExec.exe /X" + name;
                                if (string.IsNullOrEmpty(un)) continue;
                                var p = new Program { Name = dn, Publisher = Reg.S(k, "Publisher") ?? "", Version = Reg.S(k, "DisplayVersion") ?? "", Uninstall = un,
                                    InstallLocation = Reg.S(k, "InstallLocation"), Icon = Reg.S(k, "DisplayIcon"), Hive = a[0], RegPath = a[1] + "\\" + name };
                                long kb; if (long.TryParse(Reg.S(k, "EstimatedSize"), out kb) && kb > 0) p.Bytes = kb * 1024;
                                string d = Reg.S(k, "InstallDate"); DateTime dt;
                                if (d != null && DateTime.TryParseExact(d, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out dt)) p.Date = dt.ToString("yyyy-MM-dd");
                                if (seen.Add(p.Hive + p.Name + "|" + p.Version + "|" + p.Uninstall)) r.Add(p);
                            }
                        }
                        catch (System.Security.SecurityException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
            }
            Sort(r); return r;
        }

        static void Sort(List<Program> l) { var c = new System.Globalization.CultureInfo("tr-TR").CompareInfo; l.Sort((x, y) => c.Compare(x.Name, y.Name, System.Globalization.CompareOptions.IgnoreCase)); }

        public static List<Program> StoreApps()
        {
            var r = new List<Program>(); string o;
            Run.PowerShell("$n=@{};Get-StartApps|%{$f=($_.AppID -split '!')[0];if(-not $n[$f]){$n[$f]=$_.Name}};" +
                "Get-AppxPackage|?{-not $_.IsFramework -and -not $_.NonRemovable -and -not $_.IsResourcePackage -and $_.SignatureKind -eq 'Store' -and $n[$_.PackageFamilyName]}|" +
                "%{$n[$_.PackageFamilyName]+\"`t\"+$_.PackageFullName+\"`t\"+$_.Version+\"`t\"+$_.Publisher}", 60000, out o);
            foreach (var line in o.Split('\n'))
            {
                var c = line.TrimEnd('\r').Split('\t');
                if (c.Length < 4 || !SafePackage(c[1])) continue;
                var m = Regex.Match(c[3], @"(?:^|,\s*)O=(""[^""]+""|[^,]+)");
                r.Add(new Program { Name = c[0], Package = c[1], Version = c[2], Publisher = m.Success ? m.Groups[1].Value.Trim('"') : "" });
            }
            Sort(r); return r;
        }
        static bool SafePackage(string s) { return Regex.IsMatch(s, @"^[A-Za-z0-9._~\-]+$"); }

        public static bool RemoveStoreApp(Program p)
        {
            if (!SafePackage(p.Package)) return false;
            string o;
            int c = Run.PowerShell("try{Remove-AppxPackage -Package '" + p.Package + "' -ErrorAction Stop;'OK'}catch{'HATA'}", 180000, out o);
            return c == 0 && o.Contains("OK");
        }

        public static bool RestorePoint(string name)
        {
            string o;
            int c = Run.PowerShell("try{Checkpoint-Computer -Description '" + name.Replace("'", "''") + "' -RestorePointType APPLICATION_UNINSTALL -ErrorAction Stop -WarningAction Stop;'OK'}catch{'HATA'}", 240000, out o);
            return c == 0 && o.Contains("OK");
        }

        // "C:\Program Files\X\unins.exe /S" gibi tırnaksız satırlarda exe'yi ayırır
        public static string SplitExe(string cmd) { string a; return SplitExe(cmd, out a); }
        public static string SplitExe(string cmd, out string args)
        {
            args = ""; if (string.IsNullOrEmpty(cmd)) return null;
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (cmd[0] == '"') { int q = cmd.IndexOf('"', 1); if (q < 0) return cmd.Trim('"'); args = cmd.Substring(q + 1).Trim(); return cmd.Substring(1, q - 1); }
            for (int i = cmd.IndexOf(' '); i > 0; i = cmd.IndexOf(' ', i + 1))
                if (File.Exists(cmd.Substring(0, i))) { args = cmd.Substring(i + 1).Trim(); return cmd.Substring(0, i); }
            if (File.Exists(cmd)) return cmd;
            var m = Regex.Match(cmd, @"^(.+?\.exe)(?:\s+(.*))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (m.Success) { args = m.Groups[2].Value; return m.Groups[1].Value; }
            return cmd;
        }

        // Programın kendi kaldırıcısını açar
        public static Process StartUninstaller(Program p)
        {
            string args, exe = SplitExe(p.Uninstall, out args);
            if (Path.GetFileNameWithoutExtension(exe).Equals("msiexec", StringComparison.OrdinalIgnoreCase))
            {
                exe = Run.Sys("msiexec.exe");
                args = Regex.Replace(args, @"^/I\s*(?=\{)", "/X", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            else if (Path.IsPathRooted(exe) && !File.Exists(exe)) throw new FileNotFoundException("Kaldırıcı bulunamadı: " + exe);
            var si = new ProcessStartInfo(exe, args) { UseShellExecute = true };
            if (Path.IsPathRooted(exe)) si.WorkingDirectory = Path.GetDirectoryName(exe);
            return Process.Start(si);
        }
    }
}
