using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Kokten
{
    enum Mode { Recycle = 0, Delete = 1, Wipe = 2 }

    class Failure { public string Path; public string Why; public bool CanSchedule; public bool Locked; }

    class Outcome
    {
        public long Files, Dirs, Bytes; public int Done, Settings; public bool Cancelled;
        public List<string> Removed = new List<string>();
        public List<Failure> Failures = new List<Failure>();
        public List<string> Notes = new List<string>();
        public void Note(string n) { if (!Notes.Contains(n)) Notes.Add(n); }
    }

    class Job
    {
        volatile bool cancel;
        public bool Cancelled { get { return cancel; } }
        public void Cancel() { cancel = true; }
        public Action<string, double> OnReport; // kesir < 0: belirsiz
        int last;
        public void Report(string text, double frac, bool force = false)
        {
            int now = Environment.TickCount;
            if (!force && unchecked(now - last) < 60) return;
            last = now;
            if (OnReport != null) OnReport(text, frac);
        }
    }

    class Eraser
    {
        readonly Mode mode; readonly Job job; readonly IntPtr owner;
        readonly Outcome o = new Outcome();
        readonly RandomNumberGenerator rng = RandomNumberGenerator.Create();
        long totalBytes, doneBytes;

        public Eraser(Mode m, Job j, IntPtr hwnd) { mode = m; job = j; owner = hwnd; }

        public Outcome Run(IList<string> paths)
        {
            if (mode == Mode.Wipe)
            {
                long f = 0;
                foreach (var p in paths) Fs.Measure(p, ref f, ref totalBytes, () => job.Cancelled);
            }
            int i = 0;
            foreach (var raw in paths)
            {
                if (job.Cancelled) { o.Cancelled = true; break; }
                i++;
                string why; string p = Guard.Normalize(raw, out why);
                if (p != null) why = Guard.Check(p);
                if (why != null) { o.Failures.Add(new Failure { Path = raw, Why = "Korunuyor: " + why }); continue; }
                var e = Fs.Get(p);
                if (e == null) { o.Removed.Add(raw); continue; } // zaten yok
                job.Report(Path.GetFileName(p), (double)(i - 1) / paths.Count, true);

                if (mode == Mode.Recycle)
                {
                    long f = 0, b = 0; Fs.Measure(p, ref f, ref b, () => job.Cancelled);
                    if (job.Cancelled) { o.Cancelled = true; break; }
                    why = Native.Recycle(owner, p);
                    if (why != null) { AddFailure(p, why, true); continue; }
                    o.Files += f; o.Bytes += b;
                }
                else if (!Remove(e)) { if (job.Cancelled) { o.Cancelled = true; break; } continue; }
                o.Done++; o.Removed.Add(raw);
            }
            return o;
        }

        void AddFailure(string path, string why, bool schedule)
        {
            var f = new Failure { Path = path, Why = why, CanSchedule = schedule };
            if (o.Failures.Count < 25)
            {
                var e = Fs.Get(path);
                var who = e != null && !e.IsDir ? Native.Lockers(new[] { path }) : new List<string>();
                if (who.Count > 0) { f.Why = "Şu program kullanıyor: " + string.Join(", ", who.ToArray()); f.Locked = true; }
            }
            o.Failures.Add(f);
        }

        bool Fail(string path) { int c = Marshal.GetLastWin32Error(); AddFailure(path, Native.ErrorText(c), c == 5 || c == 32 || c == 33 || c == 1224); return false; }

        bool Remove(Entry e)
        {
            if (job.Cancelled) return false;
            string lp = Native.Long(e.Path);

            if (e.IsLink) // yalnızca bağlantı kalkar, gösterdiği yer durur
            {
                bool ok = e.IsDir ? Native.RemoveDirectoryW(lp) : Native.DeleteFileW(lp);
                if (!ok) return Fail(e.Path);
                o.Note("Bağlantılar kaldırıldı, gösterdikleri klasörlere dokunulmadı.");
                return true;
            }
            if (e.IsDir)
            {
                bool all = true; List<Entry> kids;
                try { kids = Fs.List(e.Path); }
                catch (Win32Exception x) { AddFailure(e.Path, Native.ErrorText(x.NativeErrorCode), false); return false; }
                foreach (var k in kids) { if (!Remove(k)) all = false; if (job.Cancelled) return false; }
                if (!all) return false;
                if ((e.Attr & Native.AttrReadOnly) != 0) Native.SetFileAttributesW(lp, Native.AttrDir);
                if (!Native.RemoveDirectoryW(lp)) return Fail(e.Path);
                o.Dirs++; return true;
            }

            job.Report(e.Name, totalBytes > 0 ? (double)doneBytes / totalBytes : -1);
            if ((e.Attr & Native.AttrReadOnly) != 0) Native.SetFileAttributesW(lp, 0x80);
            if (mode == Mode.Wipe)
            {
                bool overwritten;
                if (!Overwrite(e, out overwritten)) return false;
                if (overwritten)
                {
                    string anon = Path.Combine(Path.GetDirectoryName(lp), Guid.NewGuid().ToString("N"));
                    if (Native.MoveFileExW(lp, anon, 0)) { if (!Native.DeleteFileW(anon)) return Fail(Native.Short(anon)); }
                    else if (!Native.DeleteFileW(lp)) return Fail(e.Path);
                    o.Files++; o.Bytes += e.Size; return true;
                }
            }
            if (!Native.DeleteFileW(lp)) return Fail(e.Path);
            o.Files++; o.Bytes += e.Size;
            return true;
        }

        bool Overwrite(Entry e, out bool did)
        {
            did = false;
            if (e.IsCloudOnly) { o.Note("Yalnızca bulutta duran dosyalar indirilmeden silindi, üzerine yazılmadı."); return true; }
            using (var h = Native.CreateFileW(Native.Long(e.Path), 0xC0000000, 0, IntPtr.Zero, 3, 0x80000000 | 0x08000000, IntPtr.Zero))
            {
                if (h.IsInvalid) return Fail(e.Path);
                Native.FileInfoByHandle inf;
                if (!Native.GetFileInformationByHandle(h, out inf)) return Fail(e.Path);
                if (inf.Links > 1)
                {
                    // Aynı içerik başka bir adla da duruyor; üzerine yazmak o dosyayı da bozar
                    o.Note("Başka bir yerde de kullanılan dosyaların (hard link) üzerine yazılmadı, yalnızca buradaki adı silindi.");
                    return true;
                }
                try
                {
                    using (var fs = new FileStream(h, FileAccess.ReadWrite, 1))
                    {
                        long left = fs.Length; var buf = new byte[1 << 20];
                        fs.Position = 0;
                        while (left > 0)
                        {
                            if (job.Cancelled) { AddFailure(e.Path, "Durduruldu; dosyanın bir kısmının üzerine yazıldı.", false); return false; }
                            rng.GetBytes(buf);
                            int n = (int)Math.Min(left, buf.Length);
                            fs.Write(buf, 0, n); left -= n; doneBytes += n;
                            job.Report(e.Name, totalBytes > 0 ? (double)doneBytes / totalBytes : -1);
                        }
                        fs.Flush(true);
                        fs.SetLength(0); fs.Flush(true);
                    }
                    did = true; return true;
                }
                catch (IOException x) { AddFailure(e.Path, "Üzerine yazılamadı: " + x.Message, false); return false; }
            }
        }

        // Kilitli dosyayı Windows bir sonraki açılışta siler
        public static bool ScheduleAtRestart(string path)
        {
            if (Guard.Check(path) != null) return false;
            var e = Fs.Get(path); if (e == null) return true;
            if (e.IsDir && !e.IsLink)
                foreach (var k in Fs.TryList(e.Path)) if (!ScheduleAtRestart(k.Path)) return false;
            return Native.MoveFileExW(Native.Long(path), null, 4);
        }
    }
}
