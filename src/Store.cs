using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Kokten
{
    // Geçmiş ve kayıt defteri yedekleri: %LOCALAPPDATA%\Kokten
    class Session
    {
        public string Dir; public string Title; public DateTime When;
        readonly StringBuilder log = new StringBuilder();
        int n;

        public static Session Begin(string title)
        {
            var s = new Session { Title = title, When = DateTime.Now };
            string name = s.When.ToString("yyyyMMdd-HHmmss-fff");
            s.Dir = Path.Combine(Store.Root, "Gecmis", name);
            Directory.CreateDirectory(s.Dir);
            s.Save();
            return s;
        }
        public void Log(string line) { log.AppendLine(line); }
        public void Save() { File.WriteAllText(Path.Combine(Dir, "kayit.txt"), Title + "\r\n" + log, new UTF8Encoding(true)); }

        // Anahtarı .reg olarak yedekler; yedek alınamazsa false döner ve silme yapılmaz
        public bool Backup(string fullKey)
        {
            if (fullKey.IndexOf('"') >= 0) return false;
            string f = Path.Combine(Dir, "yedek-" + (++n).ToString("000") + ".reg");
            int code = Run.Hidden(Run.Sys("reg.exe"), "export \"" + fullKey + "\" \"" + f + "\" /y", 30000);
            return code == 0 && File.Exists(f) && new FileInfo(f).Length > 40;
        }
        public string[] RegFiles() { try { return Directory.GetFiles(Dir, "yedek-*.reg"); } catch { return new string[0]; } }
    }

    static class Store
    {
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kokten");

        public static List<Session> All()
        {
            var r = new List<Session>();
            string g = Path.Combine(Root, "Gecmis");
            if (!Directory.Exists(g)) return r;
            foreach (var d in Directory.GetDirectories(g))
            {
                try
                {
                    var lines = File.ReadAllLines(Path.Combine(d, "kayit.txt"));
                    r.Add(new Session { Dir = d, Title = lines.Length > 0 ? lines[0] : "", When = Directory.GetCreationTime(d) });
                }
                catch { }
            }
            r.Sort((a, b) => string.CompareOrdinal(b.Dir, a.Dir));
            return r;
        }
        public static void Clear()
        {
            string g = Path.Combine(Root, "Gecmis");
            if (Directory.Exists(g)) Directory.Delete(g, true);
        }
    }

    static class Run
    {
        public static string Sys(string exe) { return Path.Combine(Environment.SystemDirectory, exe); }

        public static int Hidden(string exe, string args, int timeoutMs)
        {
            string x; return Hidden(exe, args, timeoutMs, out x);
        }
        public static int Hidden(string exe, string args, int timeoutMs, out string output)
        {
            output = "";
            try
            {
                var si = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
                using (var p = Process.Start(si))
                {
                    var sb = new StringBuilder();
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.BeginOutputReadLine();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return -2; }
                    p.WaitForExit();
                    lock (sb) output = sb.ToString();
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }
        public static int PowerShell(string script, int timeoutMs, out string output)
        {
            string b = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue';[Console]::OutputEncoding=[Text.Encoding]::UTF8;" + script));
            return Hidden(Sys(@"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + b, timeoutMs, out output);
        }
    }

    static class Fmt
    {
        public static string Size(long b)
        {
            if (b <= 0) return "0 KB";
            double v = b / 1024.0; string[] u = { "KB", "MB", "GB", "TB" }; int i = 0;
            while (v >= 1000 && i < 3) { v /= 1024; i++; }
            return v.ToString(v < 10 && i > 0 ? "0.0" : "0", new System.Globalization.CultureInfo("tr-TR")) + " " + u[i];
        }
    }
}
