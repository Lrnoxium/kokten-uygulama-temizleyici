using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Kokten
{
    // Dosya sistemine doğrudan erişim. Uzun yollar (260+ karakter) ve bağlantılar (junction/symlink) burada ele alınır.
    static class Native
    {
        public const uint AttrReadOnly = 0x1, AttrHidden = 0x2, AttrSystem = 0x4, AttrDir = 0x10, AttrReparse = 0x400,
            AttrOffline = 0x1000, AttrRecallOpen = 0x40000, AttrRecallData = 0x400000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct FindData
        {
            public uint Attributes;
            public uint CreateLow, CreateHigh, AccessLow, AccessHigh, WriteLow, WriteHigh;
            public uint SizeHigh, SizeLow;
            public uint Tag;
            public uint Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct FileInfoByHandle
        {
            public uint Attributes, CreateLow, CreateHigh, AccessLow, AccessHigh, WriteLow, WriteHigh;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindFirstFileW(string path, out FindData data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool FindNextFileW(IntPtr h, out FindData data);
        [DllImport("kernel32.dll")] public static extern bool FindClose(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool DeleteFileW(string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool RemoveDirectoryW(string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetFileAttributesW(string path, uint attr);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool MoveFileExW(string from, string to, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetFileInformationByHandle(SafeFileHandle h, out FileInfoByHandle info);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetFinalPathNameByHandleW(SafeFileHandle h, StringBuilder sb, uint len, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetLongPathNameW(string path, StringBuilder sb, uint len);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] inb, int inLen, byte[] outb, int outLen, out int ret, IntPtr ov);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ShFileOp
        {
            public IntPtr hwnd; public uint func; public IntPtr from; public IntPtr to; public ushort flags;
            [MarshalAs(UnmanagedType.Bool)] public bool aborted; public IntPtr maps; public IntPtr title;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref ShFileOp op);
        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern uint ExtractIconExW(string file, int index, IntPtr[] large, IntPtr[] small, uint n);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);

        // Yönetici olarak çalışırken Gezgin'den sürükle-bırak için gerekli
        [DllImport("shell32.dll")] public static extern void DragAcceptFiles(IntPtr hwnd, bool accept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern uint DragQueryFileW(IntPtr drop, uint i, StringBuilder sb, uint len);
        [DllImport("shell32.dll")] public static extern void DragFinish(IntPtr drop);
        [DllImport("user32.dll")] public static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, uint msg, uint action, IntPtr s);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr hwnd, string app, string id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageW(IntPtr hwnd, int msg, IntPtr w, string l);

        [StructLayout(LayoutKind.Sequential)] struct RmUniqueProcess { public int Pid; public uint Low, High; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct RmProcessInfo
        {
            public RmUniqueProcess Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Service;
            public int Type; public uint Status; public uint Session; [MarshalAs(UnmanagedType.Bool)] public bool Restartable;
        }
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint h, int flags, StringBuilder key);
        [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint h);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmRegisterResources(uint h, uint nFiles, string[] files, uint nApps, IntPtr apps, uint nSvc, string[] svc);
        [DllImport("rstrtmgr.dll")]
        static extern int RmGetList(uint h, out uint needed, ref uint count, [In, Out] RmProcessInfo[] info, ref uint reasons);

        public static string Long(string p)
        {
            if (p.StartsWith(@"\\?\")) return p;
            if (p.StartsWith(@"\\")) return @"\\?\UNC\" + p.Substring(2);
            return @"\\?\" + p;
        }
        public static string Short(string p)
        {
            if (p.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + p.Substring(8);
            if (p.StartsWith(@"\\?\")) return p.Substring(4);
            return p;
        }

        public static string KnownFolder(string guid)
        {
            IntPtr p = IntPtr.Zero;
            try
            {
                if (SHGetKnownFolderPath(new Guid(guid), 0x4000, IntPtr.Zero, out p) != 0) return null;
                return Marshal.PtrToStringUni(p);
            }
            catch { return null; }
            finally { if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); }
        }

        // Yolun üst klasöründeki bağlantıları çözer; son parçanın kendisi izlenmez.
        public static string ResolveParent(string path)
        {
            string parent = Path.GetDirectoryName(path);
            if (parent == null) return path;
            using (var h = CreateFileW(Long(parent), 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
            {
                if (h.IsInvalid) return path;
                var sb = new StringBuilder(33000);
                uint n = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                if (n == 0 || n >= sb.Capacity) return path;
                return Path.Combine(Short(sb.ToString()), Path.GetFileName(path));
            }
        }

        public static string LongName(string path)
        {
            var sb = new StringBuilder(33000);
            uint n = GetLongPathNameW(Long(path), sb, (uint)sb.Capacity);
            return n == 0 || n >= sb.Capacity ? path : Short(sb.ToString());
        }

        // Dönüş: null = silindi, aksi halde neden
        public static string Recycle(IntPtr owner, string path)
        {
            string root = Path.GetPathRoot(path);
            DriveType t = DriveType.Unknown;
            try { if (!root.StartsWith(@"\\")) t = new DriveInfo(root).DriveType; } catch { }
            if (t != DriveType.Fixed)
                return "Bu sürücüde Çöp Kutusu yok (ağ sürücüsü veya USB bellek). “Kalıcı sil” seçeneğini kullan.";
            if (path.Length >= 260) return "Yol Çöp Kutusu için fazla uzun. “Kalıcı sil” seçeneğini kullan.";
            var op = new ShFileOp();
            op.hwnd = owner; op.func = 3;
            op.from = Marshal.StringToHGlobalUni(path + "\0");
            // ALLOWUNDO | NOCONFIRMATION | SILENT | NOERRORUI | WANTNUKEWARNING
            op.flags = 0x40 | 0x10 | 0x4 | 0x400 | 0x4000;
            try
            {
                int r = SHFileOperationW(ref op);
                if (op.aborted) return "İşlemi iptal ettin.";
                if (Fs.Get(path) == null) return null;
                return r == 0 ? "Bir kısmı silinemedi." : ErrorText(r == 0x20 ? 32 : r == 0x78 ? 5 : r);
            }
            finally { Marshal.FreeHGlobal(op.from); }
        }

        public static List<string> Lockers(IEnumerable<string> files)
        {
            var names = new List<string>();
            uint h = 0; bool open = false;
            try
            {
                if (RmStartSession(out h, 0, new StringBuilder(64)) != 0) return names;
                open = true;
                var arr = new List<string>(files).ToArray();
                if (RmRegisterResources(h, (uint)arr.Length, arr, 0, IntPtr.Zero, 0, null) != 0) return names;
                uint need, count = 32, why = 0;
                var info = new RmProcessInfo[32];
                if (RmGetList(h, out need, ref count, info, ref why) == 0)
                    for (int i = 0; i < count; i++)
                        if (!string.IsNullOrEmpty(info[i].AppName) && !names.Contains(info[i].AppName)) names.Add(info[i].AppName);
            }
            catch { }
            finally { if (open) try { RmEndSession(h); } catch { } }
            return names;
        }

        // true = SSD, false = HDD, null = bilinmiyor
        public static bool? IsSsd(string path)
        {
            try
            {
                string root = Path.GetPathRoot(path);
                if (root.Length < 2 || root[1] != ':') return null;
                using (var h = CreateFileW(@"\\.\" + root.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid) return null;
                    var q = new byte[12]; q[0] = 7; // StorageDeviceSeekPenaltyProperty
                    var o = new byte[12]; int ret;
                    if (!DeviceIoControl(h, 0x002D1400, q, q.Length, o, o.Length, out ret, IntPtr.Zero) || ret < 9) return null;
                    return o[8] == 0;
                }
            }
            catch { return null; }
        }

        public static string ErrorText(int code)
        {
            switch (code)
            {
                case 2: case 3: return "Bulunamadı.";
                case 5: return "Erişim reddedildi. Dosya kullanımda ya da Windows tarafından korunuyor.";
                case 19: return "Disk yazmaya karşı korumalı.";
                case 32: case 33: case 1224: return "Başka bir program kullanıyor.";
                case 145: return "Klasör boşaltılamadı.";
                default: return new Win32Exception(code).Message + " (" + code + ")";
            }
        }
    }

    class Entry
    {
        public string Path; public string Name; public uint Attr; public uint Tag; public long Size;
        public bool IsDir { get { return (Attr & Native.AttrDir) != 0; } }
        // Sadece gerçek bağlantılar (junction, symlink). OneDrive klasörleri de "reparse" taşır ama bağlantı değildir.
        public bool IsLink { get { return (Attr & Native.AttrReparse) != 0 && (Tag & 0x20000000) != 0; } }
        public bool IsCloudOnly { get { return (Attr & (Native.AttrOffline | Native.AttrRecallOpen | Native.AttrRecallData)) != 0; } }
    }

    static class Fs
    {
        static Entry Make(string path, ref Native.FindData d)
        {
            return new Entry { Path = path, Name = d.Name, Attr = d.Attributes, Tag = (d.Attributes & Native.AttrReparse) != 0 ? d.Tag : 0, Size = ((long)d.SizeHigh << 32) | d.SizeLow };
        }

        public static Entry Get(string path)
        {
            if (path.IndexOfAny(new[] { '*', '?' }) >= 0) return null;
            Native.FindData d;
            IntPtr h = Native.FindFirstFileW(Native.Long(path), out d);
            if (h == new IntPtr(-1)) return null;
            Native.FindClose(h);
            return Make(path, ref d);
        }

        public static List<Entry> List(string dir)
        {
            var r = new List<Entry>();
            Native.FindData d;
            IntPtr h = Native.FindFirstFileW(Native.Long(dir.TrimEnd('\\')) + @"\*", out d);
            if (h == new IntPtr(-1))
            {
                int e = Marshal.GetLastWin32Error();
                if (e == 2 || e == 3 || e == 18) return r;
                throw new Win32Exception(e);
            }
            try
            {
                do { if (d.Name != "." && d.Name != "..") r.Add(Make(dir.TrimEnd('\\') + "\\" + d.Name, ref d)); }
                while (Native.FindNextFileW(h, out d));
            }
            finally { Native.FindClose(h); }
            return r;
        }

        public static List<Entry> TryList(string dir)
        {
            try { return List(dir); } catch { return new List<Entry>(); }
        }

        // Bağlantıların içine girmeden sayar
        public static void Measure(string path, ref long files, ref long bytes, Func<bool> cancel)
        {
            var e = Get(path);
            if (e != null) Measure(e, ref files, ref bytes, cancel);
        }
        static void Measure(Entry e, ref long files, ref long bytes, Func<bool> cancel)
        {
            if (cancel != null && cancel()) return;
            if (e.IsLink) return;
            if (!e.IsDir) { files++; bytes += e.Size; return; }
            foreach (var c in TryList(e.Path)) Measure(c, ref files, ref bytes, cancel);
        }
    }
}
